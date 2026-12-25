using NanoMixer.Core;
using Xunit;

namespace NanoMixer.Tests;

public sealed class EngineTests
{
    private const int Master = 0, Games = 1, Chrome = 2, Spotify = 3, Discord = 4, System = 5, Other = 6, Empty = 7;

    private static readonly AudioSession ChromeTab = new("c1", "chrome.exe", @"C:\Program Files\Google\Chrome\Application\chrome.exe");
    private static readonly AudioSession SpotifyApp = new("s1", "spotify.exe", @"C:\Users\x\AppData\Roaming\Spotify\Spotify.exe");
    private static readonly AudioSession Game = new("g1", "rocketleague.exe", @"D:\Steam\steamapps\common\rocketleague\Binaries\Win64\RocketLeague.exe");
    private static readonly AudioSession Unknown = new("u1", "foobar2000.exe", @"C:\Program Files\foobar2000\foobar2000.exe");

    private readonly FakeOutput _out = new();
    private readonly MixerEngine _engine;

    public EngineTests() => _engine = new MixerEngine(_out, new MixerConfig { Curve = VolumeCurve.Linear });

    [Fact]
    public void Nieuwe_app_krijgt_het_volume_van_zijn_schuif()
    {
        _engine.SetPosition(Chrome, 0.4);
        _engine.SetSessions([ChromeTab]);
        Assert.Equal(0.4f, _out.Volume["c1"], 3);
    }

    [Fact]
    public void Zolang_een_schuif_niet_bewogen_is_blijft_het_volume_met_rust()
    {
        _engine.SetSessions([ChromeTab, SpotifyApp, Game, Unknown]);
        Assert.Empty(_out.Volume);
        Assert.Empty(_out.Mute);
        Assert.Empty(_out.Balance);
    }

    [Fact]
    public void Schuif_regelt_alleen_zijn_eigen_apps()
    {
        _engine.SetSessions([ChromeTab, SpotifyApp, Game, Unknown]);
        _engine.SetPosition(Games, 0.5);
        _engine.SetPosition(Other, 0.2);
        Assert.Equal(["g1", "u1"], _out.Volume.Keys.Order());
    }

    [Fact]
    public void Los_gekozen_game_gaat_voor_de_schuif_games()
    {
        _engine.SetSessions([Game]);
        _engine.ToggleTarget(Empty, Target.App("RocketLeague.exe"));
        Assert.Equal(Empty, _engine.Snapshot().Apps.Single().Control);
    }

    [Fact]
    public void App_zit_op_hooguit_een_schuif()
    {
        _engine.ToggleTarget(Empty, Target.App("chrome.exe"));
        Assert.Empty(_engine.Config.Controls[Chrome].Targets);
        Assert.Single(_engine.Config.Controls[Empty].Targets);
        _engine.ToggleTarget(Empty, Target.App("chrome.exe"));
        Assert.Empty(_engine.Config.Controls[Empty].Targets);
    }

    [Fact]
    public void Dempen_en_weer_aan()
    {
        _engine.SetSessions([ChromeTab]);
        _engine.ToggleMute(Chrome);
        Assert.True(_out.Mute["c1"]);
        _engine.ToggleMute(Chrome);
        Assert.False(_out.Mute["c1"]);
    }

    [Fact]
    public void Solo_dempt_de_andere_schuiven_en_herstelt_ze()
    {
        _engine.SetSessions([ChromeTab, SpotifyApp]);
        _engine.ToggleMute(Spotify);
        _engine.ToggleSolo(Chrome);
        Assert.False(_out.Mute.GetValueOrDefault("c1"));
        _engine.ToggleSolo(Chrome);
        Assert.True(_out.Mute["s1"]);
        _engine.ToggleMute(Spotify);
        Assert.False(_out.Mute["s1"]);
    }

    [Fact]
    public void Loskoppelen_van_een_gedempte_schuif_laat_niets_stil_achter()
    {
        _engine.UpdateConfig(_engine.Config.WithControl(Other, c => c with { Targets = [] }));
        _engine.SetSessions([ChromeTab]);
        _engine.ToggleMute(Chrome);
        _engine.ToggleTarget(Chrome, Target.App("chrome.exe"));
        Assert.False(_out.Mute["c1"]);
    }

    [Fact]
    public void Afsluiten_haalt_eigen_demping_weg()
    {
        _engine.SetSessions([ChromeTab, SpotifyApp]);
        _engine.ToggleMute(Chrome);
        _engine.Release();
        Assert.False(_out.Mute["c1"]);
        Assert.False(_out.Mute.ContainsKey("s1"));
    }

    [Fact]
    public void Wisselen_van_uitvoer_neemt_de_stand_van_de_schuif_mee()
    {
        _engine.SyncEndpoint(Endpoint.Master, new EndpointState(0.9f, false, "koptelefoon", "Koptelefoon"));
        Assert.Empty(_out.Endpoints);
        _engine.SetPosition(Master, 0.3);
        _out.Endpoints.Clear();

        _engine.SyncEndpoint(Endpoint.Master, new EndpointState(1f, false, "speakers", "Luidsprekers"));
        Assert.Equal(0.3f, _out.Endpoints[Endpoint.Master], 3);
        Assert.Equal("Luidsprekers", _engine.Snapshot().OutputName);
        Assert.Equal(0.3, _engine.Snapshot().Controls[Master].Position, 3);
    }

    [Fact]
    public void Volume_van_buitenaf_blijft_staan_zolang_de_uitvoer_gelijk_is()
    {
        _engine.SyncEndpoint(Endpoint.Master, new EndpointState(0.9f, false, "a"));
        _engine.SetPosition(Master, 0.3);
        _out.Endpoints.Clear();
        _engine.SyncEndpoint(Endpoint.Master, new EndpointState(0.6f, false, "a"));
        Assert.Empty(_out.Endpoints);
        Assert.Equal(0.6, _engine.Snapshot().Controls[Master].Position, 3);
    }

    [Fact]
    public void App_op_het_nieuwe_apparaat_krijgt_zijn_volume_en_balans()
    {
        _engine.SetPosition(Spotify, 0.5);
        _engine.SetPosition(Spotify + 8, 0);
        _engine.SetSessions([SpotifyApp]);
        _engine.SetSessions([SpotifyApp with { Key = "s-speakers" }]);
        Assert.Equal(0.5f, _out.Volume["s-speakers"], 3);
        Assert.Equal(-1f, _out.Balance["s-speakers"], 3);
    }

    [Fact]
    public void Draaiknop_regelt_balans_van_de_schuif_eronder()
    {
        _engine.SetSessions([ChromeTab, SpotifyApp]);
        _engine.SetPosition(Chrome + 8, 1);
        Assert.Equal(1f, _out.Balance["c1"]);
        Assert.False(_out.Balance.ContainsKey("s1"));
        _engine.SetPosition(Chrome + 8, 64 / 127.0);
        Assert.Equal(0f, _out.Balance["c1"]);
    }

    [Fact]
    public void Draaiknop_boven_hoofdvolume_of_op_balans_alles_regelt_al_het_geluid()
    {
        _engine.SetPosition(Master + 8, 0);
        Assert.Equal(-1f, _out.MasterBalance);
        _engine.UpdateConfig(new MixerConfig().WithControl(9, c => c with { Role = ControlRole.MasterBalance }));
        _engine.SetPosition(9, 1);
        Assert.Equal(1f, _out.MasterBalance);
    }

    [Fact]
    public void Draaiknop_kan_ook_het_volume_van_een_app_regelen()
    {
        _engine.SetSessions([SpotifyApp]);
        _engine.SetPosition(Spotify + 8, 0);
        _engine.ToggleTarget(15, Target.App("spotify.exe"));
        Assert.Equal(ControlRole.Volume, _engine.Config.Controls[15].Role);
        Assert.Equal(0f, _out.Balance["s1"]);
        _engine.SetPosition(15, 0.25);
        Assert.Equal(0.25f, _out.Volume["s1"], 3);
    }

    [Fact]
    public void Hoofdvolume_dempen_volgt_windows()
    {
        _engine.SyncEndpoint(Endpoint.Master, new EndpointState(0.5f, true, "a"));
        Assert.True(_engine.Snapshot().Controls[Master].Muted);
        _engine.ToggleMute(Master);
        Assert.False(_engine.Snapshot().Controls[Master].Muted);
    }

    [Fact]
    public void Windows_geluiden_hebben_een_eigen_schuif()
    {
        _engine.SetSessions([new AudioSession("sys", "", null, IsSystemSounds: true)]);
        _engine.SetPosition(System, 0.1);
        Assert.Equal(0.1f, _out.Volume["sys"], 3);
    }
}

internal sealed class FakeOutput : IAudioOutput
{
    public Dictionary<string, float> Volume { get; } = [];
    public Dictionary<string, bool> Mute { get; } = [];
    public Dictionary<string, float> Balance { get; } = [];
    public Dictionary<Endpoint, float> Endpoints { get; } = [];
    public float? MasterBalance { get; private set; }

    public void SetSessionVolume(string key, float volume) => Volume[key] = volume;
    public void SetSessionMute(string key, bool muted) => Mute[key] = muted;
    public void SetSessionBalance(string key, float balance) => Balance[key] = balance;
    public void SetEndpointVolume(Endpoint endpoint, float volume) => Endpoints[endpoint] = volume;
    public void SetEndpointMute(Endpoint endpoint, bool muted) { }
    public void SetMasterBalance(float balance) => MasterBalance = balance;
}
