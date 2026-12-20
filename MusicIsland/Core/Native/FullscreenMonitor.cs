using System.Runtime.InteropServices;

namespace MusicIsland.Core.Native;

internal sealed class FullscreenMonitor : IDisposable
{
    private static readonly HashSet<string> IgnoredClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman",
        "WorkerW",
        "Shell_TrayWnd",
        "Shell_SecondaryTrayWnd",
        "NotifyIconOverflowWindow"
    };

    private readonly IntPtr _islandHwnd;
    private readonly NativeMethods.WinEventDelegate _winEventDelegate;

    private IntPtr _foregroundHook;
    private IntPtr _locationHook;
    private bool _isFullscreen;
    private bool _disposed;

    public event Action<bool>? FullscreenChanged;

    public bool IsFullscreen => _isFullscreen;

    public FullscreenMonitor(IntPtr islandHwnd)
    {
        _islandHwnd = islandHwnd;
        _winEventDelegate = OnWinEvent;
    }

    public void Start()
    {
        if (_disposed || _foregroundHook != IntPtr.Zero)
            return;

        uint flags = NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS;
        _foregroundHook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            NativeMethods.EVENT_SYSTEM_FOREGROUND,
            IntPtr.Zero,
            _winEventDelegate,
            0,
            0,
            flags);

        _locationHook = NativeMethods.SetWinEventHook(
            NativeMethods.EVENT_OBJECT_LOCATIONCHANGE,
            NativeMethods.EVENT_OBJECT_LOCATIONCHANGE,
            IntPtr.Zero,
            _winEventDelegate,
            0,
            0,
            flags);

        EvaluateFullscreen();
    }

    private void OnWinEvent(
        IntPtr hWinEventHook,
        uint eventType,
        IntPtr hwnd,
        int idObject,
        int idChild,
        uint dwEventThread,
        uint dwmsEventTime)
    {
        if (_disposed)
            return;

        // For location changes, only evaluate top-level window moves/resizes of the active foreground window.
        if (eventType == NativeMethods.EVENT_OBJECT_LOCATIONCHANGE)
        {
            if (idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero || hwnd != NativeMethods.GetForegroundWindow())
                return;
        }

        EvaluateFullscreen();
    }

    public void EvaluateFullscreen()
    {
        bool nowFullscreen = DetectFullscreenOnIslandMonitor();
        if (nowFullscreen != _isFullscreen)
        {
            _isFullscreen = nowFullscreen;
            FullscreenChanged?.Invoke(_isFullscreen);
        }
    }

    private bool DetectFullscreenOnIslandMonitor()
    {
        IntPtr fgHwnd = NativeMethods.GetForegroundWindow();
        if (fgHwnd == IntPtr.Zero || fgHwnd == _islandHwnd)
            return false;

        // Ignore every window owned by this process (island, tray menu, tooltips).
        NativeMethods.GetWindowThreadProcessId(fgHwnd, out uint fgPid);
        if (fgPid == (uint)Environment.ProcessId)
            return false;

        if (!NativeMethods.IsWindowVisible(fgHwnd) || NativeMethods.IsIconic(fgHwnd))
            return false;

        string className = NativeMethods.GetWindowClassName(fgHwnd);
        if (IgnoredClasses.Contains(className))
            return false;

        IntPtr islandMonitor = NativeMethods.MonitorFromWindow(_islandHwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        IntPtr fgMonitor = NativeMethods.MonitorFromWindow(fgHwnd, NativeMethods.MONITOR_DEFAULTTONEAREST);
        if (islandMonitor == IntPtr.Zero || fgMonitor != islandMonitor)
            return false;

        // Exclusive D3D fullscreen / presentation mode are unambiguous OS signals.
        // QUNS_BUSY is NOT trusted on its own: it is also reported in non-fullscreen situations.
        if (NativeMethods.SHQueryUserNotificationState(out var state) == 0 &&
            state is NativeMethods.QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN
                  or NativeMethods.QUERY_USER_NOTIFICATION_STATE.QUNS_PRESENTATION_MODE)
        {
            return true;
        }

        // A normal (even maximized) window keeps its caption/resize frame. Borderless fullscreen
        // (browser F11 / video fullscreen, borderless games) strips WS_CAPTION and WS_THICKFRAME.
        // This also rejects maximized windows when the taskbar is auto-hidden (rcWork == rcMonitor),
        // where the maximized rect overhangs the monitor by the invisible resize borders.
        long style = NativeMethods.GetWindowLongPtr(fgHwnd, NativeMethods.GWL_STYLE).ToInt64();
        if ((style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION || (style & NativeMethods.WS_THICKFRAME) != 0)
            return false;

        // Process is Per-Monitor DPI Aware v2, so GetWindowRect and rcMonitor are both physical pixels.
        if (!NativeMethods.GetWindowRect(fgHwnd, out var winRect))
            return false;

        var monitorInfo = new NativeMethods.MONITORINFO { cbSize = Marshal.SizeOf<NativeMethods.MONITORINFO>() };
        if (!NativeMethods.GetMonitorInfo(fgMonitor, ref monitorInfo))
            return false;

        var monRect = monitorInfo.rcMonitor;
        return winRect.Left <= monRect.Left &&
               winRect.Top <= monRect.Top &&
               winRect.Right >= monRect.Right &&
               winRect.Bottom >= monRect.Bottom;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_foregroundHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
        }

        if (_locationHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWinEvent(_locationHook);
            _locationHook = IntPtr.Zero;
        }
    }
}
