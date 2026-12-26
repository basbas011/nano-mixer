using NanoMixer.App.Platform;
using NanoMixer.Core;
using NAudio;
using NAudio.Midi;

namespace NanoMixer.App.Midi;

/// <summary>De verbinding met de nanoKONTROL2: zoekt hem op, verbindt opnieuw en stuurt de lampjes.</summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class NanoKontrolDevice(bool alreadyRestarted) : IController
{
    private static readonly string NotFound = Lang.T("nanoKONTROL2 not plugged in", "nanoKONTROL2 niet aangesloten");
    private static readonly string Busy = Lang.T("nanoKONTROL2 is in use; close Power Mixer or any other MIDI program", "nanoKONTROL2 is bezet; sluit Power Mixer of een ander MIDI-programma");
    private readonly ReconnectPolicy _policy = new(alreadyRestarted);
    private bool _busy;
    private string? _device;
    private readonly Lock _gate = new();
    private readonly Dictionary<int, bool> _leds = [];
    private MidiIn? _input;
    private MidiOut? _output;
    private byte[]? _originalScene;
    private bool _ledControl;
    private bool _sceneRequested;
    private volatile int _channel;
    private volatile bool _wrongMode;
    private string _problem = NotFound;

    public event Action<int, int>? ControlChanged;

    /// <summary>De app moet opnieuw starten voordat Windows het apparaat laat zien.</summary>
    public event Action? RestartNeeded;

    public ControllerStatus Status => _input is null ? new(false, _problem)
        : _wrongMode ? new(false, Lang.T("nanoKONTROL2 is in a DAW mode; switch it to CC (see README)", "nanoKONTROL2 staat in een DAW-stand; zet hem op CC (zie README)"))
        : new(true, _device is null ? Lang.T("nanoKONTROL2 connected", "nanoKONTROL2 verbonden") : Lang.T($"{_device} connected", $"{_device} verbonden"));

    public IReadOnlyList<string> Devices { get; private set; } = [];

    public void SetDevice(string? name)
    {
        if (_device == name) return;
        _device = name;
        Close();
    }

    public void Poll()
    {
        var onUsb = Usb.HasNanoKontrol2();
        var names = InputNames();
        Devices = [.. names.OfType<string>().Distinct()];
        var index = NanoKontrol2.FindInput(names, _device);
        if (_input is not null && index is null) Close();
        if (_input is null && index is { } found) Open(found, names[found]!);

        switch (_policy.Tick(onUsb, _input is not null))
        {
            case ConnectionAdvice.Unplugged:
                Close();
                _problem = NotFound;
                break;
            case ConnectionAdvice.Restart:
                Log.Write($"nanoKONTROL2 is on USB but cannot be opened; restarting. {DescribePorts()}");
                _problem = Lang.T("nanoKONTROL2 plugged in; restarting the mixer to connect", "nanoKONTROL2 aangesloten; de mixer start opnieuw om hem te verbinden");
                RestartNeeded?.Invoke();
                break;
            case ConnectionAdvice.DriverProblem:
                Log.Write($"nanoKONTROL2 is on USB but cannot be opened, even after a restart. {DescribePorts()}");
                _problem = _busy ? Busy : Lang.T("nanoKONTROL2 is on USB, but Windows offers no MIDI port (see README, Korg driver)", "nanoKONTROL2 zit in USB, maar Windows geeft geen MIDI-poort (zie README, Korg-driver)");
                break;
            case ConnectionAdvice.Wait when _input is null:
                _problem = onUsb ? Lang.T("nanoKONTROL2 plugged in; connecting…", "nanoKONTROL2 aangesloten; verbinden…") : NotFound;
                break;
        }
    }

    public void Reconnect()
    {
        Close();
        Poll();
    }

    private void Open(int index, string name)
    {
        MidiIn? input = null;
        try
        {
            input = new MidiIn(index);
            input.MessageReceived += OnMessage;
            input.SysexMessageReceived += OnSysex;
            input.Start();
            _input = input;
            _wrongMode = _busy = false;
        }
        catch (MmException e)
        {
            input?.Dispose();
            _busy = true;
            Log.Error(e);
            return;
        }

        try
        {
            if (NanoKontrol2.FindOutput(OutputNames(), name) is { } output) _output = new MidiOut(output);
        }
        catch (MmException e)
        {
            // Zonder uitgang werken alleen de lampjes niet.
            Log.Error(e);
        }
    }

    private void OnMessage(object? sender, MidiInMessageEventArgs e)
    {
        var status = e.RawMessage & 0xFF;
        switch (status & 0xF0)
        {
            case 0xB0:
                _channel = status & 0x0F;
                ControlChanged?.Invoke((e.RawMessage >> 8) & 0x7F, (e.RawMessage >> 16) & 0x7F);
                break;
            case 0x90 or 0xE0:
                // In een DAW-stand sturen de knoppen noten en de schuiven pitchbend.
                _wrongMode = true;
                break;
        }
    }

    public void SetLedControl(bool enabled)
    {
        lock (_gate)
        {
            _ledControl = enabled;
            if (enabled && !_sceneRequested && _output is not null)
            {
                _sceneRequested = true;
                Send(NanoKontrol2.SceneDumpRequest(_channel));
            }
            else if (!enabled)
            {
                RestoreScene();
            }
        }
    }

    private void OnSysex(object? sender, MidiInSysexMessageEventArgs e)
    {
        // Niet vanuit de MIDI-callback terugsturen: dat kan het stuurprogramma laten vastlopen.
        var message = e.SysexBytes;
        ThreadPool.QueueUserWorkItem(_ =>
        {
            lock (_gate)
            {
                if (!_ledControl || _output is null || _originalScene is not null) return;
                if (NanoKontrol2.WithLedMode(message, external: true) is not { } scene) return;
                _originalScene = message;
                Send(scene);
                _leds.Clear();
            }
        });
    }

    public void SetLed(int cc, bool on)
    {
        lock (_gate)
        {
            if (_output is null || (_leds.TryGetValue(cc, out var current) && current == on)) return;
            _leds[cc] = on;
            TrySend(o => o.Send(0xB0 | _channel | (cc << 8) | ((on ? 127 : 0) << 16)));
        }
    }

    private void RestoreScene()
    {
        if (_originalScene is not null) Send(_originalScene);
        _originalScene = null;
        _sceneRequested = false;
    }

    private void Send(byte[] sysex) => TrySend(o => o.SendBuffer(sysex));

    private void TrySend(Action<MidiOut> send)
    {
        if (_output is null) return;
        try
        {
            send(_output);
        }
        catch (MmException e)
        {
            Log.Error(e);
        }
    }

    private void Close()
    {
        lock (_gate)
        {
            foreach (var cc in _leds.Where(l => l.Value).Select(l => l.Key).ToList()) SetLed(cc, false);
            RestoreScene();
            _leds.Clear();
            _output?.Dispose();
            _output = null;
        }
        // Buiten het slot: afsluiten wacht op een lopende callback.
        _input?.Dispose();
        _input = null;
    }

    private static string DescribePorts() => "MIDI inputs: " + string.Join(", ", InputNames().Select(n => n ?? "(unreadable)"));

    /// <summary>De namen op volgorde van apparaatnummer; null als een apparaat net is losgekoppeld.</summary>
    internal static List<string?> InputNames() => Names(MidiIn.NumberOfDevices, i => MidiIn.DeviceInfo(i).ProductName);

    private static List<string?> OutputNames() => Names(MidiOut.NumberOfDevices, i => MidiOut.DeviceInfo(i).ProductName);

    private static List<string?> Names(int count, Func<int, string> name)
    {
        var names = new List<string?>();
        for (var i = 0; i < count; i++)
        {
            try
            {
                names.Add(name(i));
            }
            catch (MmException)
            {
                names.Add(null);
            }
        }
        return names;
    }

    public void Dispose() => Close();
}
