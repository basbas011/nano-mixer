# Nano mixer

Volumemixer per app voor Windows, bediend met een Korg nanoKONTROL2. Gemaakt als vervanger voor Power Mixer.

- **8 schuiven**: elke schuif regelt het hoofdvolume, een of meer apps (Chrome, Spotify, Discord…), games, Windows-geluiden, alle overige apps of de microfoon.
- **8 draaiknoppen**: balans links/rechts van de schuif eronder, balans van al het geluid, of het volume van nog een app.
- **Games** worden vanzelf herkend aan hun installatiemap (Steam, Epic, Xbox, GOG, EA, Ubisoft, Riot…) en aan de gamelijst van Windows. Klopt het niet, dan pas je het aan bij Instellingen.
- **Gaat mee met je uitvoer**: wissel je in Windows van koptelefoon naar speakers, dan krijgt het nieuwe apparaat de stand van je schuiven.
- **Mini-schuifjes bij de taakbalk**: klik op een icoon om te dempen, rechtsklik om de mixer te openen, sleep aan het streepje links om te verplaatsen.

## Installeren

1. Open bij [Actions](../../actions/workflows/build.yml?query=branch%3Amain) de bovenste geslaagde run, download onderaan **NanoMixer**, pak hem uit en zet `NanoMixer.exe` op een vaste plek.
2. Sluit Power Mixer af. De Korg-driver laat meestal maar één programma tegelijk toe.
3. Start `NanoMixer.exe`. Windows kan waarschuwen omdat de app niet ondertekend is; kies dan *Meer informatie* en *Toch uitvoeren*.

Het kruisje verbergt alleen het venster. Afsluiten doe je via het icoon naast de klok.

## Knoppen

| Knop | Standaard |
| --- | --- |
| S | Alleen dit kanaal laten horen |
| M | Kanaal dempen |
| R | De app die voor je staat op deze schuif zetten, of eraf halen |
| Play, Stop, terug, vooruit | Muziek bedienen |
| Opnemen (rondje) | Microfoon dempen |
| Cycle | Alles dempen |

De overige knoppen kies je zelf bij Instellingen.

## Als het niet werkt

- **"staat in een DAW-stand"**: zet in de KORG KONTROL Editor *Control Mode* op *CC* en schrijf dat naar het apparaat. De mixer gaat uit van de fabrieksindeling van de knoppen.
- **"is bezet"**: een ander programma gebruikt de nanoKONTROL2. Sluit het af en klik op de melding om opnieuw te verbinden.
- Instellingen en logbestand staan in `%APPDATA%\NanoMixer`.

De schuiven hebben geen motor. Verander je het volume op het scherm, dan blijft de echte schuif staan tot je hem weer beweegt.

## Zelf bouwen

Nodig: .NET 10 SDK.

```
dotnet test
dotnet run --project src/NanoMixer.App
```

- `src/NanoMixer.Core`: de regels van de mixer, los van Windows en getest.
- `src/NanoMixer.App`: vensters (Avalonia), geluid en MIDI (NAudio).

Elke push naar `main` bouwt en test de app. Een tag zoals `v0.1.0` zet hem ook bij Releases.
