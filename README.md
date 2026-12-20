# MusicIsland

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%2F%2011%20(x64)-0078D4?style=flat-square)
![.NET 8](https://img.shields.io/badge/.NET-8.0%20WPF-512BD4?style=flat-square)
![WinRT GSMTC](https://img.shields.io/badge/Media-Windows%20GSMTC-2F6FED?style=flat-square)
![WASAPI](https://img.shields.io/badge/Audio-WASAPI%20Per--App-0F2A66?style=flat-square)

A lightweight, click-to-open Dynamic Island media controller for Windows 10/11 built with C# and WPF on .NET 8. Designed to stay out of your way—no accidental hover popups, zero focus stealing while typing or gaming, and direct per-app volume control without opening the Windows Volume Mixer.

---

## Preview

### Collapsed — Hidden Handle (`72 × 4 px`)
Sits as a subtle thin bar at the top-center of your primary display so browser tabs and window titles remain unobstructed. Hovering gently brightens it without opening; click it to expand.

![Collapsed thin handle at top-center of screen](assets/SS%20Tampilan%20Hidden%20Bar.png)

### Expanded — Dynamic Island (`360 × 114 px`)
Flat Deep Blue translucent panel featuring a 1-line truncated track title, clickable source badge (`BRAVE` / `SPOTIFY`), interactive progress/seek bar, transport controls, and a per-app volume slider.

![Expanded MusicIsland media controller](assets/SS%20Tampilan%20Dynamic%20Island.png)

---

## Key Features

- **Strict Click-to-Open & Per-Pixel Click-Through:** Sweeping the cursor over the top edge never triggers the panel. Transparent margins outside the handle and expanded card pass all clicks straight through to windows underneath.
- **Auto-Hide to Thin Handle:** Collapses back into a `72 × 4 px` top handle after **5 seconds of idle time**, on any **click outside** the island, or when pressing **`Esc`** (via low-level `WH_MOUSE_LL` / `WH_KEYBOARD_LL` hooks installed only while expanded).
- **Zero Focus Stealing:** Uses `WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW`, and `WM_MOUSEACTIVATE` (`MA_NOACTIVATE`) so clicking Play/Pause, scrubbing, or adjusting volume never pulls keyboard focus away from your editor, browser, or game, and keeps the overlay hidden from `Alt+Tab` and the taskbar.
- **Universal Media Control (Windows GSMTC):** Works out of the box with Brave, Chrome, Edge, Firefox, Spotify, Apple Music, VLC, and any app reporting to Windows System Media Transport Controls—no extensions or account logins required. Smart multi-session priority picks the currently playing source automatically, and clicking the source badge cycles between active sessions.
- **Reliable Next / Previous on YouTube Mixes & Playlists:** Always attempts `TrySkipNextAsync()` / `TrySkipPreviousAsync()` regardless of transient GSMTC control flags, falling back to Win32 `SendInput` (`VK_MEDIA_NEXT_TRACK` / `VK_MEDIA_PREV_TRACK`) when a browser session declines the WinRT skip call.
- **Interactive Progress & Seek Bar:** Reads GSMTC `TimelineProperties`, computes live playback time, and supports click-to-seek and drag scrubbing via `TryChangePlaybackPositionAsync`. The `500 ms` `DispatcherTimer` runs **only while expanded and playing**, keeping idle CPU near `0%`.
- **Per-App Volume Control (WASAPI):** Adjusts the active media app's own audio session (`ISimpleAudioVolume`)—not the system master volume—via slider, mute toggle, or mouse wheel scroll (`±5%`). Applies changes across all matching audio sessions for multi-process Chromium browsers (Brave/Chrome/Edge) and automatically adapts when default output devices change (`IMMNotificationClient`).
- **Fullscreen Auto-Hide:** Event-driven detection (`SetWinEventHook`, `SHQueryUserNotificationState`, and monitor bounds filtering) hides the overlay automatically during fullscreen games and browser videos (`F11` / YouTube fullscreen) while ignoring desktop shells and normal maximized windows.
- **Minimal System Tray & Single Instance:** Enforced single instance via a local `Mutex`, with a tray context menu for **Show / Hide Island**, **Run at Windows Startup** (`HKCU\...\Run`), and **Exit**, plus unhandled exception logging to `crash.log`.

---

## Tech Stack

| Layer | Technology |
| :--- | :--- |
| **Runtime & UI** | C# / WPF on `.NET 8` (`net8.0-windows10.0.19041.0`, Per-Monitor DPI Aware v2) |
| **Media Control** | Native WinRT `Windows.Media.Control` (GSMTC) |
| **Per-App Audio** | `NAudio.Wasapi` (`2.2.1`) — `MMDeviceEnumerator`, `IAudioSessionManager2`, `ISimpleAudioVolume`, `IMMNotificationClient` |
| **System Tray** | `H.NotifyIcon.Wpf` (`2.1.3`) |
| **Window & Input Interop** | Win32 P/Invoke (`SetWindowLongPtr`, `SetWindowsHookEx`, `SetWinEventHook`, `SendInput`, `SHQueryUserNotificationState`) |

---

## How to Build & Run

### Prerequisites
- Windows 10 (build 19041+) or Windows 11 (x64)
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

### Build & Launch
```powershell
dotnet restore .\MusicIsland\MusicIsland.csproj
dotnet build .\MusicIsland\MusicIsland.csproj -c Release
.\MusicIsland\bin\Release\net8.0-windows10.0.19041.0\MusicIsland.exe
```

---

## Project Structure

```text
dynamic-island-project/
├── assets/
│   ├── SS Tampilan Hidden Bar.png
│   └── SS Tampilan Dynamic Island.png
├── MusicIsland/
│   ├── MusicIsland.csproj
│   ├── app.manifest
│   ├── App.xaml / App.xaml.cs              # Single-instance Mutex, crash.log, app lifecycle
│   ├── Core/
│   │   ├── Audio/
│   │   │   └── AppVolumeController.cs      # WASAPI per-app volume & device-change listener
│   │   ├── Media/
│   │   │   ├── MediaController.cs          # GSMTC sessions, timeline, seeking & skip fallback
│   │   │   └── MediaSessionState.cs        # Immutable media snapshot & app name normalizer
│   │   └── Native/
│   │       ├── NativeMethods.cs            # Win32 interop & SendInput media-key helper
│   │       ├── GlobalDismissHook.cs        # Expanded-only WH_MOUSE_LL / WH_KEYBOARD_LL hooks
│   │       └── FullscreenMonitor.cs        # Event-driven fullscreen detection
│   ├── Services/
│   │   └── StartupService.cs               # HKCU Run registry toggle
│   ├── Themes/
│   │   └── GlassTheme.xaml                 # Flat Deep Blue translucent styles & sliders
│   └── UI/
│       ├── IslandWindow.xaml / .xaml.cs    # Overlay window, thin handle, animations & timers
│       └── TrayIconHelper.cs               # Programmatic tray icon & context menu
├── design.md
├── prd.md
└── README.md
```

---

## Known Limitations

- **Per-Process Browser Volume (Not Per-Tab):** Windows WASAPI exposes audio sessions per process (`brave.exe`, `chrome.exe`, `msedge.exe`), so adjusting browser volume affects all tabs in that browser rather than an individual tab.
- **Media-Key Fallback Focus Routing:** When a browser rejects GSMTC `TrySkipNextAsync()` / `TrySkipPreviousAsync()` and MusicIsland falls back to global `SendInput` (`VK_MEDIA_NEXT_TRACK` / `VK_MEDIA_PREV_TRACK`), Windows routes the key to whichever application currently owns hardware media-key focus. If another desktop media player (e.g., Spotify) is open alongside Brave, that player may intercept the fallback key.
- **Player Timeline Support:** Seeking and live timestamps rely on the media source publishing valid GSMTC `TimelineProperties` (livestreams or unsupported players display `--:--`).
