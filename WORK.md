# QuickPlay – arbetsplan för UI-ombyggnaden

Baseline 1.3.7.0. .NET 10 och WinUI med RibbonSpace och Digi21. Releaseformaten är en portabel x64-EXE och en per-user x64-MSI. 21 testgrupper passerade. Den portabla appens huvudfönster startade från enbart EXE-filen. Administrativ MSI-extraktion verifierade fem filversioner och 524 filhashar. Inbäddad licenstext matchade källfilen.

## Genomfört och verifierat

- Ribbonflikar, klassiskt/kompakt läge, dockbara paneler, återställning och sparad layout är implementerade. Testsvitens 21 grupper passerade, inklusive utökad kontroll av inställningarnas JSON-rundresa.
- Ändrad kortkommandorouting ger ribbon och öppna menyer företräde och återför fokus vid ribbonkommandon. Den interaktiva dubbelnavigeringen har ännu inte reproducerats eller verifierats efter ändringen. Flytande paneler är avstängda i första etappen eftersom fokus, dialoger och drag och släpp i separata fönster saknar körverifiering.
- .NET-migreringen krävde en typad IStorageItem-array för WinRT-urklippet. Release-publiceringen och WiX Rebuild lyckades. Administrativ extraktion verifierade ProductVersion 1.3.6.0, fem filversioner och SHA-256 för 524 filer mot publiceringen. PRI-indexet innehåller teman för båda UI-paketen.
- Återstående manuell kontroll: appstart och visuell layout, tangentbord efter ribbon/flyout/dialog, sökning i filterfält, waveformsökning, panelbyten under uppspelning, snabba spår- och mappbyten i UI, återstart med sparad layout, små fönster, minimera/återställ och DPI. MSI:ns licenssida och installation över tidigare version är också oprövade.

## Verktyg och verifiering

Använd inte Computer Use eller GUI-styrning för den här uppgiften. Använd kodinspektion, kommandoradsverktyg, automatiserade tester och loggar. Lista UI-kontroller som kräver manuell testning, inklusive eventuell kontroll av MSI:ns licenssida, och markera dem som ej verifierade tills de faktiskt har kontrollerats.

## Arbeta sparsamt

- Läs riktat. Sök först efter berörda filer, symboler och anrop. Läs tillräckligt för att förstå beteendet och undvik att läsa om samma kod i onödan.
- Gör minsta kompletta ändring. Återanvänd befintlig kod. Håll koden tydlig och koncis, med kommentarer där de förklarar ett verkligt skäl. Hoppa över spekulativa hjälpfunktioner, extra abstraktioner och orelaterad städning.
- Fånga enkla fel tidigt. Läs igenom diffen, kontrollera ändrade anrop och kör riktade kontroller innan fullständigt test och bygge enligt planen. Redovisa kort vad som ändrats, verifierats och återstår.

## Överenskommet

1. **Uppgradera hela lösningen till .NET 10.** Det gäller WinUI, Core, Audio, Waveform och testerna. Kontrollera Windows App SDK, byggverktyg, målversionen av Windows och nuvarande lägsta stödda Windows-version. Uppdatera bygg- och publiceringsflödet, WiX och dokumentationen. WiX pekar i dag på en hårdkodad .NET 8-mapp; använd den aktuella publiceringens sökväg.
2. **Ersätt menyerna med `RibbonSpace.WinUI` 1.1.0.** Återanvänd befintliga kommandon och bevara direktgenvägar, Alt-tangenter och bekräftelsedialoger. Stöd klassiskt och kompakt läge. Behåll **Continue** i titelraden. Tagger är referensen för flikar, KeyTips och sparat ribbonläge.
3. **Gör spellistan och vågformen dockbara med `Digi21.WinUI.Docking` 1.6.0.** Standardlayouten har vågformen överst och spellistan under. Återanvänd samma vyinstanser när paneler flyttas. Lägg till **View → Panels** och **Reset Layout**. Spara docklayout och ribbonläge i befintliga applikationsinställningar, med standardlayout för äldre eller ogiltiga värden.
4. **Åtgärda fokusbuggen och granska regressioner i berörda flöden.** Användarens normala arbetsflöde har fungerat problemfritt i flera veckor. Bevara befintlig uppspelnings- och spellistlogik. Kontrollera flytt och döljning av paneler under uppspelning, snabba spår- och mappbyten, sena vågformsresultat, sparning vid avslut samt bevarat urval, filter och kolumnbredder. Reproducera konkreta fel och lägg till riktade regressionstester där de behövs.
5. **Verifiera och leverera Windows x64 Release.** Kör testsviten. Kontrollera omstart, layoutåterställning, små fönster, maximering, minimera/återställ och olika DPI. Bygg den självständiga appen och MSI:n och rapportera den faktiska exe- och MSI-sökvägen.

## Fokus och kortkommandon – måste åtgärdas

Felet i [TODO.md](TODO.md) gör att piltangenter kan navigera i meny eller lista och samtidigt styra uppspelningen. I dag fångar huvudvyn `PreviewKeyDown` och kontrollerar fokus mot huvudvyns XamlRoot. Prova detta med RibbonSpace och dockningen innan vi väljer fokusstrategi.

- Ha en gemensam kommandorouting för aktiva QuickPlay-fönster och återanvänd de konfigurerbara genvägarna. Appen ska sakna Windows-globala genvägar. En tangenttryckning ska ge högst en åtgärd.
- Ribbon, menyer, öppna dialoger och redigerbara filterfält ska få sina normala navigerings- och redigeringstangenter. När en meny stängs ska rätt kontroll få tillbaka fokus och uppspelningsgenvägarna åter fungera utan ett klick i spellistan. Prova både återställning av föregående fokus och routing efter aktivt UI-läge. Om flytande dockor ingår ska samma beteende gälla deras fönster.
- Testa File, Settings, Keyboard och About med uppspelning aktiv. Öppna via mus och tangentbord, stäng via Escape eller välj ett kommando, och kontrollera att piltangenterna ger rätt åtgärd före och efter stängning. Testa också piltangenter i filterfält och bekräfta att genvägarna är inaktiva när en annan app är aktiv.

## Öppen fråga för en tidig prototyp

Prova flytande paneler i början. Beslut om stöd i första etappen tas efter kontroll av tangentbordsfokus, dialogernas XamlRoot, dra och släpp, fönsterlivslängd och fortsatt uppspelning. Dockning inom huvudfönstret ingår. En separat spårinfodocka var ett tidigt förslag; de överenskomna dockorna är spellistan och vågformen.

## MSI – använd projektskillen

Följ [quickplay-msi](.agents/skills/quickplay-msi/SKILL.md) och [releaseguiden](docs/RELEASING.md). Gör det slutliga WiX-bygget med `-t:Rebuild` och färsk självständig publicering, eftersom ett inkrementellt bygge kan behålla en äldre inbäddad licenstext. Administrativt extrahera den byggda MSI:n och kontrollera ProductVersion, filversioner, SHA-256 mot publiceringen, BASS och WinUI-resurserna, inklusive de nya paketens resurser. Kontrollera den faktiska licenssidan före publicering. Kör uppgraderingstest i isolerad miljö när det ingår. Versionshöjning, installation på användarens dator och publicering är separata beslut.

## Referens

Tagger finns lokalt i `C:\Git\Tagger`. Se `src/Tagger/Tagger.csproj` för paketvalen, `MainWindow.xaml` för Ribbon och DockSite samt `MainWindow.Settings.cs` för sparning och återställning av docklayout. Tagger använder .NET 10; RibbonSpace.WinUI 1.1.0 har en .NET 10-assembly, medan Digi21.WinUI.Docking 1.6.0 har en .NET 8-assembly.
