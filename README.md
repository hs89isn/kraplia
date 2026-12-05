# Kraplia — a Dynamic Island for Windows and Linux

**English** · [Українська](README.uk.md)

A small pill at the top of your screen, inspired by Dynamic Island. Hover over it and it flows into a panel with music, weather, clipboard history, notes, a timer and system stats.

The interface is available in **7 languages**: English, Українська, Русский, Français, Deutsch, Español, Polski.

![Pill](docs/en/pill.png)

![Home](docs/en/home.png)

## Features

**The pill (collapsed)**
- a clock, the weather and an “Eyes” character that follows your cursor and blinks;
- when music plays: cover art, an equalizer and the **current lyric line, in sync**;
- “live activities”: volume, keyboard layout (e.g. UK/EN), Caps Lock, “Copied”, new song, charging and low battery;
- the timer and stopwatch tick right in the pill, with a sound when time is up;
- scroll over the pill to change the volume; middle-click pauses the music.

**The panel (expanded)**

| | |
|---|---|
| **Home**: music from any player (Spotify, YouTube in a browser, AIMP, Apple Music…) with cover art, seeking and lyrics; clock, weather, volume, CPU/RAM/battery | ![](docs/en/home.png) |
| **Weather** tiles: wind with a compass, humidity, pressure, sunrise and sunset, hourly and daily forecast | ![](docs/en/weather.png) |
| **Clipboard**: history of the last 30 texts; click to copy again, right-click to delete | ![](docs/en/clipboard.png) |
| **Notes**: saved automatically | ![](docs/en/notes.png) |
| **Timer and stopwatch** with quick presets | ![](docs/en/timer.png) |
| **System**: CPU, memory, disk, network speed; quick actions: screenshot and screen recording, Wi‑Fi, Bluetooth, mixer, calculator, Task Manager, lock | ![](docs/en/system.png) |
| **Appearance**: 9 themes plus your own (any background and accent color), transparency, scale, a MacBook-style notch shape, weather city, interface language | ![](docs/en/look.png) |

### Themes

| Neon | Glass (translucent) | Light | Sunset |
|---|---|---|---|
| ![](docs/en/theme-neon.png) | ![](docs/en/theme-glass.png) | ![](docs/en/theme-light.png) | ![](docs/en/theme-sunset.png) |

## Setup

On first launch a short wizard asks for the language, then where to install the app, which shortcuts to create, whether to start with Windows, the theme and your weather city. You can change all of it later in the **Appearance** tab or in the tray menu.

| 1. Language | 2. Install |
|---|---|
| ![](docs/setup-lang.png) | ![](docs/en/setup.png) |

“Run without installing” starts the island right away and leaves the file where it is.

## Windows

1. Download `Kraplia.exe` from **Releases** and run it.
2. Follow the wizard. By default the app goes to `%LOCALAPPDATA%\Programs\Kraplia`, so no administrator rights are needed.

Works on Windows 10 and 11 (needs .NET Framework 4.8, which is already part of Windows).

### Hotkeys

| Keys | Action |
|---|---|
| `Ctrl + Alt + T` | next theme |
| `Ctrl + Alt + I` | hide or show the island |
| `Ctrl + Alt + Space` | open or close the panel |

The tray icon (next to the Windows clock) has a menu with themes, interface language, autostart, the settings folder and Quit.

### Light on memory

- No Electron, browser or heavy frameworks: the island is drawn by hand on a transparent layered window.
- It usually uses **~20 MB of RAM** and **~0.3% of one CPU core** when idle. When collapsed it hands unused memory back to the system.
- It hides itself in fullscreen games and movies.

### If your antivirus blocks the download

Norton, Avast and other antivirus programs may block `Kraplia.exe`. The file is new, few people have downloaded it yet, and it has no paid code-signing certificate. The setup wizard also copies itself to another folder and can add itself to autostart, which some antivirus programs treat as suspicious. There is no virus, and all the code is open in this repository. The easiest fix is to build the app yourself, which takes a minute:

1. **Code → Download ZIP** (or `git clone https://github.com/hs89isn/kraplia`) and unpack it.
2. Run `build.bat`.
3. Open `bin\Kraplia.exe`.

You can also add the file to your antivirus exclusions. In Norton: **Security → History**, choose **Quarantine**, select Kraplia.exe, then **Options → Restore & exclude this file**.

### Building from source

Nothing to install, because the C# compiler already ships with Windows:

```bat
build.bat
```

The app appears in `bin\Kraplia.exe`.

## Linux

The [`linux`](linux) folder contains a separate version written in Python + GTK 3. It has the same tabs, themes, languages and setup wizard.

```sh
cd linux
sh install.sh
```

`install.sh` checks for the dependencies and prints the install command for your distribution (apt, dnf, pacman or zypper), for example on Ubuntu/Debian:

```sh
sudo apt install python3-gi python3-gi-cairo gir1.2-gtk-3.0
# optional: global hotkeys and a tray icon
sudo apt install gir1.2-keybinder-3.0 gir1.2-ayatanaappindicator3-0.1
```

Then the wizard opens. It copies the app to `~/.local/share/kraplia` by default, adds it to the app menu and to autostart (`~/.config/autostart`).

How the Linux version works:
- music comes from any MPRIS player (Spotify, Firefox, Chromium, VLC, Rhythmbox, mpv…);
- volume uses `wpctl` (PipeWire) or `pactl` (PulseAudio);
- system stats come from `/proc` and `/sys`;
- settings and notes are stored in `~/.config/kraplia`;
- right-click the island for the menu (themes, language, autostart, setup, quit).

Limitations:
- It runs on X11. On Wayland it runs through XWayland, which GNOME, KDE and others include.
- Global hotkeys need Keybinder, and the tray icon needs AppIndicator. Without them, use the right-click menu.
- No keyboard-layout indicator, custom colors or transparency slider yet.
- **The Linux version is new and has not been tested on a real Linux desktop yet.** Please open an issue if something doesn't work.

## Translations

All strings live in one table in [`src/Lang.cs`](src/Lang.cs): each line is the Ukrainian text followed by its English, Russian, French, German, Spanish and Polish versions. The Linux version reads the same table from `linux/lang.json`; regenerate it after editing with:

```sh
python tools/gen_lang.py
```

## Data and privacy

- Settings and notes are stored locally: `%APPDATA%\Kraplia` on Windows, `~/.config/kraplia` on Linux.
- Clipboard history is kept in memory only and disappears when you quit.
- Weather comes from [open-meteo.com](https://open-meteo.com) and lyrics from [lrclib.net](https://lrclib.net). Both are free and need no API keys. Only the song title and artist are sent to lrclib.net.
