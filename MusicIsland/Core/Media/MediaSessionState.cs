namespace MusicIsland.Core.Media;

internal sealed record MediaSessionState(
    bool HasSession,
    string SourceAppId,
    string DisplaySourceName,
    string ProcessNameHint,
    string Title,
    bool IsPlaying,
    bool CanNext,
    bool CanPrevious,
    int SessionCount,
    TimeSpan StartTime,
    TimeSpan EndTime,
    TimeSpan Position,
    DateTimeOffset LastUpdatedTime)
{
    public TimeSpan Duration => EndTime > StartTime ? EndTime - StartTime : TimeSpan.Zero;

    public bool HasTimeline => Duration > TimeSpan.Zero;

    public TimeSpan GetCurrentPosition(DateTimeOffset now)
    {
        if (!HasTimeline)
            return TimeSpan.Zero;

        TimeSpan pos = Position;
        if (IsPlaying && LastUpdatedTime != DateTimeOffset.MinValue)
        {
            TimeSpan elapsed = now - LastUpdatedTime;
            if (elapsed > TimeSpan.Zero)
                pos += elapsed;
        }

        if (pos < StartTime)
            pos = StartTime;
        else if (pos > EndTime)
            pos = EndTime;

        return pos - StartTime;
    }

    public static MediaSessionState Empty { get; } = new(
        HasSession: false,
        SourceAppId: string.Empty,
        DisplaySourceName: "NO MEDIA",
        ProcessNameHint: string.Empty,
        Title: "No media playing",
        IsPlaying: false,
        CanNext: false,
        CanPrevious: false,
        SessionCount: 0,
        StartTime: TimeSpan.Zero,
        EndTime: TimeSpan.Zero,
        Position: TimeSpan.Zero,
        LastUpdatedTime: DateTimeOffset.MinValue);
}

internal static class AppSourceNormalizer
{
    private static readonly (string Pattern, string DisplayName, string ProcessName)[] KnownApps =
    [
        ("brave", "BRAVE", "brave"),
        ("chrome", "CHROME", "chrome"),
        ("msedge", "EDGE", "msedge"),
        ("edge", "EDGE", "msedge"),
        ("spotify", "SPOTIFY", "spotify"),
        ("vlc", "VLC", "vlc"),
        ("firefox", "FIREFOX", "firefox"),
        ("308046b0af4a39cb", "FIREFOX", "firefox"),
        ("applemusic", "APPLE MUSIC", "applemusic"),
        ("opera", "OPERA", "opera"),
        ("vivaldi", "VIVALDI", "vivaldi"),
        ("arc", "ARC", "arc"),
        ("zen", "ZEN", "zen"),
        ("tidal", "TIDAL", "tidal"),
        ("deezer", "DEEZER", "deezer"),
        ("foobar2000", "FOOBAR2000", "foobar2000"),
        ("musicbee", "MUSICBEE", "musicbee"),
        ("itunes", "ITUNES", "itunes"),
        ("zunemusic", "MEDIA PLAYER", "microsoft.media.player"),
        ("microsoft.media.player", "MEDIA PLAYER", "microsoft.media.player")
    ];

    public static (string DisplayName, string ProcessName) Normalize(string? sourceAppUserModelId)
    {
        if (string.IsNullOrWhiteSpace(sourceAppUserModelId))
            return ("MEDIA", string.Empty);

        string raw = sourceAppUserModelId.Trim();
        string lower = raw.ToLowerInvariant();

        foreach (var (pattern, displayName, processName) in KnownApps)
        {
            if (lower.Contains(pattern, StringComparison.Ordinal))
                return (displayName, processName);
        }

        // Strip path prefix if present
        int slashIdx = raw.LastIndexOfAny(['\\', '/']);
        string cleaned = slashIdx >= 0 ? raw[(slashIdx + 1)..] : raw;

        // Strip UWP "!AppId" suffix
        int bangIdx = cleaned.IndexOf('!');
        if (bangIdx > 0)
            cleaned = cleaned[..bangIdx];

        // Strip UWP "_publisherHash" suffix
        int underscoreIdx = cleaned.IndexOf('_');
        if (underscoreIdx > 0)
            cleaned = cleaned[..underscoreIdx];

        // Strip .exe suffix
        if (cleaned.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            cleaned = cleaned[..^4];

        // If dotted package name like Vendor.AppName, take the last segment for display
        int dotIdx = cleaned.LastIndexOf('.');
        string shortName = dotIdx >= 0 && dotIdx < cleaned.Length - 1
            ? cleaned[(dotIdx + 1)..]
            : cleaned;

        string processHint = shortName.Trim().ToLowerInvariant();
        string display = string.IsNullOrWhiteSpace(shortName)
            ? "MEDIA"
            : shortName.Trim().ToUpperInvariant();

        return (display, processHint);
    }
}
