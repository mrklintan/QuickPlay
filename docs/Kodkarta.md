# QuickPlay – kodkarta

## WPF från pass 6

[RowClick](../src/QuickPlay.Wpf/MainWindow.Columns.cs) ignorerar klick på raden som spelas. [WPF-testet](../tests/QuickPlay.Wpf.Tests/Program.cs) kontrollerar bibehållen position och klick på en annan rad.

Flytande panelers meny-, maximera- och återställningsikoner följer AvalonDocks `DocumentWellTabButtonSelected` i [Components.xaml](../src/QuickPlay.Wpf/Themes/Components.xaml). [CheckDocking](../tests/QuickPlay.Wpf.Tests/Program.cs) kontrollerar färgerna vid temabyte.

[PlayerTitle och ColumnChoices](../src/QuickPlay.Wpf/MainWindow.Columns.cs) styr spelarens namnlist och den gemensamma kolumnordningen. [TagLibTrackMetadataReader](../src/QuickPlay.Core/TagLibTrackMetadataReader.cs) markerar filnamnsbaserad titel med TitleFromFileName. [WPF-testerna](../tests/QuickPlay.Wpf.Tests/Program.cs) provar taggkombinationer, kolumnmeny och återställd rubrik efter dockning.

[ShowSettings](../src/QuickPlay.Wpf/MainWindow.Appearance.cs) behåller storleksändring med fönsterkanten och visar endast Stäng i namnlisten. [WPF-testet](../tests/QuickPlay.Wpf.Tests/Program.cs) kontrollerar fönsterstilen i öppnad dialog.

Kortformen `quickplay:"C:\Musik\Min lista.m3u"` går via LaunchSource.ParseCommandLine som hanterar Windows yttre citattecken. LaunchSource.Parse kontrollerar lokala mappar och M3U/M3U8. ForwardArgument skickar ett kodat open-anrop till en öppen spelare. LocalPathEntry kontrollerar molnfiler och länkar i LaunchSource och TrackCatalog. Se TrackCatalogTests, MigrationChecks, Verify-WpfPackages.ps1 och Verify-QuickPlayInstallation.ps1 -Playlist för prov via installerat protokoll.

[Vågformsanalys](../src/QuickPlay.Waveform/BassWaveformAnalyzer.cs) ger först 75 och sedan 300 punkter. [WaveView](../src/QuickPlay.Wpf/Player/WaveView.cs) följer WinUI-spelarens DrawWaveform med en blå, speglad polygon och vit markör. CheckWaveShape provar formen vid två bredder.

[App.StartPlayer](../src/QuickPlay.Wpf/App.xaml.cs) → [BassSetup](../src/QuickPlay.Wpf/BassSetup.cs) frågar innan nedladdning av en saknad bass.dll. [Releaseskriptet](../.agents/skills/quickplay-release/release.ps1) och spelaren använder [Install-Bass.ps1](../scripts/Install-Bass.ps1). CheckBassPrompt provar ja, nej och befintlig DLL.

- [Kommandon](../src/QuickPlay.Wpf/MainWindow.Commands.cs) hanterar tangentbord, radmeny och filåtgärder. [Genvägar](../src/QuickPlay.Wpf/MainWindow.Keyboard.cs) och [språkresurser](../src/QuickPlay.Wpf/Localization/Strings.resx) används med ApplicationCommand och stabila kolumn-ID:n.
- [Profilmigrering](../src/QuickPlay.Wpf/ProfileMigration.cs) och [session](../src/QuickPlay.Wpf/MainWindow.Session.cs) hanterar säkerhetskopior, tyst återställning, sparning och uppdateringar.
- [LaunchSource](../src/QuickPlay.Core/LaunchSource.cs) validerar direkta sökvägar och quickplay-länkar vid start och via pipe. [WiX](../installer/QuickPlay.Installer/Package.wxs) kör [registrering](../installer/QuickPlay.Installer/Protocol.cs). [Integrationstester](../tests/QuickPlay.Wpf.Tests/MigrationChecks.cs) använder en tillfällig registernyckel. [Paketkontrollen](../scripts/Verify-WpfPackages.ps1) använder QUICKPLAY_DATA_ROOT för separata profiler och kanaler.

[Dockning](../src/QuickPlay.Wpf/MainWindow.Docking.cs) sparar och återläser AvalonDock XML via WpfDockLayout under WpfProfile i settings.json. Kontrollera med `dotnet run --project tests/QuickPlay.Wpf.Tests -c Release -- --layout`. Kolumnfilter i MainWindow.Columns.cs använder PlaylistFilter.Matches och sparas per kolumn-ID. [App](../src/QuickPlay.Wpf/App.xaml.cs) delar [FolderActivation](../src/QuickPlay.WinUI/FolderActivation.cs) med WinUI. MyLibrary skickar mapp eller M3U-fil via samma kanal. Testa versionerna en i taget i samma Windows-session.

Följ [App](../src/QuickPlay.Wpf/App.xaml.cs) → [MainWindow](../src/QuickPlay.Wpf/MainWindow.xaml.cs) för OpenAsync, StartTrack och AnalyzeAsync. [Kolumner](../src/QuickPlay.Wpf/MainWindow.Columns.cs) och [Utseende](../src/QuickPlay.Wpf/MainWindow.Appearance.cs) ligger i egna delar av samma klass. [ThemeService](../src/QuickPlay.Wpf/Theme/ThemeService.cs) och [WaveView](../src/QuickPlay.Wpf/Player/WaveView.cs) bygger på MyLibrary. Kör `dotnet run --project tests/QuickPlay.Wpf.Tests -c Release` för WPF. Se [migreringsplanen](Plan-MyLibrary.md) för återstående pass. Tabellen nedan gäller WinUI och de gemensamma projekten.

## Snabbval för återanvändning

Börja med användarens ord. Följ sedan symbolen i [huvudfönstret](../src/QuickPlay.WinUI/MainWindow.xaml.cs) och den länkade källan. Gruppnamnen i tabellen har suffixet `Tests` i [testprogrammet](../tests/QuickPlay.Tests/Program.cs).

| Uppgift | Ingång och delad logik | Testgrupp eller separat kontroll |
|---|---|---|
| Ribbon, tangentbord, fokus | [MainWindow.xaml](../src/QuickPlay.WinUI/MainWindow.xaml) → OnRibbonCommand → ExecuteCommand för ApplicationCommand. Se [ShortcutDefaults](../src/QuickPlay.Core/ShortcutDefaults.cs) och ShortcutManager | Shortcut, prova även fokus efter menyval |
| Öppna mapp från MyLibrary | [PortableLauncher](../tools/PortableLauncher.cs) → [App](../src/QuickPlay.WinUI/App.xaml.cs) → [FolderActivation](../src/QuickPlay.WinUI/FolderActivation.cs) vid vidarebefordran | Prova ny och öppen instans samt sökväg med blanksteg |
| Mapp, släpp, M3U och M3U8 | ChoosePlaylistAsync eller OnDrop → OpenFolderAsync → [TrackCatalog.LoadFolder](../src/QuickPlay.Core/TrackCatalog.cs) och ReadPlaylist | TrackCatalog, FolderNavigator |
| Artist, titel, BPM och spårnummer | [TagLibTrackMetadataReader](../src/QuickPlay.Core/TagLibTrackMetadataReader.cs), MetadataNumber och [PlaylistSorter](../src/QuickPlay.Core/PlaylistSorter.cs) | Metadata, NaturalSorting |
| Kö, spelad status, nästa spår | [PlaybackQueue](../src/QuickPlay.Core/PlaybackQueue.cs), PlayedTrackPolicy och [TrackNavigator](../src/QuickPlay.Core/TrackNavigator.cs) | PlaybackQueue, PlayedTrackPolicy, TrackNavigatorBoundary, TrackNavigatorRemoval |
| Filter och kolumner | [PlaylistFilter](../src/QuickPlay.Core/PlaylistFilter.cs), PlaylistLayoutSettings och PlaylistSettingsPage | PlaylistFilter, PlaylistLayoutSettings |
| Startpunkt, DJ Mode, låtslut | [PlaybackController](../src/QuickPlay.Audio/PlaybackController.cs), AuditionPositionPolicy, ContinuePlaybackPolicy och NaturalPlaybackEndPolicy | PlaybackController, AuditionPositionPolicy, ContinuePlaybackPolicy, NaturalPlaybackEndPolicy |
| Ljud, långa sökvägar, vågform | [BassAudioBackend](../src/QuickPlay.Audio/BassAudioBackend.cs) och [BassWaveformAnalyzer](../src/QuickPlay.Waveform/BassWaveformAnalyzer.cs) | BassFilePath, prova ljud och snabb växling separat |
| Inställningar och fönster | [SettingsDialog](../src/QuickPlay.WinUI/SettingsDialog.cs), ApplicationSettings, JsonSettingsStore och [WindowPlacement](../src/QuickPlay.WinUI/WindowPlacement.cs) | Settings, prova flera skärmar vid ändrad placering |
| Spara och återställa kön | [PlaylistSaveCoordinator](../src/QuickPlay.Core/PlaylistSaveCoordinator.cs), JsonPlaylistStore och PlaylistRestoreLogWriter | PlaylistStore, PlaylistRestoreLog |
| Utforskaren, kopiering, papperskorgen | [ShellFileService](../src/QuickPlay.WinUI/Services/ShellFileService.cs) och [ClipboardFileService](../src/QuickPlay.WinUI/Services/ClipboardFileService.cs) | ExplorerFileSelector, prova filåtgärder med testkopior |
| Uppdatering och paket | [ReleaseUpdate](../src/QuickPlay.Core/ReleaseUpdate.cs), [WiX](../installer/QuickPlay.Installer/QuickPlay.Installer.wixproj) och [portabelt bygge](../scripts/Build-Portable.ps1) | ReleaseUpdate, [paketkontroller](../.agents/skills/quickplay-msi/SKILL.md) |

## När resultatet avviker

- **Låt saknas.** Kontrollera först om TrackCatalog tog med filen. Jämför sedan kön med filter och Hide played. Vid omstart, läs återställningsloggen under `%TEMP%\QuickPlay`.
- **Fel låt spelas.** Följ det aktiva spårets sökväg mellan kö och ljudmotor. Jämför med visad rad efter sortering och med vilken fil vågformen tillhör.
- **Äldre version efter paketering.** Jämför publiceringen i `installer/QuickPlay.Installer/obj/x64/Release/app-publish` med extraherad MSI. Den portabla byggaren läser samma publicering.

Kör [testprogrammet](../.agents/skills/quickplay-test/SKILL.md) från projektroten. Täckningen av Core och Audio lämnar WinUI, BASS-uppspelning och installation att verifiera separat.
