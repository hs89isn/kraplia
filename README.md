# Kraplia — a Dynamic Island for Windows and Linux

**English** · [Українська](README.uk.md)

A small pill at the top of your screen, inspired by Dynamic Island. Hover over it and it flows into a panel with music and synced lyrics, weather, clipboard history, notes, a timer, system stats and quick toggles. It also shows FPS in games, calls, Claude Code alerts, and has an Alt+Space search.

The interface is available in **7 languages**: English, Українська, Русский, Français, Deutsch, Español, Polski.

![Pill](docs/en/pill.png)

![Home](docs/en/home.png)

## Features

**The pill (collapsed)**
- a clock, the weather and an “Eyes” character that follows your cursor and blinks;
- when music plays: cover art, an equalizer and the **current lyric line, in sync**;
- “live activities”: volume, keyboard layout (e.g. UK/EN), Caps Lock, “Copied”, new song, charging and low battery;
- the timer and stopwatch tick right in the pill, with a sound when time is up;
- scroll over the pill to change the volume; middle-click pauses the music;
- the **icon of the app that is playing** (Spotify, a browser, a media player…) next to the cover art;
- **game mode**: in a game from **Steam**, **Epic Games** (Fortnite and others), **Xbox / PC Game Pass**, **Roblox** or **Minecraft** (Java or Bedrock) the pill shows **FPS · CPU · GPU**. Other apps, such as Zoom or a browser in fullscreen, never turn it on (FPS needs administrator rights, see below);
- **calls**: when an app uses the microphone (Telegram, Discord, Teams, Zoom…), a green bubble with a call timer appears next to the pill; click it to mute or unmute the microphone;
- **Claude Code alerts**: when Claude Code needs your attention or finishes a task, the island tells you;
- the island **reaches toward your cursor** when you move close, like a drop of liquid;
- **New Year mode**: snow falls from the island and **piles up on top of it** as a snow cap, and a **garland** hangs underneath, blinking and flashing to the music (15 December to 15 January, or always, or never).

| Game mode | Call | Claude Code |
|---|---|---|
| ![](docs/en/game.png) | ![](docs/en/call.png) | ![](docs/en/claude.png) |

**The panel (expanded)**

| | |
|---|---|
| **Home, your way**: press the pencil to choose and reorder blocks: music with cover art, seeking and lyrics plus clock and weather; **quick-launch apps** (press **+** to add any program, right-click to move or remove); **screenshots**; volume; CPU/RAM/battery | ![](docs/en/home.png) |
| **Music**: the player and the **full lyrics**, scrolling with the song; the current line is highlighted | ![](docs/en/music.png) |
| **AI**: **Claude** and **Gemini** chat **right inside the island**, each on its own switch. Sign in once and you stay signed in | ![](docs/en/ai.png) |
| **Weather** tiles: wind with a compass, humidity, pressure, sunrise and sunset, hourly and daily forecast | ![](docs/en/weather.png) |
| **Clipboard**: history of the last 30 texts; click to copy again, right-click to delete | ![](docs/en/clipboard.png) |
| **Notes**: saved automatically | ![](docs/en/notes.png) |
| **Timer and stopwatch** with quick presets | ![](docs/en/timer.png) |
| **System**: CPU, memory, disk, network speed; **real toggles** for Wi‑Fi, Bluetooth, dark mode and the microphone; screenshot, screen recording, calculator, lock | ![](docs/en/system.png) |
| **Appearance**: 10 themes (including **Liquid glass**) plus your own (any background and accent color), transparency, scale, a MacBook-style notch shape, weather city, interface language | ![](docs/en/look.png) |
| **Appearance → More**: game mode, desktop widgets, reach-for-cursor, New Year mode, FPS and Claude Code | ![](docs/en/more.png) |

### Claude and Gemini (AI tab)

Open the **AI** tab (the sparkle icon). The panel grows taller and the chat is right there, inside the island: switch between **Claude** and **Gemini** at the top. The tray menu opens them too. Each chat keeps its conversation while you switch.

- It uses **WebView2**, the Edge engine that comes with Windows 10 and 11, so nothing extra is installed. If your Windows lacks it, the tab offers to install it or to open the chat in a separate window.
- You sign in on claude.ai or gemini.google.com itself. Kraplia never sees your password. The sign-in is kept in `%APPDATA%\Kraplia\chat`. Delete that folder to sign out everywhere.
- The buttons at the top go back, reload, and open the chat in a separate Edge window. Links from answers open in your usual browser.
- While you type in the chat, the panel stays open. Click anywhere else and it folds back.

### Screenshots with drawing

Press `Ctrl + Alt + S`, or **Area** on Home, and drag over part of the screen. **Full screen** takes the whole screen at once. Then draw right on the picture:

- **pen**, **arrow**, **box**, **highlighter**, **hide details** (pixelates what's under it) and **text**, keys `1`–`6`;
- six colors, `Ctrl + Z` undoes;
- `Enter` or `Ctrl + C` copies the picture, `Ctrl + S` also saves it to **Pictures\Kraplia**, `Esc` closes.

![Screenshot with drawing](docs/en/snip.png)

### Home, your way

Press the **pencil** at the top of Home. Turn blocks on or off and move them with the arrows. **Reset** brings back the default set. The panel grows or shrinks to fit what you chose.

![Home settings](docs/en/home-edit.png)

### Search (Alt+Space)

Press `Alt + Space` and type:
- an app name to launch it (apps come from the Start menu);
- `timer 10` or `10 min` to start a timer, `stopwatch` for the stopwatch;
- a sum such as `(12+8)*3`, and Enter copies the result;
- anything else to search the web.

| Apps and timer | Calculator |
|---|---|
| ![](docs/en/search.png) | ![](docs/en/search-calc.png) |

### Desktop widgets

Turn them on in **Appearance → More** or in the tray menu. There are two: a **load graph** (CPU, GPU, RAM) and a **clock with weather**. They sit on the desktop under your windows. Drag them with the mouse; right-click for the menu.

| Load | Clock and weather |
|---|---|
| ![](docs/en/widget-load.png) | ![](docs/en/widget-clock.png) |

### Themes

| Liquid glass | Neon | Glass (translucent) | Light | Sunset |
|---|---|---|---|---|
| ![](docs/en/theme-liquid.png) | ![](docs/en/theme-neon.png) | ![](docs/en/theme-glass.png) | ![](docs/en/theme-light.png) | ![](docs/en/theme-sunset.png) |

![Snow](docs/en/snow.png)

## Setup

On first launch a short wizard asks for the language, then where to install the app, which shortcuts to create, whether to start with Windows, the keys that quit Kraplia, the theme and your weather city. You can change all of it later in the **Appearance** tab or in the tray menu.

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
| `Alt + Space` | search |
| `Ctrl + Alt + S` | screenshot of an area, with drawing |
| `Ctrl + Alt + Q` | quit Kraplia. You choose these keys in the setup wizard and can change or turn them off in **Appearance → More** or the tray menu |

The tray icon (next to the Windows clock) has a menu with search, Claude, Gemini, themes, widgets, interface language, autostart, Claude Code, FPS, the settings folder and Quit.

### FPS in games

Windows only lets programs with administrator rights count frames in other apps. GPU and CPU load work without them. To see FPS too, open **Appearance → More → Restart** (or **Turn on FPS** in the tray menu) and confirm the Windows prompt. Kraplia then runs as administrator until you quit it. FPS works for DirectX games (DXGI, Direct3D 9–12).

### Claude Code alerts

In **Appearance → More** press **Connect** (or **Connect Claude Code** in the tray menu). Kraplia adds two hooks, `Notification` and `Stop`, to `~/.claude/settings.json`, and keeps your other settings. Before the change it saves a copy as `settings.json.kraplia-backup`. Restart Claude Code after connecting.

To set it up by hand, add this to `~/.claude/settings.json` (use your path to Kraplia.exe):

```json
{
  "hooks": {
    "Notification": [ { "hooks": [ { "type": "command", "command": "\"C:/Users/you/AppData/Local/Programs/Kraplia/Kraplia.exe\" --claude-hook" } ] } ],
    "Stop":         [ { "hooks": [ { "type": "command", "command": "\"C:/Users/you/AppData/Local/Programs/Kraplia/Kraplia.exe\" --claude-hook" } ] } ]
  }
}
```

Other programs and scripts can also post a message to the island:

```bat
Kraplia.exe --notify "Build" "Done in 42 s"
```

### Light on memory

- No Electron, browser or heavy frameworks: the island is drawn by hand on a transparent layered window.
- It usually uses **~20 MB of RAM** and **~0.3% of one CPU core** when idle. When collapsed it hands unused memory back to the system.
- It hides itself in fullscreen apps and movies, but stays visible during a call. In games it shrinks to the FPS pill.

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

The [`linux`](linux) folder contains a separate version written in Python + GTK 3. It has the same tabs, themes, languages and setup wizard. The features added in 1.2 (the Music tab, game mode and FPS, calls, search, widgets, Claude Code alerts, snow, Liquid glass) are Windows-only for now.

```sh
cd linux
sh install.sh
```

`install.sh` checks for the dependencies and prints the install command for your distribution (apt, dnf, pacman or zypper), for example on Ubuntu/Debian:

```sh
sudo apt install python3-gi python3-gi-cairo gir1.2-gtk-3.0
# for Wayland (KDE Plasma, Hyprland, Sway…): layer-shell and clipboard history
sudo apt install gir1.2-gtklayershell-0.1 wl-clipboard
# optional: a tray icon, and hotkeys on X11
sudo apt install gir1.2-ayatanaappindicator3-0.1 gir1.2-keybinder-3.0
```

### Wayland

Kraplia runs **natively on Wayland** where the compositor supports the layer-shell protocol: KDE Plasma, Hyprland, Sway, river, Wayfire, COSMIC and others. There the island is a layer surface like panels and docks. It sits at the top centre of the screen, stays above windows, lets clicks through outside the island, and fullscreen apps cover it. It needs the `gtk-layer-shell` package (`gir1.2-gtklayershell-0.1` on Debian/Ubuntu, `gtk-layer-shell` on Fedora and Arch). For clipboard history, also install `wl-clipboard`.

**GNOME** does not support layer-shell, so there Kraplia runs through XWayland automatically. To force one way, set `KRAPLIA_BACKEND=wayland` or `KRAPLIA_BACKEND=x11`.

Wayland does not let apps grab global hotkeys, so bind these commands to keys in your desktop's keyboard settings:

| Command | Action |
|---|---|
| `python3 ~/.local/share/kraplia/kraplia.py --toggle` | open or close the panel |
| `python3 ~/.local/share/kraplia/kraplia.py --hide` | hide or show the island |
| `python3 ~/.local/share/kraplia/kraplia.py --next-theme` | next theme |
| `python3 ~/.local/share/kraplia/kraplia.py --quit` | quit Kraplia |

For example, in Hyprland: `bind = CTRL ALT, Q, exec, python3 ~/.local/share/kraplia/kraplia.py --quit`; in Sway: `bindsym Ctrl+Alt+q exec python3 ~/.local/share/kraplia/kraplia.py --quit`; in KDE: *System Settings → Keyboard → Shortcuts → Add New → Command or Script*.

Then the wizard opens. It copies the app to `~/.local/share/kraplia` by default, adds it to the app menu and to autostart (`~/.config/autostart`).

How the Linux version works:
- music comes from any MPRIS player (Spotify, Firefox, Chromium, VLC, Rhythmbox, mpv…);
- volume uses `wpctl` (PipeWire) or `pactl` (PulseAudio);
- system stats come from `/proc` and `/sys`;
- settings and notes are stored in `~/.config/kraplia`;
- right-click the island for the menu (themes, language, autostart, setup, quit).

Limitations:
- On X11, global hotkeys need Keybinder. On Wayland, use the commands above. The tray icon needs AppIndicator. Without it, use the right-click menu.
- On Wayland the eyes follow the cursor only while it is over the island, because Wayland does not tell apps where the cursor is elsewhere.
- No keyboard-layout indicator, custom colors or transparency slider yet.
- **The Linux version is new and has not been tested on a real Linux desktop yet.** Please open an issue if something doesn't work.

## Translations

All strings live in one table in [`src/Lang.cs`](src/Lang.cs): each line is the Ukrainian text followed by its English, Russian, French, German, Spanish and Polish versions. The Linux version reads the same table from `linux/lang.json`; regenerate it after editing with:

```sh
python tools/gen_lang.py
```

## Data and privacy

- Settings and notes are stored locally: `%APPDATA%\Kraplia` on Windows, `~/.config/kraplia` on Linux.
- Kraplia keeps a short log of starts, exits and errors in `%APPDATA%\Kraplia\kraplia.log`. If the island closes by itself, that file shows why.
- Clipboard history is kept in memory only and disappears when you quit.
- Search, FPS, call detection and widgets work entirely on your computer. “Search the web” opens your browser.
- Kraplia changes `~/.claude/settings.json` only when you press **Connect**, and makes a backup first.
- Weather comes from [open-meteo.com](https://open-meteo.com) and lyrics from [lrclib.net](https://lrclib.net). Both are free and need no API keys. Only the song title and artist are sent to lrclib.net.
