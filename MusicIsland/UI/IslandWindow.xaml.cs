using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;
using MusicIsland.Core.Audio;
using MusicIsland.Core.Media;
using MusicIsland.Core.Native;

namespace MusicIsland.UI;

public partial class IslandWindow : Window
{
    private const double CollapsedWidth = 110;
    private const double CollapsedHeight = 24;
    private const double ExpandedWidth = 340;
    private const double ExpandedHeight = 96;
    private const double TopGapPx = 4;
    private const double ShadowMargin = 24;
    private static readonly TimeSpan MorphDuration = TimeSpan.FromMilliseconds(220);

    private readonly MediaController _mediaController;
    private readonly AppVolumeController _volumeController;

    private GlobalDismissHook? _dismissHook;
    private FullscreenMonitor? _fullscreenMonitor;
    private HwndSource? _hwndSource;

    private MediaSessionState _currentMedia = MediaSessionState.Empty;
    private bool _isExpanded;
    private bool _isSuppressingSliderEvent;
    private bool _isManuallyHidden;
    private bool _isFullscreenHidden;
    private bool _isVolumeAvailable;

    public bool IsManuallyHidden => _isManuallyHidden;

    internal IslandWindow(MediaController mediaController, AppVolumeController volumeController)
    {
        InitializeComponent();

        _mediaController = mediaController;
        _volumeController = volumeController;

        _mediaController.StateChanged += OnMediaStateChanged;
        _volumeController.AudioEndpointChanged += OnAudioEndpointChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

        SourceInitialized += OnSourceInitialized;
        Closed += OnWindowClosed;

        PositionAtTopCenter();
        ApplyMediaState(MediaSessionState.Empty);
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var helper = new WindowInteropHelper(this);
        IntPtr hwnd = helper.Handle;

        // Prevent focus stealing (WS_EX_NOACTIVATE) and hide from Alt+Tab (WS_EX_TOOLWINDOW)
        IntPtr exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
        long newExStyle = exStyle.ToInt64() | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, new IntPtr(newExStyle));

        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);

        _dismissHook = new GlobalDismissHook(GetIslandScreenBounds, RequestCollapseFromHook);

        _fullscreenMonitor = new FullscreenMonitor(hwnd);
        _fullscreenMonitor.FullscreenChanged += OnFullscreenChanged;
        _fullscreenMonitor.Start();

        PositionAtTopCenter();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(NativeMethods.MA_NOACTIVATE);
        }

        return IntPtr.Zero;
    }

    public void PositionAtTopCenter()
    {
        double screenWidth = SystemParameters.PrimaryScreenWidth;
        Left = Math.Round((screenWidth - Width) / 2.0);
        // Offset by ShadowMargin so the visible pill sits TopGapPx below the top screen edge
        Top = TopGapPx - ShadowMargin;
    }

    public void SetManuallyHidden(bool hidden)
    {
        _isManuallyHidden = hidden;
        if (hidden && _isExpanded)
            Collapse();

        UpdateWindowVisibility();
    }

    public void ToggleManuallyHidden() => SetManuallyHidden(!_isManuallyHidden);

    private void OnFullscreenChanged(bool isFullscreen)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _isFullscreenHidden = isFullscreen;
            if (isFullscreen && _isExpanded)
                Collapse();

            UpdateWindowVisibility();
        });
    }

    private void UpdateWindowVisibility()
    {
        bool shouldShow = !_isManuallyHidden && !_isFullscreenHidden;
        if (shouldShow)
        {
            if (Visibility != Visibility.Visible)
                Visibility = Visibility.Visible;
        }
        else
        {
            if (Visibility != Visibility.Hidden)
                Visibility = Visibility.Hidden;
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(PositionAtTopCenter);
    }

    private void OnMediaStateChanged(MediaSessionState state)
    {
        Dispatcher.BeginInvoke(() => ApplyMediaState(state));
    }

    private void OnAudioEndpointChanged()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (_isExpanded)
                RefreshAppVolumeUi();
        });
    }

    private void ApplyMediaState(MediaSessionState state)
    {
        _currentMedia = state;

        var dotBrush = state.IsPlaying
            ? (Brush)FindResource("CobaltBrush")
            : (Brush)FindResource("MistBrush");

        StatusDot.Fill = dotBrush;
        ExpandedStatusDot.Fill = dotBrush;

        SourceLabel.Text = state.DisplaySourceName;
        TitleText.Text = state.Title;

        PlayIcon.Visibility = state.IsPlaying ? Visibility.Collapsed : Visibility.Visible;
        PauseIcon.Visibility = state.IsPlaying ? Visibility.Visible : Visibility.Collapsed;

        PlayPauseButton.IsEnabled = state.HasSession;
        PrevButton.IsEnabled = state.HasSession && state.CanPrevious;
        NextButton.IsEnabled = state.HasSession && state.CanNext;
        SourceButton.Cursor = state.SessionCount > 1 ? Cursors.Hand : Cursors.Arrow;
        SourceButton.ToolTip = state.SessionCount > 1
            ? $"Click to switch source ({state.SessionCount} active)"
            : state.DisplaySourceName;

        if (_isExpanded)
            RefreshAppVolumeUi();
    }

    private void RefreshAppVolumeUi()
    {
        if (!_currentMedia.HasSession || string.IsNullOrWhiteSpace(_currentMedia.ProcessNameHint))
        {
            SetVolumeControlsUnavailable();
            return;
        }

        var volState = _volumeController.GetVolumeState(_currentMedia.ProcessNameHint);
        if (!volState.IsAvailable)
        {
            SetVolumeControlsUnavailable();
            return;
        }

        _isVolumeAvailable = true;
        VolumeSlider.IsEnabled = true;
        MuteButton.IsEnabled = true;

        int percent = (int)Math.Round(volState.Volume * 100f);
        UpdateSliderSilently(percent);
        UpdateMuteVisuals(volState.IsMuted, percent);
    }

    private void SetVolumeControlsUnavailable()
    {
        _isVolumeAvailable = false;
        VolumeSlider.IsEnabled = false;
        MuteButton.IsEnabled = false;
        UpdateSliderSilently(0);
        SpeakerOnIcon.Visibility = Visibility.Visible;
        SpeakerMutedIcon.Visibility = Visibility.Collapsed;
        VolumePercentText.Text = "--%";
    }

    private void UpdateSliderSilently(double value)
    {
        _isSuppressingSliderEvent = true;
        try
        {
            VolumeSlider.Value = Math.Clamp(value, 0, 100);
        }
        finally
        {
            _isSuppressingSliderEvent = false;
        }
    }

    private void UpdateMuteVisuals(bool isMuted, int percent)
    {
        SpeakerOnIcon.Visibility = isMuted ? Visibility.Collapsed : Visibility.Visible;
        SpeakerMutedIcon.Visibility = isMuted ? Visibility.Visible : Visibility.Collapsed;
        VolumePercentText.Text = isMuted ? "0%" : $"{percent}%";
    }

    // Strict click-to-open: hover ONLY gives subtle rim highlight, never expands
    private void OnIslandMouseEnter(object sender, MouseEventArgs e)
    {
        if (!_isExpanded)
            IslandContainer.BorderBrush = (Brush)FindResource("IvoryBevelRimHover");
    }

    private void OnIslandMouseLeave(object sender, MouseEventArgs e)
    {
        IslandContainer.BorderBrush = (Brush)FindResource("IvoryBevelRim");
    }

    private void OnIslandMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isExpanded)
        {
            Expand();
            e.Handled = true;
        }
    }

    private void Expand()
    {
        if (_isExpanded)
            return;

        _isExpanded = true;
        IslandContainer.BorderBrush = (Brush)FindResource("IvoryBevelRim");
        IslandContainer.CornerRadius = new CornerRadius(20);

        // Refresh WASAPI sessions lazily on expand (handles sleep/wake or newly opened audio streams)
        _volumeController.ReinitializeEndpoint();
        RefreshAppVolumeUi();

        CollapsedPanel.Visibility = Visibility.Collapsed;
        CollapsedPanel.Opacity = 0;
        ExpandedPanel.Visibility = Visibility.Visible;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        IslandContainer.BeginAnimation(WidthProperty, new DoubleAnimation(ExpandedWidth, MorphDuration) { EasingFunction = ease });
        IslandContainer.BeginAnimation(HeightProperty, new DoubleAnimation(ExpandedHeight, MorphDuration) { EasingFunction = ease });
        ExpandedPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, MorphDuration) { EasingFunction = ease });

        _dismissHook?.Install();
    }

    public void Collapse()
    {
        if (!_isExpanded)
            return;

        _isExpanded = false;
        _dismissHook?.Uninstall();

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        var fadeOut = new DoubleAnimation(0, TimeSpan.FromMilliseconds(110)) { EasingFunction = ease };
        fadeOut.Completed += (_, _) =>
        {
            if (!_isExpanded)
            {
                ExpandedPanel.Visibility = Visibility.Collapsed;
                IslandContainer.CornerRadius = new CornerRadius(12);
                CollapsedPanel.Visibility = Visibility.Visible;
                CollapsedPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(110)) { EasingFunction = ease });
            }
        };
        ExpandedPanel.BeginAnimation(OpacityProperty, fadeOut);

        IslandContainer.BeginAnimation(WidthProperty, new DoubleAnimation(CollapsedWidth, MorphDuration) { EasingFunction = ease });
        IslandContainer.BeginAnimation(HeightProperty, new DoubleAnimation(CollapsedHeight, MorphDuration) { EasingFunction = ease });
    }

    private void RequestCollapseFromHook()
    {
        Dispatcher.BeginInvoke(Collapse);
    }

    private NativeMethods.RECT GetIslandScreenBounds()
    {
        try
        {
            Point topLeft = IslandContainer.PointToScreen(new Point(0, 0));
            Point bottomRight = IslandContainer.PointToScreen(new Point(IslandContainer.ActualWidth, IslandContainer.ActualHeight));

            return new NativeMethods.RECT
            {
                Left = (int)Math.Floor(topLeft.X),
                Top = (int)Math.Floor(topLeft.Y),
                Right = (int)Math.Ceiling(bottomRight.X),
                Bottom = (int)Math.Ceiling(bottomRight.Y)
            };
        }
        catch
        {
            return default;
        }
    }

    private async void OnPlayPauseClick(object sender, RoutedEventArgs e)
    {
        await _mediaController.TogglePlayPauseAsync();
    }

    private async void OnPrevClick(object sender, RoutedEventArgs e)
    {
        await _mediaController.PreviousAsync();
    }

    private async void OnNextClick(object sender, RoutedEventArgs e)
    {
        await _mediaController.NextAsync();
    }

    private void OnSourceClick(object sender, RoutedEventArgs e)
    {
        if (_currentMedia.SessionCount > 1)
            _mediaController.CycleSession();
    }

    private void OnMuteClick(object sender, RoutedEventArgs e)
    {
        if (!_currentMedia.HasSession || string.IsNullOrWhiteSpace(_currentMedia.ProcessNameHint))
            return;

        var result = _volumeController.ToggleMute(_currentMedia.ProcessNameHint);
        if (result.IsAvailable)
        {
            int percent = (int)Math.Round(result.Volume * 100f);
            UpdateMuteVisuals(result.IsMuted, percent);
        }
    }

    private void OnVolumeSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isSuppressingSliderEvent || !_currentMedia.HasSession || string.IsNullOrWhiteSpace(_currentMedia.ProcessNameHint))
            return;

        int percent = (int)Math.Round(e.NewValue);
        float scalar = percent / 100f;

        if (_volumeController.SetVolume(_currentMedia.ProcessNameHint, scalar))
        {
            _isVolumeAvailable = true;
            UpdateMuteVisuals(isMuted: false, percent);
        }
    }

    private void OnWindowPreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_isExpanded || !_isVolumeAvailable || !_currentMedia.HasSession)
            return;

        double step = e.Delta > 0 ? 5.0 : -5.0;
        double next = Math.Clamp(VolumeSlider.Value + step, 0, 100);
        VolumeSlider.Value = next;
        e.Handled = true;
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _mediaController.StateChanged -= OnMediaStateChanged;
        _volumeController.AudioEndpointChanged -= OnAudioEndpointChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

        _dismissHook?.Dispose();
        _fullscreenMonitor?.Dispose();
        _hwndSource?.RemoveHook(WndProc);
    }
}
