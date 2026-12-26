namespace NanoMixer.Core;

/// <summary>Een geluidsstroom van een programma, zoals Windows die in de volumemixer kent.</summary>
/// <param name="Key">Uniek per stroom; een app kan er meerdere hebben.</param>
public sealed record AudioSession(string Key, string Exe, string? Path, bool IsSystemSounds = false);

public enum Endpoint { Master, Microphone }

/// <param name="Id">Het apparaat; verandert als je in Windows een andere uitvoer kiest.</param>
public readonly record struct EndpointState(float Volume, bool Muted, string Id = "", string Name = "");

public interface IAudioOutput
{
    void SetSessionVolume(string key, float volume);
    void SetSessionMute(string key, bool muted);

    /// <param name="balance">-1 is helemaal links, 0 is het midden, 1 is helemaal rechts.</param>
    void SetSessionBalance(string key, float balance);
    void SetEndpointVolume(Endpoint endpoint, float volume);
    void SetEndpointMute(Endpoint endpoint, bool muted);
    void SetMasterBalance(float balance);
}

public sealed record ControlState(string Label, IReadOnlyList<Target> Targets, double Position, bool PositionKnown, bool Muted, bool Solo, bool Active, ControlRole Role, string? IconPath);

public sealed record RunningApp(string Exe, bool IsGame, int? Control);

public sealed record MixerSnapshot(MixerConfig Config, IReadOnlyList<ControlState> Controls, IReadOnlyList<RunningApp> Apps, bool MasterMuted, bool MicrophoneMuted, string? OutputName);

/// <summary>
/// De regels van de mixer: welke app bij welke schuif hoort en wat dempen en solo doen.
/// Niet thread-safe; alle aanroepen komen van één thread.
/// </summary>
public sealed class MixerEngine
{
    private readonly IAudioOutput _output;
    private readonly bool[] _muted = new bool[MixerConfig.ControlCount];
    private readonly bool[] _solo = new bool[MixerConfig.ControlCount];
    private readonly Dictionary<string, AudioSession> _sessions = [];
    private readonly HashSet<string> _mutedByUs = [];
    private readonly Dictionary<Endpoint, EndpointState> _endpoints = [];
    private readonly HashSet<string> _balanced = [];
    private string? _outputId;
    private bool _masterBalanced;
    private IReadOnlyList<string> _windowsGames = [];
    private GameDetector _games;

    public MixerEngine(IAudioOutput output, MixerConfig config)
    {
        _output = output;
        Config = config;
        _games = new GameDetector(config);
    }

    public MixerConfig Config { get; private set; }

    public void SetWindowsGames(IReadOnlyList<string> paths)
    {
        if (paths.SequenceEqual(_windowsGames)) return;
        _windowsGames = paths;
        _games = new GameDetector(Config, _windowsGames);
        ApplyAll();
    }

    public void UpdateConfig(MixerConfig config)
    {
        Config = config.Sanitized();
        _games = new GameDetector(Config, _windowsGames);
        for (var i = 0; i < MixerConfig.ControlCount; i++)
        {
            if (Config.Controls[i] is { Role: ControlRole.Volume, Targets.Count: > 0 }) continue;
            _muted[i] = _solo[i] = false;
        }
        ApplyAll();
        ApplyMasterBalance();
    }

    /// <summary>Verwerkt de huidige lijst van geluidsstromen; nieuwe krijgen meteen het volume van hun schuif.</summary>
    public void SetSessions(IReadOnlyCollection<AudioSession> sessions)
    {
        var keys = sessions.Select(s => s.Key).ToHashSet();
        foreach (var gone in _sessions.Keys.Where(k => !keys.Contains(k)).ToList())
        {
            _sessions.Remove(gone);
            _mutedByUs.Remove(gone);
            _balanced.Remove(gone);
        }
        foreach (var session in sessions)
        {
            if (_sessions.TryGetValue(session.Key, out var known) && known == session) continue;
            _sessions[session.Key] = session;
            Apply(session);
        }
    }

    /// <summary>Neemt over wat er buiten de mixer om is veranderd, bijvoorbeeld met de volumetoetsen.</summary>
    public void SyncEndpoint(Endpoint endpoint, EndpointState? state)
    {
        if (state is not { } s)
        {
            _endpoints.Remove(endpoint);
            return;
        }
        _endpoints[endpoint] = s;
        if (endpoint != Endpoint.Master) return;

        var switched = _outputId is not null && _outputId != s.Id;
        _outputId = s.Id;
        if (switched) MoveToNewOutput();
    }

    /// <summary>Na het wisselen van uitvoer krijgt het nieuwe apparaat de stand van de schuif, zodat die blijft kloppen.</summary>
    private void MoveToNewOutput()
    {
        var master = Config.Controls.FirstOrDefault(c => c.Role == ControlRole.Volume && c.Targets.Any(t => t.Kind == TargetKind.Master));
        if (master?.Position is { } position) SetEndpointVolume(Endpoint.Master, position);
        _masterBalanced = false;
        ApplyMasterBalance();
    }

    public void SetPosition(int control, double position)
    {
        position = Math.Clamp(position, 0, 1);
        Config = Config.WithControl(control, c => c with { Position = position });
        if (Config.Controls[control].Role != ControlRole.Volume)
        {
            ApplyMasterBalance();
            foreach (var session in SessionsOf(control - MixerConfig.FaderCount)) ApplyBalance(session, control - MixerConfig.FaderCount);
            return;
        }
        foreach (var endpoint in EndpointsOf(control))
        {
            SetEndpointVolume(endpoint, position);
            // Windows vergeet de verhouding links/rechts als het volume op nul heeft gestaan.
            if (endpoint == Endpoint.Master) ApplyMasterBalance();
        }
        foreach (var session in SessionsOf(control)) _output.SetSessionVolume(session.Key, VolumeFor(position));
    }

    /// <summary>Zet alle draaiknoppen die de balans regelen in het midden.</summary>
    public void ResetBalance()
    {
        for (var i = 0; i < MixerConfig.ControlCount; i++)
            if (Config.Controls[i] is { Role: not ControlRole.Volume, Position: not null }) SetPosition(i, 0.5);
    }

    public void ToggleMute(int control)
    {
        if (Config.Controls[control].Role != ControlRole.Volume) return;
        var endpoints = EndpointsOf(control);
        var muted = !IsMuted(control);
        foreach (var endpoint in endpoints) SetEndpointMute(endpoint, muted);
        // Een kanaal met alleen het hoofdvolume of de microfoon volgt Windows en heeft geen eigen stand.
        if (Config.Controls[control].Targets.Count == endpoints.Count) return;
        _muted[control] = muted;
        ApplyMutes(forceControl: control);
    }

    public void ToggleSolo(int control)
    {
        if (Config.Controls[control].Role != ControlRole.Volume || !Config.Controls[control].Targets.Any(t => ToEndpoint(t.Kind) is null)) return;
        _solo[control] = !_solo[control];
        ApplyMutes();
    }

    public void ToggleEndpointMute(Endpoint endpoint)
    {
        if (_endpoints.TryGetValue(endpoint, out var state)) SetEndpointMute(endpoint, !state.Muted);
    }

    /// <summary>Koppelt iets aan een kanaal, of maakt het daar weer van los. Alles zit op hooguit één kanaal.</summary>
    public void ToggleTarget(int control, Target target)
    {
        var remove = Config.Controls[control].Targets.Contains(target);
        var controls = Config.Controls.Select((c, i) =>
        {
            var targets = c.Targets.Where(t => t != target);
            var chosen = i == control && !remove;
            return c with { Targets = [.. chosen ? targets.Append(target) : targets], Role = chosen ? ControlRole.Volume : c.Role };
        }).ToList();
        UpdateConfig(Config with { Controls = controls });
    }

    /// <summary>Haalt de demping weg die de mixer zelf heeft gezet, zodat er niets stil blijft na het afsluiten.</summary>
    public void Release()
    {
        foreach (var key in _mutedByUs) _output.SetSessionMute(key, false);
        _mutedByUs.Clear();
    }

    public MixerSnapshot Snapshot()
    {
        var owners = _sessions.Values.ToDictionary(s => s.Key, Owner);
        var active = owners.Values.OfType<int>().ToHashSet();
        var controls = Config.Controls.Select((c, i) =>
        {
            var endpoints = EndpointsOf(i);
            var live = endpoints.Count > 0 && _endpoints.TryGetValue(endpoints[0], out var state) ? state.Volume : (double?)null;
            return new ControlState(c.Label, c.Targets, live ?? c.Position ?? 1, live is not null || c.Position is not null,
                IsMuted(i), _solo[i], active.Contains(i) || live is not null, c.Role,
                _sessions.Values.FirstOrDefault(s => owners[s.Key] == i && s.Path is not null)?.Path);
        }).ToList();
        var apps = _sessions.Values.Where(s => !s.IsSystemSounds)
            .GroupBy(s => s.Exe)
            .Select(g => new RunningApp(g.Key, g.Any(s => _games.IsGame(s.Exe, s.Path)), g.Select(s => owners[s.Key]).FirstOrDefault(o => o is not null)))
            .OrderBy(a => a.Exe, StringComparer.Ordinal).ToList();
        return new MixerSnapshot(Config, controls, apps,
            _endpoints.TryGetValue(Endpoint.Master, out var master) && master.Muted,
            _endpoints.TryGetValue(Endpoint.Microphone, out var mic) && mic.Muted,
            _endpoints.TryGetValue(Endpoint.Master, out var output) ? output.Name : null);
    }

    /// <summary>Het niveau per kanaal: de hardste van alles wat eraan gekoppeld is.</summary>
    public float[] ReadLevels(Func<string, float> session, Func<Endpoint, float> endpoint)
    {
        var levels = new float[MixerConfig.ControlCount];
        for (var i = 0; i < levels.Length; i++)
            foreach (var e in EndpointsOf(i)) levels[i] = Math.Max(levels[i], endpoint(e));
        foreach (var s in _sessions.Values)
            if (Owner(s) is { } owner) levels[owner] = Math.Max(levels[owner], session(s.Key));
        return levels;
    }

    public float VolumeFor(double position) =>
        // Windows werkt met een lineaire factor; het oor niet. Kwadrateren maakt halverwege ook half zo hard.
        (float)(Config.Curve == VolumeCurve.Natural ? position * position : position);

    /// <summary>Het kanaal waar een stroom bij hoort. Een app die apart gekozen is gaat voor "Games", en dat gaat voor "Overige apps".</summary>
    private int? Owner(AudioSession session)
    {
        if (session.IsSystemSounds) return Find(t => t.Kind == TargetKind.SystemSounds);
        return Find(t => t.Kind == TargetKind.App && t.Exe == session.Exe)
            ?? (_games.IsGame(session.Exe, session.Path) ? Find(t => t.Kind == TargetKind.Games) : null)
            ?? Find(t => t.Kind == TargetKind.OtherApps);

        int? Find(Func<Target, bool> match)
        {
            for (var i = 0; i < Config.Controls.Count; i++)
                if (Config.Controls[i].Role == ControlRole.Volume && Config.Controls[i].Targets.Any(match)) return i;
            return null;
        }
    }

    private List<AudioSession> SessionsOf(int control) => [.. _sessions.Values.Where(s => Owner(s) == control)];

    private List<Endpoint> EndpointsOf(int control) =>
        Config.Controls[control].Role != ControlRole.Volume ? []
            : [.. Config.Controls[control].Targets.Select(t => ToEndpoint(t.Kind)).OfType<Endpoint>()];

    private bool IsMuted(int control)
    {
        var endpoints = EndpointsOf(control);
        return endpoints.Count > 0 && endpoints.Count == Config.Controls[control].Targets.Count
            ? endpoints.All(e => _endpoints.TryGetValue(e, out var s) && s.Muted)
            : _muted[control];
    }

    private void SetEndpointVolume(Endpoint endpoint, double volume)
    {
        _output.SetEndpointVolume(endpoint, (float)volume);
        if (_endpoints.TryGetValue(endpoint, out var state)) _endpoints[endpoint] = state with { Volume = (float)volume };
    }

    private void SetEndpointMute(Endpoint endpoint, bool muted)
    {
        _output.SetEndpointMute(endpoint, muted);
        if (_endpoints.TryGetValue(endpoint, out var state)) _endpoints[endpoint] = state with { Muted = muted };
    }

    private void ApplyAll()
    {
        foreach (var session in _sessions.Values) Apply(session);
    }

    private void Apply(AudioSession session)
    {
        var owner = Owner(session);
        // Zolang een schuif nooit bewogen is, blijft het volume zoals Windows het had.
        if (owner is { } o && Config.Controls[o].Position is { } position) _output.SetSessionVolume(session.Key, VolumeFor(position));
        ApplyMute(session, owner, force: false);
        ApplyBalance(session, owner);
    }

    private void ApplyBalance(AudioSession session, int? owner)
    {
        double? balance = null;
        if (owner is { } o and < MixerConfig.FaderCount && Config.Controls[o + MixerConfig.FaderCount] is { Role: ControlRole.ChannelBalance } knob)
            balance = BalanceFor(knob.Position);
        if (balance is { } b)
        {
            _balanced.Add(session.Key);
            _output.SetSessionBalance(session.Key, (float)b);
        }
        else if (_balanced.Remove(session.Key))
        {
            _output.SetSessionBalance(session.Key, 0);
        }
    }

    private void ApplyMasterBalance()
    {
        double? balance = null;
        for (var i = 0; i < MixerConfig.FaderCount && balance is null; i++)
        {
            var knob = Config.Controls[i + MixerConfig.FaderCount];
            if (knob.Role == ControlRole.MasterBalance || (knob.Role == ControlRole.ChannelBalance && EndpointsOf(i).Contains(Endpoint.Master)))
                balance = BalanceFor(knob.Position);
        }
        if (balance is null && !_masterBalanced) return;
        _masterBalanced = balance is not null;
        _output.SetMasterBalance((float)(balance ?? 0));
    }

    /// <summary>Zet een knopstand om naar -1..1, met een klein dood gebied zodat het midden te vinden is.</summary>
    private static double? BalanceFor(double? position) =>
        position is not { } p ? null : Math.Abs(p - 0.5) < 0.04 ? 0 : p * 2 - 1;

    private void ApplyMutes(int? forceControl = null)
    {
        foreach (var session in _sessions.Values)
        {
            var owner = Owner(session);
            ApplyMute(session, owner, force: owner is not null && owner == forceControl);
        }
    }

    /// <param name="force">Ook dempen opheffen dat de mixer niet zelf gezet heeft, omdat de gebruiker op de knop drukt.</param>
    private void ApplyMute(AudioSession session, int? owner, bool force)
    {
        var muted = owner is { } o && (_muted[o] || (_solo.Contains(true) && !_solo[o]));
        if (muted)
        {
            if (_mutedByUs.Add(session.Key) || force) _output.SetSessionMute(session.Key, true);
        }
        else if (_mutedByUs.Remove(session.Key) || force)
        {
            _output.SetSessionMute(session.Key, false);
        }
    }

    private static Endpoint? ToEndpoint(TargetKind kind) => kind switch
    {
        TargetKind.Master => Endpoint.Master,
        TargetKind.Microphone => Endpoint.Microphone,
        _ => null,
    };
}
