using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using MusicIsland.Core.Audio;
using MusicIsland.Core.Media;
using MusicIsland.Core.Native;

namespace MusicIsland.UI;

public partial class IslandWindow : Window
{
    private const double CollapsedHandleWidth = 72;
    private const double CollapsedHandleHeight = 4;
    private const double ExpandedWidth = 360;
    private const double ExpandedHeight = 114;
    private const double TopGapPx = 4;
    private const double ShadowMargin = 24;

    private static readonly TimeSpan ExpandDuration = TimeSpan.FromMilliseconds(220);
    private static readonly TimeSpan CollapseDuration = TimeSpan.FromMilliseconds(190);
    private static readonly TimeSpan IdleAutoCollapseTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan ProgressTickInterval = TimeSpan.FromMilliseconds(500);

    private readonly MediaController _mediaController;
    private readonly AppVolumeController _volumeController;
    private readonly DispatcherTimer _progressTimer;
    private readonly DispatcherTimer _idleCollapseTimer;

    private GlobalDismissHook? _dismissHook;
    private FullscreenMonitor? _fullscreenMonitor;
    private HwndSource? _hwndSource;

    private MediaSessionState _currentMedia = MediaSessionState.Empty;
    private int _morphGeneration;
    private bool _isExpanded;
    private bool _isHandleHovered;
    private bool _isSuppressingVolumeEvent;
    private bool _isSuppressingSeekEvent;
    private bool _isDraggingSeek;
    private bool _isDraggingVolume;
    private bool _pendingClickSeek;
    private bool _isManuallyHidden;
    private bool _isFullscreenHidden;
    private bool _isVolumeAvailable;

    public bool IsManuallyHidden => _isManuallyHidden;

    internal IslandWindow(MediaController mediaController, AppVolumeController volumeController)
    {
        InitializeComponent();

        _mediaController = mediaController;
        _volumeController = volumeController;

        // Strictly expanded-only timers: both remain stopped while collapsed to keep idle CPU ~0%.
        _progressTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = ProgressTickInterval
        };
        _progressTimer.Tick += OnProgressTimerTick;

        _idleCollapseTimer = new DispatcherTimer(DispatcherPriority.Normal, Dispatcher)
        {
            Interval = IdleAutoCollapseTimeout
        };
        _idleCollapseTimer.Tick += OnIdleCollapseTimerTick;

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
        // Defer until Show() finishes so Visibility.Hidden is not overwritten by ShowWindow
        Dispatcher.BeginInvoke(UpdateWindowVisibility);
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
        bool shouldShow = _currentMedia.HasSession && !_isManuallyHidden && !_isFullscreenHidden;
        Visibility target = shouldShow ? Visibility.Visible : Visibility.Hidden;
        if (Visibility != target)
            Visibility = target;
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

        if (!state.HasSession)
        {
            if (_isExpanded)
                Collapse();

            HandleHitTarget.Visibility = Visibility.Collapsed;
        }
        else if (!_isExpanded && IslandContainer.Visibility != Visibility.Visible)
        {
            HandleHitTarget.Visibility = Visibility.Visible;
        }

        UpdateThinHandleVisuals();
        UpdateWindowVisibility();

        SourceLabel.Text = state.DisplaySourceName;
        TitleText.Text = state.Title;

        PlayIcon.Visibility = state.IsPlaying ? Visibility.Collapsed : Visibility.Visible;
        PauseIcon.Visibility = state.IsPlaying ? Visibility.Visible : Visibility.Collapsed;

        PlayPauseButton.IsEnabled = state.HasSession;
        // Never disable Prev/Next based on GSMTC IsNextEnabled/IsPreviousEnabled (YouTube Mix/Playlists often report false)
        PrevButton.IsEnabled = state.HasSession;
        NextButton.IsEnabled = state.HasSession;

        SourceButton.Cursor = state.SessionCount > 1 ? Cursors.Hand : Cursors.Arrow;
        SourceButton.ToolTip = state.SessionCount > 1
            ? $"Click to switch source ({state.SessionCount} active)"
            : state.DisplaySourceName;

        if (_isExpanded)
        {
            UpdateTimelineUi();
            SyncProgressTimerState();
            RefreshAppVolumeUi();
        }
    }

    private void UpdateThinHandleVisuals()
    {
        if (_currentMedia.IsPlaying)
        {
            ThinHandleBar.Background = (Brush)FindResource(_isHandleHovered ? "HandlePlayingHoverBrush" : "HandlePlayingBrush");
        }
        else
        {
            ThinHandleBar.Background = (Brush)FindResource(_isHandleHovered ? "HandlePausedHoverBrush" : "HandlePausedBrush");
        }

        ThinHandleBar.Opacity = 1.0;
    }

    // Strict click-to-open: hovering the thin handle only brightens it subtly; never expands.
    private void OnHandleMouseEnter(object sender, MouseEventArgs e)
    {
        _isHandleHovered = true;
        UpdateThinHandleVisuals();
    }

    private void OnHandleMouseLeave(object sender, MouseEventArgs e)
    {
        _isHandleHovered = false;
        UpdateThinHandleVisuals();
    }

    private void OnHandleMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isExpanded)
        {
            Expand();
            e.Handled = true;
        }
    }

    private void OnIslandUserInteraction(object sender, MouseEventArgs e)
    {
        if (_isExpanded)
            ResetIdleCollapseTimer();
    }

    private void Expand()
    {
        if (_isExpanded)
            return;

        _isExpanded = true;
        _isHandleHovered = false;
        int gen = ++_morphGeneration;

        // Refresh timeline & WASAPI sessions lazily on expand
        _mediaController.RefreshTimelineNow();
        _volumeController.ReinitializeEndpoint();
        UpdateTimelineUi();
        RefreshAppVolumeUi();

        HandleHitTarget.Visibility = Visibility.Collapsed;
        IslandContainer.Visibility = Visibility.Visible;

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        IslandContainer.BeginAnimation(WidthProperty, new DoubleAnimation(CollapsedHandleWidth, ExpandedWidth, ExpandDuration) { EasingFunction = ease });
        IslandContainer.BeginAnimation(HeightProperty, new DoubleAnimation(CollapsedHandleHeight, ExpandedHeight, ExpandDuration) { EasingFunction = ease });
        IslandContainer.BeginAnimation(OpacityProperty, new DoubleAnimation(0.25, 1.0, ExpandDuration) { EasingFunction = ease });
        ExpandedPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, ExpandDuration) { EasingFunction = ease });

        _dismissHook?.Install();
        SyncProgressTimerState();
        ResetIdleCollapseTimer();

        _ = gen; // generation guards any pending collapse completion callback
    }

    public void Collapse()
    {
        if (!_isExpanded)
            return;

        _isExpanded = false;
        _isDraggingSeek = false;
        _isDraggingVolume = false;
        _pendingClickSeek = false;
        int gen = ++_morphGeneration;

        // Stop all hooks & timers immediately so idle CPU returns to ~0%
        _dismissHook?.Uninstall();
        _progressTimer.Stop();
        _idleCollapseTimer.Stop();

        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };

        ExpandedPanel.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(90)) { EasingFunction = ease });

        var widthAnim = new DoubleAnimation(CollapsedHandleWidth, CollapseDuration) { EasingFunction = ease };
        var heightAnim = new DoubleAnimation(CollapsedHandleHeight, CollapseDuration) { EasingFunction = ease };
        var opacityAnim = new DoubleAnimation(0, CollapseDuration) { EasingFunction = ease };
        opacityAnim.Completed += (_, _) =>
        {
            if (gen == _morphGeneration && !_isExpanded)
            {
                IslandContainer.Visibility = Visibility.Collapsed;
                UpdateThinHandleVisuals();
                HandleHitTarget.Visibility = _currentMedia.HasSession ? Visibility.Visible : Visibility.Collapsed;
                UpdateWindowVisibility();
            }
        };

        IslandContainer.BeginAnimation(WidthProperty, widthAnim);
        IslandContainer.BeginAnimation(HeightProperty, heightAnim);
        IslandContainer.BeginAnimation(OpacityProperty, opacityAnim);
    }

    private void RequestCollapseFromHook()
    {
        Dispatcher.BeginInvoke(Collapse);
    }

    private void ResetIdleCollapseTimer()
    {
        if (!_isExpanded)
            return;

        _idleCollapseTimer.Stop();
        if (!_isDraggingSeek && !_isDraggingVolume)
            _idleCollapseTimer.Start();
    }

    private void OnIdleCollapseTimerTick(object? sender, EventArgs e)
    {
        if (!_isExpanded || _isDraggingSeek || _isDraggingVolume)
            return;

        Collapse();
    }

    private void SyncProgressTimerState()
    {
        bool shouldTick = _isExpanded && _currentMedia.IsPlaying && _currentMedia.HasTimeline && !_isDraggingSeek;
        if (shouldTick)
        {
            if (!_progressTimer.IsEnabled)
                _progressTimer.Start();
        }
        else
        {
            if (_progressTimer.IsEnabled)
                _progressTimer.Stop();
        }
    }

    private void OnProgressTimerTick(object? sender, EventArgs e)
    {
        if (!_isExpanded || _isDraggingSeek)
        {
            _progressTimer.Stop();
            return;
        }

        UpdateTimelineUi();
    }

    private void UpdateTimelineUi()
    {
        if (_isDraggingSeek)
            return;

        if (!_currentMedia.HasSession || !_currentMedia.HasTimeline)
        {
            SeekSlider.IsEnabled = false;
            SetSeekSliderSilently(0, 1);
            ElapsedTimeText.Text = "--:--";
            TotalTimeText.Text = "--:--";
            return;
        }

        TimeSpan duration = _currentMedia.Duration;
        TimeSpan current = _currentMedia.GetCurrentPosition(DateTimeOffset.Now);

        SeekSlider.IsEnabled = true;
        SetSeekSliderSilently(current.TotalSeconds, Math.Max(1.0, duration.TotalSeconds));
        ElapsedTimeText.Text = FormatTime(current);
        TotalTimeText.Text = FormatTime(duration);
    }

    private void SetSeekSliderSilently(double value, double maximum)
    {
        _isSuppressingSeekEvent = true;
        try
        {
            SeekSlider.Maximum = maximum;
            SeekSlider.Value = Math.Clamp(value, 0, maximum);
        }
        finally
        {
            _isSuppressingSeekEvent = false;
        }
    }

    private static string FormatTime(TimeSpan ts)
    {
        if (ts < TimeSpan.Zero)
            ts = TimeSpan.Zero;

        return ts.TotalHours >= 1
            ? ts.ToString(@"h\:mm\:ss")
            : ts.ToString(@"mm\:ss");
    }

    private void OnSeekSliderPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!SeekSlider.IsEnabled)
            return;

        _pendingClickSeek = true;
        _idleCollapseTimer.Stop();
    }

    private async void OnSeekSliderPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_pendingClickSeek && !_isDraggingSeek)
        {
            _pendingClickSeek = false;
            double seconds = SeekSlider.Value;
            await _mediaController.SeekAsync(TimeSpan.FromSeconds(seconds));
            SyncProgressTimerState();
            ResetIdleCollapseTimer();
        }
    }

    private void OnSeekThumbDragStarted(object sender, DragStartedEventArgs e)
    {
        _isDraggingSeek = true;
        _pendingClickSeek = false;
        _progressTimer.Stop();
        _idleCollapseTimer.Stop();
    }

    private async void OnSeekThumbDragCompleted(object sender, DragCompletedEventArgs e)
    {
        _isDraggingSeek = false;
        double seconds = SeekSlider.Value;
        await _mediaController.SeekAsync(TimeSpan.FromSeconds(seconds));
        SyncProgressTimerState();
        ResetIdleCollapseTimer();
    }

    private void OnSeekSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_isSuppressingSeekEvent)
            return;

        // Live preview of timestamp while dragging or clicking along the seek track
        ElapsedTimeText.Text = FormatTime(TimeSpan.FromSeconds(e.NewValue));
    }

    private void RefreshAppVolumeUi()
    {
        if (_isDraggingVolume)
            return;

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
        UpdateVolumeSliderSilently(percent);
        UpdateMuteVisuals(volState.IsMuted, percent);
    }

    private void SetVolumeControlsUnavailable()
    {
        _isVolumeAvailable = false;
        VolumeSlider.IsEnabled = false;
        MuteButton.IsEnabled = false;
        UpdateVolumeSliderSilently(0);
        SpeakerOnIcon.Visibility = Visibility.Visible;
        SpeakerMutedIcon.Visibility = Visibility.Collapsed;
        VolumePercentText.Text = "--%";
    }

    private void UpdateVolumeSliderSilently(double value)
    {
        _isSuppressingVolumeEvent = true;
        try
        {
            VolumeSlider.Value = Math.Clamp(value, 0, 100);
        }
        finally
        {
            _isSuppressingVolumeEvent = false;
        }
    }

    private void UpdateMuteVisuals(bool isMuted, int percent)
    {
        SpeakerOnIcon.Visibility = isMuted ? Visibility.Collapsed : Visibility.Visible;
        SpeakerMutedIcon.Visibility = isMuted ? Visibility.Visible : Visibility.Collapsed;
        VolumePercentText.Text = isMuted ? "0%" : $"{percent}%";
    }

    private void OnVolumeThumbDragStarted(object sender, DragStartedEventArgs e)
    {
        _isDraggingVolume = true;
        _idleCollapseTimer.Stop();
    }

    private void OnVolumeThumbDragCompleted(object sender, DragCompletedEventArgs e)
    {
        _isDraggingVolume = false;
        ResetIdleCollapseTimer();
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
        ResetIdleCollapseTimer();
        await _mediaController.TogglePlayPauseAsync();
    }

    private async void OnPrevClick(object sender, RoutedEventArgs e)
    {
        ResetIdleCollapseTimer();
        await _mediaController.PreviousAsync();
    }

    private async void OnNextClick(object sender, RoutedEventArgs e)
    {
        ResetIdleCollapseTimer();
        await _mediaController.NextAsync();
    }

    private void OnSourceClick(object sender, RoutedEventArgs e)
    {
        ResetIdleCollapseTimer();
        if (_currentMedia.SessionCount > 1)
            _mediaController.CycleSession();
    }

    private void OnMuteClick(object sender, RoutedEventArgs e)
    {
        ResetIdleCollapseTimer();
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
        if (_isSuppressingVolumeEvent || !_currentMedia.HasSession || string.IsNullOrWhiteSpace(_currentMedia.ProcessNameHint))
            return;

        ResetIdleCollapseTimer();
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

        ResetIdleCollapseTimer();
        double step = e.Delta > 0 ? 5.0 : -5.0;
        double next = Math.Clamp(VolumeSlider.Value + step, 0, 100);
        VolumeSlider.Value = next;
        e.Handled = true;
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _progressTimer.Stop();
        _idleCollapseTimer.Stop();

        _mediaController.StateChanged -= OnMediaStateChanged;
        _volumeController.AudioEndpointChanged -= OnAudioEndpointChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;

        _dismissHook?.Dispose();
        _fullscreenMonitor?.Dispose();
        _hwndSource?.RemoveHook(WndProc);
    }
}
