using MusicIsland.Core.Native;
using Windows.Media.Control;

namespace MusicIsland.Core.Media;

internal sealed class MediaController : IDisposable
{
    private static readonly HashSet<string> ChromiumBrowsers = new(StringComparer.OrdinalIgnoreCase)
    {
        "brave",
        "chrome",
        "msedge"
    };

    private static readonly TimeSpan SkipCooldown = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan BrowserSkipConfirmDelay = TimeSpan.FromMilliseconds(400);

    private readonly object _sync = new();
    private readonly Dictionary<GlobalSystemMediaTransportControlsSession, string> _trackedSessions = new();
    private readonly Dictionary<string, DateTime> _lastActiveUtc = new(StringComparer.OrdinalIgnoreCase);

    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private GlobalSystemMediaTransportControlsSession? _activeSession;
    private string? _manualSelectedAppId;
    private int _refreshVersion;
    private int _skipSequence;
    private long _lastSkipUtcTicks;
    private bool _disposed;

    public MediaSessionState CurrentState { get; private set; } = MediaSessionState.Empty;

    public event Action<MediaSessionState>? StateChanged;

    public async Task InitializeAsync()
    {
        try
        {
            _manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            if (_disposed || _manager is null)
                return;

            _manager.SessionsChanged += OnSessionsChanged;
            _manager.CurrentSessionChanged += OnCurrentSessionChanged;

            SyncTrackedSessions();
            await RefreshStateAsync();
        }
        catch
        {
            PublishState(MediaSessionState.Empty);
        }
    }

    public async Task TogglePlayPauseAsync()
    {
        var session = GetActiveSessionSnapshot();
        if (session is null)
            return;

        try
        {
            await session.TryTogglePlayPauseAsync();
        }
        catch
        {
            // Session may have just closed
        }
    }

    public Task NextAsync() => SkipWithFallbackAsync(isNext: true);

    public Task PreviousAsync() => SkipWithFallbackAsync(isNext: false);

    private async Task SkipWithFallbackAsync(bool isNext)
    {
        var session = GetActiveSessionSnapshot();
        if (session is null)
            return;

        // Cooldown prevents rapid double-clicks from stacking overlapping fallbacks and double-skipping
        long nowTicks = DateTime.UtcNow.Ticks;
        long prevTicks = Volatile.Read(ref _lastSkipUtcTicks);
        if (nowTicks - prevTicks < SkipCooldown.Ticks)
            return;

        Volatile.Write(ref _lastSkipUtcTicks, nowTicks);
        int skipId = Interlocked.Increment(ref _skipSequence);

        var beforeState = CurrentState;
        string beforeTitle = beforeState.Title;
        TimeSpan beforePos = beforeState.GetCurrentPosition(DateTimeOffset.Now);
        bool isChromium = ChromiumBrowsers.Contains(beforeState.ProcessNameHint);
        ushort fallbackVk = isNext ? NativeMethods.VK_MEDIA_NEXT_TRACK : NativeMethods.VK_MEDIA_PREV_TRACK;

        bool skipped = false;
        try
        {
            // Always attempt skip regardless of Controls.IsNextEnabled/IsPreviousEnabled
            skipped = isNext
                ? await session.TrySkipNextAsync()
                : await session.TrySkipPreviousAsync();
        }
        catch
        {
            // Fall through to immediate media-key fallback
        }

        if (!skipped)
        {
            NativeMethods.SendMediaKey(fallbackVk);
            return;
        }

        // Only Chromium browsers (Brave/Chrome/Edge) silently ignore Mix/Playlist skips while returning true
        if (!isChromium)
            return;

        await Task.Delay(BrowserSkipConfirmDelay);

        if (_disposed || skipId != Volatile.Read(ref _skipSequence))
            return;

        var afterState = CurrentState;
        bool titleChanged = !string.Equals(afterState.Title, beforeTitle, StringComparison.Ordinal);
        bool sessionChanged = !string.Equals(afterState.SourceAppId, beforeState.SourceAppId, StringComparison.OrdinalIgnoreCase);

        bool rewoundToStart = false;
        if (!isNext && beforePos >= TimeSpan.FromSeconds(3))
        {
            TimeSpan afterPos = afterState.GetCurrentPosition(DateTimeOffset.Now);
            rewoundToStart = afterPos < TimeSpan.FromSeconds(3);
        }

        if (!titleChanged && !sessionChanged && !rewoundToStart)
        {
            NativeMethods.SendMediaKey(fallbackVk);
        }
    }

    public async Task SeekAsync(TimeSpan offsetFromStart)
    {
        var session = GetActiveSessionSnapshot();
        var current = CurrentState;
        if (session is null || !current.HasTimeline)
            return;

        TimeSpan clamped = offsetFromStart;
        if (clamped < TimeSpan.Zero)
            clamped = TimeSpan.Zero;
        else if (clamped > current.Duration)
            clamped = current.Duration;

        TimeSpan absolutePosition = current.StartTime + clamped;

        try
        {
            bool changed = await session.TryChangePlaybackPositionAsync(absolutePosition.Ticks);
            if (changed)
            {
                // Optimistically update timeline so the seek bar doesn't snap back before GSMTC confirms
                PublishState(current with
                {
                    Position = absolutePosition,
                    LastUpdatedTime = DateTimeOffset.Now
                });
            }
        }
        catch
        {
            // Session may not support seeking or may have closed
        }
    }

    public void RefreshTimelineNow()
    {
        _ = RefreshStateAsync();
    }

    public void CycleSession()
    {
        lock (_sync)
        {
            if (_manager is null)
                return;

            var sessions = _manager.GetSessions();
            if (sessions.Count <= 1)
                return;

            string currentId = _activeSession?.SourceAppUserModelId ?? string.Empty;
            int currentIdx = -1;
            for (int i = 0; i < sessions.Count; i++)
            {
                if (string.Equals(sessions[i].SourceAppUserModelId, currentId, StringComparison.OrdinalIgnoreCase))
                {
                    currentIdx = i;
                    break;
                }
            }

            var nextSession = sessions[(currentIdx + 1) % sessions.Count];
            _manualSelectedAppId = nextSession.SourceAppUserModelId;
            _lastActiveUtc[_manualSelectedAppId] = DateTime.UtcNow;
        }

        _ = RefreshStateAsync();
    }

    private void OnSessionsChanged(GlobalSystemMediaTransportControlsSessionManager sender, SessionsChangedEventArgs args)
    {
        SyncTrackedSessions();
        _ = RefreshStateAsync();
    }

    private void OnCurrentSessionChanged(GlobalSystemMediaTransportControlsSessionManager sender, CurrentSessionChangedEventArgs args)
    {
        try
        {
            var current = sender.GetCurrentSession();
            if (current is not null)
            {
                lock (_sync)
                {
                    _lastActiveUtc[current.SourceAppUserModelId] = DateTime.UtcNow;
                }
            }
        }
        catch
        {
            // Ignore transient WinRT errors
        }

        _ = RefreshStateAsync();
    }

    private void OnSessionMediaPropertiesChanged(GlobalSystemMediaTransportControlsSession sender, MediaPropertiesChangedEventArgs args)
    {
        lock (_sync)
        {
            _lastActiveUtc[sender.SourceAppUserModelId] = DateTime.UtcNow;
        }

        _ = RefreshStateAsync();
    }

    private void OnSessionTimelinePropertiesChanged(GlobalSystemMediaTransportControlsSession sender, TimelinePropertiesChangedEventArgs args)
    {
        // Only refresh if this is the active session so background sessions don't wake the UI unnecessarily
        lock (_sync)
        {
            if (_activeSession != sender)
                return;
        }

        _ = RefreshStateAsync();
    }

    private void OnSessionPlaybackInfoChanged(GlobalSystemMediaTransportControlsSession sender, PlaybackInfoChangedEventArgs args)
    {
        try
        {
            var playbackInfo = sender.GetPlaybackInfo();
            bool isPlaying = playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            lock (_sync)
            {
                _lastActiveUtc[sender.SourceAppUserModelId] = DateTime.UtcNow;
                if (isPlaying && !string.Equals(_manualSelectedAppId, sender.SourceAppUserModelId, StringComparison.OrdinalIgnoreCase))
                {
                    // If another session starts playing while the manually pinned one is paused, promote the playing one.
                    if (_activeSession is not null)
                    {
                        var activeStatus = _activeSession.GetPlaybackInfo()?.PlaybackStatus;
                        if (activeStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                            _manualSelectedAppId = null;
                    }
                }
            }
        }
        catch
        {
            // Ignore transient WinRT errors
        }

        _ = RefreshStateAsync();
    }

    private void SyncTrackedSessions()
    {
        lock (_sync)
        {
            if (_disposed || _manager is null)
                return;

            IReadOnlyList<GlobalSystemMediaTransportControlsSession> currentSessions;
            try
            {
                currentSessions = _manager.GetSessions();
            }
            catch
            {
                return;
            }

            var currentSet = new HashSet<GlobalSystemMediaTransportControlsSession>(currentSessions);

            // Unsubscribe removed sessions
            var toRemove = _trackedSessions.Keys.Where(s => !currentSet.Contains(s)).ToList();
            foreach (var removed in toRemove)
            {
                removed.MediaPropertiesChanged -= OnSessionMediaPropertiesChanged;
                removed.PlaybackInfoChanged -= OnSessionPlaybackInfoChanged;
                removed.TimelinePropertiesChanged -= OnSessionTimelinePropertiesChanged;
                _trackedSessions.Remove(removed);
            }

            // Subscribe newly added sessions
            foreach (var session in currentSessions)
            {
                if (!_trackedSessions.ContainsKey(session))
                {
                    string appId = session.SourceAppUserModelId ?? string.Empty;
                    _trackedSessions[session] = appId;
                    if (!_lastActiveUtc.ContainsKey(appId))
                        _lastActiveUtc[appId] = DateTime.UtcNow;

                    session.MediaPropertiesChanged += OnSessionMediaPropertiesChanged;
                    session.PlaybackInfoChanged += OnSessionPlaybackInfoChanged;
                    session.TimelinePropertiesChanged += OnSessionTimelinePropertiesChanged;
                }
            }

            if (_manualSelectedAppId is not null &&
                !currentSessions.Any(s => string.Equals(s.SourceAppUserModelId, _manualSelectedAppId, StringComparison.OrdinalIgnoreCase)))
            {
                _manualSelectedAppId = null;
            }
        }
    }

    private async Task RefreshStateAsync()
    {
        int version = Interlocked.Increment(ref _refreshVersion);

        GlobalSystemMediaTransportControlsSession? chosen;
        int sessionCount;

        lock (_sync)
        {
            if (_disposed || _manager is null)
                return;

            IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions;
            try
            {
                sessions = _manager.GetSessions();
            }
            catch
            {
                PublishState(MediaSessionState.Empty);
                return;
            }

            sessionCount = sessions.Count;
            chosen = SelectBestSession(sessions);
            _activeSession = chosen;
        }

        if (chosen is null)
        {
            PublishState(MediaSessionState.Empty);
            return;
        }

        try
        {
            string appId = chosen.SourceAppUserModelId ?? string.Empty;
            var (displaySource, processHint) = AppSourceNormalizer.Normalize(appId);

            var playbackInfo = chosen.GetPlaybackInfo();
            bool isPlaying = playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
            bool canNext = playbackInfo?.Controls?.IsNextEnabled ?? true;
            bool canPrevious = playbackInfo?.Controls?.IsPreviousEnabled ?? true;

            TimeSpan startTime = TimeSpan.Zero;
            TimeSpan endTime = TimeSpan.Zero;
            TimeSpan position = TimeSpan.Zero;
            DateTimeOffset lastUpdated = DateTimeOffset.MinValue;

            try
            {
                var timeline = chosen.GetTimelineProperties();
                if (timeline is not null)
                {
                    startTime = timeline.StartTime;
                    endTime = timeline.EndTime;
                    position = timeline.Position;
                    // Guard against default WinRT FILETIME (year 1601) when a player omits LastUpdatedTime
                    lastUpdated = timeline.LastUpdatedTime.Year > 1900
                        ? timeline.LastUpdatedTime
                        : DateTimeOffset.Now;
                }
            }
            catch
            {
                // Some sessions do not expose timeline properties
            }

            string title = string.Empty;
            try
            {
                var props = await chosen.TryGetMediaPropertiesAsync();
                if (props is not null)
                {
                    title = !string.IsNullOrWhiteSpace(props.Title)
                        ? props.Title.Trim()
                        : (!string.IsNullOrWhiteSpace(props.Artist) ? props.Artist.Trim() : string.Empty);
                }
            }
            catch
            {
                // Some sessions temporarily fail TryGetMediaPropertiesAsync during track switch
            }

            if (version != Volatile.Read(ref _refreshVersion) || _disposed)
                return;

            if (string.IsNullOrWhiteSpace(title))
                title = displaySource;

            var state = new MediaSessionState(
                HasSession: true,
                SourceAppId: appId,
                DisplaySourceName: displaySource,
                ProcessNameHint: processHint,
                Title: title,
                IsPlaying: isPlaying,
                CanNext: canNext,
                CanPrevious: canPrevious,
                SessionCount: sessionCount,
                StartTime: startTime,
                EndTime: endTime,
                Position: position,
                LastUpdatedTime: lastUpdated);

            PublishState(state);
        }
        catch
        {
            if (version == Volatile.Read(ref _refreshVersion))
                PublishState(MediaSessionState.Empty);
        }
    }

    private GlobalSystemMediaTransportControlsSession? SelectBestSession(
        IReadOnlyList<GlobalSystemMediaTransportControlsSession> sessions)
    {
        if (sessions.Count == 0)
            return null;

        // 1. Respect manual selection if still present
        if (!string.IsNullOrWhiteSpace(_manualSelectedAppId))
        {
            var manual = sessions.FirstOrDefault(s =>
                string.Equals(s.SourceAppUserModelId, _manualSelectedAppId, StringComparison.OrdinalIgnoreCase));
            if (manual is not null)
                return manual;
        }

        // 2. Prioritize Playing sessions, most recently active first
        var playing = sessions
            .Where(s =>
            {
                try
                {
                    return s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                }
                catch
                {
                    return false;
                }
            })
            .OrderByDescending(GetLastActiveUtc)
            .FirstOrDefault();

        if (playing is not null)
            return playing;

        // 3. Otherwise pick the most recently active paused session
        return sessions.OrderByDescending(GetLastActiveUtc).FirstOrDefault();
    }

    private DateTime GetLastActiveUtc(GlobalSystemMediaTransportControlsSession session)
    {
        string id = session.SourceAppUserModelId ?? string.Empty;
        return _lastActiveUtc.TryGetValue(id, out var ts) ? ts : DateTime.MinValue;
    }

    private GlobalSystemMediaTransportControlsSession? GetActiveSessionSnapshot()
    {
        lock (_sync)
        {
            return _activeSession;
        }
    }

    private void PublishState(MediaSessionState state)
    {
        if (state == CurrentState)
            return;

        CurrentState = state;
        StateChanged?.Invoke(state);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            _disposed = true;

            foreach (var session in _trackedSessions.Keys)
            {
                session.MediaPropertiesChanged -= OnSessionMediaPropertiesChanged;
                session.PlaybackInfoChanged -= OnSessionPlaybackInfoChanged;
                session.TimelinePropertiesChanged -= OnSessionTimelinePropertiesChanged;
            }
            _trackedSessions.Clear();

            if (_manager is not null)
            {
                _manager.SessionsChanged -= OnSessionsChanged;
                _manager.CurrentSessionChanged -= OnCurrentSessionChanged;
                _manager = null;
            }

            _activeSession = null;
        }
    }
}
