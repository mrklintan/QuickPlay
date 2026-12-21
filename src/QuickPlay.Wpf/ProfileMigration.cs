using QuickPlay.Core;
using QuickPlay.Desktop.Theme;

namespace QuickPlay.Desktop;

internal static class ProfileMigration
{
    internal static string Prepare(string local)
    {
        var root = Path.Combine(local, "QuickPlay");
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "settings.json");
        var legacy = Path.Combine(local, "DJPlayer", "settings.json");
        if (!File.Exists(path) && !File.Exists(path + ".bak") && File.Exists(legacy)) File.Copy(legacy, path);
        var old = new JsonSettingsStore(path).Load();
        if (old.WpfProfile != null) return path;
        var playlist = Path.Combine(root, "playlist.json");
        foreach (var file in new[] { path, playlist, path + ".bak", playlist + ".bak" })
            if (File.Exists(file) && !File.Exists(file + ".before-wpf")) File.Copy(file, file + ".before-wpf");

        var sessions = new JsonPlaylistStore(playlist, path);
        var saved = sessions.Load();
        if (!File.Exists(playlist) && saved.HasSavedPlaylist) sessions.Save(saved);
        var preview = Path.Combine(local, "QuickPlay.Wpf.Preview", "settings.json");
        var profile = Appearance.Load(preview);
        if (!File.Exists(preview) && (File.Exists(path) || File.Exists(path + ".bak")))
        {
            profile.Layout = old.PlaylistLayout;
            profile.ContinuePlay = old.ContinuePlay;
            profile.RemovePlayed = old.RemovePlayedTracks;
            profile.StartSeconds = Seconds(old.AuditionStartPosition.TotalSeconds);
            profile.PlayedSeconds = Seconds(old.PlayedThresholdSeconds);
        }
        profile.DjMode = old.DjMode;
        profile.DjStart = Seconds(old.ContinuePlayStartPosition.TotalSeconds);
        profile.Advance = Seconds(old.AdvanceBeforeTrackEnd.TotalSeconds);
        profile.ShortSeek = Seconds(old.ShortSeekSeconds);
        profile.LongSeek = Seconds(old.LongSeekSeconds);
        profile.Shortcuts = old.Shortcuts;
        profile.Window = old.Window;
        profile.Compact = old.CompactRibbon;
        profile.QuickAccess = old.QuickAccessToolbarVisible == true;
        profile.Save(path);
        return path;
    }

    static double Seconds(double value) => Math.Clamp(value, 0, 922337203685);
}
