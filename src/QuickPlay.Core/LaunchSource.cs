namespace QuickPlay.Core;

public sealed record LaunchSource(string PathName, bool LocalOnly)
{
    private const string Scheme = "quickplay:";

    public static LaunchSource? ParseCommandLine(string commandLine, string[] args)
    {
        // Windows inserts the URI into "%1". The inner quotes in quickplay:"C:\My Music"
        // can split one path into several argv entries. Accept only that exact wrapper.
        var line = commandLine.AsSpan().Trim();
        if (line.IsEmpty) return Parse(args);
        var end = line[0] == '"' ? line[1..].IndexOf('"') + 1 : line.IndexOfAny(' ', '\t');
        if (end > 0)
        {
            var tail = line[(end + 1)..].Trim();
            if (tail.StartsWith("\"quickplay:\"", StringComparison.OrdinalIgnoreCase) && tail.EndsWith("\"\""))
                return Parse(tail[1..^1].ToString());
            if (tail.StartsWith("quickplay:\"", StringComparison.OrdinalIgnoreCase))
                return Parse(tail.ToString());
        }
        return Parse(args);
    }

    public string ForwardArgument => LocalOnly
        ? $"quickplay://open?{(Directory.Exists(PathName) ? "folder" : "playlist")}={Uri.EscapeDataString(PathName)}"
        : PathName;

    private static LaunchSource? ShortPath(string value)
    {
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"') value = value[1..^1];
        if (value.Contains('"') || !IsLocal(value) || !TrackCatalog.SourceExists(value)) return null;
        return new(Path.GetFullPath(value), true);
    }

    public static LaunchSource? Parse(params string[] args)
    {
        if (args.Length == 0) return new("", false);
        if (args.Length != 1 || string.IsNullOrWhiteSpace(args[0]) || args[0].Any(char.IsControl)) return null;
        var input = args[0];
        try
        {
            if (!input.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase))
                return TrackCatalog.SourceExists(input) ? new(Path.GetFullPath(input), false) : null;

            var shortValue = input[Scheme.Length..];
            if (!shortValue.StartsWith("//", StringComparison.Ordinal))
            {
                // Prefer literal Windows filenames, including percent signs.
                var literal = ShortPath(shortValue);
                if (literal != null || !shortValue.Contains('%')) return literal;
                return ShortPath(Uri.UnescapeDataString(shortValue));
            }

            const string folder = "quickplay://open?folder=";
            const string playlist = "quickplay://open?playlist=";
            var isFolder = input.StartsWith(folder, StringComparison.OrdinalIgnoreCase);
            if (!isFolder && !input.StartsWith(playlist, StringComparison.OrdinalIgnoreCase)) return null;
            var value = input[(isFolder ? folder.Length : playlist.Length)..];
            for (var i = 0; i < value.Length; i++)
            {
                if (char.IsAsciiLetterOrDigit(value[i]) || value[i] is '-' or '_' or '.' or '~') continue;
                if (value[i] != '%' || !Uri.IsHexEncoding(value, i)) return null;
                i += 2;
            }
            var path = Uri.UnescapeDataString(value);
            if (!IsLocal(path)) return null;
            if (isFolder ? !Directory.Exists(path) : !TrackCatalog.IsPlaylist(path) || !File.Exists(path)) return null;
            return new(Path.GetFullPath(path), true);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        { return null; }
    }

    internal static bool IsLocal(string path)
    {
        if (path.Length < 3 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] is not ('\\' or '/') ||
            path[2..].Contains(':') || path.Any(char.IsControl) || path.Contains('\uFFFD')) return false;
        try
        {
            if (new DriveInfo(path[..1]).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram)) return false;
            var full = Path.GetFullPath(path);
            var current = full[..3];
            foreach (var part in full[3..].Split('\\', StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, part);
                if (!LocalPathEntry.IsAllowed(current)) return false;
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        { return false; }
    }
}
