using Microsoft.Win32;
using QuickPlay.Core;
using QuickPlay.Waveform;
using QuickPlay.Desktop;
using QuickPlay.Desktop.Theme;
using System.IO;
using System.Windows.Input;

internal static partial class Program
{
    static void CheckProtocol()
    {
        string sandbox = @"Software\QuickPlayTests-" + Guid.NewGuid().ToString("N");
        using var root = Registry.CurrentUser.CreateSubKey(sandbox);
        try
        {
            const string app = @"C:\Äldre mapp\QuickPlay.WinUI.exe";
            const string moved = @"D:\Ny mapp\QuickPlay.WinUI.exe";
            const string sub = @"quickplay\shell\open\command";
            string? Command()
            {
                using var key = root.OpenSubKey(sub);
                return key?.GetValue(null) as string;
            }
            Protocol.Apply(root, app, true);
            Check(Command() == "\"" + app + "\" \"%1\"", "quoted protocol command");
            using (var key = root.OpenSubKey(sub, true)) key!.DeleteValue("");
            Protocol.Apply(root, app, true);
            Check(Command() != null, "repair protocol");
            Protocol.Apply(root, app, false);
            Check(Command() == null, "unregister protocol");
            Protocol.Apply(root, moved, true);
            Check(Command()!.Contains(moved), "upgrade to new location");
            using (var key = root.OpenSubKey(sub, true)) key!.SetValue("", "foreign");
            Protocol.Apply(root, moved, false);
            Protocol.Apply(root, app, true);
            Check(Command() == "foreign", "preserve foreign handler");
        }
        finally { Registry.CurrentUser.DeleteSubKeyTree(sandbox); }
    }

    sealed class LateAnalyzer : IWaveformAnalyzer
    {
        public readonly TaskCompletionSource<WaveformData> Old = new();
        public Task<WaveformData> AnalyzeAsync(string filePath, int peakCount, CancellationToken cancellationToken = default)
        {
            // Simulate an in-flight decoder that returns after a track switch.
            if (Path.GetFileName(filePath) == "B.wav" && !Old.Task.IsCompleted) return Old.Task;
            return Task.FromResult(new WaveformData(Enumerable.Repeat(.75f, peakCount).ToArray()));
        }
    }

    static void CheckMigration(string temp)
    {
        var local = Directory.CreateDirectory(Path.Combine(temp, "Å äö # % &")).FullName;
        var settings = Path.Combine(local, "QuickPlay", "settings.json");
        var list = Path.Combine(local, "QuickPlay", "playlist.json");
        var playlist = Path.Combine(local, "Ö %& #.m3u8");
        string[] paths = ["A.wav","B.wav","C.wav"];
        File.WriteAllLines(playlist, paths);
        paths = paths.Select(name => Path.Combine(local, name)).ToArray();
        foreach (var path in paths) File.WriteAllBytes(path, []);
        var uri = "quickplay://open?folder=" + Uri.EscapeDataString(local);
        var m3u = Path.Combine(local, "Upfront Club & Underground.m3u");
        File.WriteAllLines(m3u, paths);
        foreach (var target in new[] { local, playlist, m3u })
        {
            var expected = new LaunchSource(target, true);
            var link = $"quickplay:\"{target}\"";
            Check(LaunchSource.Parse(link) == expected &&
                LaunchSource.Parse("QUICKPLAY:" + target) == expected &&
                LaunchSource.Parse("quickplay:" + Uri.EscapeDataString($"\"{target}\"")) == expected &&
                LaunchSource.ParseCommandLine($"\"C:\\Test App\\QuickPlay.WinUI.exe\" \"{link}\"", ["split", "args"]) == expected &&
                LaunchSource.Parse(expected.ForwardArgument) == expected, "short protocol and pipe " + Path.GetExtension(target));
        }
        Check(LaunchSource.Parse("quickplay:" + paths[0]) == null &&
            LaunchSource.Parse("quickplay:\"\\\\server\\share\"") == null &&
            LaunchSource.Parse("quickplay:\"" + local + "\"", "extra") == null &&
            LaunchSource.ParseCommandLine($"app.exe \"quickplay:\"{local}\"\" \"extra\"", ["split", "args"]) == null &&
            LaunchSource.Parse("quickplay:\"" + local + "\"\n") == null, "reject invalid short links");
        Check(LaunchSource.Parse(uri) == new LaunchSource(local, true) &&
            LaunchSource.Parse("quickplay://open?playlist=" + Uri.EscapeDataString(playlist)) == new LaunchSource(playlist, true)
            && LaunchSource.Parse(playlist) == new LaunchSource(playlist, false), "folder and playlist activation");
        Check(LaunchSource.Parse(uri, uri) == null && LaunchSource.Parse(uri + "&playlist=x") == null &&
            LaunchSource.Parse(uri + "%0A") == null && LaunchSource.Parse(uri + "%xy") == null &&
            LaunchSource.Parse(uri.Replace("folder=", "playlist=")) == null &&
            LaunchSource.Parse("quickplay://open?folder=%5C%5Cserver%5Cshare") == null &&
            LaunchSource.Parse(uri.Replace("open?", "delete?")) == null, "invalid and network URIs rejected");
        var old = new ApplicationSettings { DjMode = true, ShortSeekSeconds = 7, LongSeekSeconds = 41,
            ContinuePlayStartPosition = TimeSpan.FromSeconds(24), AdvanceBeforeTrackEnd = TimeSpan.FromSeconds(20),
            RemovePlayedTracks = false, DockLayout = "legacy", RibbonLayout = "legacy-ribbon" };
        old.Shortcuts[ApplicationCommand.NextTrack] = new(78);
        new JsonSettingsStore(settings).Save(old);
        new JsonPlaylistStore(list).Save(new PlaylistState { RootFolder = playlist, CurrentTrack = paths[1],
            Tracks = paths.Select(path => new PlaylistTrackState { Path = path, Played = path == paths[0] }).ToList() });
        var original = File.ReadAllText(settings);
        ProfileMigration.Prepare(local);
        var profile = Appearance.Load(settings);
        Check(File.ReadAllText(settings + ".before-wpf") == original && File.Exists(list + ".before-wpf") &&
            profile.DjMode && profile.ShortSeek == 7 && profile.Shortcuts[ApplicationCommand.NextTrack].Key == 78 &&
            new JsonSettingsStore(settings).Load().DockLayout == "legacy", "preserve WinUI settings and back up both files");
        profile.Language = "es";
        profile.Save(settings);
        ProfileMigration.Prepare(local);
        Check(Appearance.Load(settings).Language == "es", "one-time migration");
        var audio = new TestAudio();
        var analyzer = new LateAnalyzer();
        var view = new MainWindow(settings, audio, analyzer) { ShowActivated = false, ShowInTaskbar = false, Left = -16000, Top = -16000 };
        view.Show();
        var load = view.RestoreSessionAsync();
        var timeout = DateTime.UtcNow.AddSeconds(12);
        while (!load.IsCompleted && DateTime.UtcNow < timeout) Pump();
        Check(view.Search.PlaceholderText == "Buscar" && !audio.IsPlaying && view.Tracks.Items.Count == 3 &&
            ((TrackRow)view.Tracks.Items[0]).Track.FilePath == paths[1], "Spanish UI and silent restore with current first");
        void KeyPress(System.Windows.UIElement target, Key key)
        {
            var args = new KeyEventArgs(Keyboard.PrimaryDevice, System.Windows.PresentationSource.FromVisual(view)!,
                Environment.TickCount, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            target.RaiseEvent(args);
        }
        view.SearchPane.IsSelected = true;
        Pump();
        KeyPress(view.Search, Key.Space);
        KeyPress(view.Search, Key.Delete);
        Check(!audio.IsPlaying && paths.All(File.Exists), "text fields keep Space and Delete");
        KeyPress(view.Tracks, Key.Space);
        Check(audio.IsPlaying, "Space routed once");
        KeyPress(view.Tracks, Key.Space);
        Check(!audio.IsPlaying, "Space pauses once");
        view.Execute(ApplicationCommand.PlayPause);
        view.Execute(ApplicationCommand.SeekForwardShort);
        Check(audio.Position.TotalSeconds == 67, "configured short seek");
        audio.Seek(TimeSpan.FromSeconds(221));
        view.UpdateClock();
        Check(audio.Position.TotalSeconds == 24 && view.PlayerPane.Title == "Reproductor - C.wav", "DJ advance skips previously played track");
        analyzer.Old.SetResult(new WaveformData([.1f]));
        Pump();
        Check(view.Wave.Peaks.Length == MainWindow.DetailedPeaks && view.Wave.Peaks[0] == .75f, "late decoder result cannot replace active waveform");
        view.Execute(ApplicationCommand.SeekForwardLong);
        Check(audio.Position.TotalSeconds == 65, "configured long seek");
        view.TogglePlayed(((TrackRow)view.Tracks.Items[1]).Track);
        KeyPress(view.Tracks, Key.N);
        Check(view.PlayerPane.Title == "Reproductor - A.wav", "custom shortcut and manual unplayed");
        view.RemoveTrack(((TrackRow)view.Tracks.Items[1]).Track);
        Check(view.Tracks.Items.Count == 2 && paths.All(File.Exists), "queue removal preserves files");
        view.ClearQueue();
        for (int i = 0; i < 10; i++) _ = view.OpenAsync(playlist);
        var final = view.OpenAsync(local);
        timeout = DateTime.UtcNow.AddSeconds(12);
        while (!final.IsCompleted && DateTime.UtcNow < timeout) Pump();
        Check(final.IsCompletedSuccessfully && view.Status.Text == local && view.Tracks.Items.Count == 3,
            "rapid changes retain newest source");
        view.ClearQueue();
        view.Close();
        Check(!new JsonPlaylistStore(list).Load().HasSavedPlaylist && !audio.IsPlaying, "clear and flush playlist on exit");
        File.Copy(settings + ".before-wpf", settings, true);
        File.Copy(list + ".before-wpf", list, true);
        Check(File.ReadAllText(settings) == original && new JsonPlaylistStore(list).Load().CurrentTrack == paths[1],
            "restore legacy profile from backup");
        L.Use("en");
        Check(L.Get("Search") == "Search", "English resource fallback");
        L.Use("sv");
    }
}
