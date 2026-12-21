---
name: quickplay-handbok
description: Uppdatera QuickPlays svenska användarhandbok och skapa lokal HTML vid ändrade användarflöden eller på begäran.
---

# Skriv för den som provlyssnar

Ändra [Markdown-källan](../../../docs/Anvandarhandbok.md). Börja med användarens mål, ange exakta engelska knappnamn och visa vad som händer med ljud, kö och filer. Kontrollera mot MainWindow.xaml, kommandots kod och ShortcutDefaults. Förklara standardvärden och hur användaren kommer tillbaka. Håll [README](../../../README.md) i synk.

Kör `pwsh -NoProfile -File .agents/skills/quickplay-handbok/handbok.ps1`. Granska `artifacts/Handbok_sv.html` vid smal och bred vy efter layoutändringar. Ändra [mallen](mall.html) för layout. Redigera aldrig genererad HTML direkt.

Vid skärmbilder, använd anonym testmusik i isolerad profil. Fånga bara appfönstret. Kontrollera varje bild mot text, menyval och aktivt läge. Ge bilder alternativtext och kontrollera att de laddas även från HTML-filens plats.
