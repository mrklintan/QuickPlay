# QuickPlay

## Börja här

1. Kontrollera `git status --short`. Bevara pågående arbete. Sök efter uppgiften i [kodkartan](docs/Kodkarta.md#snabbval-för-återanvändning), till exempel `rg -ni 'filter' docs/Kodkarta.md`.
2. Följ knappens Id, kommandot eller symptomet till metoden som äger beteendet och närmaste test. Sök i src och tests. Hoppa över bin, obj, artifacts, Release och .packages.
3. Vid en liten ändring räcker ägaren, anroparna och kontrollen. Återanvänd befintlig logik. Dela större jobb efter verifierbara resultat och kontrollera lagrade data när kontrakt ändras.
4. Kontrollera diffen. Redovisa vad som verifierats och vad som återstår. För rena dokumentändringar räcker kontroll av länkar, kommandon och källhänvisningar.

Arbeta själv om användaren inte ber om [flera agenter](.agents/skills/quickplay-agentflode/SKILL.md). Läs relevant skill för uppgiften. Använd Better C# Apps vid kodarbete och granskning.

| Uppgift | Ingång |
|---|---|
| Kod, skript, XAML och tester | [Ändra kod](.agents/skills/new-or-edit-code/SKILL.md) |
| Granskning utan ändringar | [Kod](.agents/skills/review-code/SKILL.md) eller [UX](.agents/skills/review-ux/SKILL.md) |
| Verifiering | [Testprogram](.agents/skills/quickplay-test/SKILL.md) och vid uttrycklig begäran [Debug](.agents/skills/quickplay-debug/SKILL.md) |
| Lokal leverans | [Release x64](.agents/skills/quickplay-release/SKILL.md) och [MSI](.agents/skills/quickplay-msi/SKILL.md) |
| UI och hjälp | [Användarhandbok](docs/Anvandarhandbok.md) och [HTML-bygge](.agents/skills/quickplay-handbok/SKILL.md) |
| Låtlista från bild | [Matchning och M3U8](.agents/skills/quickplay-screenshot-tracks/SKILL.md) |

## Projektgränser och beteenden

WPF-migreringen pågår enligt [planen](docs/Plan-MyLibrary.md). För WPF, börja i `src/QuickPlay.Wpf` och kör `dotnet run --project tests/QuickPlay.Wpf.Tests -c Release` utöver de gemensamma testerna. WPF-kandidaten använder den befintliga profilen efter säkerhetskopiering. Använd QUICKPLAY_DATA_ROOT med en tillfällig absolut sökväg för isolerade prov.

- QuickPlay använder WPF, .NET 10 och BASS x64. MyLibrary skickar en mapp eller M3U-fil. QuickPlay äger mottagning, fönster, kö och uppspelning. Kontrollera även portabla startaren vid ändrade argument.
- Låt aktivt ljud ha företräde framför vågformsanalys. Kontrollera snabba spårbyten, sena resultat och avbrutna operationer. Bevara skillnaden mellan provlyssning, Continue Play och DJ Mode.
- Skilj synliga rader från uppspelningskön. Filter ska inte kasta bort låtar. Kontrollera aktivt spår efter sortering och navigering. Skilj rensning av kön från bekräftad flytt till papperskorgen.
- Håll genvägar, ribbon och fokus i textfält samordnade. En tangenttryckning ska ge avsedd åtgärd en gång.
- Bevara äldre settings.json, separat playlist.json, säker sparning och återställning utan automatisk uppspelning. Använd tillfälliga testfiler. Isolera UI-prov från användarens profil och öppna instans.
- Prioritera automatiska tester. Bygg normalt Release. Ändra bara version på begäran i [Directory.Build.props](Directory.Build.props). Följ [releaseguiden](docs/RELEASING.md).

Uppdatera berörda rader i kodkartan när anropsvägar eller tester ändras. Vid ändrat användarflöde, uppdatera handboken och berörda avsnitt i [README](README.md).
