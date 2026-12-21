---
name: quickplay-screenshot-tracks
description: Tolka skärmbilder av låtlistor och matcha lokala låtar för en M3U8-lista till QuickPlay.
---

# Från bild till provlyssning

Använd bifogade bilder i ordning. Behåll artist, titel, medverkande och mix i en UTF-8-JSON-array med `artist`, `title` och valfritt `mix`. Markera avklippt text med … och slå ihop överlappande bilder utan att gissa versioner.

Använd angiven musikkälla eller en befintlig export. Be om saknat underlag om det behövs. Jämför filnamn och taggar. Redovisa osäkra versioner och saknade spår för sig. Om uppgiften bara gäller identifiering räcker träffrapporten.

För spellista, skriv en ny UTF-8-fil med ändelsen `.m3u8`, först `#EXTM3U` och sedan en befintlig absolut filsökväg per säker träff i bildordning. Kontrollera filtyper och dubletter enligt [TrackCatalog](../../../src/QuickPlay.Core/TrackCatalog.cs). Räkna unika läsbara spår och lämna länkar till resultatet. Använd **File → Open M3U Playlist...** för kontroll i testprofil. Låt användarens `playlist.json` och musikfiler vara orörda.
