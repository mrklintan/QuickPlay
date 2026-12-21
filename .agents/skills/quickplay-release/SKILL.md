---
name: quickplay-release
description: Bygg lokal QuickPlay Release x64 med tester, MSI och portabel EXE. Använd för ett komplett lokalt paket.
---

# Lokal leverans

Kontrollera diff, version i [Directory.Build.props](../../../Directory.Build.props), [kodkarta](../../../docs/Kodkarta.md) och [handbok](../quickplay-handbok/SKILL.md). Följ [versionsreglerna](../../../docs/RELEASING.md). Ändra bara version på begäran.

Kör `pwsh -NoProfile -File .agents/skills/quickplay-release/release.ps1` från roten när QuickPlay är stängt. Använd `-ListOnly` för förhandsvisning. Skriptet kör tester, bygger om WiX med ny publicering, bygger den portabla startaren och kopierar paketen till `Release/<version>/`. Befintliga paket med samma namn där kräver ett medvetet val av `-Replace`.

Följ därefter [MSI-kontrollerna](../quickplay-msi/SKILL.md) på leveranskopian mot `installer/QuickPlay.Installer/obj/x64/Release/app-publish`. Kontrollera även portabel start och mappargument i isolerad miljö. Ange sökvägar, version och vilka kontroller som återstår. Installation, signering och publicering är separata uppdrag.
