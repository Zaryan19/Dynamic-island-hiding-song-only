using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MusicIsland.Core.Native;

internal sealed class GlobalDismissHook : IDisposable
{
    private readonly Func<NativeMethods.RECT> _getIslandBoundsScreen;
    private readonly Action _onDismissRequested;
    private readonly NativeMethods.LowLevelHookProc _mouseProc;
    private readonly NativeMethods.LowLevelHookProc _keyboardProc;

    private IntPtr _mouseHook = IntPtr.Zero;
    private IntPtr _keyboardHook = IntPtr.Zero;
    private bool _disposed;

    public bool IsInstalled => _mouseHook != IntPtr.Zero || _keyboardHook != IntPtr.Zero;

    public GlobalDismissHook(Func<NativeMethods.RECT> getIslandBoundsScreen, Action onDismissRequested)
    {
        _getIslandBoundsScreen = getIslandBoundsScreen;
        _onDismissRequested = onDismissRequested;
        _mouseProc = MouseHookCallback;
        _keyboardProc = KeyboardHookCallback;
    }

    public void Install()
    {
        if (_disposed || IsInstalled)
            return;

        using var process = Process.GetCurrentProcess();
        using var module = process.MainModule;
        IntPtr moduleHandle = NativeMethods.GetModuleHandle(module?.ModuleName);

        _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, moduleHandle, 0);
        _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, moduleHandle, 0);
    }

    public void Uninstall()
    {
        if (_mouseHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
            _mouseHook = IntPtr.Zero;
        }

        if (_keyboardHook != IntPtr.Zero)
        {
            NativeMethods.UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }
    }

    private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            if (msg is NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_RBUTTONDOWN or NativeMethods.WM_MBUTTONDOWN)
            {
                var hookStruct = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
                var bounds = _getIslandBoundsScreen();
                bool inside =
                    hookStruct.pt.X >= bounds.Left &&
                    hookStruct.pt.X <= bounds.Right &&
                    hookStruct.pt.Y >= bounds.Top &&
                    hookStruct.pt.Y <= bounds.Bottom;

                if (!inside)
                {
                    _onDismissRequested();
                }
            }
        }

        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int msg = wParam.ToInt32();
            if (msg is NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN)
            {
                var hookStruct = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
                if (hookStruct.vkCode == NativeMethods.VK_ESCAPE)
                {
                    _onDismissRequested();
                }
            }
        }

        return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Uninstall();
    }
}
