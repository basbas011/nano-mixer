using System.Collections.Concurrent;
using System.Diagnostics;
using NanoMixer.Core;

namespace NanoMixer.App;

public sealed record ControllerStatus(bool Connected, string Text);

/// <summary>Wat de vensters van de mixer nodig hebben.</summary>
public interface IMixer
{
    MixerSnapshot Snapshot { get; }
    ControllerStatus Controller { get; }

    /// <summary>De MIDI-ingangen die Windows nu meldt.</summary>
    IReadOnlyList<string> MidiDevices { get; }

    /// <summary>Hoe hard elk kanaal nu klinkt, na het volume; 1 is de limiet.</summary>
    IReadOnlyList<float> Levels { get; }

    float MicrophoneLevel { get; }

    /// <summary>De uitvoerapparaten die nu aanstaan.</summary>
    IReadOnlyList<OutputDevice> Outputs { get; }

    /// <summary>Wordt vanaf een achtergrondthread aangeroepen.</summary>
    event Action? Changed;

    /// <summary>Zolang hier iemand naar luistert worden de geluidsmeters bijgehouden. Komt van een achtergrondthread.</summary>
    event Action? LevelsChanged;

    void Do(Action<MixerEngine> action);

    /// <summary>Beweegt een schuif of draaiknop. Loopt Windows achter, dan telt alleen de laatste stand.</summary>
    void Move(int control, double position);
    void Press(ButtonActionKind kind);

    /// <summary>Er is een venster in beeld dat de microfoonmeter altijd laat zien.</summary>
    void ShowMicrophone(bool visible);
    void Reconnect();
}

public interface IAudioSystem : IAudioOutput, IDisposable
{
    IReadOnlyList<AudioSession> ReadSessions();
    EndpointState? ReadEndpoint(Endpoint endpoint);

    /// <summary>Het hardste punt sinds de vorige keer, zoals het klinkt na het volume; 1 is de limiet.</summary>
    float ReadLevel(string key);
    float ReadLevel(Endpoint endpoint);

    IReadOnlyList<OutputDevice> Outputs { get; }
    void SetDefaultOutput(string id);

    /// <summary>Houdt de microfoon open zodat er iets te meten valt.</summary>
    void ListenToMicrophone(bool on);
}

public interface IController : IDisposable
{
    ControllerStatus Status { get; }
    IReadOnlyList<string> Devices { get; }

    /// <summary>Wordt vanaf de MIDI-thread aangeroepen met controllernummer en waarde (0-127).</summary>
    event Action<int, int>? ControlChanged;

    void Poll();
    void Reconnect();
    void SetLedControl(bool enabled);

    /// <param name="name">Een naam uit <see cref="Devices"/>, of null om zelf te zoeken.</param>
    void SetDevice(string? name);
    void SetLed(int cc, bool on);
}

public interface IDesktop
{
    string? FocusedExe();
    IReadOnlyList<string> WindowsGames();
    void MediaKey(ButtonActionKind kind);
}

/// <summary>
/// Verbindt de regels van de mixer met geluid, MIDI en Windows. Alles draait op één eigen thread,
/// zodat de COM-objecten van Windows en de toestand van de mixer nooit door elkaar lopen.
/// </summary>
public sealed class MixerHost : IMixer, IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(15);
    private static readonly TimeSpan MeterInterval = TimeSpan.FromMilliseconds(40);
    private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(2);
    private const int GameListEveryTicks = 30;

    // Het verversen kan op sommige pc's lang duren. Tijdens het schuiven wachten we daar dus mee, maar niet eindeloos.
    private static readonly TimeSpan QuietAfterMove = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan MaxPostpone = TimeSpan.FromSeconds(5);
    private const int SlowMilliseconds = 50;

    private readonly BlockingCollection<Action> _queue = [];
    private readonly Func<IAudioSystem> _createAudio;
    private readonly IController _controller;
    private readonly IDesktop _desktop;
    private readonly string _configPath;
    private readonly Thread _thread;
    private readonly Lock _movesGate = new();
    private readonly Dictionary<int, double> _moves = [];
    private long _lastMove;
    private readonly Dictionary<string, long> _slowest = [];
    private volatile MixerSnapshot _snapshot;
    private volatile ControllerStatus _status;
    private volatile IReadOnlyList<string> _midiDevices = [];
    private volatile IReadOnlyList<float> _levels = new float[MixerConfig.ControlCount];
    private volatile IReadOnlyList<OutputDevice> _outputs = [];
    private volatile float _microphoneLevel;
    private volatile bool _microphoneVisible;
    private bool _refreshNow;
    private MixerConfig _saved;
    private DateTime _dirtySince = DateTime.MaxValue;

    public MixerHost(Func<IAudioSystem> createAudio, IController controller, IDesktop desktop, string configPath)
    {
        _createAudio = createAudio;
        _controller = controller;
        _desktop = desktop;
        _configPath = configPath;
        _saved = ConfigStore.Load(configPath);
        _snapshot = new MixerEngine(new NullOutput(), _saved).Snapshot();
        _status = controller.Status;
        _thread = new Thread(Run) { Name = "Mixer", IsBackground = true };
        _thread.Start();
    }

    public MixerSnapshot Snapshot => _snapshot;
    public ControllerStatus Controller => _status;
    public IReadOnlyList<string> MidiDevices => _midiDevices;
    public IReadOnlyList<float> Levels => _levels;
    public float MicrophoneLevel => _microphoneLevel;
    public IReadOnlyList<OutputDevice> Outputs => _outputs;
    public event Action? Changed;
    public event Action? LevelsChanged;

    private MixerEngine Engine { get; set; } = null!;
    private IAudioSystem _audio = null!;

    public void Do(Action<MixerEngine> action) => Post(() => action(Engine));

    public void Move(int control, double position)
    {
        lock (_movesGate)
        {
            var waiting = _moves.Count > 0;
            _moves[control] = position;
            if (waiting) return;
        }
        Post(ApplyMoves);
    }

    private void ApplyMoves()
    {
        KeyValuePair<int, double>[] moves;
        lock (_movesGate)
        {
            moves = [.. _moves];
            _moves.Clear();
        }
        _lastMove = Stopwatch.GetTimestamp();
        Timed("moving faders", () =>
        {
            foreach (var (control, position) in moves) Engine.SetPosition(control, position);
        });
    }

    public void Press(ButtonActionKind kind) => Post(() => Press(new ButtonAction(kind)));

    public void ShowMicrophone(bool visible)
    {
        _microphoneVisible = visible;
        Post(() => _refreshNow = true);
    }

    public void Reconnect() => Post(_controller.Reconnect);

    private void Post(Action action)
    {
        try
        {
            _queue.Add(action);
        }
        catch (InvalidOperationException)
        {
            // De mixer sluit af; een late schuifbeweging mag dan verloren gaan.
        }
    }

    private void Run()
    {
        using var audio = _createAudio();
        Engine = new MixerEngine(audio, _saved);
        _audio = audio;
        _controller.ControlChanged += OnControlChange;

        var ticks = 0;
        var nextTick = Stopwatch.StartNew();
        var due = TimeSpan.Zero;
        var meterDue = TimeSpan.Zero;
        var publishDue = TimeSpan.Zero;
        var unpublished = true;
        while (!_queue.IsCompleted)
        {
            var wait = due - nextTick.Elapsed;
            if (wait <= TimeSpan.Zero) wait = QuietAfterMove - Stopwatch.GetElapsedTime(_lastMove);
            if (LevelsChanged is not null && meterDue - nextTick.Elapsed is var untilMeter && untilMeter < wait) wait = untilMeter;
            if (_queue.TryTake(out var action, wait > TimeSpan.Zero ? wait : TimeSpan.Zero))
            {
                Guard(action);
                unpublished = true;
            }
            if (_refreshNow) due = nextTick.Elapsed;
            if (nextTick.Elapsed >= due && (Stopwatch.GetElapsedTime(_lastMove) > QuietAfterMove || nextTick.Elapsed >= due + MaxPostpone || _refreshNow))
            {
                _refreshNow = false;
                if (ticks++ % GameListEveryTicks == 0) Guard(() => Engine.SetWindowsGames(_desktop.WindowsGames()));
                Guard(() => Timed("refreshing audio", () => Refresh(audio)));
                Guard(() => Timed("checking MIDI", _controller.Poll));
                due = nextTick.Elapsed + RefreshInterval;
                unpublished = true;
            }
            // Bij snel schuiven is de wachtrij zelden leeg; het scherm moet dan toch bijblijven.
            if (unpublished && (_queue.Count == 0 || nextTick.Elapsed >= publishDue))
            {
                Guard(Publish);
                unpublished = false;
                publishDue = nextTick.Elapsed + FrameInterval;
            }
            if (LevelsChanged is { } levelsChanged && nextTick.Elapsed >= meterDue)
            {
                Guard(() => Timed("reading levels", () =>
                {
                    _levels = Engine.ReadLevels(audio.ReadLevel, audio.ReadLevel);
                    _microphoneLevel = audio.ReadLevel(Endpoint.Microphone);
                }));
                levelsChanged();
                meterDue = nextTick.Elapsed + MeterInterval;
            }
            if (DateTime.UtcNow - _dirtySince > SaveDelay) Guard(Save);
        }
        Guard(Engine.Release);
        Guard(Save);
    }

    private void Refresh(IAudioSystem audio)
    {
        Engine.SetSessions(audio.ReadSessions());
        foreach (var endpoint in Enum.GetValues<Endpoint>()) Engine.SyncEndpoint(endpoint, audio.ReadEndpoint(endpoint));
        _outputs = audio.Outputs;
        // Alleen luisteren zolang de meter ergens te zien is.
        audio.ListenToMicrophone(Engine.Config.MicrophoneMeter && LevelsChanged is not null
            && (_microphoneVisible || Engine.Config.Controls.Any(c => c.Role == ControlRole.Volume && c.Targets.Any(t => t.Kind == TargetKind.Microphone))));
    }

    private void OnControlChange(int cc, int value)
    {
        if (NanoKontrol2.ControlIndex(cc) is { } control) Move(control, value / 127.0);
        else if (value > 0) Post(() =>
        {
            if (Engine.Config.Buttons.TryGetValue(cc, out var button)) Press(button);
        });
    }

    private void Press(ButtonAction button)
    {
        switch (button.Kind)
        {
            case ButtonActionKind.None: break;
            case ButtonActionKind.MuteChannel: Engine.ToggleMute(button.Channel); break;
            case ButtonActionKind.SoloChannel: Engine.ToggleSolo(button.Channel); break;
            case ButtonActionKind.MuteMaster: Engine.ToggleEndpointMute(Endpoint.Master); break;
            case ButtonActionKind.MuteMicrophone: Engine.ToggleEndpointMute(Endpoint.Microphone); break;
            case ButtonActionKind.ResetBalance: Engine.ResetBalance(); break;
            case ButtonActionKind.SwitchOutput: SwitchOutput(); break;
            case ButtonActionKind.AssignFocusedApp:
                if (_desktop.FocusedExe() is { } exe) Engine.ToggleTarget(button.Channel, Target.App(exe));
                break;
            default: _desktop.MediaKey(button.Kind); break;
        }
    }

    private void SwitchOutput()
    {
        var current = _audio.ReadEndpoint(Endpoint.Master)?.Id;
        if (OutputSwitch.Next([.. _audio.Outputs.Select(o => o.Id)], Engine.Config.SwitchOutputs ?? [], current) is not { } next) return;
        _audio.SetDefaultOutput(next);
        _refreshNow = true;
    }

    private void Publish()
    {
        var snapshot = Engine.Snapshot();
        _controller.SetDevice(snapshot.Config.MidiDevice);
        _controller.SetLedControl(snapshot.Config.ControlLeds);
        foreach (var (cc, button) in snapshot.Config.Buttons)
        {
            _controller.SetLed(cc, button.Kind switch
            {
                ButtonActionKind.MuteChannel => snapshot.Controls[button.Channel].Muted,
                ButtonActionKind.SoloChannel => snapshot.Controls[button.Channel].Solo,
                ButtonActionKind.AssignFocusedApp => snapshot.Controls[button.Channel].Active,
                ButtonActionKind.MuteMaster => snapshot.MasterMuted,
                ButtonActionKind.MuteMicrophone => snapshot.MicrophoneMuted,
                _ => false,
            });
        }
        if (!ReferenceEquals(snapshot.Config, _saved) && _dirtySince == DateTime.MaxValue) _dirtySince = DateTime.UtcNow;
        _snapshot = snapshot;
        _status = _controller.Status;
        _midiDevices = _controller.Devices;
        Changed?.Invoke();
    }

    private void Save()
    {
        _dirtySince = DateTime.MaxValue;
        if (ReferenceEquals(Engine.Config, _saved)) return;
        var config = Engine.Config;
        ConfigStore.Save(_configPath, config);
        _saved = config;
    }

    /// <summary>Schrijft op als iets traag is, zodat vertraging op een pc terug te vinden is.</summary>
    private void Timed(string name, Action action)
    {
        var start = Stopwatch.GetTimestamp();
        action();
        var elapsed = (long)Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (elapsed < SlowMilliseconds || elapsed < _slowest.GetValueOrDefault(name) * 2) return;
        _slowest[name] = elapsed;
        Log.Write($"Slow: {name} took {elapsed} ms");
    }

    private static void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            Log.Error(e);
        }
    }

    public void Dispose()
    {
        _queue.CompleteAdding();
        _thread.Join(TimeSpan.FromSeconds(3));
        _controller.Dispose();
    }

    private sealed class NullOutput : IAudioOutput
    {
        public void SetSessionVolume(string key, float volume) { }
        public void SetSessionMute(string key, bool muted) { }
        public void SetSessionBalance(string key, float balance) { }
        public void SetMasterBalance(float balance) { }
        public void SetEndpointVolume(Endpoint endpoint, float volume) { }
        public void SetEndpointMute(Endpoint endpoint, bool muted) { }
    }
}
