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
        for (var value = 0; value <= 127; value++)
        {
            _controller.Send(0, value);
            Thread.Sleep(1);
        }

        // Elke stand apart zou 128 x 20 ms duren.
        Assert.True(SpinWait.SpinUntil(() => _audio.Volumes.LastOrDefault() == 1f, 500));
        Assert.InRange(_audio.Volumes.Count, 1, 60);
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
        public float ReadLevel(Endpoint endpoint) => 0;
        public EndpointState? ReadEndpoint(Endpoint endpoint) => null;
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
