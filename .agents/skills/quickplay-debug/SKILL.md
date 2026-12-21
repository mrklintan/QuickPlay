---
name: quickplay-debug
description: Bygg QuickPlay för Windows x64 i Debug bara på uttrycklig begäran.
---

# Debugbygge

Kör `pwsh -NoProfile -File .agents/skills/quickplay-debug/debug.ps1` från roten. Skriptet bygger WinUI med projektets vanliga utmatningskatalog och kör [testprogrammet](../quickplay-test/SKILL.md) i Debug. Använd `-ListOnly` för att se kommandona. Läs byggloggen för exakt sökväg. Lämna Release orörd.
