# QuickPlay

<p align="center">
  <img src="src/QuickPlay.WinUI/Assets/QuickPlay.png" width="192" height="192" alt="QuickPlay application icon" />
</p>

<br />

<h3 align="center">
  🍕 <a href="https://gate.sc/?url=http%3A%2F%2Fko-fi.com%2Fmrklintan&token=633c6f-1-1784833790045">Support QuickPlay on Ko-fi</a>
</h3>

<br />

<img width="1920" height="1020" alt="image" src="https://github.com/user-attachments/assets/c159db01-786f-4c17-93f7-0d2af7dd236b" />
QuickPlay is a Windows 11 / WPF desktop application for rapidly auditioning audio tracks. Open or drop a music folder, inspect metadata and a clickable waveform, and move through tracks or sibling folders without interrupting your workflow.

The player pane title shows the available artist and title tags. If both are missing, it shows the filename including its extension. The column menu and Settings list visible columns in playlist order, with a lock for required columns. The About tab shows the running version.

## Quick start

The [WPF candidate](docs/Plan-MyLibrary.md) retains the external name `QuickPlay.WinUI.exe` for compatibility. Swedish is the default. Choose English or Spanish under **Inställningar → Utseende → Språk** and restart. First launch backs up existing QuickPlay settings and playlist files with the suffix `.before-wpf`. The MSI registers `quickplay://open?folder=...` and `quickplay://open?playlist=...` for local sources if the protocol is available. The portable launcher accepts direct folder and M3U paths without registering a handler.

After installing the MSI, use **Win+R** with `quickplay:"C:\Music\Club Mixes"` or `quickplay:"C:\Music\House & Disco.m3u"`. The short form accepts existing local folders and M3U/M3U8 files, including locally synced Dropbox tracks. The portable launcher accepts these arguments without registering itself.

1. Start QuickPlay and choose **Playlist → Open folder** or drop a music folder onto the window. The current source also supports **Playlist → Open M3U** and dropping a local M3U or M3U8 file.
2. Clicking the playing row keeps the current playback position. Use **↑** and **↓** to audition tracks, **Space** to pause or resume, and the waveform to jump to a different position.
3. Press **Ctrl+C** to copy the loaded track and paste it into a folder in Explorer.

See the [Swedish user guide](docs/Anvandarhandbok.md) for filters, playback modes and playlist recovery.

## Purpose

QuickPlay is designed for the moment when you have a large folder of music and need to work through it quickly. Instead of opening every file separately or repeatedly dragging a playback position, QuickPlay starts each track at a configurable audition point and immediately continues from the same point when you move to the next or previous track.

The goal is to make listening, deciding, and organizing feel like one continuous action. You can move through tracks and neighboring folders from the keyboard, click anywhere in the waveform to listen from that position, copy a track you want to keep, or send an unwanted track to the Windows Recycle Bin after confirmation. Metadata such as artist, title, BPM, key, Mixed In Key Energy, and duration stays visible while you review the folder.

QuickPlay is especially useful for DJs, collectors, producers, and anyone sorting downloads, recordings, samples, or large music archives.

## Vibe-coded project

QuickPlay is entirely vibe coded. The application, architecture, interface, playback behavior, waveform processing, shortcut system, documentation, and tests were developed iteratively through natural-language collaboration with OpenAI Codex.

The project is published openly as both a useful audio tool and a practical example of what can be built through an AI-assisted, test-and-refine workflow.

## Features

- Configurable audition start position, defaulting to `01:00`.
- Immediate playback when moving between tracks or sibling folders.
- A 75-point preview is refined to the original 300-point solid blue waveform with a white playhead. Click the waveform to seek.
- Metadata display for artist, title, BPM, musical key, Mixed In Key Energy, and duration, including AIFF/AIF support.
- Optional Disc Number and Track Number columns with multi-disc-aware sorting.
- Playback and waveform analysis for audio files stored at Windows paths that are 260 characters or longer.
- Customizable playlist columns with persistent visibility, order, widths, and sorting.
- Natural, numeric-aware playlist sorting with the current track pinned visually.
- Clear playlist state: unplayed tracks are bold, played tracks are normal, and the active track is italic.
- Independent played-time threshold and optional removal of played tracks.
- Continue Play for automatic full-track playback from `00:00` to the natural end.
- Optional DJ Mode with configurable intro skipping, early advancement, natural track-end fallback, and manual-seek protection.
- Playlist context actions for toggling a track between played and unplayed or marking every track as unplayed.
- The current folder, remaining playlist, and active row are restored after restart without starting playback automatically.
- End-of-folder playback continues with the first supported track in the next sibling folder without wrapping.
- Ribbon tabs for Playlist, Playback and About.
- Settings for appearance, playback, columns and shortcuts.
- Configurable keyboard shortcuts with conflict confirmation.
- Safe fallback when a track is shorter than the audition position.
- Copy the active file or move it to the Windows Recycle Bin.
- Recursively load supported audio from subfolders while keeping the explicitly opened folder as the sibling-navigation root.
- Track counts during metadata loading for folders containing at least 100 supported audio files, including restored and automatically opened folders.
- Built-in update checking from **About → Check for Updates**, with an interactive x64 MSI handoff for newer GitHub releases.
- Open File Explorer with the current audio file selected.
- Clear the current playlist and return to the no-folder-open state after confirmation.
- Closing the WPF window saves the profile and waits for playlist writes to finish.

## Required external BASS file

BASS is not included in this repository because it is third-party software with its own licensing terms.

The local release script offers to install a missing BASS library. Quickplay also asks at startup if the DLL is missing beside the executable. Both use `scripts/Install-Bass.ps1` to extract only the x64 DLL and check its architecture and Un4seen signature. No download starts without approval in these flows.

For manual builds:

1. Download the Windows BASS package from the official Un4seen Developments website: <https://www.un4seen.com/bass.html>
2. Read and accept the licence included in the downloaded package (`bass.txt`). BASS is free for non-commercial use; commercial use requires an appropriate licence.
3. Create this directory inside the repository if it does not exist:

   ```text
   src/Bass/x64
   ```

4. Copy the 64-bit DLL from the downloaded package to:

   ```text
   src/Bass/x64/bass.dll
   ```

The final expected path is `src/Bass/x64/bass.dll`. The `QuickPlay.Wpf` project copies that DLL beside the application executable during build.

At runtime, QuickPlay checks that the 64-bit `bass.dll` can be loaded. If it is missing or incompatible, the application shows a clear message with the official download address and asks whether to open that page.

## Prebuilt Windows x64 release

The GitHub Releases page provides a ready-to-run, self-contained Windows x64 EXE and MSI. It includes the QuickPlay executable, the required .NET and Windows App SDK runtime files, `bass.dll`, and all applicable licence and third-party notices.

Because the prebuilt package includes BASS under its free non-commercial terms, that package is provided for **non-commercial use only**. Commercial use requires an appropriate BASS licence from Un4seen Developments. This restriction applies to the BASS-powered binary package, not to QuickPlay's own source code.

Run the standalone EXE directly or use the MSI for per-user installation.

To build the standalone executable:
```powershell
.\scripts\Build-Portable.ps1 # uses the fresh MSI publish output
```

## Build and run

Requirements:

- Windows 10 version 1809 or later; Windows 11 recommended.
- Visual Studio with .NET desktop development and WPF tooling.
- .NET 10 SDK.
- The external BASS DLL installed as described above.

Open `QuickPlay.sln`, select `QuickPlay.Wpf` as the startup project, choose the `x64` platform, and press F5.

To create the complete self-contained Windows x64 Release used for distribution:

```powershell
dotnet publish .\src\QuickPlay.Wpf\QuickPlay.Wpf.csproj -c Release -r win-x64 --self-contained true -p:Platform=x64
```

The executable and all required runtime files are written to:

```text
src\QuickPlay.Wpf\bin\x64\Release\net10.0-windows\win-x64\publish
```

Close QuickPlay before publishing so Windows does not lock the executable. The WPF publish folder includes localized satellite assemblies, themes, BASS and third-party notices.

To build the per-user x64 MSI (including a fresh complete publish):

```powershell
dotnet build .\installer\QuickPlay.Installer\QuickPlay.Installer.wixproj -c Release -p:Platform=x64 -t:Rebuild
```

The installer is written to `installer\QuickPlay.Installer\bin\x64\Release\en-US\QuickPlay-<version>-x64.msi`. Double-click it for the normal interactive setup: review and accept the MIT and third-party terms, install, then close the completion confirmation. It installs without elevation under `%LOCALAPPDATA%\Programs\QuickPlay`, creates a Start Menu shortcut named **QuickPlay**, and supports standard uninstall and future major upgrades.

Use **About → Check for Updates** to compare the installed version with the latest GitHub release. When a newer release is available, QuickPlay downloads its x64 MSI to a temporary folder and starts the normal interactive installer. QuickPlay saves its settings and playlist, then closes automatically after the installer starts successfully. If downloading, saving, or starting the installer fails, QuickPlay stays open and displays the error. Complete the installer separately and then restart QuickPlay from the Start menu.

See [Code signing](docs/CODE_SIGNING.md) for the self-signed development workflow. A self-signed certificate is not automatically trusted on other computers.

To run the behavior checks:

```powershell
dotnet run --project tests\QuickPlay.Tests\QuickPlay.Tests.csproj -c Release
dotnet run --project tests\QuickPlay.Wpf.Tests -c Release
```

## Keyboard defaults

- Ctrl+O: open a folder.
- Space: play or pause.
- Up/Down: previous/next unplayed track.
- Ctrl+Left/Right: seek backward/forward by the short duration.
- Left/Right: seek backward/forward by the long duration.
- Ctrl+Up/Down: previous/next sibling folder.
- Ctrl+C: copy the active audio file.
- Delete: confirm and move the active track to the Recycle Bin.

Shortcut assignments can be changed from **Settings → Shortcuts**. Audition Start Position, Continue Play, DJ Mode timing, short/long seek durations, **Mark as played after (seconds)**, and the independent **Remove played tracks from queue** switch are available under **Settings → Playback**. This switch only removes rows from the in-memory playlist; it never deletes audio files. Played time is measured as actual playback time and supports long values such as 600 seconds. If removal is disabled, played tracks remain in the playlist in normal text. If a new shortcut is already in use, QuickPlay asks whether to move it; the previous action then becomes unassigned.

Save applies changes together. Cancel restores the original theme and discards edits.

Manual navigation and direct track activation use Audition Start Position. Continue Play automatically starts each next unplayed track at `00:00` and waits for its natural end. DJ Mode is an optional Continue Play mode: **Start next track at** skips the intro and **Advance before track end** controls how early normal forward playback advances. Seeking manually into that final window does not skip the track, and `00:00` waits for natural completion. Natural track-end detection remains the fallback. If no eligible track remains, playback continues with the next sibling folder without wrapping at the final folder. Disabling Continue Play stops playback at the natural end. The current mode can be changed from the Playback tab.

Press Alt to show ribbon key tips. Use S for Playlist, U for Playback or A for About.

## Playlist layout and playback queue

Artist and Title are always the first two playlist columns. Use **Playlist → Columns** to add or remove optional metadata columns, including Disc Number, Track Number, and File Type. File Type uses the TagLib audio format description (for example, `AIFF Audio` or `MPEG Version 1 Audio, Layer 3`) and supports sorting and column filtering. It is blank when the format cannot be read. Drag a column-header divider to resize it, and click a header to toggle ascending or descending sorting. Track Number sorting compares normalized Disc Number first and Track Number second. Values such as `01` and `02/12` are handled safely. Column visibility, order, widths, sort column, and sort direction are saved in the existing QuickPlay settings file.

**Playlist → Hide played** hides rows marked as played without removing tracks from the queue or stopping playback. The current track remains visible even after being marked as played; it is hidden when playback moves to another track. Uncheck it to show those rows again. It combines with column filters and is saved between launches. Tracks already removed by the separate Remove played tracks setting cannot be restored by this view option.

Uncheck **Playlist → Columns → Show filter buttons** to clear all filters, hide the filter fields and button, and give the playlist its full width. This choice is remembered between launches. While the button is hidden, **Show filters** and **Clear filters** are disabled. Showing the button again enables **Show filters**; **Clear filters** is enabled only when a filter is active. Use **Playlist → Show filters** to show or collapse the filter fields; QuickPlay remembers this choice. Collapsing keeps filters active, and the button shows the number of active column filters. **Playlist → Clear filters** removes every filter, even while the fields are collapsed. Type in the filter box beneath any playlist column heading to show rows containing that text, ignoring letter case. For example, `dance` matches `dance`, `Dance`, and `eurodance`. Multiple column filters must all match. Clear a box (or press Escape in it) to remove that filter. Sorting remains available by clicking the column name. Filters only affect visible rows; playback navigation and the saved playlist retain the full queue. Filter button visibility, filter field visibility, and all column filter texts are saved in settings.json and restored at startup. Hiding a column clears its filter. Hiding the filter button also clears saved filters.

All newly loaded tracks start in bold text, meaning that they are waiting to be played. The active track stays pinned at the top and is always italic. After the configured playback time it becomes played and changes to normal weight while remaining italic. When moving on, the previous track is appended to the end without re-sorting; if **Remove played tracks from queue** is enabled and that track is played, its row is removed instead. The audio file remains untouched. Up and Down search in their respective direction for the next bold track and skip normal tracks. A normal track can still be replayed by clicking it directly. Right-click a row to use **Mark as Played** or **Mark as Unplayed**, depending on its current status. **Mark All as Unplayed** is always available. Explicit column sorting pins the active track and sorts the remaining rows.

QuickPlay stores application preferences in `%LOCALAPPDATA%\QuickPlay\settings.json` and the current folder, active row, remaining tracks, and played status separately in `%LOCALAPPDATA%\QuickPlay\playlist.json`. Playlist state is saved in the background only when it changes, using atomic replacement and backup files to protect against interrupted writes. On the next launch QuickPlay restores the playlist without autoplay. Missing files are reported and a detailed log is written under `%TEMP%\QuickPlay`; if the folder is unavailable or no saved tracks can be loaded, QuickPlay continues with an empty playlist and the saved column layout.

## Known issue

After using the application menu, keyboard focus can remain in a state where arrow keys affect both menu/list navigation and playback. Clicking the track list restores the expected playback shortcut behavior. This is tracked in [TODO.md](TODO.md) for a future focus-routing fix.

## Working on QuickPlay

Start with [AGENTS.md](AGENTS.md) and the [code map](docs/Kodkarta.md) to find the command handler, shared logic and tests for a feature. The [project skills](.agents/skills) cover implementation, reviews, verification, documentation and packaging.

For local x64 packages, follow the [release guide](docs/RELEASING.md). The [release script](.agents/skills/quickplay-release/release.ps1) runs the behavior checks and builds both the MSI and portable launcher into `Release/<version>/`. Use PowerShell 7 with `-ListOnly` to preview the steps.

## Architecture

- `QuickPlay.Core`: settings, track discovery, metadata, and navigation.
- `QuickPlay.Audio`: BASS-backed playback and playback coordination.
- `QuickPlay.Waveform`: background waveform analysis.
- `QuickPlay.Wpf`: desktop player, Windows input and presentation. `QuickPlay.WinUI` remains the reference for migration.
- `QuickPlay.Tests`: dependency-free behavior checks.

Application settings are stored under `%LOCALAPPDATA%\QuickPlay`. On first launch, QuickPlay copies existing settings from `%LOCALAPPDATA%\DJPlayer` when available.

## Licensing

QuickPlay's own source code uses the standard [MIT License](LICENSE). Third-party software is excluded from that licence and retains its own terms; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). In particular, BASS is separately licensed and is not covered by MIT.
