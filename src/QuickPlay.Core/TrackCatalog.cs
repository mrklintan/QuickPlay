namespace QuickPlay.Core;

public sealed class TrackCatalog
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    { ".aac", ".aif", ".aiff", ".flac", ".m4a", ".mp3", ".ogg", ".wav", ".wma" };

    public IReadOnlyList<Track> LoadFolder(string folderPath, bool localOnly = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folderPath);
        if (File.Exists(folderPath) && IsPlaylist(folderPath)) return ReadPlaylist(folderPath, localOnly).ToArray();
        return EnumerateFilesSafely(Path.GetFullPath(folderPath), localOnly)
            .Where(path => SupportedExtensions.Contains(Path.GetExtension(path)))
            .OrderBy(path => Path.GetRelativePath(folderPath, path), NaturalStringComparer.Instance)
            .Select(path => new Track(path))
            .ToArray();
    }

    public static bool IsPlaylist(string path) =>
        string.Equals(Path.GetExtension(path), ".m3u", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Path.GetExtension(path), ".m3u8", StringComparison.OrdinalIgnoreCase);

    public static bool SourceExists(string path) => Directory.Exists(path) || (IsPlaylist(path) && File.Exists(path));

    private static IEnumerable<Track> ReadPlaylist(string playlist, bool localOnly)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(playlist))!;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadLines(playlist))
        {
            var entry = line.Trim().Trim('"');
            if (entry.Length == 0 || entry.StartsWith('#')) continue;
            if (Uri.TryCreate(entry, UriKind.Absolute, out var uri))
            {
                if (!uri.IsFile) continue;
                if (entry.StartsWith("file:", StringComparison.OrdinalIgnoreCase)) entry = uri.LocalPath;
            }
            string path;
            try { path = Path.GetFullPath(entry, directory); }
            catch (ArgumentException) { continue; }
            catch (NotSupportedException) { continue; }
            if (SupportedExtensions.Contains(Path.GetExtension(path)) && seen.Add(path) && (!localOnly || LaunchSource.IsLocal(path)) && File.Exists(path))
                yield return new Track(path);
        }
    }

    private static IEnumerable<string> EnumerateFilesSafely(string rootFolder, bool localOnly)
    {
        var pending = new Stack<string>();
        pending.Push(rootFolder);
        while (pending.Count > 0)
        {
            var folder = pending.Pop();
            string[] files;
            string[] subfolders;
            try
            {
                files = Directory.GetFiles(folder);
                subfolders = Directory.GetDirectories(folder);
            }
            catch (IOException) { continue; }
            catch (UnauthorizedAccessException) { continue; }

            foreach (var file in files)
                if (!localOnly || LocalPathEntry.IsAllowed(file)) yield return file;
            for (var index = subfolders.Length - 1; index >= 0; index--)
                if (LocalPathEntry.IsAllowed(subfolders[index])) pending.Push(subfolders[index]);
        }
    }
}
