using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace MusicIsland.Core.Audio;

internal readonly record struct AppVolumeState(float Volume, bool IsMuted, bool IsAvailable);

internal sealed class AppVolumeController : IMMNotificationClient, IDisposable
{
    private readonly object _sync = new();
    private MMDeviceEnumerator? _enumerator;
    private MMDevice? _defaultDevice;
    private bool _disposed;

    public event Action? AudioEndpointChanged;

    public AppVolumeController()
    {
        try
        {
            _enumerator = new MMDeviceEnumerator();
            _enumerator.RegisterEndpointNotificationCallback(this);
            RefreshDefaultDevice_Locked();
        }
        catch
        {
            // Audio service may be unavailable; will retry lazily on demand
        }
    }

    public AppVolumeState GetVolumeState(string processNameHint)
    {
        if (string.IsNullOrWhiteSpace(processNameHint))
            return new AppVolumeState(0f, false, false);

        lock (_sync)
        {
            if (_disposed)
                return new AppVolumeState(0f, false, false);

            var sessions = FindMatchingSessions_Locked(processNameHint);
            if (sessions.Count == 0)
                return new AppVolumeState(0f, false, false);

            // Prefer an actively playing WASAPI session when reading state
            AudioSessionControl chosen = sessions.FirstOrDefault(s => s.State == AudioSessionState.AudioSessionStateActive)
                ?? sessions[0];

            try
            {
                float vol = Math.Clamp(chosen.SimpleAudioVolume.Volume, 0f, 1f);
                bool muted = chosen.SimpleAudioVolume.Mute;
                return new AppVolumeState(vol, muted, true);
            }
            catch
            {
                return new AppVolumeState(0f, false, false);
            }
            finally
            {
                DisposeSessions(sessions);
            }
        }
    }

    public bool SetVolume(string processNameHint, float volume)
    {
        if (string.IsNullOrWhiteSpace(processNameHint))
            return false;

        float clamped = Math.Clamp(volume, 0f, 1f);

        lock (_sync)
        {
            if (_disposed)
                return false;

            var sessions = FindMatchingSessions_Locked(processNameHint);
            if (sessions.Count == 0)
                return false;

            bool updated = false;
            try
            {
                foreach (var session in sessions)
                {
                    try
                    {
                        session.SimpleAudioVolume.Volume = clamped;
                        if (clamped > 0f && session.SimpleAudioVolume.Mute)
                            session.SimpleAudioVolume.Mute = false;
                        updated = true;
                    }
                    catch
                    {
                        // Individual session may have ended
                    }
                }
            }
            finally
            {
                DisposeSessions(sessions);
            }

            return updated;
        }
    }

    public AppVolumeState ToggleMute(string processNameHint)
    {
        if (string.IsNullOrWhiteSpace(processNameHint))
            return new AppVolumeState(0f, false, false);

        lock (_sync)
        {
            if (_disposed)
                return new AppVolumeState(0f, false, false);

            var sessions = FindMatchingSessions_Locked(processNameHint);
            if (sessions.Count == 0)
                return new AppVolumeState(0f, false, false);

            try
            {
                var primary = sessions.FirstOrDefault(s => s.State == AudioSessionState.AudioSessionStateActive)
                    ?? sessions[0];
                bool targetMute = !primary.SimpleAudioVolume.Mute;
                float currentVol = Math.Clamp(primary.SimpleAudioVolume.Volume, 0f, 1f);

                foreach (var session in sessions)
                {
                    try
                    {
                        session.SimpleAudioVolume.Mute = targetMute;
                    }
                    catch
                    {
                        // Ignore ended sessions
                    }
                }

                return new AppVolumeState(currentVol, targetMute, true);
            }
            catch
            {
                return new AppVolumeState(0f, false, false);
            }
            finally
            {
                DisposeSessions(sessions);
            }
        }
    }

    public void ReinitializeEndpoint()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            RefreshDefaultDevice_Locked();
        }
    }

    private List<AudioSessionControl> FindMatchingSessions_Locked(string processNameHint)
    {
        var matches = new List<AudioSessionControl>();

        if (_defaultDevice is null)
            RefreshDefaultDevice_Locked();

        if (_defaultDevice is null)
            return matches;

        try
        {
            var sessionManager = _defaultDevice.AudioSessionManager;
            sessionManager.RefreshSessions();
            var sessions = sessionManager.Sessions;

            for (int i = 0; i < sessions.Count; i++)
            {
                AudioSessionControl? session = null;
                try
                {
                    session = sessions[i];
                    uint pid = session.GetProcessID;
                    if (pid == 0)
                    {
                        session.Dispose();
                        continue;
                    }

                    string? procName = TryGetProcessName((int)pid);
                    if (procName is not null && IsProcessMatch(procName, processNameHint))
                    {
                        matches.Add(session);
                    }
                    else
                    {
                        session.Dispose();
                    }
                }
                catch
                {
                    session?.Dispose();
                }
            }
        }
        catch (COMException)
        {
            // Default endpoint may have been disconnected (e.g. headphones unplugged / sleep-wake)
            RefreshDefaultDevice_Locked();
        }
        catch
        {
            // Ignore transient audio device errors
        }

        return matches;
    }

    private static bool IsProcessMatch(string processName, string hint)
    {
        if (string.Equals(processName, hint, StringComparison.OrdinalIgnoreCase))
            return true;

        return processName.Contains(hint, StringComparison.OrdinalIgnoreCase) ||
               hint.Contains(processName, StringComparison.OrdinalIgnoreCase);
    }

    private static string? TryGetProcessName(int pid)
    {
        try
        {
            using var proc = Process.GetProcessById(pid);
            return proc.ProcessName;
        }
        catch
        {
            return null;
        }
    }

    private void RefreshDefaultDevice_Locked()
    {
        try
        {
            _defaultDevice?.Dispose();
            _defaultDevice = null;

            _enumerator ??= new MMDeviceEnumerator();
            _defaultDevice = _enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        }
        catch
        {
            _defaultDevice = null;
        }
    }

    private static void DisposeSessions(List<AudioSessionControl> sessions)
    {
        foreach (var session in sessions)
        {
            try
            {
                session.Dispose();
            }
            catch
            {
                // Ignore
            }
        }
    }

    // IMMNotificationClient callbacks (called on MTA audio notification thread)
    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
    {
        if (flow != DataFlow.Render || (role != Role.Multimedia && role != Role.Console))
            return;

        lock (_sync)
        {
            if (!_disposed)
                RefreshDefaultDevice_Locked();
        }

        AudioEndpointChanged?.Invoke();
    }

    public void OnDeviceStateChanged(string deviceId, DeviceState newState)
    {
        lock (_sync)
        {
            if (!_disposed)
                RefreshDefaultDevice_Locked();
        }

        AudioEndpointChanged?.Invoke();
    }

    public void OnDeviceAdded(string pwstrDeviceId) { }
    public void OnDeviceRemoved(string deviceId) { }
    public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
                return;

            _disposed = true;

            try
            {
                _enumerator?.UnregisterEndpointNotificationCallback(this);
            }
            catch
            {
                // Ignore
            }

            _defaultDevice?.Dispose();
            _defaultDevice = null;

            _enumerator?.Dispose();
            _enumerator = null;
        }
    }
}
