using QuickPlay.Core;

namespace QuickPlay.Tests;

internal static class SettingsTests
{
    public static void Run()
    {
        TestAssert.Equal(TimeSpan.FromMinutes(1), new ApplicationSettings().AuditionStartPosition);
        TestAssert.Equal(true, new ApplicationSettings().ContinuePlay);
        TestAssert.Equal(false, new ApplicationSettings().DjMode);
        TestAssert.Equal(TimeSpan.FromSeconds(30), new ApplicationSettings().ContinuePlayStartPosition);
        TestAssert.Equal(TimeSpan.FromSeconds(30), new ApplicationSettings().AdvanceBeforeTrackEnd);
        TestAssert.Equal(true, new ApplicationSettings().RemovePlayedTracks);
        TestAssert.Equal(5d, new ApplicationSettings().PlayedThresholdSeconds);
        var folder = Path.Combine(Path.GetTempPath(), $"QuickPlay-{Guid.NewGuid():N}");
        var path = Path.Combine(folder, "settings.json");
        try
        {
            var store = new JsonSettingsStore(path);
            Directory.CreateDirectory(folder);
            File.WriteAllText(
                path,
                """
                {
                  "ContinuePlay": false,
                  "ContinuePlayStartPosition": "00:00:12"
                }
                """);
            var migrated = store.Load();
            TestAssert.Equal(false, migrated.PlaylistLayout.HidePlayed);
            TestAssert.Equal(true, migrated.PlaylistLayout.ShowFilters);
            TestAssert.Equal(true, migrated.PlaylistLayout.ShowFilterButton);
            TestAssert.Equal(true, migrated.ContinuePlay);
            TestAssert.Equal(false, migrated.DjMode);
            TestAssert.Equal(TimeSpan.FromSeconds(30), migrated.ContinuePlayStartPosition);
            TestAssert.Equal(TimeSpan.FromSeconds(30), migrated.AdvanceBeforeTrackEnd);

            File.WriteAllText(
                path,
                """
                {
                  "ContinuePlay": false,
                  "ContinuePlayStartPosition": "00:00:12",
                  "AdvanceBeforeTrackEnd": "00:00:18"
                }
                """);
            var previousRelease = store.Load();
            TestAssert.Equal(false, previousRelease.ContinuePlay);
            TestAssert.Equal(false, previousRelease.DjMode);
            TestAssert.Equal(TimeSpan.FromSeconds(12), previousRelease.ContinuePlayStartPosition);
            TestAssert.Equal(TimeSpan.FromSeconds(18), previousRelease.AdvanceBeforeTrackEnd);

            var settings = new ApplicationSettings
            {
                DockLayout = "<DockSiteLayout Version=\"3\" />",
                CompactRibbon = true,
                QuickAccessToolbarVisible = false,
                RibbonLayout = """{"displayMode":"Simplified"}""",
                AuditionStartPosition = TimeSpan.FromSeconds(42),
                ContinuePlay = false,
                DjMode = true,
                ContinuePlayStartPosition = TimeSpan.FromSeconds(12),
                AdvanceBeforeTrackEnd = TimeSpan.FromSeconds(18),
                ShortSeekSeconds = 7,
                LongSeekSeconds = 45,
                RemovePlayedTracks = true,
                PlayedThresholdSeconds = 600
            };
            settings.PlaylistLayout.HidePlayed = true;
            settings.PlaylistLayout.ShowFilters = false;
            settings.PlaylistLayout.ShowFilterButton = false;
            settings.Shortcuts[ApplicationCommand.PlayPause] = new ShortcutGesture(80);
            settings.Shortcuts[ApplicationCommand.SeekBackwardShort] = ShortcutGesture.Unassigned;
            settings.PlaylistLayout.Columns =
            [
                PlaylistColumn.Artist,
                PlaylistColumn.Title,
                PlaylistColumn.Album,
                PlaylistColumn.Energy
            ];
            settings.PlaylistLayout.ColumnWidths[PlaylistColumn.Artist] = 245;
            settings.PlaylistLayout.SortColumn = PlaylistColumn.Energy;
            settings.PlaylistLayout.SortDirection = PlaylistSortDirection.Descending;
            store.Save(settings);
            var loaded = store.Load();
            TestAssert.Equal(settings.DockLayout, loaded.DockLayout);
            TestAssert.Equal(settings.RibbonLayout, loaded.RibbonLayout);
            TestAssert.Equal(true, loaded.CompactRibbon);
            TestAssert.Equal<bool?>(false, loaded.QuickAccessToolbarVisible);
            TestAssert.Equal(true, loaded.PlaylistLayout.HidePlayed);
            TestAssert.Equal(false, loaded.PlaylistLayout.ShowFilters);
            TestAssert.Equal(false, loaded.PlaylistLayout.ShowFilterButton);
            loaded.PlaylistLayout.ShowFilterButton = true;
            loaded.PlaylistLayout.ShowFilters = false;
            loaded.PlaylistLayout.Filters[PlaylistColumn.Artist] = "AbBa";
            loaded.PlaylistLayout.Filters[PlaylistColumn.Title] = "dance";
            store.Save(loaded);
            var filtered = store.Load();
            TestAssert.Equal(false, filtered.PlaylistLayout.ShowFilters);
            TestAssert.Equal("AbBa", filtered.PlaylistLayout.Filters[PlaylistColumn.Artist]);
            TestAssert.Equal("dance", filtered.PlaylistLayout.Filters[PlaylistColumn.Title]);
            filtered.PlaylistLayout.ShowFilterButton = false;
            store.Save(filtered);
            TestAssert.Equal(0, store.Load().PlaylistLayout.Filters.Count);
            TestAssert.Equal(TimeSpan.FromSeconds(42), loaded.AuditionStartPosition);
            TestAssert.Equal(false, loaded.ContinuePlay);
            TestAssert.Equal(true, loaded.DjMode);
            TestAssert.Equal(TimeSpan.FromSeconds(12), loaded.ContinuePlayStartPosition);
            TestAssert.Equal(TimeSpan.FromSeconds(18), loaded.AdvanceBeforeTrackEnd);
            TestAssert.Equal(7d, loaded.ShortSeekSeconds);
            TestAssert.Equal(45d, loaded.LongSeekSeconds);
            TestAssert.Equal(true, loaded.RemovePlayedTracks);
            TestAssert.Equal(600d, loaded.PlayedThresholdSeconds);
            TestAssert.Equal(new ShortcutGesture(80), loaded.Shortcuts[ApplicationCommand.PlayPause]);
            TestAssert.Equal(ShortcutGesture.Unassigned, loaded.Shortcuts[ApplicationCommand.SeekBackwardShort]);
            TestAssert.Equal("Artist,Title,Album,Energy", string.Join(',', loaded.PlaylistLayout.Columns));
            TestAssert.Equal(245d, loaded.PlaylistLayout.ColumnWidths[PlaylistColumn.Artist]);
            TestAssert.Equal(PlaylistColumn.Energy, loaded.PlaylistLayout.SortColumn);
            TestAssert.Equal(PlaylistSortDirection.Descending, loaded.PlaylistLayout.SortDirection);
            settings.AuditionStartPosition = TimeSpan.FromSeconds(55);
            store.Save(settings);
            TestAssert.Equal(true, File.Exists(path + ".bak"));
            File.WriteAllText(path, """{ "AuditionStartPosition": """);
            var recovered = store.Load();
            TestAssert.Equal(TimeSpan.FromSeconds(42), recovered.AuditionStartPosition);
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
    }
}
