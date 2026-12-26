using System.Runtime.InteropServices;
using NanoMixer.App.Platform;
using NanoMixer.Core;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace NanoMixer.App.Audio;

/// <summary>De volumemixer van Windows, over alle actieve uitvoerapparaten tegelijk.</summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class WindowsAudio : IAudioSystem
{
    private readonly MMDeviceEnumerator _enumerator = new();
    private readonly Dictionary<string, MMDevice> _outputs = [];
    private readonly Dictionary<string, (AudioSessionControl Control, AudioSession Info)> _sessions = [];
    private readonly Dictionary<Endpoint, MMDevice> _endpoints = [];
    private readonly MicrophoneListener _microphone = new();

    public IReadOnlyList<OutputDevice> Outputs { get; private set; } = [];

    public void SetDefaultOutput(string id) => DefaultOutput.Set(id);

    public void ListenToMicrophone(bool on) =>
        _microphone.Listen(_enumerator, on && _endpoints.TryGetValue(Endpoint.Microphone, out var device) ? device.ID : null);

    public IReadOnlyList<AudioSession> ReadSessions()
    {
        UpdateOutputs();
        var seen = new HashSet<string>();
        foreach (var (id, device) in _outputs.ToList())
        {
            try
            {
                ReadSessions(id, device.AudioSessionManager, seen);
            }
            catch (Exception e) when (IsDeviceError(e))
            {
                Log.Error(e);
                _outputs.Remove(id);
                device.Dispose();
            }
        }
        foreach (var key in _sessions.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            _sessions[key].Control.Dispose();
            _sessions.Remove(key);
        }
        return [.. _sessions.Values.Select(s => s.Info)];
    }

    private void UpdateOutputs()
    {
        var present = new HashSet<string>();
        foreach (var device in _enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            present.Add(device.ID);
            if (!_outputs.TryAdd(device.ID, device)) device.Dispose();
        }
        foreach (var id in _outputs.Keys.Where(id => !present.Contains(id)).ToList())
        {
            _outputs[id].Dispose();
            _outputs.Remove(id);
        }
        if (!_outputs.Keys.ToHashSet().SetEquals(Outputs.Select(o => o.Id)))
            Outputs = [.. _outputs.Values.Select(d => new OutputDevice(d.ID, d.FriendlyName)).OrderBy(d => d.Name, StringComparer.CurrentCulture)];
    }

    private void ReadSessions(string deviceId, AudioSessionManager manager, HashSet<string> seen)
    {
        manager.RefreshSessions();
        var sessions = manager.Sessions;
        for (var i = 0; i < sessions.Count; i++)
        {
            var control = sessions[i];
            var keep = false;
            try
            {
                if (control.State == AudioSessionState.AudioSessionStateExpired) continue;
                var key = $"{deviceId}|{control.GetSessionInstanceIdentifier}";
                // Sommige apps openen meerdere stromen met dezelfde naam.
                for (var n = 2; !seen.Add(key); n++) key = $"{deviceId}|{control.GetSessionInstanceIdentifier}#{n}";
                if (_sessions.ContainsKey(key)) continue;
                if (Describe(key, control) is not { } info) continue;
                _sessions[key] = (control, info);
                keep = true;
            }
            catch (Exception e) when (IsDeviceError(e))
            {
                // De app is net afgesloten.
            }
            finally
            {
                if (!keep) control.Dispose();
            }
        }
    }

    private static AudioSession? Describe(string key, AudioSessionControl control)
    {
        if (control.IsSystemSoundsSession) return new AudioSession(key, "", null, IsSystemSounds: true);
        var (exe, path) = Processes.Describe(control.GetProcessID);
        return exe is null ? null : new AudioSession(key, exe, path);
    }

    public EndpointState? ReadEndpoint(Endpoint endpoint)
    {
        var (flow, role) = endpoint == Endpoint.Master ? (DataFlow.Render, Role.Multimedia) : (DataFlow.Capture, Role.Communications);
        try
        {
            if (!_enumerator.TryGetDefaultAudioEndpoint(flow, role, out var current))
            {
                Forget(endpoint);
                return null;
            }
            if (_endpoints.TryGetValue(endpoint, out var known) && known.ID == current.ID)
            {
                current.Dispose();
            }
            else
            {
                Forget(endpoint);
                _endpoints[endpoint] = current;
            }
            var volume = _endpoints[endpoint].AudioEndpointVolume;
            return new EndpointState(volume.MasterVolumeLevelScalar, volume.Mute, _endpoints[endpoint].ID, _endpoints[endpoint].FriendlyName);
        }
        catch (Exception e) when (IsDeviceError(e))
        {
            Forget(endpoint);
            return null;
        }
    }

    public void SetSessionVolume(string key, float volume) => WithSession(key, v => v.Volume = volume);

    public void SetSessionMute(string key, bool muted) => WithSession(key, v => v.Mute = muted);

    public void SetSessionBalance(string key, float balance)
    {
        if (!_sessions.TryGetValue(key, out var session)) return;
        try
        {
            SessionBalance.Set(session.Control, balance);
        }
        catch (Exception e) when (IsDeviceError(e))
        {
            // Mono-uitvoer of een app die net is afgesloten.
        }
    }

    public void SetMasterBalance(float balance) => WithEndpoint(Endpoint.Master, v =>
    {
        if (v.Channels.Count < 2) return;
        var (left, right) = SessionBalance.Factors(balance);
        var volume = v.MasterVolumeLevelScalar;
        v.Channels[0].VolumeLevelScalar = volume * left;
        v.Channels[1].VolumeLevelScalar = volume * right;
    });

    public void SetEndpointVolume(Endpoint endpoint, float volume) => WithEndpoint(endpoint, v => v.MasterVolumeLevelScalar = volume);

    public void SetEndpointMute(Endpoint endpoint, bool muted) => WithEndpoint(endpoint, v => v.Mute = muted);

    // Windows meet vóór het volume; de meter laat zien wat er na de schuif overblijft.
    public float ReadLevel(string key)
    {
        var level = 0f;
        if (_sessions.TryGetValue(key, out var session))
            WithSession(key, v => level = v.Mute ? 0 : session.Control.AudioMeterInformation.MasterPeakValue * v.Volume);
        return level;
    }

    public float ReadLevel(Endpoint endpoint)
    {
        var level = 0f;
        if (_endpoints.TryGetValue(endpoint, out var device))
            WithEndpoint(endpoint, v => level = v.Mute ? 0
                : device.AudioMeterInformation.MasterPeakValue * (endpoint == Endpoint.Master ? v.MasterVolumeLevelScalar : 1));
        return level;
    }

    private void WithSession(string key, Action<SimpleAudioVolume> action)
    {
        if (!_sessions.TryGetValue(key, out var session)) return;
        try
        {
            action(session.Control.SimpleAudioVolume);
        }
        catch (Exception e) when (IsDeviceError(e))
        {
            // De app of het apparaat is net verdwenen; de volgende verversing ruimt het op.
        }
    }

    private void WithEndpoint(Endpoint endpoint, Action<AudioEndpointVolume> action)
    {
        if (!_endpoints.TryGetValue(endpoint, out var device)) return;
        try
        {
            action(device.AudioEndpointVolume);
        }
        catch (Exception e) when (IsDeviceError(e))
        {
            Forget(endpoint);
        }
    }

    private void Forget(Endpoint endpoint)
    {
        if (_endpoints.Remove(endpoint, out var device)) device.Dispose();
    }

    private static bool IsDeviceError(Exception e) => e is COMException or InvalidOperationException or InvalidCastException;

    public void Dispose()
    {
        _microphone.Dispose();
        foreach (var (control, _) in _sessions.Values) control.Dispose();
        foreach (var device in _outputs.Values.Concat(_endpoints.Values)) device.Dispose();
        _enumerator.Dispose();
    }
}
