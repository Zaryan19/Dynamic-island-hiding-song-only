using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using H.NotifyIcon;
using MusicIsland.Services;

namespace MusicIsland.UI;

internal sealed class TrayIconHelper : IDisposable
{
    private readonly IslandWindow _islandWindow;
    private readonly Action _onExitRequested;
    private readonly TaskbarIcon _trayIcon;
    private readonly Icon _icon;
    private readonly MenuItem _toggleVisibilityItem;
    private readonly MenuItem _startupItem;
    private bool _disposed;

    public TrayIconHelper(IslandWindow islandWindow, Action onExitRequested)
    {
        _islandWindow = islandWindow;
        _onExitRequested = onExitRequested;

        _toggleVisibilityItem = new MenuItem { Header = "Hide Island" };
        _toggleVisibilityItem.Click += OnToggleVisibilityClick;

        _startupItem = new MenuItem
        {
            Header = "Run at Windows Startup",
            IsCheckable = true,
            IsChecked = StartupService.IsRunAtStartupEnabled()
        };
        _startupItem.Click += OnStartupToggleClick;

        var exitItem = new MenuItem { Header = "Exit" };
        exitItem.Click += (_, _) => _onExitRequested();

        var menu = new ContextMenu();
        menu.Opened += OnMenuOpened;
        menu.Items.Add(_toggleVisibilityItem);
        menu.Items.Add(_startupItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(exitItem);

        _trayIcon = new TaskbarIcon
        {
            ToolTipText = "Music Island",
            Icon = _icon = LoadAppTrayIcon(),
            ContextMenu = menu,
            MenuActivation = H.NotifyIcon.Core.PopupActivationMode.RightClick,
            NoLeftClickDelay = true
        };

        try
        {
            _trayIcon.ForceCreate();
        }
        catch (InvalidOperationException ex)
        {
            // Shell_NotifyIcon can fail (e.g. Explorer not ready at logon); keep the island running.
            App.WriteCrashLog("Tray icon creation failed", ex);
        }
    }

    private void OnMenuOpened(object sender, RoutedEventArgs e)
    {
        _toggleVisibilityItem.Header = _islandWindow.IsManuallyHidden ? "Show Island" : "Hide Island";
        _startupItem.IsChecked = StartupService.IsRunAtStartupEnabled();
    }

    private void OnToggleVisibilityClick(object sender, RoutedEventArgs e)
    {
        _islandWindow.ToggleManuallyHidden();
        _toggleVisibilityItem.Header = _islandWindow.IsManuallyHidden ? "Show Island" : "Hide Island";
    }

    private void OnStartupToggleClick(object sender, RoutedEventArgs e)
    {
        bool desired = _startupItem.IsChecked;
        if (!StartupService.SetRunAtStartup(desired))
            _startupItem.IsChecked = StartupService.IsRunAtStartupEnabled();
    }

    private static Icon LoadAppTrayIcon()
    {
        var resource = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico"));
        if (resource is not null)
        {
            using var stream = resource.Stream;
            return new Icon(stream, new System.Drawing.Size(32, 32));
        }

        // Fallback to the executable's own embedded icon if resource lookup fails
        string? exePath = Environment.ProcessPath;
        if (!string.IsNullOrEmpty(exePath))
        {
            var extracted = Icon.ExtractAssociatedIcon(exePath);
            if (extracted is not null)
                return extracted;
        }

        return SystemIcons.Application;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _trayIcon.Dispose();
        _icon.Dispose();
    }
}
