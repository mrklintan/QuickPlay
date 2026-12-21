# QuickPlay till WPF – en del av MyLibrary-familjen

**Beslut** – QuickPlay migreras från WinUI 3 till WPF på .NET 10 x64. WPF är nu mål för MSI och portabel kandidat med bibehållet externt namn QuickPlay.WinUI.exe.

## Status till och med pass 6

- Pass 4 omfattar DJ-läge, köregler, filkommandon, anpassningsbara genvägar och svenska, engelska och spanska.
- Pass 5 inför säkerhetskopior före profilövergång, separat kö, återställning utan ljud, uppdateringskontroll och quickplay://open för mapp eller M3U. MyLibrarys lokala källkod använder pipe, explicit EXE, Windows-protokoll och äldre reservväg.
- Pass 6 bygger lokala x64-paket. Följ [leveranskontrollen](RELEASING.md) inför distribution. WinUI-källan behålls tills verklig uppgradering, reparation och avinstallation verifierats i en isolerad Windows-installation. Hörbar provlyssning och fysisk flerskärmskontroll återstår.

### Kontroller av den lokala kandidaten 1.3.7.0

QuickPlay.Tests passerade 21 testgrupper. WPF-proven omfattade även försenad vågform, elva snabba källval, tangentbord i textfält, tyst WAV på BASS, språk, profilåtergång och registreringslogik på en separat testnyckel. MyLibrarys grupp main passerade. Om bass.dll saknas frågar både spelaren och releaseskriptet om installation.

Paketkontrollen verifierade MSI-version, inbäddat avtal och 518 filer mot publiceringen i både administrativt extraherad MSI och portabel EXE. Båda startade med tillfällig profil, tyst WAV och aktivering av nästa källa via pipe. Tyst MSI-uppgradering inom samma version, ikonen i Program och funktioner och Windows Shell-anrop via installerat protokoll med 49 spår har verifierats. Uppdatering mot GitHub och papperskorgsflödet återstår att prova. WPF sparar och stänger direkt utan WinUI-versionens extra avslutsfråga.

## Underlag från pass 0–3

- Delar av pass 0–3 är genomförda. [WPF-skalet](../src/QuickPlay.Wpf/MainWindow.xaml) öppnar mappar och M3U/M3U8. Kön, BASS och analys kommer från befintliga projekt. Förhandsprofilen läses vid övergången. Namnrymden QuickPlay.Desktop undviker en kollision med Wpf.Ui i genererad XAML-kod.
- MyLibrarys lokala arbetskopia med HEAD `5e53c5c` användes som underlag. Arbetskopian hade lokala ändringar. Temafilerna, resurserna, spelindikatorn och vågformsritningen finns under motsvarande namn i QuickPlay.Wpf. WaveView och InputFocus kommer från PreviewPlayer. Dialogen, dockningslayouten och DataGrid använder anpassade delar av MyLibrarys mönster. Kontrollerna är lokala tills det gemensamma biblioteket införs.
- [Automatiska WPF-prov](../tests/QuickPlay.Wpf.Tests/Program.cs) täcker öppning, metadatareserv, styrning, filter, kolumnval, profil och tema. Med `--bass` kontrolleras även en tyst WAV-fil på standardenheten. Återstår bland annat hörbar jämförelse, DPI, fokus efter menyval och uppmätt starttid.
- Panelerna kan frigöras och återställas från dokumentflik. Inställningar innehåller Utseende, Uppspelning och Kolumner. Pass 3 sparar dockning, flikar, flytande fönsters placering och storlek samt kolumnfilter. Standardlayouten har Spelare och Sök i samma panel över Spellista. Separat omstartsprocess och 600 testspår har verifierats.

## Målarkitektur

Skapa `src/QuickPlay.Wpf/QuickPlay.Wpf.csproj` med `net10.0-windows`, `UseWPF`, `WinExe` och x64. Lägg till projektet i lösningen bredvid [nuvarande skal](../src/QuickPlay.WinUI/QuickPlay.WinUI.csproj) tills funktionerna är verifierade. Låt det befintliga bygget fortsätta leverera WinUI under övergången. Ge WPF-bygget en separat utdatakatalog och använd isolerad testprofil och separat kanal under parallella jämförelser.

- **QuickPlay.Wpf** äger start, fönster, kommandon, dockning, dialoger och vymodeller. Koppla knappar, menyer och tangentbord till samma åtgärd och aktiveringsvillkor.
- **QuickPlay.Core** behåller katalog, metadata, sortering, filter, kö, genvägar, inställningar, lagring och uppdateringsregler. **QuickPlay.Audio** och **QuickPlay.Waveform** behåller BASS, uppspelningsregler och analys. Dessa projekt ska fortsätta fungera utan WPF-referenser.
- **Delade WPF-delar** hämtas ur MyLibrarys `src/Shell`. Börja med befintliga filer och XAML-resurser. Isolera beroenden mot MyLibrarys arbetsyta, databas och specifika inställningar. Undvik att referera till hela MyLibrary eller bygga mot en fast sökväg på en utvecklares dator.

Utgå från paketversionerna i MyLibrarys lokala `src/MyLibrary.csproj` vid jämförelsen. Fluent.Ribbon 11.0.2 ersätter RibbonSpace, Dirkster.AvalonDock med Serializer.Xml och Themes.VS 5.1.0 ersätter Digi21.WinUI.Docking. Använd WPF-UI 4.3.0 och CommunityToolkit.Mvvm 8.4.2 som i MyLibrary. Ta med Microsoft.Extensions.Hosting 10.0.15 om den återanvända uppstarten behöver det. Kontrollera återställning, licenser och WPF-resurser i en ren byggmiljö.

## Återanvändningskarta

Alla källor i vänsterkolumnen är relativa till MyLibrarys `src/Shell/`. Läs aktuell arbetskopia före import. Dokumentera fil, revision, lokala avvikelser och tester för varje övertagen del. Bevara MIT-notisen och kontrollera tredjepartsresurser separat.

| Källa i MyLibrary | Vad som tas över | Anpassning i QuickPlay |
|---|---|---|
| `DesktopApplication.xaml(.cs)`, `ShellWindow.xaml(.cs)` | Startordning, resursordning, fönsterstruktur och Fluent.Ribbon | Byt ut bibliotekskommandon mot QuickPlays åtgärder. Bevara ikon, BASS-kontroll, mappargument och en instans per användarsession. |
| `Theme/DisabledControls.cs`, `Theme/MenuAccent.cs`, `Theme/ThemeService.cs`, `Themes/Components.xaml`, `Themes/Controls.xaml` | Återanvänd nedtoning, accentlista, dynamiska resurser, fönster- och dockningstema | Koppla till QuickPlays inställningar. Kontrollera XAML-namnrymder och pack-URI:er som pekar på MyLibrary. Lämna mappträdets mallar utanför. |
| `Navigation/DockingService.cs`, `Settings/WindowLayout.cs`, `Settings/Monitors.cs` | Layout, återställning, skärmhantering och tema för flytande fönster | Två paneler för spellista och spelare. Ta bort beroenden till mappanelen. Behåll storlek och maximering, låt Windows placera huvudfönstret. |
| `Tracks/LibraryList.xaml` och `.xaml.cs`, `Tracks/DjBadges.cs` | Virtualiserad DataGrid, rubrikmeny, bredder, textklippning, markering och tonartsmärken | Använd skrivskyddade spårrader, enkel markering och QuickPlays kolumn-ID:n. Frikoppla DataTable, cellredigering, historik och filskrivning. |
| `Player/PlayingIndicator.cs`, `Player/PreviewPlayer.cs` | Staplar, spelarknappar, vågformsritning, tomläge och fokusregler | Separera presentation från IPreviewAudio, egna timers och analys. Koppla till befintlig PlaybackController och vågformsdata. En aktiv ljudström och en ägare av låtbyten. |
| `Settings/SettingsWindow.cs`, `Settings/SettingsCategories.cs`, `Settings/ShortcutSettings.cs` | Kategorier, utseende, tangentregistrering och visuell återkoppling | Behåll QuickPlays uppspelningsval, konfliktbekräftelse och Spara/Avbryt. Återanvänd befintlig JSON-lagring. |
| `Localization/UiText.cs`, `Localization/UiLabels.cs`, `Localization/Strings*.resx`, `SwedishRibbonLocalization.cs` | Språkbyte, ribbontexter och gemensamma termer | Importera relevanta nycklar för engelska, svenska och spanska. Lägg till spelarens egna texter och tillgänglighetsnamn. |

**Ägarskap.** Börja med källkod i QuickPlay för att kunna prova varje komponent utan en samtidig MyLibrary-release. Isolera oförändrade delar från appspecifika kopplingar. När båda apparna har verifierade användningsfall, flytta samma källor till ett versionssatt gemensamt WPF-bibliotek. Låt båda apparna konsumera en låst version innan lokala dubbletter tas bort. Testa resursuppslag, översättningar och separat bygge av varje repo. Samordna införandet i MyLibrary som ett eget pass. QuickPlay ska alltid kunna köras utan installerat MyLibrary.

## Målbild för arbetsytan

```text
QuickPlay                                                 ─  □  ×
Arkiv   Spela   Åtgärder   Visa   Om   Spelas nu
[Öppna mapp] [Öppna spellista]           [Inställningar]
─────────────────────────────────────────────────────────────────
Spellista  ·  House / December                 24 av 186   Filter 2
     Artist           Titel               BPM   Key   Energi  Längd
 ▂▅▃▆ Nora Vale       After Hours         124    8A      6     5:32
     Studio North     Echoes (Club Mix)   126    8B      7     6:10
─────────────────────────────────────────────────────────────────
Spelare   Nora Vale – After Hours
 [▶/Ⅱ]   01:14  ━━━━━━━━━━━━━│────────────────────────────  05:32
```

Skissen visar ett föreslaget svenskt läge. Behåll nuvarande flikar och tangentvägar under första etappen. Samla ofta använda inställningar under **Visa** med samma kommandon som under **Arkiv**. Visa aktuell källa och antal synliga låtar av hela kön. Gör det tydligt att filtrering gäller visningen och att nästa låt kan vara dold.

Erbjud layouten ovan med spelaren nedanför listan, som i MyLibrary. Behåll sparad dockning och erbjud ett uttryckligt val för att återställa panelerna. Visa låten i spelarpanelen även när en annan flik än Spelas nu är aktiv. I smala fönster får knappar och låtinformation en egen rad ovanför vågformen.

## 1. Tema, accent och läsbarhet

Bygg **Inställningar → Utseende** med MyLibrarys AppearanceSettings i WPF. Använd [nuvarande SettingsDialog](../src/QuickPlay.WinUI/SettingsDialog.cs) som referens för Spara och Avbryt. Visa tre alternativknappar för tema och en lista med färgprov och namn för accent, i samma ordning som i MyLibrary.

| Inställning | Alternativ och beteende |
|---|---|
| Tema | Ljust, Mörkt, Följ Windows. Uppdatera direkt när systemtemat ändras i det sista läget. |
| Accent | Windows accentfärg, blå `#0078D4`, grön `#107C10`, lila `#8764B8`, röd `#C42B1C`, orange `#CA5010`, turkos `#038387`. |
| Förhandsvisning | Visa ändringen i hela appen direkt. Spara bekräftar. Avbryt och stängning utan att spara återställer tidigare val, även för öppna paneler. |
| Första start och uppgradering | Föreslaget förval för nya profiler är Följ Windows och Windows accent. Äldre QuickPlay-profiler utan temaval behåller mörkt läge. Okänd accent faller tillbaka på Windows. |

Tema och accent är oberoende. Mörkt tema kan följa Windows accent och en egen grön accent kan följa Windows tema. Spara valen i QuickPlays egna inställningar. Undvik att läsa den andra appens privata inställningsfil vid start.

### Så ska nedtoningen fungera

MyLibrary registrerar regeln i `src/Shell/DesktopApplication.xaml.cs` och tillämpar den i `src/Shell/Theme/DisabledControls.cs`, metoden `Dim`. **Maximal opacitet är 0,55 när IsEnabled är falskt.** För en helt ogenomskinlig kontroll motsvarar det 45 procents nedtoning. Ett befintligt värde på 0,40 ska förbli 0,40.

- Tona ned yttersta inaktiverade kontrollen en gång. Ett inaktiverat barn i samma grupp ska inte ge 0,55 × 0,55. Aktivera gruppen igen och kontrollera att ett fortsatt inaktiverat barn fortfarande är nedtonat.
- Kontrollera både initialt inaktiverade knappar och tillstånd som ändras under körning. Återställ ursprungligt värde när kontrollen aktiveras.
- Registrera DisabledControls.Register() tidigt som i MyLibrary, innan WPF-kontroller skapas. Kontrollera även Fluent.Ribbon och AvalonDock. Undvik dubbla effekter från redan dämpad text och extra opacitet. I högkontrastläge ska systemets färger och läsbarhet prioriteras.
- Regeln gäller inte hela fönster, tappat fokus, paus eller redan spelade låtar. En spelad låt kan fortfarande väljas.

### Teknisk genomföring

Använd MyLibrarys ThemeService i WPF från första passet. Inventera de fasta färger som behöver motsvarande temaresurser i [MainWindow.xaml](../src/QuickPlay.WinUI/MainWindow.xaml#L13), [titelrad, vågform och kolumnhuvuden](../src/QuickPlay.WinUI/MainWindow.xaml.cs#L679) samt [inställningskort](../src/QuickPlay.WinUI/SettingsDialog.cs#L180). Inventera även dynamiskt skapade menyer, dialoger, överlägg, laddningsindikatorer och panelrubriker.

Definiera gemensamma roller för bakgrund, panel, rubrik, kant, text, hovring, val, fokus, accent och avaktiverat läge. Bind WPF-kontroller med DynamicResource. Uppdatera redan ritad vågform och spelhuvud vid temabyte utan att analysera om ljudfilen. Använd läsbara nyanser av accentfärgen i respektive tema. Låt Camelot-färger behålla sin musikaliska betydelse.

**Klart när** en låt fortsätter utan avbrott genom temabyte, accentbyte och Avbryt. Öppna Inställningar igen och kontrollera sparade val efter omstart. Prova tom kö, laddad låt och aktiva filter så att exempelvis Rensa filter växlar utseende korrekt.

## 2. Kolumner och låtlista

MyLibrary har samma kolumnval via Visa, inställningar och högerklick på en rubrik. QuickPlay har redan [16 kolumndefinitioner](../src/QuickPlay.Core/PlaylistColumn.cs), [sparad layout](../src/QuickPlay.Core/PlaylistLayoutSettings.cs) och en [inställningssida](../src/QuickPlay.WinUI/PlaylistSettingsPage.cs). Behåll Core-modellerna och ersätt den nuvarande sidan med en WPF-vy. Använd LibraryList som grund. Låt DataGrid.Sorting anropa QuickPlays sortering och markera händelsen som hanterad så att vyn och kön inte sorteras var för sig.

1. Öppna samma alfabetiska, bockade meny från **Visa → Kolumner**, högerklick och Skift+F10 på en rubrik. Sortera namnen på valt språk. Behåll inställningssidans möjlighet att ångra med Avbryt genom en arbetskopia.
2. Dra valfria rubriker för att byta ordning. Behåll klick för sortering och dra i kanten för bredd. Visa insättningsmarkör. Låt tangentbordsanvändare flytta kolumner med befintliga upp- och nedknappar. Artist och Titel ligger kvar först enligt dagens validering. Visa varför de är låsta.
3. Visa hela texten i en hjälpruta endast när den är avklippt, även för rubriker. [Dagens hjälprutor](../src/QuickPlay.WinUI/PlaylistCellViewModel.cs#L64) väljer efter fälttyp. Mät i den visade cellen efter ändrad bredd, DPI och återanvändning av rader.
4. Behåll filter knutna till kolumnens identitet när den flyttas. Döljning rensar bara det fältets filter. Fäll ihop filterraden utan att rensa. Behåll aktiv låt, ljudposition och rulläge vid layoutändring.
5. Återställ kolumner ska tydligt ange vad som återställs. Återställ ordning, synlighet och bredder tillsammans. Håll åtgärden skild från att tömma kön eller återställa fönsterlayout.

### Fält att jämföra på samma musikfiler

| QuickPlay | Gemensam visning eller regel att prova |
|---|---|
| Artist, Title, Album, Genre, Comment | Artist, Titel, Album, Genre, Kommentar. Jämför flera artister, tom titel, filnamnsreserv och långa mixnamn. |
| Bpm, Key, Energy | BPM, Key, Energi. Visa saknat värde tomt. Jämför Camelot 1A, 1B, 2A, 10A, 12B samt 01A och fri text. Behåll originaltaggen. |
| DiscNumber, TrackNumber, Year | Disknummer, Spårnummer, År. Jämför 2, 02/12 och 10. Bevara QuickPlays sortering på skiva före spår. |
| Duration, FileName, FullPath | Längd, Filnamn, Sökväg. Jämför korta klipp, en timme och långa sökvägar. Enas om vad Sökväg innehåller innan fält mappas. |
| Grouping, FileType | Behåll QuickPlays egna fält. Kontrollera betydelsen innan de kopplas till fält i MyLibrary. |

Behåll förvalet **Artist, Titel, BPM, Key, Energi, Längd**. Utvärdera Albumartist och Kompositör som nästa valfria kolumner efter jämförelse av metadata. Spara stabila fältidentiteter och lägg till nya enumvärden sist. Ett språkbyte får aldrig ändra sparade kolumnval.

**Klart när** en användare kan lägga till Genre, flytta den, filtrera, ändra bredd och starta om med samma resultat. Kontrollera även att avbruten dragning inte sorterar kön och att äldre settings.json fortfarande läses.

## 3. Spelare, fokus och språk

- Använd samma fyrastapelsindikator i accentfärg som MyLibrary. Placera den i en smal, fast statusyta före Artist. Animera bara den laddade raden vid uppspelning, pausa staplarna vid paus och dölj dem när spelaren är tom. Ge statusen ett tillgängligt namn. Skilj fokusram, markering, laddad låt och spelad historik åt.
- Behåll fetstil för ospelat, normal stil för spelat och aktiv låt överst. Visa ett tydligt tomläge med **Öppna mapp** och **Öppna spellista**. Låt knapparna återanvända befintliga kommandon.
- Reproducera [det dokumenterade fokusproblemet](../TODO.md) mot aktuell ribbon innan ändring. Använd MyLibrarys ArrowsBelongTo som grund för fokusreglerna och jämför med [OnKeyDown](../src/QuickPlay.WinUI/MainWindow.xaml.cs#L538). Piltangenter i menyer, listval och textfält ska stanna där. Efter stängd meny ska nästa uppspelningskommando köras exakt en gång. Mellanslag i söktext ska ge ett blanksteg.
- Använd MyLibrarys ordlista för engelska, svenska och spanska. Flytta användartexter till resurser i samband med respektive vy. Behåll befintliga genvägar och ge tydliga namn åt **Dölj spelade**, **Ta bort ur kön** och **Flytta fil till papperskorgen**. Inga taggar ändras från listan.

**Klart när** öppna mapp → filtrera → välj låt → pausa → öppna kolumnmeny → Esc → byt låt fungerar med enbart tangentbord. Kontrollera att Delete i ett textfält aldrig riktas mot musikfilen.

## 4. Flytta beteendet utan att förlora användarens data

### Uppstart, filer och uppspelning

- Flytta livscykeln från [App.xaml.cs](../src/QuickPlay.WinUI/App.xaml.cs) till WPF. Behåll mutex, [FolderActivation](../src/QuickPlay.WinUI/FolderActivation.cs), användar- och sessionsavgränsning samt `QuickPlay.Folder.v1`. Skicka mottagen mapp eller M3U-fil till WPF:s Dispatcher. En uttrycklig källa vid start ska vinna över automatisk återställning. Kontrollera tomt argument och aktivering av befintligt fönster.
- Inventera [MainWindow.xaml.cs](../src/QuickPlay.WinUI/MainWindow.xaml.cs) per kommando. Flytta befintlig logik för inläsning, uppspelningsordning och sparande i små steg. Ersätt WinUI-väljare, urklipp, drag och släpp, fönsterhandtag och dialoger med WPF-motsvarigheter. Testa kopiera, visa i Utforskaren och bekräftad flytt till papperskorgen med temporära filer.
- Behåll M3U/M3U8, undermappar, syskonmappar, långa sökvägar, förloppsvisning och felrapporter. Verifiera att ingen fördröjd vågform eller metadata hamnar på fel rad efter snabbt spårbyte. Prioritera uppspelning, visa en snabb översikt med 75 punkter och sedan den klassiska vågformen med 300 sammanbundna punkter.
- Bevara provlyssning från 01:00, korta låtar, Continue Play, DJ Mode, manuell spolning, spelad tid, historik och borttagning ur kön. Använd QuickPlays konfigurerade spolsteg i stället för PreviewPlayers fasta 15 sekunder. Stoppa bakgrundsarbete och invänta sparning vid avslut och uppdatering.
- Jämför MyLibrarys `src/Core/Audio/BassFilePath.cs` med [QuickPlays variant](../src/QuickPlay.Audio/BassFilePath.cs). Dela den likvärdiga sökvägslogiken separat från WPF när båda sviterna täcker UNC, prefix och långa sökvägar. Jämför metadata på samma MP3, AIF, AIFF och WAV före ytterligare sammanslagning.

### Profil och bakåtkompatibilitet

1. Testa med kopior av äldre `settings.json` och `playlist.json`. Säkerhetskopiera före första migrering. Bevara befintlig sökväg, atomisk sparning, kolumn-ID:n, bredder, filter, sortering, genvägar, uppspelningsval, köordning och spelad status. Återställ utan automatisk uppspelning.
2. [ApplicationSettings](../src/QuickPlay.Core/ApplicationSettings.cs) innehåller `DockLayout` och `RibbonLayout` i de gamla kontrollernas format. Läs aldrig dessa direkt med AvalonDock eller Fluent.Ribbon. Behåll originalen och spara WPF-layout separat med formatversion. Översätt synlig snabbåtkomst, kompakt läge och panelordning där motsvarigheter finns. Använd standardlayout för enbart den del som inte går att tolka.
3. Kontrollera fönstermått i pixlar respektive WPF-enheter vid 100, 150 och 200 procent DPI. Testa bortkopplad skärm och trasig layout. Upprepad start ska inte migrera på nytt eller återställa övriga val. Verifiera återgång med säkerhetskopian i en isolerad profil.

## 5. Start via quickplay:

**Förslag för WPF-versionen** – låt Windows välja vilken installerad QuickPlay som startas. MyLibrary anropar exempelvis `quickplay://open?folder=C%3A%5CMusik%5CHouse%202026`. MyLibrary använder exakt två åtgärder. Öppna en mapp med `quickplay://open?folder=...` eller en exporterad M3U-fil med `quickplay://open?playlist=...`. Windows hanterar kopplingen till programfilen.

1. Registrera protokollet per användare i WiX under `HKCU\Software\Classes\quickplay` med `URL Protocol` och ett öppningskommando med citerad programsökväg och citerat URI-argument. Härled sökvägen från installerad fil. Hantera uppgradering, reparation och avinstallation utan att ta över någon annans registrering eller ändra användarens standardval.
2. QuickPlay tar emot både direkta sökvägar till mappar eller M3U-filer och den nya URI:n. Tillåt enbart åtgärden open med antingen ett folder-värde eller ett playlist-värde. Avvisa kombinationer. Koda värdet i avsändaren, avkoda en gång, avvisa extra argument, styrtecken och ogiltiga sökvägar. Begränsa första versionen till befintliga lokala musikmappar och M3U-spellistor. Länkar kan komma från webben. Tillåt inga filändringar via protokollet. Behåll fungerande direktväg för nätverksmappar.
3. I MyLibrary behålls snabb överföring till redan öppen spelare via befintlig pipe. Vid kallstart respekteras en uttryckligt vald EXE, annars öppnas URI:n via Windows Shell. Om hanterare saknas används äldre EXE-sökväg som reserv. Starta aldrig båda efter ett lyckat anrop. Den portabla utgåvan registreras inte automatiskt.
4. Prova registrering, uppgradering med ändrad programsökväg, avinstallation, äldre MyLibrary, portabel EXE, redan öppen spelare, saknad hanterare och mappnamn med mellanslag, åäö, #, % och &. Felaktiga länkar ska lämna kön orörd.

## 6. Byte av leverans

**Föreslagen kompatibilitetslösning** – behåll det externa filnamnet `QuickPlay.WinUI.exe` i första WPF-leveransen genom projektets AssemblyName. Projektnamn och namnrymd är QuickPlay.Wpf. MyLibrarys `src/Shell/Workspace/LibraryWorkspace.Commands.cs` använder det äldre namnet som standard. Även sparade sökvägar, MSI-genvägen och [portabla startaren](../tools/PortableLauncher.cs) måste fungera. Ett framtida namnbyte kräver en egen kompatibilitetsplan.

- Växla [WiX-publiceringen](../installer/QuickPlay.Installer/QuickPlay.Installer.wixproj) först när WPF klarar jämförelsetesterna. Använd en ren publiceringskatalog för att undvika gamla WinUI-filer. Kontrollera [Package.wxs](../installer/QuickPlay.Installer/Package.wxs), [portabelt bygge](../scripts/Build-Portable.ps1), ikonsökvägar, signering och [installationskontroll](../scripts/Verify-QuickPlayInstallation.ps1).
- Behåll x64, självförsörjande publicering, stabil UpgradeCode, versionskälla och uppdateringsflöde. Verifiera WPF-resurser, språkfiler, teman, BASS och licenser i både extraherad MSI och portabel app. Ersätt gamla XBF/PRI-kontroller. Kontrollera att Windows App SDK, RibbonSpace och Digi21 inte ligger kvar som gamla byggrester.
- Prova uppgradering från tidigare släppt MSI i isolerad miljö. Kontrollera en installation, fungerande genväg, mottagning från MyLibrary, sparad profil, normal avinstallation och återgång. Kontrollera portabel kallstart och vidarebefordran till redan öppen spelare separat.
- Uppdatera lösning, README, AGENTS, kodkarta, handbok, releaseguide, berörda skills och byggskript vid bytet. Ta bort det gamla skalet först när WPF-paketen och återgången är verifierade. Bevara en reproducerbar referens till föregående bygge.

## Arbetsordning och godkännande

| Pass | Leverans | Kontroll innan nästa pass |
|---|---|---|
| 0 | Frys jämförelseunderlaget för WinUI och MyLibrary, inklusive pågående lokala ändringar. Dokumentera kommandon, profiler, bilder, starttid och spårbyten. | Kör [befintliga testprogrammet](../.agents/skills/quickplay-test/SKILL.md) i Release. Spara baslinje med samma testmusik och fönsterstorlek. |
| 1 | WPF-projekt, start, resurser, Fluent.Ribbon, AvalonDock och tema från MyLibrary. | Öppna båda panelerna. Prova tre temaval och sju accenter, nedtoning, fokusramar, högkontrast och omstart. |
| 2 | Ett helt arbetsflöde från mapp till WPF-lista och hörbar uppspelning. | Välj mapp, spela, pausa, spola och byt låt. Samma ljudmotor används hela vägen. |
| 3 | Kolumner, sortering, filter, menyer, dragning och sparad layout. | Kör kolumnscenariot ovan med stor kö, horisontell rullning och återanvända rader. |
| 4 | Full spelare, vågform, köregler, filåtgärder, genvägar och språk. | Jämför samtliga kommandon med baslinjen. Prova tangentbordsflödet, snabb navigering och kontrollera ljud på riktig enhet. |
| 5 | Profilövergång, mappaktivering via quickplay:, uppdatering och felhantering. | Prova äldre profil, saknade filer, trasig layout, saknad BASS samt protokoll och reservvägar enligt avsnitt 5. |
| 6 | MSI och portabel WPF-kandidat. | Verifiera uppgradering, versioner, paket, återgång och dokumentation innan WinUI avvecklas. |
| 7 | Samla verifierade komponenter i gemensamt bibliotek med MyLibrary. | Bygg och testa båda apparna oberoende med samma komponentversion. |

Kör Core- och Audio-tester efter varje kodpass. Komplettera med ett separat WPF-testprogram på STA-tråd med Dispatcher, temporär profil och testljud. Återanvänd relevanta kontroller från MyLibrarys `src/Checks/WpfSettingsChecks.cs` och `DjSetChecks.cs`. Verifiera fokus, menykommandon, språk, DPI, kolumner och inaktiverade grupper automatiskt. Jämför bilder och provlyssna för det som återstår. Dokumentera vilka scenarier som passerat, avvikelser och ägare per pass.

## Underlag

[QuickPlays kodkarta](Kodkarta.md) och [handbok](Anvandarhandbok.md) beskriver dagens app. MyLibrarys `Doc/Handbok/sv/bilder/oversikt.png`, `Doc/Anvandarhandbok.md`, `Doc/Kodkarta.md` och lokala källkod är referens för målbilden. Länkar till WinUI ovan avser utgångsläget och ska ersättas med motsvarande WPF-filer vid övergången.
