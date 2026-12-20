using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using H.NotifyIcon;
using MusicIsland.Services;

namespace MusicIsland.UI;

internal sealed class TrayIconHelper : IDisposable
{
    private readonly IslandWindow _islandWindow;
    private readonly Action _onExitRequested;
    private readonly TaskbarIcon _trayIcon;
    private readonly System.Drawing.Icon _icon;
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
            // H.NotifyIcon cannot convert a DrawingImage via IconSource, so hand it a real Icon.
            Icon = _icon = CreateTrayIcon(),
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

    private static DrawingImage CreatePillTrayIconSource()
    {
        var group = new DrawingGroup();

        // Light Liquid Glass pill body with subtle slate hairline rim
        var pillRect = new RectangleGeometry(new Rect(1, 5, 30, 22), 11, 11);
        var glassFill = new LinearGradientBrush(
            Color.FromRgb(0xFA, 0xFB, 0xFD),
            Color.FromRgb(0xE6, 0xEA, 0xF0),
            new Point(0, 0),
            new Point(0, 1));
        var rimPen = new Pen(new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)), 1.5);
        group.Children.Add(new GeometryDrawing(glassFill, rimPen, pillRect));

        // Soft periwinkle active dot on the left
        var periwinkleDot = new EllipseGeometry(new Point(10.5, 16), 4.2, 4.2);
        var periwinkleBrush = new SolidColorBrush(Color.FromRgb(0x73, 0x9C, 0xE0));
        group.Children.Add(new GeometryDrawing(periwinkleBrush, null, periwinkleDot));

        // Crisp dark charcoal mini-bars on the right
        var barBrush = new SolidColorBrush(Color.FromRgb(0x1A, 0x1D, 0x24));
        group.Children.Add(new GeometryDrawing(barBrush, null, new RectangleGeometry(new Rect(18, 13.5, 2.2, 5), 1, 1)));
        group.Children.Add(new GeometryDrawing(barBrush, null, new RectangleGeometry(new Rect(21.5, 11.5, 2.2, 9), 1, 1)));
        group.Children.Add(new GeometryDrawing(barBrush, null, new RectangleGeometry(new Rect(25, 13, 2.2, 6), 1, 1)));

        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private static System.Drawing.Icon CreateTrayIcon()
    {
        const int size = 32;
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
            dc.DrawImage(CreatePillTrayIconSource(), new Rect(0, 0, size, size));

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var png = new MemoryStream();
        encoder.Save(png);
        byte[] pngBytes = png.ToArray();

        // Single-image ICO container with embedded PNG payload (supported since Vista).
        var ico = new MemoryStream();
        using (var w = new BinaryWriter(ico, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            w.Write((short)0);          // reserved
            w.Write((short)1);          // type: icon
            w.Write((short)1);          // image count
            w.Write((byte)size);        // width
            w.Write((byte)size);        // height
            w.Write((byte)0);           // palette
            w.Write((byte)0);           // reserved
            w.Write((short)1);          // color planes
            w.Write((short)32);         // bits per pixel
            w.Write(pngBytes.Length);   // payload size
            w.Write(22);                // payload offset (6 + 16)
            w.Write(pngBytes);
        }

        ico.Position = 0;
        return new System.Drawing.Icon(ico);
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
