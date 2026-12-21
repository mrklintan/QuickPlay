# QuickPlay release versioning

`QuickPlayReleaseVersion` in `Directory.Build.props` is the only release-version
source. It supplies:

- the application version;
- `AssemblyVersion` and `FileVersion` for every QuickPlay assembly;
- the MSI `ProductVersion` and output file name.

Do not add project-local version properties. Before every public release, increase
one of the first three version fields. Windows Installer uses the first three
fields for upgrade ordering, so changing only the fourth field is not a reliable
public MSI upgrade.

The MSI performs a major upgrade with a stable `UpgradeCode`. Related QuickPlay
products are removed inside the installation transaction before new files are
copied. Same-version packages are also treated as upgrades. This makes a rebuilt
MSI replace every application file instead of retaining an equal-version EXE or
DLL from an earlier package.

## Local packages

From the repository root, close QuickPlay and run the following in PowerShell 7 after reviewing the [BASS prerequisite](../README.md#required-external-bass-file). If `src/Bass/x64/bass.dll` is missing the script asks before downloading it. Declining stops the build. For unattended builds supply the library beforehand.

```powershell
pwsh -NoProfile -File .agents/skills/quickplay-release/release.ps1
```

The script runs the Release test program, rebuilds WiX with a fresh publish and builds the standalone EXE. It checks the copied files against their build outputs in `installer` and `artifacts`. Find both copies in `Release/<version>/`. Use `-ListOnly` to preview and `-Replace` only to replace existing delivery copies for that version.

Follow the [MSI verification steps](../.agents/skills/quickplay-msi/SKILL.md) on the delivery copy. Run `pwsh -NoProfile -File scripts/Verify-WpfPackages.ps1` for administrative extraction, license and version checks, payload comparison and launch of the MSI payload and portable app with temporary profiles and silent audio. The WPF executable retains the compatibility name QuickPlay.WinUI.exe. Packaging does not install or publish a release.

## Upgrade verification in an authorized test environment

1. Before final packaging, check the complete x64 Release solution if needed. Use the final rebuilt MSI for the upgrade.

   ```powershell
   dotnet build .\QuickPlay.sln -c Release -p:Platform=x64
   ```

2. Install the new MSI over the previously released version using the normal
   interactive installer.
3. Run:

   ```powershell
   .\scripts\Verify-QuickPlayInstallation.ps1
   ```

   To test the installed Windows protocol, pass `-Playlist 'C:\Music\My list.m3u'` to the script. It opens the playlist through Windows Shell in a temporary profile, checks the queue and closes the test player. Playback may start.

4. Confirm that only one QuickPlay uninstall entry remains and that the EXE,
   WPF DLL (QuickPlay.WinUI.dll), Core, Audio, and Waveform file versions all match `QuickPlayReleaseVersion`. Test protocol registration, repair, upgrade and removal with and without a pre-existing handler.

Use `-t:Rebuild` for the final MSI packaging pass. Incremental WiX builds can retain an old embedded LicenseAgreement.rtf even after that file changes. Verify the license heading in the MSI UI before publishing; the heading is intentionally version-independent.
