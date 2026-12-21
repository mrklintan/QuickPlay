using QuickPlay.Core;

namespace QuickPlay.Tests;

internal static class TrackCatalogTests
{
    public static void Run()
    {
        for (uint variant = 0; variant < 16; variant++)
            TestAssert.Equal(true, LocalPathEntry.IsCloudTag(0x9000001Au | (variant << 12)));
        foreach (var tag in new uint[] { 0xA000000C, 0xA0000003, 0x9000001B, 0 })
            TestAssert.Equal(false, LocalPathEntry.IsCloudTag(tag));
        var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"QuickPlay-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllBytes(System.IO.Path.Combine(folder, "recording.aif"), []);
            File.WriteAllBytes(System.IO.Path.Combine(folder, "notes.txt"), []);
            var cd1 = Directory.CreateDirectory(System.IO.Path.Combine(folder, "CD1")).FullName;
            var cd2 = Directory.CreateDirectory(System.IO.Path.Combine(folder, "CD2")).FullName;
            File.WriteAllBytes(System.IO.Path.Combine(cd1, "Track02.wav"), []);
            File.WriteAllBytes(System.IO.Path.Combine(cd1, "Track01.mp3"), []);
            File.WriteAllBytes(System.IO.Path.Combine(cd2, "Track01.flac"), []);

            var tracks = new TrackCatalog().LoadFolder(folder);

            TestAssert.Equal(4, tracks.Count);
            TestAssert.Equal("Track01.mp3", tracks[0].DisplayName);
            TestAssert.Equal("Track02.wav", tracks[1].DisplayName);
            TestAssert.Equal("Track01.flac", tracks[2].DisplayName);
            TestAssert.Equal("recording.aif", tracks[3].DisplayName);

            foreach (var extension in new[] { ".m3u", ".M3U8" })
            {
                var playlist = Path.Combine(folder, "mix" + extension);
                File.WriteAllLines(playlist, ["#EXTM3U", "#EXTINF:30,Example", "", "CD2/Track01.flac",
                    Path.Combine(folder, "recording.aif"), "./recording.aif", "missing.wav", "notes.txt"]);
                var listed = new TrackCatalog().LoadFolder(playlist);
                TestAssert.Equal(2, listed.Count);
                TestAssert.Equal("Track01.flac", listed[0].DisplayName);
                TestAssert.Equal("recording.aif", listed[1].DisplayName);
            }
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
