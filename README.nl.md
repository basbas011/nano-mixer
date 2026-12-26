# Nano mixer

Volumemixer per app voor Windows, bediend met een Korg nanoKONTROL2. Gemaakt als vervanger voor Power Mixer.

![Het venster van Nano mixer met acht schuiven](docs/hoofdvenster.png)

> **Deze app is met AI gemaakt.** Claude (van Anthropic) schreef de code en deze uitleg; ik bedacht hem en gebruik hem op mijn eigen pc. Hij is gebruikt met één echte nanoKONTROL2, op één pc met Windows 11. Reken dus op oneffenheden en [meld wat er misgaat](../../issues).

[**Nano mixer downloaden**](../../releases/latest/download/NanoMixer-Setup.exe) · Windows 10 of 11, 64-bit · [English](README.md)

- **8 schuiven**: elke schuif regelt het hoofdvolume, een of meer apps (Chrome, Spotify, Discord…), games, Windows-geluiden, alle overige apps of de microfoon.
- **8 draaiknoppen**: balans links/rechts van de schuif eronder, balans van al het geluid, of het volume van nog een app.
- **Games** worden vanzelf herkend aan hun installatiemap (Steam, Epic, Xbox, GOG, EA, Ubisoft, Riot…) en aan de gamelijst van Windows. Klopt het niet, dan pas je het aan bij Instellingen.
- **Wisselen van uitvoer** met één knop. Bij Instellingen kies je tussen welke apparaten.
- **Gaat mee met je uitvoer**: wissel je in Windows van koptelefoon naar speakers, dan krijgt het nieuwe apparaat de stand van je schuiven.
- **Geluidsmeters**: naast elke schuif en in de mini-balk zie je in groen hoe hard elk kanaal klinkt; rood betekent dat het geluid de limiet raakt. Voor de microfoonmeter luistert de mixer zelf mee zolang de meter in beeld is; er wordt niets opgenomen en je kunt het uitzetten bij Instellingen. Bij een Bluetooth-microfoon beweegt de meter alleen als een ander programma hem gebruikt, omdat het geluid anders naar telefoonkwaliteit zakt.
- **Mini-schuifjes bij de taakbalk**: klik op een icoon om te dempen of op het tandwieltje om de mixer te openen. Sleep aan het streepje links om hem te verplaatsen, ook naar een ander scherm. Vult een game of film dat scherm, dan verdwijnt hij even.

## Installeren

1. Sluit Power Mixer af. De Korg-driver laat meestal maar één programma tegelijk toe.
2. [Download](../../releases/latest/download/NanoMixer-Setup.exe) en start `NanoMixer-Setup.exe`. Beheerdersrechten zijn niet nodig.
3. Windows kan waarschuwen omdat de app niet ondertekend is; kies dan *Meer informatie* en *Toch uitvoeren*.

Bij het installeren kies je Nederlands of Engels; later wijzig je dat bij Instellingen. Nano mixer staat daarna in het startmenu en start mee met Windows, tenzij je dat uitzet. Een nieuwe versie installeer je er gewoon overheen; je instellingen blijven bewaard. Verwijderen gaat via *Instellingen > Apps*.

Het kruisje verbergt alleen het venster. Afsluiten doe je via het icoon naast de klok.

## Knoppen

| Knop | Standaard |
| --- | --- |
| S | Alleen dit kanaal laten horen |
| M | Kanaal dempen |
| R | De app die voor je staat op deze schuif zetten, of eraf halen |
| Play, Stop, terug, vooruit | Muziek bedienen |
| Opnemen (rondje) | Microfoon dempen |
| Cycle | Wisselen van uitvoer, bijvoorbeeld van koptelefoon naar speakers |
| Marker Set | Alle balansknoppen naar het midden |

De overige knoppen kies je zelf bij Instellingen.

## Als het niet werkt

- **"staat in een DAW-stand"**: zet in de KORG KONTROL Editor *Control Mode* op *CC* en schrijf dat naar het apparaat. De mixer gaat uit van de fabrieksindeling van de knoppen.
- **Pas aangesloten en nog niet verbonden**: wacht een seconde of tien. De Korg-driver laat een nieuw apparaat pas zien aan een programma dat opnieuw start, dus de mixer herstart zichzelf dan één keer.
- **"Windows geeft geen MIDI-poort"**: de oude KORG USB-MIDI-driver botst met het nieuwe MIDI-onderdeel van Windows 11. [Microsoft raadt aan](https://devblogs.microsoft.com/windows-music-dev/windows-midi-services-rollout-known-issues-and-workarounds) die driver via *Instellingen > Apps* te verwijderen en de pc opnieuw te starten; de nanoKONTROL2 werkt dan met de driver van Windows zelf. Gebruik niet het losse hulpprogramma "Korg Driver Uninstaller".
- **"is bezet"**: een ander programma gebruikt de nanoKONTROL2. Sluit het af en klik op de melding om opnieuw te verbinden.
- Instellingen en logbestand staan in `%APPDATA%\NanoMixer`. In het logbestand kunnen paden met je Windows-gebruikersnaam staan; kijk het na voordat je het deelt.

De schuiven en draaiknoppen hebben geen motor. Verander je iets op het scherm of zet je de balans in het midden, dan blijft de echte schuif of knop staan tot je hem weer beweegt.

## Zelf bouwen

Nodig: .NET 10 SDK.

```
dotnet test
dotnet run --project src/NanoMixer.App
```

- `src/NanoMixer.Core`: de regels van de mixer, los van Windows en getest.
- `src/NanoMixer.App`: vensters (Avalonia), geluid en MIDI (NAudio).

Elke push naar `main` bouwt en test de app op Windows. Staat er een nieuwe versie in `Directory.Build.props`, dan komt hij ook bij Releases, met de tekst uit `CHANGELOG.md`.

## Licentie

[MIT](LICENSE). De gebruikte software staat in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt). Nano mixer hoort niet bij KORG of de makers van Power Mixer.
