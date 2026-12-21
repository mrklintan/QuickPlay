using Microsoft.Win32;
using QuickPlay.Audio;
using QuickPlay.Core;
using QuickPlay.Waveform;
using QuickPlay.Desktop.Player;
using QuickPlay.Desktop.Theme;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Wpf.Ui.Controls;

namespace QuickPlay.Desktop;

internal sealed partial class MainWindow : FluentWindow
{
    readonly string profile;
    readonly Appearance appearance;
    readonly ThemeService theme;
    internal IThemeService Themes => theme;
    readonly PlaybackQueue queue = new();
    readonly AudioPlayer player;
    readonly PlaybackController playback;
    readonly ApplicationSettings settings = new();
    readonly PlayerState state;
    readonly IWaveformAnalyzer analyzer;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(120) };
    CancellationTokenSource? loading, analysis;
    string source = "";
    bool paused, ended, choosingSource;
    readonly System.Diagnostics.Stopwatch played = new();

    internal MainWindow(string profile, IAudioBackend backend, IWaveformAnalyzer? analyzer = null)
    {
        this.profile = profile;
        sessions = new JsonPlaylistStore(Path.Combine(Path.GetDirectoryName(profile)!, "playlist.json"), profile);
        saves = new PlaylistSaveCoordinator(sessions);
        persist.Tick += async (_, _) =>
        {
            try { await SaveQueue(); }
            catch (IOException ex) { Status.Text = ex.Message; }
        };
        this.analyzer = analyzer ?? new BassWaveformAnalyzer();
        player = new AudioPlayer(backend);
        playback = new PlaybackController(queue, player, settings);
        state = new PlayerState(playback);
        appearance = Appearance.Load(profile);
        L.Use(appearance.Language);
        theme = new ThemeService(appearance);
        Names = new[] { L.Get("Artist"), L.Get("Title"), L.Get("Album"), L.Get("TrackNumber"), L.Get("Year"), L.Get("Genre"), L.Get("Comment"), L.Get("Bpm"), L.Get("Key"), L.Get("Energy"), L.Get("Grouping"), L.Get("Duration"), L.Get("FileName"), L.Get("Path"), L.Get("Disc"), L.Get("Type") };
        InitializeComponent();
        ApplyPlaybackSettings();
        theme.Apply(appearance.Theme, appearance.Accent);
        theme.ApplyDocking(Dock);
        Dock.LayoutFloatingWindowControlCreated += (_, e) =>
        {
            var window = e.LayoutFloatingWindowControl;
            window.PreviewKeyDown += KeyPressed;
            window.Loaded += (_, _) =>
            {
                var desktop = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                    SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
                if (desktop.IntersectsWith(new Rect(window.Left, window.Top, window.ActualWidth, 24))) return;
                window.Left = SystemParameters.WorkArea.Left + 32;
                window.Top = SystemParameters.WorkArea.Top + 32;
            };
        };
        RibbonBar.IsQuickAccessToolBarVisible = appearance.QuickAccess;
        RibbonBar.IsSimplified = appearance.Compact;
        InitializeDocking();
        HidePlayed.IsChecked = Layout.HidePlayed;
        Tracks.ContextMenu = new System.Windows.Controls.ContextMenu();
        Tracks.ContextMenuOpening += OpenTrackMenu;
        SourceInitialized += (_, _) => { theme.ApplyWindow(this); RestoreWindow(); };
        PlayingIndicator.Attach(Tracks, state, item => (item as TrackRow)?.Track.FilePath);
        Tracks.LoadingRow += (_, e) => StyleRow(e.Row);
        BuildColumns();
        timer.Tick += (_, _) => UpdateClock();
        timer.Start();
    }

    void ChooseFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(this) == true) _ = OpenAsync(dialog.FolderName);
    }

    void ChooseList(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = L.Get("Playlists") + "|*.m3u;*.m3u8" };
        if (dialog.ShowDialog(this) == true) _ = OpenAsync(dialog.FileName);
    }

    void DropSource(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths &&
            paths.FirstOrDefault(TrackCatalog.SourceExists) is {} path) _ = OpenAsync(path);
    }

    internal Task ReceiveSourceAsync(string path)
    {
        var launch = path.Length == 0 ? new LaunchSource("", false) : LaunchSource.Parse(path);
        if (launch == null || (!launch.LocalOnly && path.Length > 0 && !Path.IsPathFullyQualified(path))) return Task.CompletedTask;
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        // Keep listening while the metadata reader is working. A later selection supersedes it.
        if (path.Length > 0) _ = OpenAsync(launch.PathName, localOnly: launch.LocalOnly);
        return Task.CompletedTask;
    }

    internal async Task OpenAsync(string path, TimeSpan? automatic = null, PlaylistState? saved = null, bool localOnly = false)
    {
        if (saved == null && !TrackCatalog.SourceExists(path)) { Status.Text = L.Get("OpenError") + " " + path; return; }
        loading?.Cancel();
        using var request = loading = new CancellationTokenSource();
        var token = request.Token;
        choosingSource = true;
        Status.Text = L.Get("Reading") + " " + path;
        try
        {
            var failures = new List<PlaylistRestoreFailure>();
            bool Exists(PlaylistTrackState item)
            {
                token.ThrowIfCancellationRequested();
                if (File.Exists(item.Path)) return true;
                failures.Add(new(item.Path, L.Get("Missing")));
                return false;
            }
            var tracks = await Task.Run(() => saved == null ? new TrackCatalog().LoadFolder(path, localOnly)
                : saved.Tracks.Where(Exists).Select(t => new QuickPlay.Core.Track(t.Path)).ToArray(), token);
            if (token.IsCancellationRequested) return;
            choosingSource = false;
            var status = path;
            if (failures.Count > 0)
            {
                try { status = L.Get("Missing") + " · " + new PlaylistRestoreLogWriter().Write(path, failures); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { status = ex.Message; }
            }
            if (tracks.Count == 0) { Status.Text = L.Get("NoAudio") + " " + status; return; }
            source = path;
            waveformCache.Clear();
            var completed = saved?.Tracks.Where(t => t.Played).Select(t => t.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
            queue.SetTracks(tracks, tracks.FirstOrDefault(t => t.FilePath.Equals(saved?.CurrentTrack, StringComparison.OrdinalIgnoreCase)),
                tracks.Where(t => completed?.Contains(t.FilePath) == true));
            rows = tracks.ToDictionary(t => t, t => new TrackRow(t, TrackMetadata.FromFileName(t.FilePath)));
            Search.Clear();
            if (saved != null)
            {
                Unload();
                RefreshList();
                RefreshPlayer();
            }
            else StartTrack(() => automatic is {} offset ? playback.PlayCurrentFrom(offset) : playback.PlayCurrent());
            var reader = new TagLibTrackMetadataReader();
            var metadata = await Task.Run(async () =>
            {
                var result = new Dictionary<QuickPlay.Core.Track, TrackRow>();
                foreach (var track in tracks)
                {
                    token.ThrowIfCancellationRequested();
                    result[track] = new(track, await reader.ReadAsync(track.FilePath, token));
                    if (result.Count % 100 == 0)
                    {
                        var count = result.Count;
                        await Dispatcher.InvokeAsync(() =>
                        {
                            if (!token.IsCancellationRequested)
                                Status.Text = $"{L.Get("Reading")} {count} / {tracks.Count}";
                        });
                    }
                }
                return result;
            }, token);
            if (token.IsCancellationRequested) return;
            rows = metadata;
            if (saved != null || playback.CurrentTrack != null) Status.Text = status;
            if (saved == null && !TrackCatalog.IsPlaylist(path)) ApplyOrder();
            else foreach (var column in Tracks.Columns) column.SortDirection = null;
            RefreshList();
            if (saved == null) ChangedQueue();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex) { if (!token.IsCancellationRequested) Status.Text = ex.Message; }
        finally { if (loading == request) { loading = null; choosingSource = false; } }
    }

    void StartTrack(Func<TimeSpan?> start)
    {
        try
        {
            if (start() is null) { Status.Text = L.Get("EndQueue"); return; }
            paused = ended = false;
            previousPosition = playback.Position;
            played.Restart();
            Status.Text = source;
            _ = AnalyzeAsync(playback.CurrentTrack!.FilePath);
        }
        catch (Exception ex)
        {
            analysis?.Cancel();
            player.Unload();
            played.Reset();
            Wave.SetData(null);
            Status.Text = ex.Message;
        }
        ChangedQueue();
        RefreshList();
        RefreshPlayer();
    }

    internal const int PreviewPeaks = 75;
    internal const int DetailedPeaks = 300;
    void CacheWaveform(string path, WaveformData data)
    {
        if (waveformCache.Count >= 128) waveformCache.Remove(waveformCache.Keys.First());
        waveformCache[path] = data;
    }

    readonly Dictionary<string, WaveformData> waveformCache = new(StringComparer.OrdinalIgnoreCase);
    async Task AnalyzeAsync(string path)
    {
        analysis?.Cancel();
        using var request = analysis = new CancellationTokenSource();
        Wave.SetData(waveformCache.GetValueOrDefault(path));
        try
        {
            if (Wave.Peaks.Length == 0)
            {
                foreach (var count in new[] { PreviewPeaks, DetailedPeaks })
                {
                    var data = await analyzer.AnalyzeAsync(path, count, request.Token);
                    request.Token.ThrowIfCancellationRequested();
                    if (data.Peaks.Count == 0) continue;
                    Wave.SetData(data);
                    if (count == DetailedPeaks) CacheWaveform(path, data);
                }
            }
            await Task.Delay(350, request.Token);
            foreach (var next in queue.UpNext.Where(t => !queue.IsCompleted(t)).Take(8))
            {
                request.Token.ThrowIfCancellationRequested();
                if (waveformCache.ContainsKey(next.FilePath)) continue;
                try
                {
                    var data = await analyzer.AnalyzeAsync(next.FilePath, DetailedPeaks, request.Token);
                    request.Token.ThrowIfCancellationRequested();
                    if (data.Peaks.Count > 0) CacheWaveform(next.FilePath, data);
                }
                catch (Exception) when (!request.IsCancellationRequested) { /* Retry on playback. */ }
            }
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested) { }
        catch (Exception ex) { if (!request.IsCancellationRequested) Status.Text = ex.Message; }
        finally { if (analysis == request) analysis = null; }
    }

    void Previous(object? sender, RoutedEventArgs e) => Advance(false);
    void Next(object? sender, RoutedEventArgs e) => Advance(true);
    void Toggle(object? sender, RoutedEventArgs e)
    {
        if (ended || playback.CurrentTrack == null) { StartTrack(() => playback.PlayCurrent()); return; }
        ControlPlayback(() => playback.TogglePause());
    }

    void ControlPlayback(Action action)
    {
        try
        {
            action();
            previousPosition = playback.Position;
            paused = !playback.IsPlaying;
            ended = false;
            if (paused) played.Stop(); else played.Start();
            RefreshPlayer();
        }
        catch (Exception ex) { Status.Text = ex.Message; }
    }

    void Seek(object sender, MouseButtonEventArgs e)
    {
        if (Wave.ActualWidth > 0 && playback.CurrentTrack != null)
            ControlPlayback(() => playback.SeekToFraction(e.GetPosition(Wave).X / Wave.ActualWidth));
    }

    void RefreshPlayer()
    {
        state.Refresh();
        PlayIcon.Symbol = playback.IsPlaying ? SymbolRegular.Pause24 : SymbolRegular.Play24;
        Transport.IsEnabled = PlayButton.IsEnabled = queue.Current != null;
        Length.Text = TrackRow.FormatDuration(playback.Duration);
        DrawPosition();
    }

    void DrawPosition()
    {
        var position = playback.Position;
        Elapsed.Text = TrackRow.FormatDuration(position);
        Wave.Playhead = playback.Duration > TimeSpan.Zero ? position / playback.Duration : null;
    }

    TimeSpan previousPosition;
    internal void UpdateClock()
    {
        if (playback.CurrentTrack is not {} track || ended || paused || confirming) return;
        DrawPosition();
        if (!queue.IsCompleted(track) && PlayedTrackPolicy.ShouldMarkCompleted(settings, played.Elapsed))
        {
            queue.MarkCurrentCompleted();
            ChangedQueue();
            if (Tracks.ItemContainerGenerator.ContainerFromItem(rows[track]) is System.Windows.Controls.DataGridRow row)
                StyleRow(row);
        }
        var position = playback.Position;
        var action = ContinuePlaybackPolicy.Resolve(settings.ContinuePlay, settings.DjMode, previousPosition,
            position, playback.Duration, settings.AdvanceBeforeTrackEnd, playback.IsPlaying, paused);
        previousPosition = position;
        if (action == NaturalPlaybackEndAction.None || choosingSource) return;
        queue.MarkCurrentCompleted();
        ChangedQueue();
        ended = !playback.IsPlaying;
        if (ended) played.Stop();
        RefreshPlayer();
        RefreshList();
        if (action == NaturalPlaybackEndAction.Continue)
            Advance(true, ContinuePlaybackPolicy.AutomaticStartPosition(settings.DjMode, settings.ContinuePlayStartPosition));
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (e.Cancel) return;
        // Capture while the owned floating windows still exist.
        try { SaveWindow(); SaveQueue().GetAwaiter().GetResult(); }
        catch (Exception ex)
        {
            e.Cancel = true;
            System.Windows.MessageBox.Show(this, ex.Message, L.Get("SaveError"));
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        lifetime.Cancel();
        persist.Stop();
        timer.Stop();
        loading?.Cancel();
        analysis?.Cancel();
        theme.Dispose();
        player.Dispose();
        base.OnClosed(e);
    }
}
