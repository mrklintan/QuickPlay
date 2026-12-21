---
name: quickplay-test
description: Välj kontroller och kör QuickPlays beteendetester vid ändringar, felsökning eller release.
---

# Verifiera beteendet

Slå upp berörda grupper i [kodkartan](../../../docs/Kodkarta.md). Läs testet och identifiera vad som saknas. Kör från roten i PowerShell 7.

```powershell
dotnet run --project tests/QuickPlay.Tests/QuickPlay.Tests.csproj -c Release
```

[Program.cs](../../../tests/QuickPlay.Tests/Program.cs) kör alla registrerade grupper och stannar vid första fel. Kontrollera slutrad och exitkod. Registrera nya grupper där och uppdatera kartan. Använd temporära filer och falsk ljudbackend för reproducerbara fall.

Bygg även WinUI vid ändrad XAML eller UI-kod med `dotnet build src/QuickPlay.WinUI/QuickPlay.WinUI.csproj -c Release -p:Platform=x64 -r win-x64`. Kontrollera berörda övergångar i ett isolerat testkonto vid behov. Rapportera faktisk ljuduppspelning, visuella tester och [MSI](../quickplay-msi/SKILL.md) separat.
