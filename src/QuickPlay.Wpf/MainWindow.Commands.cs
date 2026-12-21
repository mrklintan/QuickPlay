using QuickPlay.Core;
using QuickPlay.Desktop.Player;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Track = QuickPlay.Core.Track;

namespace QuickPlay.Desktop;

internal sealed partial class MainWindow
{
    bool confirming;

    void Advance(bool next, TimeSpan? automatic = null)
    {
        if (queue.Current is {} current && playback.CurrentTrack == current && !queue.IsCompleted(current) &&
            PlayedTrackPolicy.ShouldMarkCompleted(settings, played.Elapsed))
        {
            queue.MarkCurrentCompleted();
            ChangedQueue();
            RefreshList();
        }
        if (!queue.UpNext.Any(t => !queue.IsCompleted(t)))
        {
            _ = SiblingAsync(next, automatic);
            return;
        }
        StartTrack(() => automatic is {} offset
            ? playback.MoveNextAndPlayFrom(offset, settings.RemovePlayedTracks)
            : next ? playback.MoveNextAndPlay(settings.RemovePlayedTracks)
                   : playback.MovePreviousAndPlay(settings.RemovePlayedTracks));
    }

    async Task SiblingAsync(bool next, TimeSpan? automatic = null)
    {
        try
        {
            var navigator = new FolderNavigator();
            var folder = Directory.Exists(source)
                ? next ? navigator.MoveNext(source) : navigator.MovePrevious(source)
                : null;
            if (folder != null) await OpenAsync(folder, automatic);
            else Status.Text = L.Get("EndQueue");
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    static ShortcutGesture Gesture(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;
        return new(KeyInterop.VirtualKeyFromKey(key),
            (modifiers.HasFlag(ModifierKeys.Control) ? ShortcutModifiers.Control : 0) |
            (modifiers.HasFlag(ModifierKeys.Shift) ? ShortcutModifiers.Shift : 0) |
            (modifiers.HasFlag(ModifierKeys.Alt) ? ShortcutModifiers.Alt : 0) |
            (modifiers.HasFlag(ModifierKeys.Windows) ? ShortcutModifiers.Windows : 0));
    }

    void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Handled || confirming || InputFocus.ArrowsBelongTo(e.OriginalSource as DependencyObject)) return;
        var gesture = Gesture(e);
        if (gesture == new ShortcutGesture(79, ShortcutModifiers.Control))
        {
            e.Handled = true;
            if (!e.IsRepeat) ChooseFolder(this, e);
            return;
        }
        if (queue.Current == null) return;
        if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && Tracks.IsKeyboardFocusWithin &&
            Tracks.SelectedItem is TrackRow selected)
        {
            e.Handled = true;
            StartTrack(() => playback.SelectAndPlay(selected.Track, settings.RemovePlayedTracks));
            return;
        }
        if (new ShortcutManager(settings).Resolve(gesture) is not {} command) return;
        e.Handled = true;
        if (e.IsRepeat && command is ApplicationCommand.DeleteCurrentTrack or ApplicationCommand.PlayPause) return;
        Execute(command);
    }

    void RunCommand(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string name }) Execute(Enum.Parse<ApplicationCommand>(name));
    }

    internal void Execute(ApplicationCommand command)
    {
        if (queue.Current is not {} track) return;
        switch (command)
        {
            case ApplicationCommand.PlayPause: Toggle(this, new()); break;
            case ApplicationCommand.NextTrack: Advance(true); break;
            case ApplicationCommand.PreviousTrack: Advance(false); break;
            case ApplicationCommand.NextFolder: _ = SiblingAsync(true); break;
            case ApplicationCommand.PreviousFolder: _ = SiblingAsync(false); break;
            case ApplicationCommand.CopyCurrentTrack: FileAction(track, "Copy"); break;
            case ApplicationCommand.DeleteCurrentTrack: FileAction(track, "Recycle"); break;
            case ApplicationCommand.SeekBackwardShort: SeekSeconds(-settings.ShortSeekSeconds); break;
            case ApplicationCommand.SeekForwardShort: SeekSeconds(settings.ShortSeekSeconds); break;
            case ApplicationCommand.SeekBackwardLong: SeekSeconds(-settings.LongSeekSeconds); break;
            case ApplicationCommand.SeekForwardLong: SeekSeconds(settings.LongSeekSeconds); break;
        }
    }

    void SeekSeconds(double seconds) => ControlPlayback(() => playback.SeekBy(TimeSpan.FromSeconds(seconds)));

    void OpenTrackMenu(object sender, ContextMenuEventArgs e)
    {
        var row = e.CursorLeft < 0 ? Tracks.SelectedItem as TrackRow :
            (ItemsControl.ContainerFromElement(Tracks, e.OriginalSource as DependencyObject) as DataGridRow)?.Item as TrackRow;
        if (row == null) { e.Handled = true; return; }
        var track = row.Track;
        var menu = Tracks.ContextMenu;
        menu.Items.Clear();
        void Add(string id, Action action)
        {
            var item = new MenuItem { Header = L.Get(id) };
            item.Click += (_, _) => { if (queue.Tracks.Contains(track)) action(); };
            menu.Items.Add(item);
        }
        Add(queue.IsCompleted(track) ? "Unplayed" : "Played", () => TogglePlayed(track));
        Add("AllUnplayed", () => { queue.MarkAllUnplayed(); ChangedQueue(); played.Reset(); if (playback.IsPlaying) played.Start(); RefreshList(); });
        Add("Remove", () => RemoveTrack(track));
        menu.Items.Add(new Separator());
        Add("CopyCurrentTrack", () => FileAction(track, "Copy"));
        Add("Explorer", () => FileAction(track, "Explorer"));
        Add("DeleteCurrentTrack", () => FileAction(track, "Recycle"));
    }

    internal void TogglePlayed(Track track)
    {
        if (queue.IsCompleted(track))
        {
            queue.MarkUnplayed(track);
            if (track == queue.Current) { played.Reset(); if (playback.IsPlaying) played.Start(); }
        }
        else queue.MarkCompleted(track);
        ChangedQueue();
        RefreshList();
    }

    void ChangeVisibility(object sender, RoutedEventArgs e)
    {
        Layout.HidePlayed = HidePlayed.IsChecked == true;
        RefreshList();
    }

    void PlaybackMode(object sender, RoutedEventArgs e)
    {
        appearance.ContinuePlay = Continuous.IsChecked == true;
        appearance.DjMode = Dj.IsChecked == true;
        ApplyPlaybackSettings();
    }

    void Explore(object sender, RoutedEventArgs e)
    {
        if (queue.Current is {} track) FileAction(track, "Explorer");
    }

    internal void FileAction(Track track, string action)
    {
        try
        {
            var path = track.FilePath;
            if (!File.Exists(path)) { Status.Text = L.Get("Missing") + " " + path; return; }
            switch (action)
            {
                case "Copy":
                    Clipboard.SetFileDropList(new() { path });
                    Status.Text = L.Get("Copied") + " " + path;
                    break;
                case "Explorer": new ExplorerFileSelector().Select(path); break;
                case "Recycle":
                    confirming = true;
                    if (MessageBox.Show(this, path, L.Get("DeleteCurrentTrack"), MessageBoxButton.YesNo,
                            MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes ||
                        !queue.Tracks.Contains(track)) return;
                    var current = queue.Current;
                    var position = playback.Position;
                    var resume = playback.IsPlaying;
                    var release = current?.FilePath.Equals(path, StringComparison.OrdinalIgnoreCase) == true;
                    if (release) Unload();
                    try
                    {
                        if (new QuickPlay.WinUI.Services.ShellFileService().MoveToRecycleBinWithConfirmation(path))
                            RemoveTrack(track, true);
                    }
                    finally
                    {
                        if (release && queue.Current == current && File.Exists(path))
                        {
                            StartTrack(() => playback.PlayCurrentFrom(position));
                            if (!resume && playback.IsPlaying) ControlPlayback(() => playback.TogglePause());
                        }
                    }
                    break;
            }
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { confirming = false; }
    }

    internal void RemoveTrack(Track track, bool fileRemoved = false)
    {
        bool Keep(Track item) => item != track && (!fileRemoved ||
            !item.FilePath.Equals(track.FilePath, StringComparison.OrdinalIgnoreCase));
        var remaining = queue.Tracks.Where(Keep).ToArray();
        var restart = queue.Current != null && !Keep(queue.Current);
        queue.SetTracks(remaining, completed: queue.Completed.ToArray());
        ChangedQueue();
        if (remaining.Length == 0) ClearQueue();
        else if (restart) StartTrack(() => playback.PlayCurrent());
        else RefreshList();
    }

    void Unload()
    {
        analysis?.Cancel();
        player.Unload();
        played.Reset();
        Wave.SetData(null);
    }

    void ConfirmClear(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, L.Get("ClearPrompt"), L.Get("Clear"), MessageBoxButton.YesNo,
            MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes) ClearQueue();
    }

    internal void ClearQueue()
    {
        loading?.Cancel();
        Unload();
        queue.SetTracks([]);
        ChangedQueue();
        rows.Clear();
        waveformCache.Clear();
        source = "";
        Search.Clear();
        Status.Text = L.Get("Ready");
        RefreshList();
        RefreshPlayer();
    }
}
