---
name: quickplay-msi
description: Build, troubleshoot, and verify QuickPlay's WiX Windows x64 MSI. Use for installer or release packaging, license RTF changes, stale payloads, and MSI version or upgrade issues.
---

# QuickPlay MSI

Work from the repository root. Read README.md (Build and run), docs/RELEASING.md, Directory.Build.props, and the installer .wixproj and Package.wxs. The current project files determine the target framework, publish path, and version.

## Build

1. Check git status and preserve existing changes. Read QuickPlayReleaseVersion from Directory.Build.props. Public upgrades must increase one of the first three version fields. Change the version only when requested. Preserve the stable UpgradeCode and transactional major-upgrade behavior that replaces equal-version app files.
2. Check that QuickPlay has exited normally and that the x64 BASS input exists. Confirm that WiX harvests the publish directory for the current WPF framework, especially after framework changes.
3. Keep SkipQuickPlayPublish unset so WiX runs a fresh self-contained app publish. Always use Rebuild for the final MSI because an incremental WiX build can retain an old embedded LicenseAgreement.rtf even after it changes.

   ```powershell
   dotnet build .\installer\QuickPlay.Installer\QuickPlay.Installer.wixproj -c Release -p:Platform=x64 -t:Rebuild
   ```

   Check the exit code and use the exact MSI path from this invocation. Resolve build failures before accepting any artifact. Check that its filename matches the expected version.

## Verify the exact MSI

Run `pwsh -NoProfile -File scripts/Verify-WpfPackages.ps1` on the local delivery. It checks the license, versions, payloads and both launchers with isolated profiles. It does not install the application.

- Read ProductVersion from the MSI Property table via Windows Installer in read-only mode. Compare it with QuickPlayReleaseVersion from Directory.Build.props.
- Run `msiexec.exe /a "<absolute MSI path>" /qn TARGETDIR="<new empty absolute staging directory>" /L*v "<absolute log path>"`. Use a unique staging directory outside the publish tree, wait for the installer to exit, and inspect its log on failure. Verify files from this extraction.
- Check FileVersion on QuickPlay.WinUI.exe, QuickPlay.WinUI.dll, QuickPlay.Core.dll, QuickPlay.Audio.dll, and QuickPlay.Waveform.dll. Compare their SHA-256 hashes against the fresh publish output to detect stale payloads with unchanged versions. Confirm bass.dll, WinUI .xbf and .pri resources, self-contained runtime files, and notices are present.
- Before publishing, open the exact MSI in normal interactive setup and inspect the license page against installer/QuickPlay.Installer/LicenseAgreement.rtf. Verify the expected heading and text. The heading is intentionally version-independent. Cancel before installation unless an upgrade test is authorized.
- When upgrade testing is authorized, use an isolated test environment with the previously released MSI installed. Install the candidate via normal setup, run scripts/Verify-QuickPlayInstallation.ps1, and also verify the installed QuickPlay.WinUI.dll, which retains its compatibility name. Confirm a single QuickPlay uninstall entry remains and the app starts. This tests replacement of installed files separately from checking the extracted payload.

Report the exact MSI path, ProductVersion, and completed or skipped checks. A failed check leaves the package unverified. Diagnose from the relevant log, rebuild, and verify the new MSI. Build authorization does not imply authorization to install on the user's machine or to publish a release.
