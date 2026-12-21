namespace QuickPlay.Core;

public sealed record WindowGeometry(int Width, int Height, bool Maximized);

public sealed class ApplicationSettings
{
    public System.Text.Json.JsonElement? WpfProfile { get; set; }
    public WindowGeometry? Window { get; set; }
    public string? DockLayout { get; set; }
    public string? RibbonLayout { get; set; }
    public bool? QuickAccessToolbarVisible { get; set; }
    public bool CompactRibbon { get; set; }
    public static readonly TimeSpan DefaultAuditionStartPosition = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan DefaultContinuePlayStartPosition = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan DefaultAdvanceBeforeTrackEnd = TimeSpan.FromSeconds(30);
    private TimeSpan _auditionStartPosition = DefaultAuditionStartPosition;
    private TimeSpan _continuePlayStartPosition = DefaultContinuePlayStartPosition;
    private TimeSpan _advanceBeforeTrackEnd = DefaultAdvanceBeforeTrackEnd;
    private double _shortSeekSeconds = 5;
    private double _longSeekSeconds = 30;
    private double _playedThresholdSeconds = 5;

    public TimeSpan AuditionStartPosition
    {
        get => _auditionStartPosition;
        set => _auditionStartPosition = value >= TimeSpan.Zero
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Audition start position cannot be negative.");
    }

    public double ShortSeekSeconds
    {
        get => _shortSeekSeconds;
        set => _shortSeekSeconds = value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Short seek must be positive.");
    }

    public double LongSeekSeconds
    {
        get => _longSeekSeconds;
        set => _longSeekSeconds = value > 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Long seek must be positive.");
    }

    public bool ContinuePlay { get; set; } = true;
    public bool DjMode { get; set; }

    public TimeSpan ContinuePlayStartPosition
    {
        get => _continuePlayStartPosition;
        set => _continuePlayStartPosition = value >= TimeSpan.Zero
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Continue Play start position cannot be negative.");
    }

    public TimeSpan AdvanceBeforeTrackEnd
    {
        get => _advanceBeforeTrackEnd;
        set => _advanceBeforeTrackEnd = value >= TimeSpan.Zero
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Advance-before-end duration cannot be negative.");
    }

    public bool RemovePlayedTracks { get; set; } = true;

    public double PlayedThresholdSeconds
    {
        get => _playedThresholdSeconds;
        set => _playedThresholdSeconds = value >= 0
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), "Played threshold cannot be negative.");
    }

    public Dictionary<ApplicationCommand, ShortcutGesture> Shortcuts { get; set; } = ShortcutDefaults.Create();
    public PlaylistLayoutSettings PlaylistLayout { get; set; } = new();

    public void EnsureDefaults()
    {
        Shortcuts ??= [];
        foreach (var assignment in ShortcutDefaults.Create())
            Shortcuts.TryAdd(assignment.Key, assignment.Value);
        PlaylistLayout ??= new PlaylistLayoutSettings();
        PlaylistLayout.EnsureValid();
    }
}
