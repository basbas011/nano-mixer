using NanoMixer.App.Audio;
using NanoMixer.Core;
using Xunit;

namespace NanoMixer.Tests;

public sealed class CoreTests
{
    [Theory]
    [InlineData(@"D:\SteamLibrary\steamapps\common\Hades\Hades.exe", true)]
    [InlineData(@"C:\Program Files\Epic Games\Fortnite\FortniteGame\Binaries\Win64\FortniteClient-Win64-Shipping.exe", true)]
    [InlineData(@"C:\XboxGames\Halo Infinite\Content\HaloInfinite.exe", true)]
    [InlineData(@"C:\Program Files (x86)\Steam\steam.exe", false)]
    [InlineData(@"C:\Program Files (x86)\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe", false)]
    [InlineData(@"D:\SteamLibrary\steamapps\common\wallpaper_engine\wallpaper64.exe", false)]
    [InlineData(@"C:\Program Files\Google\Chrome\Application\chrome.exe", false)]
    public void Games_worden_herkend_aan_hun_map(string path, bool game) =>
        Assert.Equal(game, new GameDetector(new MixerConfig()).IsGame(AppNames.Normalize(path), path));

    [Fact]
    public void Eigen_keuze_en_mappen_en_gamelijst_van_windows_tellen_mee()
    {
        var config = new MixerConfig { GameExes = ["emulator.exe"], NotGameExes = ["hades.exe"], GameFolders = [@"E:\Spellen\"] };
        var detector = new GameDetector(config, [@"C:\Oud\doom.exe"]);
        Assert.True(detector.IsGame("emulator.exe", null));
        Assert.False(detector.IsGame("hades.exe", @"D:\steamapps\common\Hades\Hades.exe"));
        Assert.True(detector.IsGame("quake.exe", @"e:\spellen\quake\quake.exe"));
        Assert.False(detector.IsGame("quake.exe", @"e:\spellen2\quake.exe"));
        Assert.True(detector.IsGame("doom.exe", @"c:\oud\DOOM.exe"));
    }

    [Fact]
    public void Instellingen_overleven_opslaan_en_laden()
    {
        var config = new MixerConfig { GameFolders = [@"E:\Spellen"], ShowMiniBar = false, SwitchOutputs = [] }
            .WithControl(9, _ => new ControlConfig([Target.App("vlc.exe")], 0.25));
        Assert.Equal(ConfigStore.Serialize(config), ConfigStore.Serialize(ConfigStore.Deserialize(ConfigStore.Serialize(config))));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"controls":[null,{"targets":null,"position":7}],"buttons":{"48":{"kind":"MuteChannel","channel":99}},"gameExes":null}""")]
    public void Half_kapotte_instellingen_worden_hersteld(string json)
    {
        var config = ConfigStore.Deserialize(json);
        Assert.Equal(MixerConfig.ControlCount, config.Controls.Count);
        Assert.All(config.Buttons.Values, b => Assert.InRange(b.Channel, 0, 7));
    }

    [Fact]
    public void Oude_instellingen_krijgen_de_nieuwe_knoppen_maar_eigen_keuzes_blijven()
    {
        var old = ConfigStore.Deserialize("""{"buttons":{"46":{"kind":"MuteMaster"}}}""");
        Assert.Equal(ButtonActionKind.SwitchOutput, old.Buttons[NanoKontrol2.Cycle].Kind);
        Assert.Equal(ButtonActionKind.ResetBalance, old.Buttons[NanoKontrol2.MarkerSet].Kind);
        var own = ConfigStore.Deserialize("""{"switchOutputs":[],"buttons":{"46":{"kind":"MuteMaster"}}}""");
        Assert.Equal(ButtonActionKind.MuteMaster, own.Buttons[NanoKontrol2.Cycle].Kind);
        Assert.Equal(ButtonActionKind.MediaNext, ConfigStore.Deserialize("""{"buttons":{"46":{"kind":"MediaNext"}}}""").Buttons[NanoKontrol2.Cycle].Kind);
    }

    [Theory]
    [InlineData("a", "", "b")]
    [InlineData("c", "", "a")]
    [InlineData("a", "a,c", "c")]
    [InlineData("b", "a,c", "a")]
    [InlineData("a", "a", "b")]
    [InlineData("a", "weg", "b")]
    public void Wisselen_gaat_de_gekozen_uitvoer_langs(string current, string chosen, string next) =>
        Assert.Equal(next, OutputSwitch.Next(["a", "b", "c"], chosen.Split(',', StringSplitOptions.RemoveEmptyEntries), current));

    [Fact]
    public void Met_een_uitvoer_valt_er_niets_te_wisselen() => Assert.Null(OutputSwitch.Next(["a"], [], "a"));

    [Fact]
    public void Lampstand_verandert_precies_een_byte()
    {
        var dump = new byte[402];
        new byte[] { 0xF0, 0x42, 0x40, 0x00, 0x01, 0x13, 0x00, 0x7F, 0x7F, 0x02, 0x03, 0x05, 0x40 }.CopyTo(dump, 0);
        dump[^1] = 0xF7;
        var changed = NanoKontrol2.WithLedMode(dump, external: true)!;
        Assert.Equal([16], Enumerable.Range(0, dump.Length).Where(i => dump[i] != changed[i]));
        Assert.Null(NanoKontrol2.WithLedMode(dump.AsSpan(0, 100), external: true));
    }

    [Fact]
    public void Midi_apparaat_wordt_op_naam_gevonden_of_zelf_gekozen()
    {
        string?[] inputs = ["loopMIDI Port", null, "nanoKONTROL2 1 SLIDER/KNOB"];
        Assert.Equal(2, NanoKontrol2.FindInput(inputs, null));
        Assert.Equal(0, NanoKontrol2.FindInput(inputs, "loopMIDI Port"));
        Assert.Null(NanoKontrol2.FindInput(inputs, "weg"));
        Assert.Equal(1, NanoKontrol2.FindOutput(["Microsoft GS Wavetable Synth", "nanoKONTROL2 1 CTRL"], inputs[2]!));
        Assert.Null(NanoKontrol2.FindOutput(["Microsoft GS Wavetable Synth"], "loopMIDI Port"));
    }

    [Fact]
    public void NAudio_heeft_nog_het_veld_voor_balans_per_app() => Assert.NotNull(SessionBalance.SessionField);

    [Theory]
    [InlineData(0f, 1f, 1f)]
    [InlineData(-1f, 1f, 0f)]
    [InlineData(0.5f, 0.5f, 1f)]
    public void Balans_verdeelt_links_en_rechts(float balance, float left, float right) =>
        Assert.Equal((left, right), SessionBalance.Factors(balance));
}
