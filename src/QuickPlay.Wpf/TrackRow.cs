using QuickPlay.Core;
namespace QuickPlay.Desktop;

internal sealed record TrackRow(Track Track, TrackMetadata Metadata)
{
    public string this[PlaylistColumn column] => GetDisplayText(column);
    public string GetDisplayText(PlaylistColumn column) => column switch
    {
        PlaylistColumn.Artist => Metadata.Artist ?? string.Empty,
        PlaylistColumn.Title => Metadata.Title ?? string.Empty,
        PlaylistColumn.Album => Metadata.Album ?? string.Empty,
        PlaylistColumn.TrackNumber => Metadata.TrackNumber ?? string.Empty,
        PlaylistColumn.DiscNumber => Metadata.DiscNumber ?? string.Empty,
        PlaylistColumn.Year => Metadata.Year == 0 ? string.Empty : Metadata.Year.ToString(),
        PlaylistColumn.Genre => Metadata.Genre ?? string.Empty,
        PlaylistColumn.Comment => Metadata.Comment ?? string.Empty,
        PlaylistColumn.Bpm => Metadata.Bpm?.ToString() ?? string.Empty,
        PlaylistColumn.Key => Metadata.InitialKey ?? string.Empty,
        PlaylistColumn.Energy => Metadata.Energy ?? string.Empty,
        PlaylistColumn.Grouping => Metadata.Grouping ?? string.Empty,
        PlaylistColumn.Duration => Metadata.Duration > TimeSpan.Zero ? FormatDuration(Metadata.Duration) : string.Empty,
        PlaylistColumn.FileName => Metadata.FileName ?? string.Empty,
        PlaylistColumn.FileType => Metadata.FileType,
        PlaylistColumn.FullPath => Metadata.FullPath ?? string.Empty,
        _ => string.Empty
    };

    internal static string FormatDuration(TimeSpan duration) =>
        $"{(int)duration.TotalMinutes:00}:{duration.Seconds:00}";
}
