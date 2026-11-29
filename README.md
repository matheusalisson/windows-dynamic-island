<div align="center">

<img src="assets/icon.png" width="96" alt="Dynamic Island for Windows icon" />

# Dynamic Island for Windows

**An iPhone-style Dynamic Island for your Windows desktop.**
See what's playing, which app is playing it, the album art, and control everything from a sleek pill at the top of your screen.

[![Latest release](https://img.shields.io/github/v/release/matheusalisson/windows-dynamic-island?label=download&color=7c4dff)](https://github.com/matheusalisson/windows-dynamic-island/releases/latest)
[![Build](https://github.com/matheusalisson/windows-dynamic-island/actions/workflows/build.yml/badge.svg)](https://github.com/matheusalisson/windows-dynamic-island/actions/workflows/build.yml)
![Platform](https://img.shields.io/badge/platform-Windows%2010%20%7C%2011-0078d4)
![.NET](https://img.shields.io/badge/.NET-8-512bd4)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE)

<img src="docs/images/hero.png" alt="Dynamic Island for Windows, expanded, showing a track with cover art and playback controls" />

</div>

---

## Table of contents

- [Features](#features)
- [Screenshots](#screenshots)
- [Download and install](#download-and-install)
- [How to use](#how-to-use)
- [Supported apps](#supported-apps)
- [System requirements](#system-requirements)
- [How it works](#how-it-works)
- [Building from source](#building-from-source)
- [Project structure](#project-structure)
- [Troubleshooting](#troubleshooting)
- [FAQ](#faq)
- [Contributing](#contributing)
- [License](#license)

## Features

**Knows what's playing**
- Detects the **media source**: the name and icon of the app that is playing (Spotify, Chrome, Edge, Firefox, Microsoft Store apps, ...).
- Shows the **title, artist/album and cover art** of the current track.
- Picks an **accent color from the album art** and uses it for the progress bar, the equalizer and active buttons, just like iOS.

**Full playback control**
- Play / pause, previous, next.
- **Seek** by clicking or dragging the progress bar (elapsed and remaining time are shown).
- **Shuffle** and **repeat** (off → all → one), when the source app supports them.
- **Volume** slider and mute button for **the app that is playing** (like the Windows volume mixer), or the system volume if you prefer. Scroll the mouse wheel anywhere on the island to change it.
- Click the cover art or the app name to **bring the source app to the front**.

**Shows only what is actually playing**
- The island follows the app that is playing right now. Apps that are open but paused or idle are ignored.
- When you pause, the track stays on the island so you can resume it; when a different app starts playing, it takes over.

**Behaves like the real thing**
- **Compact** state with a mini cover and an animated equalizer.
- **Expands** with a spring animation when you hover over it or click it, and collapses when the mouse leaves.
- **Peeks** open by itself for a few seconds when the track changes.
- **Hides automatically** while a fullscreen game or video is in the foreground.
- Never steals focus from the window you're working in, and stays out of the taskbar and Alt+Tab.
- Tray icon and right-click menu with **Hide island**, **Start with Windows**, **Settings** and **Exit**.

**Settings**
- Choose the **monitor** the island sits on and its **size** (small to extra large).
- Change the **hover delay**, whether it **opens on track change** and for how long.
- Choose whether the volume controls change the **app volume** or the **system volume**.
- Turn off **hiding in fullscreen**.
- Saved in `%LOCALAPPDATA%\DynamicIsland\settings.json`.
- Lightweight: a single native window, no browser engine.

## Screenshots

| Compact (playing) | Expanded (playing) |
|:---:|:---:|
| <img src="docs/images/compact.png" width="330" alt="Compact island with mini cover and equalizer" /> | <img src="docs/images/expanded.png" width="430" alt="Expanded island with full controls" /> |
| **Expanded (paused)** | **Nothing playing** |
| <img src="docs/images/paused.png" width="430" alt="Expanded island while paused" /> | <img src="docs/images/idle-expanded.png" width="330" alt="Island with no media playing" /><br/><img src="docs/images/idle.png" width="200" alt="Idle island" /> |

> The screenshots are rendered from the real UI with demo data (`DynamicIsland.exe --screenshots <folder>`). The cover art is drawn in code.

## Download and install

Go to the **[latest release](https://github.com/matheusalisson/windows-dynamic-island/releases/latest)** and pick one of the downloads:

| File | Size | What it is |
|---|---|---|
| `DynamicIsland-<version>-win-x64-portable.zip` | ~69 MB | **Recommended.** A single portable `DynamicIsland.exe` (plus README and license). Nothing else to install. |
| `DynamicIsland-<version>-win-x64.exe` | ~179 MB | The same portable `.exe`, not zipped. |
| `DynamicIsland-<version>-win-x64-framework-dependent.zip` | ~6 MB | A small build that needs the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) installed. |
| `SHA256SUMS.txt` | | Checksums to verify your download. |

### Install

1. Download `DynamicIsland-<version>-win-x64-portable.zip` and extract it.
2. Move `DynamicIsland.exe` somewhere permanent, for example `%LOCALAPPDATA%\Programs\DynamicIsland\`.
3. Double-click it. The island appears at the top center of your main screen and an icon appears in the system tray.
4. *(Optional)* Right-click the island or the tray icon and enable **Start with Windows**.

> **Windows SmartScreen:** the executable is not code-signed yet, so Windows may show *"Windows protected your PC"* the first time. Click **More info → Run anyway**. You can check the file against `SHA256SUMS.txt`:
> ```powershell
> Get-FileHash .\DynamicIsland-1.0.0-win-x64-portable.zip -Algorithm SHA256
> ```

### Uninstall

1. Right-click the island and uncheck **Start with Windows** (this removes the `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\DynamicIsland` entry).
2. Choose **Exit**.
3. Delete the `.exe`, and optionally the log folder `%LOCALAPPDATA%\DynamicIsland`.

The app doesn't write anything else to your system.

## How to use

| Action | What happens |
|---|---|
| Hover over the island | Expands after a short delay |
| Click the island | Expands immediately |
| Move the mouse away | Collapses |
| Play / pause / previous / next buttons | Controls the current source |
| Click or drag the progress bar | Seeks within the track |
| Shuffle / repeat buttons | Toggles shuffle; cycles repeat off → all → one |
| Volume bar / speaker button | Sets the volume of the playing app (or system volume) / toggles mute |
| Mouse wheel over the island | Volume up / down |
| Click the cover art or the app name | Brings the source app to the front |
| Right-click the island | Start with Windows, Hide island, Settings, Exit |
| Tray icon: left click | Shows the island for a few seconds |
| Tray icon: right click | Hide/Show island, Start with Windows, Settings, Exit |

## Supported apps

Dynamic Island works with **any app that reports to the Windows media controls**, the same panel that appears next to the volume flyout when you press a media key. That includes:

- **Spotify** (desktop and Microsoft Store versions)
- **Browsers**: Chrome, Edge, Firefox, Brave, Opera and Vivaldi, for YouTube, YouTube Music, SoundCloud, Spotify Web, Deezer, Netflix, Twitch and more
- **Media Player / Groove**, **Apple Music**, **Amazon Music**, **Deezer**, **Tidal**
- **foobar2000**, **MusicBee**, **AIMP** (natively or through their SMTC plugins)

Some apps report more than others:

- **Browsers** only report the track position and duration when the website uses the Media Session API. YouTube does; some sites don't, and then the progress bar is disabled.
- **Shuffle and repeat** stay disabled unless the app accepts those commands through Windows. Spotify does; browsers don't.
- **VLC** doesn't integrate with the Windows media controls out of the box.

## System requirements

- **Windows 10 version 2004 (build 19041) or later**, or **Windows 11**
- x64 PC
- For the small framework-dependent build only: the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)

## How it works

```
 ┌─────────────────────┐   media sessions   ┌──────────────────┐   state    ┌────────────────────┐
 │ Spotify / browser / │ ─────────────────▶ │  MediaService    │ ─────────▶ │  MainWindow        │
 │ any SMTC-aware app  │ ◀───────────────── │  (WinRT SMTC API)│ ◀───────── │  (the island, WPF) │
 └─────────────────────┘   play/seek/next   └──────────────────┘  commands  └────────────────────┘
                                                                              │        ▲
                                    SourceAppResolver (app name + icon) ──────┘        │
                                    VolumeService (Core Audio) ────────────────────────┘
```

- **Media information and control** come from the official Windows API
  [`GlobalSystemMediaTransportControlsSessionManager`](https://learn.microsoft.com/uwp/api/windows.media.control.globalsystemmediatransportcontrolssessionmanager)
  (System Media Transport Controls, "SMTC"). The app subscribes to session, playback, timeline and metadata events, so it reacts instantly without polling.
- **Track position** is reported by Windows only when something changes, so the island estimates it in between from the last timestamp and playback rate.
- **Which session is shown:** only media that is playing. The system's current session wins if it's playing, then any session that's playing. When playback stops, the last playing session stays (paused) until something else plays.
- **Source app name and icon:** Microsoft Store apps are resolved with `AppInfo.GetFromAppUserModelId`. Classic desktop apps are matched to their running process, and the name and icon come from the executable.
- **Accent color:** the cover is downscaled to 32×32 and its saturated pixels are averaged, then brightened so the color stays readable on black.
- **Volume** uses the Windows Core Audio API on the default playback device. Per-app volume finds the source app's sessions in the volume mixer (`IAudioSessionManager2` / `ISimpleAudioVolume`) by process or package name; if none is found it falls back to the master volume (`IAudioEndpointVolume`).
- **Window behavior:** a transparent, topmost, layered WPF window with `WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE`. Fully transparent pixels let clicks through, so only the pill itself takes clicks. A one-second check hides the island while a fullscreen window covers its monitor.
- **Privacy:** everything runs locally. The app has no network code and no telemetry. The only files it writes are the settings and an error log.

## Building from source

Requirements: [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) on Windows 10 2004+ / 11.

```powershell
git clone https://github.com/matheusalisson/windows-dynamic-island.git
cd windows-dynamic-island
dotnet run
```

### Release build

```powershell
powershell -ExecutionPolicy Bypass -File build/publish.ps1
```

This creates the `.exe`, both zips and `SHA256SUMS.txt` in `artifacts/`. The version comes from `<Version>` in `DynamicIsland.csproj` (or `-VersionOverride 1.2.3`).

### Publishing a release

Push a version tag and GitHub Actions ([`.github/workflows/release.yml`](.github/workflows/release.yml)) builds everything and publishes the release with the files attached:

```powershell
git tag v1.1.0
git push origin v1.1.0
```

The version in the file names and in the exe comes from the tag.

### Regenerating assets

```powershell
# app icon (assets/icon.ico and assets/icon.png)
powershell -ExecutionPolicy Bypass -File tools/make-icon.ps1

# README screenshots (docs/images/*.png), rendered from the real UI with demo data
dotnet build -c Release
.\bin\Release\net8.0-windows10.0.19041.0\DynamicIsland.exe --screenshots docs\images
```

### Continuous integration

Every push to `main` and every pull request is built on GitHub Actions ([`.github/workflows/build.yml`](.github/workflows/build.yml)). The packaged artifacts are uploaded to each run.

## Project structure

```
windows-dynamic-island/
├── App.xaml / App.xaml.cs        App entry point: single instance, tray icon, error logging
├── MainWindow.xaml / .xaml.cs    The island: layout, states, animations, mouse input
├── SettingsWindow.xaml / .cs     Settings window (monitor, size, timings, volume)
├── ScreenshotRenderer.cs         --screenshots mode used to generate the README images
├── Controls/
│   ├── ScrubBar.cs               Draggable progress / volume bar
│   └── SpringEase.cs             Damped spring easing for the resize animation
├── Services/
│   ├── MediaService.cs           Reads Windows media sessions, picks one, sends commands
│   ├── SourceAppResolver.cs      Source app name + icon, bring app to front
│   ├── VolumeService.cs          App and system volume / mute (Core Audio COM interop)
│   ├── Settings.cs               User settings (settings.json)
│   ├── ImageHelpers.cs           Loads cover art, computes the accent color
│   ├── NativeMethods.cs          Win32: overlay window styles, topmost, fullscreen detection
│   ├── StartupManager.cs         "Start with Windows" (HKCU Run key)
│   └── Log.cs                    Error log in %LOCALAPPDATA%\DynamicIsland\log.txt
├── assets/                       App icon
├── docs/images/                  README screenshots
├── build/publish.ps1             Release packaging script
├── tools/make-icon.ps1           Icon generator
└── .github/workflows/            CI (build.yml) and tag releases (release.yml)
```

### Island states

| State | Size (DIP) | When |
|---|---|---|
| Idle | 130 × 32 | Nothing playing, not hovered |
| Compact | 250 × 36 | Media available, not hovered |
| Expanded | 422 × 224 | Hovered/clicked, or for 3.5 s after a track change |
| Idle expanded | 300 × 62 | Hovered with nothing playing |

## Troubleshooting

| Problem | Fix |
|---|---|
| The island says *"Nothing is playing"* while music plays | The app probably doesn't report to the Windows media controls. Press a media key: if Windows' own media panel doesn't show the track either, Dynamic Island can't see it. In browsers, make sure the tab is actually playing. |
| No progress bar / times show `--:--` | The source doesn't report a timeline (common on some websites). |
| Shuffle / repeat are greyed out | The source app doesn't accept these commands through Windows. |
| The island disappeared | A fullscreen app is in the foreground, or you chose **Hide island**. Left-click the tray icon to show it. |
| No app icon next to the source name | The source app is running elevated (as administrator), so its executable can't be read. The name still shows. |
| *"Windows protected your PC"* | The exe isn't code-signed. Click **More info → Run anyway**. |
| Anything else | Check `%LOCALAPPDATA%\DynamicIsland\log.txt` and [open an issue](https://github.com/matheusalisson/windows-dynamic-island/issues) with it. |

## FAQ

**Does it work with multiple monitors?**
Yes. By default the island sits at the top center of the primary monitor; pick another one in **Settings**. It only hides for fullscreen apps on its own monitor.

**Does it use a lot of resources?**
CPU use is close to zero when idle: it's one native WPF window driven by Windows events, and the progress timer only runs while the island is expanded. RAM use is around 150 MB, mostly the .NET/WPF runtime.

**Can it control per-app volume?**
Yes, by default the slider controls the volume of the app that is playing. Switch to the system volume in **Settings**.

**Is it affiliated with Apple?**
No. It's an independent open-source project inspired by the Dynamic Island concept.

## Contributing

Issues and pull requests are welcome.

1. Fork the repository and create a branch: `git checkout -b feature/my-idea`
2. Make your change and check that it builds: `dotnet build`
3. Open a pull request describing what changed and why.

Ideas for the roadmap: more live activities (timers, notifications, battery, calls), and an installer.

## License

[MIT](LICENSE) © matheusalisson
