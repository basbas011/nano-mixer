using System.Collections.Concurrent;
using NanoMixer.App;
using NanoMixer.Core;
using Xunit;

namespace NanoMixer.Tests;

public sealed class MixerHostTests : IDisposable
{
    private const string Key = "chrome";
    private readonly string _folder = Directory.CreateTempSubdirectory("nanomixer").FullName;
    private readonly SlowAudio _audio = new();
    private readonly Controller _controller = new();
    private readonly MixerHost _host;

    public MixerHostTests()
    {
        var path = Path.Combine(_folder, "config.json");
        var config = new MixerConfig();
        ConfigStore.Save(path, config.WithControl(0, c => c with { Role = ControlRole.Volume, Targets = [Target.App("chrome.exe")] }));
        _host = new MixerHost(() => _audio, _controller, new Desktop(), path);
        Assert.True(SpinWait.SpinUntil(() => _host.Snapshot.Apps.Count == 1, 5000));
    }

    [Fact]
    public void Snel_schuiven_stapelt_niet_op_als_windows_traag_is()
    {
        for (var value = 0; value <= 127; value++) _controller.Send(0, value);

        // Elke stand apart zou 128 x 20 ms duren.
        Assert.True(SpinWait.SpinUntil(() => _audio.Volumes.LastOrDefault() == 1f, 500));
        Assert.InRange(_audio.Volumes.Count, 1, 10);
    }

    [Fact]
    public void Het_scherm_krijgt_tijdens_snel_schuiven_steeds_de_nieuwe_stand()
    {
        var shown = new HashSet<double>();
        _host.Changed += () => shown.Add(_host.Snapshot.Controls[0].Position);
        var stop = false;
        // Zonder pauze: er staat altijd alweer een nieuwe stand klaar.
        var moving = new Thread(() =>
        {
            for (var i = 0; !Volatile.Read(ref stop); i++) _controller.Send(0, i % 128);
        });
        moving.Start();
        Thread.Sleep(1000);
        var during = shown.Count;
        Volatile.Write(ref stop, true);
        moving.Join();
        Assert.True(during > 10, $"Maar {during} standen getoond");
    }

    [Fact]
    public void Verversen_wacht_tijdens_het_schuiven_en_gaat_daarna_door()
    {
        _controller.Send(0, 1);
        var before = _audio.Refreshes;
        for (var i = 0; i < 40; i++)
        {
            _controller.Send(0, i);
            Thread.Sleep(50);
        }
        Assert.InRange(_audio.Refreshes - before, 0, 1);
        Assert.True(SpinWait.SpinUntil(() => _audio.Refreshes > before + 1, 3000));
    }

    [Fact]
    public void Geluidsmeters_lopen_alleen_als_iemand_kijkt()
    {
        Thread.Sleep(200);
        Assert.Equal(0, _host.Levels[0]);
        var count = 0;
        void Count() => Interlocked.Increment(ref count);
        _host.LevelsChanged += Count;
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref count) >= 10, 3000));
        Assert.Equal(0.25f, _host.Levels[0]);
        _host.LevelsChanged -= Count;
    }

    [Fact]
    public void Cycle_wisselt_tussen_de_gekozen_uitvoer_en_laat_dat_meteen_zien()
    {
        _host.Do(e => e.UpdateConfig(e.Config with { SwitchOutputs = ["koptelefoon", "monitor"] }));
        _controller.Send(NanoKontrol2.Cycle, 127);
        Assert.True(SpinWait.SpinUntil(() => _host.Snapshot.OutputName == "monitor", 500));
        _controller.Send(NanoKontrol2.Cycle, 0);
        _controller.Send(NanoKontrol2.Cycle, 127);
        Assert.True(SpinWait.SpinUntil(() => _host.Snapshot.OutputName == "koptelefoon", 500));
    }

    [Fact]
    public void Microfoon_gaat_alleen_open_zolang_de_meter_te_zien_is()
    {
        void Nothing() { }
        Assert.False(_audio.Listening);
        _host.LevelsChanged += Nothing;
        _host.ShowMicrophone(true);
        Assert.True(SpinWait.SpinUntil(() => _audio.Listening, 1000));
        _host.LevelsChanged -= Nothing;
        _host.ShowMicrophone(false);
        Assert.True(SpinWait.SpinUntil(() => !_audio.Listening, 1000));
    }

    public void Dispose()
    {
        _host.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private sealed class SlowAudio : IAudioSystem
    {
        private int _refreshes;
        public ConcurrentQueue<float> Volumes { get; } = [];
        public int Refreshes => Volatile.Read(ref _refreshes);

        public IReadOnlyList<AudioSession> ReadSessions()
        {
            Interlocked.Increment(ref _refreshes);
            return [new AudioSession(Key, "chrome.exe", null)];
        }

        public void SetSessionVolume(string key, float volume)
        {
            Thread.Sleep(20);
            Volumes.Enqueue(volume);
        }

        public float ReadLevel(string key) => 0.25f;
        public IReadOnlyList<OutputDevice> Outputs => [new("koptelefoon", "Koptelefoon"), new("speakers", "Speakers"), new("monitor", "Monitor")];
        public string Default { get; private set; } = "koptelefoon";
        public void SetDefaultOutput(string id) => Default = id;
        public volatile bool Listening;
        public void ListenToMicrophone(bool on) => Listening = on;
        public float ReadLevel(Endpoint endpoint) => 0;
        public EndpointState? ReadEndpoint(Endpoint endpoint) => endpoint == Endpoint.Master ? new(1, false, Default, Default) : null;
        public void SetSessionMute(string key, bool muted) { }
        public void SetSessionBalance(string key, float balance) { }
        public void SetEndpointVolume(Endpoint endpoint, float volume) { }
        public void SetEndpointMute(Endpoint endpoint, bool muted) { }
        public void SetMasterBalance(float balance) { }
        public void Dispose() { }
    }

    private sealed class Controller : IController
    {
        public event Action<int, int>? ControlChanged;
        public ControllerStatus Status => new(true, "");
        public IReadOnlyList<string> Devices => [];
        public void Send(int cc, int value) => ControlChanged?.Invoke(cc, value);
        public void Poll() { }
        public void Reconnect() { }
        public void SetLedControl(bool enabled) { }
        public void SetDevice(string? name) { }
        public void SetLed(int cc, bool on) { }
        public void Dispose() { }
    }

    private sealed class Desktop : IDesktop
    {
        public string? FocusedExe() => null;
        public IReadOnlyList<string> WindowsGames() => [];
        public void MediaKey(ButtonActionKind kind) { }
    }
}
