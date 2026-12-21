---
name: review-ux
description: Granska ett användarflöde i QuickPlay, inklusive tangentbord, fokus, tema och DPI. Använd för UX-bedömning utan kodändringar.
---

# Granska ett användarflöde

Kontrollera först att `better-csharp-apps` är aktiv. Återanvänd känd status. I Codex kan du bekräfta installation och aktivering med `codex plugin list` och hitta installerade skills i `~/.codex/plugins/cache/<marketplace>/better-csharp-apps/<version>/`. I GitHub Copilot kan du kontrollera `enabled` och `cache_path` i `~/.copilot/config.json`. Läs bara relevanta instruktioner i `skills/*/SKILL.md` utifrån deras beskrivningar. Pausa granskningen och ange orsaken om pluginen eller en nödvändig instruktion saknas.

Följ det efterfrågade flödet från startläge till synligt resultat. Jämför med rätt avsnitt i [handboken](../../../docs/Anvandarhandbok.md). Kontrollera relevanta övergångar, exempelvis piltangenter efter menyval, i filterfält och i listan.

Börja med [testprogrammet](../quickplay-test/SKILL.md). Välj tema och DPI efter berörd vy. Vid kvarvarande visuell fråga, använd ett isolerat Windows-konto med testmusik. Rikta UI Automation till QuickPlay-processen, fånga bara appens fönster och skicka aldrig globala tangenttryck.

Granska även namnlisten utifrån fönstrets uppgift. I QuickPlays modala inställningsfönster ska endast Stäng visas bland fönsterknapparna. Kontrollera att Minimera och Maximera saknas och att storleken fortfarande går att ändra med kanten.

Rapportera observation, steg, användarkonsekvens och berörd vy. Ange vad som endast bedömts i källan. Ändra ingen kod.
