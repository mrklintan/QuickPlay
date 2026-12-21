# QuickPlay – användarhandbok

## Börja använda Quickplay

Starta QuickPlay från Start-menyn efter MSI-installation eller öppna den portabla EXE-filen. Välj **Öppna mapp** eller **Öppna M3U**. Klicka på en låt för att lyssna. Klickar du på raden som redan spelas fortsätter låten utan avbrott. Använd mellanslag för paus och uppåt- eller nedåtpil för att byta låt. Klicka i vågformen för att spola. Den vita linjen visar var du är i låten. Sökfältet filtrerar synliga kolumner och påverkar bara vad som visas.

Öppna **Inställningar → Utseende** för att prova tema och accentfärg direkt. Under **Uppspelning** väljer du startpunkt, tid för spelad markering, automatisk fortsättning och om spelade låtar tas bort ur kön. Under **Kolumner** väljer du synliga fält. **Spara** behåller ändringarna. **Avbryt** återgår till tidigare färger. Välj **Kolumner** eller högerklicka på en rubrik för att välja fält. Artist och Titel ligger först. Under **Utseende → Språk** kan du välja svenska, engelska eller spanska. Starta om för att byta språk.

Spelarens namnlist visar **Spelare - artist - titel**. Om bara en av taggarna finns visas den. Saknas båda visas filnamnet med ändelse. Fliken heter alltid **Spelare**.

Kolumnmenyn och inställningarna visar först de synliga kolumnerna i spellistans ordning. Ett lås markerar de kolumner som alltid visas. På fliken **Om** hittar du programversionen.

### Om bass.dll saknas

Quickplay frågar om du vill hämta BASS x64 från www.un4seen.com. Välj **Ja** för att kontrollera och installera ljudbiblioteket i programmappen. Spelaren fortsätter starten automatiskt. **Nej** stänger Quickplay utan att ladda ned något.

Om hämtningen misslyckas kan du hämta [BASS för Windows](https://www.un4seen.com/bass.html) manuellt. Läs licensen och lägg filen `x64\bass.dll` från arkivet bredvid `QuickPlay.WinUI.exe`. Starta sedan Quickplay igen.

### Filtrera spellistan

Välj **Visa filter** och skriv under en eller flera rubriker. Exempelvis kan du kombinera Genre och BPM. Låten måste matcha alla ifyllda fält och den vanliga sökningen. Esc rensar fältet du skriver i. **Dölj filter** behåller villkoren. Antalet aktiva kolumnfilter visas på knappen. **Rensa filter** rensar alla kolumnfilter och låter Sök vara kvar.

Filter följer kolumnen när du flyttar den. Döljer du kolumnen rensas just dess filter. Kolumnfilter och filterradens synlighet sparas vid normal stängning. Uppspelningskön påverkas inte.

### Flytta och docka paneler

Klicka på pilen i namnlisten för **Sök**, **Spellista** eller **Spelare** och välj **Frigör**. Flytta fönstret genom att dra i namnlisten. Sökningen fungerar även i ett eget fönster.

I gruppen **Fönster** kan du frigöra och docka varje panel. Använd till exempel **Docka spellista** för att få tillbaka listan. Vid normal stängning sparar Quickplay dockning, vald flik samt de flytande fönstrens placering och storlek. **Återställ layout** samlar Spelare och Sök som flikar ovanför Spellista. Spelare visas först. Dina kolumnval finns kvar. Musiken fortsätter och sökningen finns kvar.

MyLibrary kan öppna en mapp eller en exporterad M3U-fil. En öppen spelare tar emot sökvägen direkt. Vid kallstart har din angivna programfil företräde. För lokala mappar och spellistor kan Windows hitta spelaren via `quickplay:` efter MSI-installation. Den portabla spelaren registrerar sig inte.

### Öppna från Windows

Efter MSI-installationen kan du trycka **Win+R** och skriva en lokal mapp eller en M3U- eller M3U8-fil inom citattecken. Exempel på två separata kommandon

```text
quickplay:"C:\Git\Musik Demo Filer"
quickplay:"C:\Users\Admin\Downloads\Upfront Club & Underground.m3u"
```

Byt ut sökvägen mot din egen. Du kan även använda musik som Dropbox har synkroniserat till datorn. Om spelaren redan är öppen byter den källa i samma fönster. Windows kan ta bort ett mellanslag precis före `#`. Använd då en kodad länk med `quickplay://open?folder=...` eller `quickplay://open?playlist=...` där mellanslaget och tecknet skrivs som `%20%23`.

## Öppna musik

Välj **Spellista → Öppna mapp** eller släpp en mapp i fönstret. QuickPlay söker även i undermappar. Med **Ctrl+↑** och **Ctrl+↓** går du till föregående eller nästa mapp på samma nivå som den du öppnade.

Välj **Spellista → Öppna M3U** eller släpp en M3U- eller M3U8-fil i fönstret. Relativa sökvägar räknas från spellistans mapp. Saknade filer, upprepade sökvägar och webbadresser hoppas över. Om en låt saknas, kontrollera först sökvägen i spellistan.

## Provlyssna

- Tryck **mellanslag** för att spela eller pausa. Byt låt med **↑** och **↓**. Klicka på en redan spelad låt för att lyssna igen.
- Normalt börjar provlyssningen vid **01:00**. Ändra startpunkten under **Inställningar → Uppspelning**. Klicka i vågformen för att hoppa till en viss del.
- Välj **Uppspelning → Spela nästa låt automatiskt** för att spela hela låtar från början. Med **Uppspelning → DJ-läge** kan du hoppa över introt och gå vidare före låtens slut. Justera tiderna i inställningarna.
- **←** och **→** spolar 30 sekunder. Håll ned **Ctrl** för 5 sekunder. Ändra båda tiderna under **Inställningar → Uppspelning**.
- Ändra tangenter under **Inställningar → Genvägar**. Om en genväg är upptagen kan du flytta den från den tidigare åtgärden.

## Hitta rätt låt

Välj **Inställningar → Kolumner** för att välja kolumner. Klicka på en rubrik för att sortera. Den aktiva låten ligger överst i kursiv stil. Fetstil visar vilka låtar du har kvar att lyssna på.

Välj **Spellista → Visa filter** och skriv till exempel ett artistnamn. Fäll ihop fälten för att behålla urvalet. **Spellista → Rensa filter** visar åter raderna som filtrerats bort. Filtren påverkar bara vad du ser. Nästa låt kan därför ligga utanför urvalet.

## Behåll, dölj eller ta bort

- Högerklicka på en rad för att ändra spelad status, välja **Ta bort ur kön** eller **Visa i Utforskaren**. Radmenyn gäller just den raden. **Ta bort ur kön** lämnar filen på disken.
- **Ctrl+C** kopierar den laddade filen. Klistra in den i målmappen i Utforskaren.
- **Spellista → Dölj spelade** döljer spelade låtar. Avmarkera för att visa dem igen. Den aktiva låten förblir synlig tills du byter.
- **Ta bort spelade låtar ur kön** tar bort spelade rader när du går vidare. Musikfilerna finns kvar. Öppna källan igen för att läsa in dem på nytt.
- **Uppspelning → Rensa kön** tömmer kön efter bekräftelse.
- **Delete** flyttar den aktuella musikfilen till Windows papperskorg efter bekräftelse. Kontrollera vilken låt som är aktiv innan du bekräftar.

## Fortsätt nästa gång

QuickPlay sparar inställningar och spellista separat under `%LOCALAPPDATA%\QuickPlay`. Vid vanlig omstart återställs kön utan att musiken börjar spela. Om filer saknas finns en logg under `%TEMP%\QuickPlay`.

Vid första starten sparas kopior av befintliga inställningar och kö med ändelsen `.before-wpf`. Har du använt WPF-förhandsversionen behålls dess tema, paneler, kolumner och befintliga uppspelningsval. Övriga val hämtas från den gamla profilen.

För att återgå till WinUI, stäng spelaren och spara en kopia av hela profilmappen. Återställ kopiorna som `settings.json` och `playlist.json` och starta den gamla versionen. Senare ändringar finns kvar i kopian av profilmappen.

Välj **Om → Sök efter uppdateringar** om du vill kontrollera om en nyare version finns på GitHub.
