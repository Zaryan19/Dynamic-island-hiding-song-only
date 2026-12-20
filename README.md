<p align="center">
  <img src="MusicIsland/logo.png" alt="MusicIsland Logo" width="84" />
</p>

<h1 align="center">MusicIsland</h1>

<p align="center">
  A tiny, unobtrusive music bar at the top of your Windows screen that stays hidden until you click it.<br />
  Control music from YouTube (Brave, Chrome, Edge), Spotify, Apple Music, or VLC without switching windows.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4?style=flat-square" alt="Windows 10/11" />
  <img src="https://img.shields.io/badge/.NET-8.0-512BD4?style=flat-square" alt=".NET 8" />
</p>

---

## Preview

### Hidden State
When you are not using it, MusicIsland shrinks into a subtle thin line at the top-center of your screen so your browser tabs and window titles stay clear.

![MusicIsland hidden thin bar at the top-center of the screen](assets/SS%20Tampilan%20Hidden%20Bar.png)

### Expanded State
Click the thin line to open a compact blue music panel with the song title, app badge, seek bar, playback buttons, and per-app volume control.

![MusicIsland expanded music controller panel](assets/SS%20Tampilan%20Dynamic%20Island.png)

---

## Why Use It?

- **Never gets in your way:** Passing your mouse across the top of the screen will not accidentally pop it open—you have to click the thin line.
- **Doesn't interrupt your work:** Keeps your typing cursor right where it is in your browser, chat, or code editor.
- **Quietly hides itself:** Shrinks back to a thin line after 5 seconds of inactivity, when you click outside, or when you press `Esc`. It also hides automatically during fullscreen games or videos.
- **Separate app volume:** Adjust the volume of just your browser or Spotify without changing your laptop's overall volume—drag the volume slider or scroll your mouse wheel over the panel.
- **Works with what you already use:** No sign-in, no account setup, and no browser extensions required.

## How to Use It

1. **Launch `MusicIsland.exe`** — a small thin bar appears at the top-center of your screen and an icon appears in the system tray.
2. **Play a song or video anywhere** — YouTube in Brave/Chrome/Edge, Spotify, Apple Music, VLC, or other Windows media apps.
3. **Click the thin line at the top** to pause/play, skip tracks, drag the progress bar, switch between open media apps (click the app badge), or change that app's volume (slider or mouse wheel).
4. **Right-click the tray icon** (bottom-right taskbar) anytime to **Hide/Show Island**, toggle **Run at Windows Startup**, or **Exit**.

---

## For Developers (Technical Details)

### Architecture & How It Works

- **Universal Media Control:** Uses Windows `GlobalSystemMediaTransportControlsSessionManager` (`Windows.Media.Control` via native WinRT projection in `net8.0-windows10.0.19041.0`). Tracks active sessions with smart priority (`Playing` → most recently active), reads `TimelineProperties` for live elapsed time and seeking (`TryChangePlaybackPositionAsync`), and falls back to Win32 `SendInput` (`VK_MEDIA_NEXT_TRACK` / `VK_MEDIA_PREV_TRACK`) when `TrySkipNextAsync()` / `TrySkipPreviousAsync()` returns `false` on YouTube Mixes/Playlists.
- **Per-App Volume:** Uses WASAPI (`NAudio.Wasapi`, `ISimpleAudioVolume`) to match the active session's `SourceAppUserModelId` to running audio sessions by process name. For multi-process Chromium browsers (Brave, Chrome, Edge), volume and mute changes are applied across all matching sessions. Registers `IMMNotificationClient` to recover cleanly when default audio output devices change.
- **Overlay, Click-Through & Zero Focus Stealing:** Frameless transparent `Topmost` WPF window (`AllowsTransparency="True"`, `Background="Transparent"`, `24px` transparent shadow margin) with `WS_EX_NOACTIVATE`, `WS_EX_TOOLWINDOW`, and `WM_MOUSEACTIVATE` → `MA_NOACTIVATE`.
- **Global Dismiss & Idle Efficiency:** Installs `WH_MOUSE_LL` (outside-click) and `WH_KEYBOARD_LL` (`Esc`) hooks **only** while expanded and immediately unhooks them on collapse. The `500ms` progress `DispatcherTimer` runs **only** while expanded and playing, and the `5s` idle auto-collapse timer stops on collapse—keeping idle CPU near `0%`.
- **Fullscreen Auto-Hide:** Event-driven `SetWinEventHook` (`EVENT_SYSTEM_FOREGROUND` & `EVENT_OBJECT_LOCATIONCHANGE`) combined with `SHQueryUserNotificationState` (`QUNS_RUNNING_D3D_FULL_SCREEN`, `QUNS_PRESENTATION_MODE`) and `GetWindowRect` vs. `rcMonitor` geometry comparison, rejecting windows with `WS_CAPTION`/`WS_THICKFRAME` (preventing false positives on maximized windows with an auto-hidden taskbar) and ignoring `Progman`, `WorkerW`, `Shell_TrayWnd`, and MusicIsland's own process.

### Tech Stack

| Layer | Technology |
| :--- | :--- |
| **Framework** | C# / WPF on `.NET 8` (`net8.0-windows10.0.19041.0`, Per-Monitor DPI Aware v2) |
| **Media API** | Native WinRT `Windows.Media.Control` (GSMTC) |
| **Per-App Audio** | `NAudio.Wasapi` (`2.2.1`) |
| **System Tray** | `H.NotifyIcon.Wpf` (`2.1.3`) |
| **OS Interop** | Win32 P/Invoke (`SetWindowLongPtr`, `SetWindowsHookEx`, `SetWinEventHook`, `SendInput`, `SHQueryUserNotificationState`) |

### Project Structure

```text
dynamic-island-project/
├── assets/
│   ├── SS Tampilan Hidden Bar.png
│   └── SS Tampilan Dynamic Island.png
├── MusicIsland/
│   ├── MusicIsland.csproj
│   ├── app.manifest
│   ├── app.ico                             # Multi-size Windows icon generated from logo.png
│   ├── logo.png                            # Source 256x256 icon artwork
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
│       └── TrayIconHelper.cs               # Embedded app.ico tray icon & context menu
├── design.md
├── prd.md
└── README.md
```

### Build & Run Instructions

Requires Windows 10 (build 19041+) or Windows 11 (x64) and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0):

```powershell
dotnet restore .\MusicIsland\MusicIsland.csproj
dotnet build .\MusicIsland\MusicIsland.csproj -c Release
.\MusicIsland\bin\Release\net8.0-windows10.0.19041.0\MusicIsland.exe
```

### Known Limitations

- **Per-Process Browser Volume (Not Per-Tab):** WASAPI operates at the process level (`brave.exe`, `chrome.exe`, `msedge.exe`), so changing volume for a browser affects all tabs in that browser.
- **Media-Key Fallback Routing:** When GSMTC skip calls return `false` and MusicIsland falls back to `SendInput` (`VK_MEDIA_NEXT_TRACK` / `VK_MEDIA_PREV_TRACK`), Windows delivers the key to whichever app currently holds hardware media-key focus—another open desktop player (e.g., Spotify) may intercept it if both are running simultaneously.
