using System.IO;
using System.Windows;
using System.Windows.Threading;
using MusicIsland.Core.Audio;
using MusicIsland.Core.Media;
using MusicIsland.UI;

namespace MusicIsland;

public partial class App : Application
{
    private const string SingleInstanceMutexName = @"Local\MusicIsland_UltraLight_SingleInstance_Mutex";

    private Mutex? _singleInstanceMutex;
    private MediaController? _mediaController;
    private AppVolumeController? _volumeController;
    private IslandWindow? _islandWindow;
    private TrayIconHelper? _trayIcon;

    private static readonly string CrashLogPath = Path.Combine(AppContext.BaseDirectory, "crash.log");

    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += (_, args) => WriteCrashLog("UnobservedTaskException", args.Exception);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        WriteCrashLog("DispatcherUnhandledException", e.Exception);
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        WriteCrashLog($"AppDomain.UnhandledException (terminating={e.IsTerminating})", e.ExceptionObject as Exception);
    }

    internal static void WriteCrashLog(string source, Exception? ex)
    {
        try
        {
            File.AppendAllText(CrashLogPath,
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] {source}{Environment.NewLine}{ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch
        {
            // Logging must never throw from the crash path
        }
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceMutex = new Mutex(initiallyOwned: true, SingleInstanceMutexName, out bool createdNew);
        if (!createdNew)
        {
            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
            Shutdown();
            return;
        }

        _mediaController = new MediaController();
        _volumeController = new AppVolumeController();
        _islandWindow = new IslandWindow(_mediaController, _volumeController);
        _trayIcon = new TrayIconHelper(_islandWindow, ShutdownApplication);

        _islandWindow.Show();

        await _mediaController.InitializeAsync();
    }

    private void ShutdownApplication()
    {
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _trayIcon?.Dispose();
        _islandWindow?.Close();
        _volumeController?.Dispose();
        _mediaController?.Dispose();

        if (_singleInstanceMutex is not null)
        {
            try
            {
                _singleInstanceMutex.ReleaseMutex();
            }
            catch
            {
                // Ignore if already released
            }

            _singleInstanceMutex.Dispose();
            _singleInstanceMutex = null;
        }

        base.OnExit(e);
    }
}
