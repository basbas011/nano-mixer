using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using NanoMixer.App;
using NanoMixer.App.Ui;
using NanoMixer.Core;
using Xunit;

namespace NanoMixer.Tests;

/// <summary>Opent de echte vensters zonder scherm. Met NANOMIXER_SHOTS=map worden er ook afbeeldingen van bewaard.</summary>
public sealed class UiTests
{
    private static readonly Lazy<HeadlessUnitTestSession> Session = new(() => HeadlessUnitTestSession.StartNew(typeof(TestApp)));

    [Fact]
    public Task Hoofdvenster() => Run(mixer => new MainWindow(mixer), "hoofdvenster");

    [Fact]
    public Task Hoofdvenster_klein() => Run(mixer => new MainWindow(mixer) { Width = 960, Height = 600 }, "klein");

    [Fact]
    public Task Schuif_koppelen() => Run(mixer => new AssignWindow(mixer, 2), "schuif");

    [Fact]
    public Task Draaiknop_koppelen() => Run(mixer => new AssignWindow(mixer, 11), "draaiknop");

    [Fact]
    public Task Instellingen() => Run(mixer => new SettingsWindow(mixer), "instellingen");

    [Fact]
    public Task Minibalk() => Run(mixer => new MiniBar(mixer, () => { }), "minibalk");

    [Fact]
    public void Geluidsmeter_is_even_rood_bij_de_limiet_en_zakt_rustig()
    {
        var meter = new LevelMeter();
        meter.Show(0.5f);
        Assert.InRange(meter.Length, 0.85, 0.9);
        Assert.False(meter.AtLimit);
        meter.Show(1);
        Assert.True(meter.AtLimit);
        meter.Show(0);
        Assert.True(meter.AtLimit);
        Assert.InRange(meter.Length, 0.9, 0.99);
        for (var i = 0; i < 30; i++) meter.Show(0);
        Assert.False(meter.AtLimit);
        Assert.Equal(0, meter.Length, 3);
    }

    private static Task Run(Func<IMixer, Window> create, string name) => Session.Value.Dispatch(() =>
    {
        var before = Lang.Dutch;
        try
        {
            Lang.Dutch = false;
            Shoot(create, name);
            Lang.Dutch = true;
            Shoot(create, name + "-nl");
        }
        finally
        {
            Lang.Dutch = before;
        }
    }, TestContext.Current.CancellationToken);

    private static void Shoot(Func<IMixer, Window> create, string name)
    {
        var mixer = new FakeMixer();
        var window = create(mixer);
        window.Show();
        mixer.Do(e => e.SetPosition(3, 0.6));
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("NANOMIXER_SHOTS") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            frame.Save(Path.Combine(folder, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }
        window.Close();
    }
}

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App.App>()
        .UseSkia().UseHarfBuzz().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

internal sealed class FakeMixer : IMixer
{
    private readonly MixerEngine _engine = new(new FakeOutput(), new MixerConfig());

    public FakeMixer()
    {
        _engine.SyncEndpoint(Endpoint.Master, new EndpointState(0.72f, false, "a", "Headphones"));
        _engine.SyncEndpoint(Endpoint.Microphone, new EndpointState(1f, false, "m", "Microphone"));
        _engine.SetSessions(
        [
            new("1", "chrome.exe", null), new("2", "spotify.exe", null), new("3", "discord.exe", null),
            new("4", "rocketleague.exe", @"D:\steamapps\common\rocketleague\RocketLeague.exe"),
        ]);
        double[] positions = [0.72, 0.85, 0.48, 0.6, 0.78, 0.2, 0.65];
        for (var i = 0; i < positions.Length; i++) _engine.SetPosition(i, positions[i]);
        _engine.SetPosition(10, 0.25);
        _engine.ToggleMute(5);
        Snapshot = _engine.Snapshot();
    }

    public MixerSnapshot Snapshot { get; private set; }
    public ControllerStatus Controller => new(true, Lang.T("nanoKONTROL2 connected", "nanoKONTROL2 verbonden"));
    public IReadOnlyList<string> MidiDevices => ["nanoKONTROL2 1 SLIDER/KNOB", "loopMIDI Port"];
    public IReadOnlyList<float> Levels { get; } = [.. Enumerable.Range(0, 16).Select(i => i == 3 ? 1f : 0.5f / (i + 1))];
    public float MicrophoneLevel => 0.1f;
    public IReadOnlyList<OutputDevice> Outputs { get; } = [new("a", "Headphones"), new("b", "Speakers")];
    public event Action? Changed;
    public event Action? LevelsChanged;

    public void Do(Action<MixerEngine> action)
    {
        action(_engine);
        Snapshot = _engine.Snapshot();
        Changed?.Invoke();
        LevelsChanged?.Invoke();
    }

    public void Move(int control, double position) => Do(e => e.SetPosition(control, position));
    public void Press(ButtonActionKind kind) { }
    public void Reconnect() { }
    public void ShowMicrophone(bool visible) { }
}
