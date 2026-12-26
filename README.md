# Nano mixer

A per-app volume mixer for Windows that you control with a Korg nanoKONTROL2. Put Chrome, Spotify, Discord or your game on a real fader. Made as a replacement for Power Mixer.

![The Nano mixer window with eight faders](docs/main-window.png)

> **This app was made with AI.** Claude (by Anthropic) wrote the code and this page; I came up with it and use it on my own PC. It has been used with one real nanoKONTROL2, on one Windows 11 PC. Expect rough edges, and please [report what goes wrong](../../issues).

[**Download Nano mixer**](../../releases/latest/download/NanoMixer-Setup.exe) · Windows 10 or 11, 64-bit · [Nederlandse uitleg](README.nl.md)

## What it does

- **8 faders**: each one controls the master volume, one or more apps, games, system sounds, all other apps, or the microphone.
- **8 knobs**: left/right balance of the fader below, balance of all sound, or the volume of another app.
- **Finds games by itself**, from where they are installed (Steam, Epic, Xbox, GOG, EA, Ubisoft, Riot and more) and from Windows' own list of games. If it gets one wrong, you can correct it in Settings.
- **Switches output with one button**, for example from headphones to speakers. The new device takes over the position of your faders.
- **Level meters** next to every fader: green is normal, red means the sound hits the limit.
- **Mini faders by the taskbar**: click an icon to mute. Drag the bar anywhere along the taskbar, also on another screen. It hides when a game or movie fills that screen.
- **English or Dutch**: choose when you install, or later in Settings.

![The mini faders](docs/mini-bar.png)

## Install

1. Close Power Mixer if you use it. The Korg driver usually lets only one program use the nanoKONTROL2 at a time.
2. [Download](../../releases/latest/download/NanoMixer-Setup.exe) and run `NanoMixer-Setup.exe`. It needs no administrator rights.
3. Windows may warn you, because the app is not signed. Choose *More info*, then *Run anyway*. If you would rather not, you can read the code and [build it yourself](#build-it-yourself).

You choose English or Dutch when the installer starts. Nano mixer is then in the Start menu and starts with Windows, unless you turn that off. To update, install the new version over the old one; your settings are kept. To remove it, go to *Settings > Apps*.

The close button only hides the window. To quit, use the icon next to the clock.

## Buttons

| Button | By default |
| --- | --- |
| S | Solo this channel |
| M | Mute this channel |
| R | Put the app in front of you on this fader, or take it off |
| Play, Stop, rewind, fast forward | Control your music |
| Record (circle) | Mute the microphone |
| Cycle | Switch output, for example from headphones to speakers |
| Marker Set | Center all balance knobs |

You can change these and choose what the other buttons do in Settings.

![Settings](docs/settings.png)

## If it does not work

- **"is in a DAW mode"**: in the KORG KONTROL Editor, set *Control Mode* to *CC* and write that to the device. The mixer expects the factory layout of the buttons.
- **Just plugged in and not connected yet**: wait about ten seconds. The Korg driver only shows a new device to programs that start after it, so the mixer restarts itself once.
- **"Windows offers no MIDI port"**: older KORG USB-MIDI drivers clash with the new MIDI system in Windows 11. On my PC, driver 1.15.56 had this problem and 1.15.63 works. You can also follow [Microsoft's advice](https://devblogs.microsoft.com/windows-music-dev/windows-midi-services-rollout-known-issues-and-workarounds): remove the driver through *Settings > Apps* and restart, so that Windows uses its own driver.
- **"is in use"**: another program is using the nanoKONTROL2. Close it and click the message to reconnect.
- Settings and the log file are in `%APPDATA%\NanoMixer`. The log can contain file paths with your Windows user name, so check it before you share it.

## Good to know

- The faders and knobs have no motors. If you change something on screen, the real fader stays where it is until you move it.
- The microphone meter listens to your microphone while the meter is on screen. Nothing is recorded, and you can turn it off in Settings. With a Bluetooth microphone the meter only moves while another program uses it, because listening would drop your sound to phone quality.
- Nano mixer does not connect to the internet and collects nothing. Updates are manual.
- Windows 11 does not let apps sit inside the taskbar, so the mini faders are a small window floating above it.

## Build it yourself

You need the .NET 10 SDK.

```
dotnet test
dotnet run --project src/NanoMixer.App
```

- `src/NanoMixer.Core`: the rules of the mixer, separate from Windows and tested.
- `src/NanoMixer.App`: windows (Avalonia), sound and MIDI (NAudio).

Comments in the code are in Dutch. Every push to `main` builds and tests the app on Windows. If the version in `Directory.Build.props` is new, that also publishes a release with the text from `CHANGELOG.md`.

## License

[MIT](LICENSE). The software it uses is listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).

Nano mixer is not made by or connected to KORG or the makers of Power Mixer.
