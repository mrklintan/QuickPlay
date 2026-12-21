using QuickPlay.Core;
using System.IO;
using System.Text.Json;
namespace QuickPlay.Desktop.Theme;

internal enum ThemeMode { System, Light, Dark }

internal sealed class Appearance
{
    public int LayoutVersion { get; set; } = 1;
    public bool Compact { get; set; }
    public bool QuickAccess { get; set; }
    public WindowGeometry? Window { get; set; }
    public ThemeMode Theme { get; set; }
    public string Accent { get; set; } = "";
    public bool Dark { get; set; }
    public double StartSeconds { get; set; } = 60;
    public double PlayedSeconds { get; set; } = 5;
    public string Language { get; set; } = "sv";
    public bool DjMode { get; set; }
    public double DjStart { get; set; } = 30;
    public double Advance { get; set; } = 30;
    public double ShortSeek { get; set; } = 5;
    public double LongSeek { get; set; } = 30;
    public Dictionary<ApplicationCommand, ShortcutGesture> Shortcuts { get; set; } = ShortcutDefaults.Create();
    public bool ContinuePlay { get; set; } = true;
    public bool RemovePlayed { get; set; } = true;
    public string? WpfDockLayout { get; set; }
    public PlaylistLayoutSettings Layout { get; set; } = DefaultColumns();

    internal static PlaylistLayoutSettings DefaultColumns() => new()
    {
        ShowFilters = false,
        Columns = [PlaylistColumn.Artist, PlaylistColumn.Title, PlaylistColumn.Genre, PlaylistColumn.Key,
            PlaylistColumn.Energy, PlaylistColumn.Bpm, PlaylistColumn.Duration]
    };

    public static Appearance Load(string path)
    {
        try
        {
            var store = new JsonSettingsStore(path);
            var settings = store.Load();
            var profile = settings.WpfProfile?.Deserialize<Appearance>() ??
                JsonSerializer.Deserialize<Appearance>(File.ReadAllText(path)) ?? new();
            if (profile.LayoutVersion != 1) { profile.WpfDockLayout = null; profile.LayoutVersion = 1; }
            if (!Enum.IsDefined(profile.Theme)) profile.Theme = ThemeMode.System;
            profile.Layout ??= DefaultColumns();
            if (profile.StartSeconds is < 0 or > 922337203685) profile.StartSeconds = 60;
            if (profile.PlayedSeconds is < 0 or > 922337203685) profile.PlayedSeconds = 5;
            if (profile.ShortSeek is <= 0 or > 922337203685) profile.ShortSeek = 5;
            if (profile.LongSeek is <= 0 or > 922337203685) profile.LongSeek = 30;
            if (profile.DjStart is < 0 or > 922337203685) profile.DjStart = 30;
            if (profile.Advance is < 0 or > 922337203685) profile.Advance = 30;
            if (profile.Language is not ("sv" or "en" or "es")) profile.Language = "sv";
            profile.Shortcuts ??= [];
            foreach (var (command, value) in ShortcutDefaults.Create())
                if (profile.Shortcuts.GetValueOrDefault(command) == null) profile.Shortcuts[command] = value;
            profile.Layout.EnsureValid();
            return profile;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            return new();
        }
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var store = new JsonSettingsStore(path);
        var settings = store.Load();
        settings.WpfProfile = JsonSerializer.SerializeToElement(this);
        settings.Window = Window;
        settings.CompactRibbon = Compact;
        settings.QuickAccessToolbarVisible = QuickAccess;
        settings.PlaylistLayout = Layout;
        settings.DjMode = DjMode;
        settings.ContinuePlay = ContinuePlay;
        settings.RemovePlayedTracks = RemovePlayed;
        settings.PlayedThresholdSeconds = PlayedSeconds;
        settings.AuditionStartPosition = TimeSpan.FromSeconds(StartSeconds);
        settings.ContinuePlayStartPosition = TimeSpan.FromSeconds(DjStart);
        settings.AdvanceBeforeTrackEnd = TimeSpan.FromSeconds(Advance);
        settings.ShortSeekSeconds = ShortSeek;
        settings.LongSeekSeconds = LongSeek;
        settings.Shortcuts = Shortcuts;
        store.Save(settings);
    }
}
