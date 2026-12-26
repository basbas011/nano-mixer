using System.Runtime.Versioning;
using NanoMixer.App.Midi;
using NanoMixer.App.Platform;
using NanoMixer.Core;
using Xunit;

namespace NanoMixer.Tests;

public sealed class ReconnectTests
{
    private static List<ConnectionAdvice> Ticks(ReconnectPolicy policy, int count, bool onUsb, bool connected) =>
        [.. Enumerable.Range(0, count).Select(_ => policy.Tick(onUsb, connected))];

    [Fact]
    public void Aansluiten_na_het_starten_geeft_precies_een_herstart()
    {
        var policy = new ReconnectPolicy(alreadyRestarted: false);
        Assert.All(Ticks(policy, 10, onUsb: false, connected: false), a => Assert.Equal(ConnectionAdvice.Wait, a));
        Assert.Single(Ticks(policy, 30, onUsb: true, connected: false), a => a == ConnectionAdvice.Restart);
    }

    [Fact]
    public void Na_een_herstart_die_niet_hielp_blijft_de_app_niet_herstarten()
    {
        var advice = Ticks(new ReconnectPolicy(alreadyRestarted: true), 30, onUsb: true, connected: false);
        Assert.DoesNotContain(ConnectionAdvice.Restart, advice);
        Assert.Equal(ConnectionAdvice.DriverProblem, advice[^1]);
    }

    [Fact]
    public void Verbindt_hij_gewoon_dan_is_er_geen_herstart()
    {
        var policy = new ReconnectPolicy(alreadyRestarted: false);
        Ticks(policy, 3, onUsb: true, connected: false);
        Assert.All(Ticks(policy, 30, onUsb: true, connected: true), a => Assert.Equal(ConnectionAdvice.Wait, a));
    }

    [Fact]
    public void Loskoppelen_wordt_gemerkt_en_opnieuw_aansluiten_mag_weer_herstarten()
    {
        var policy = new ReconnectPolicy(alreadyRestarted: true);
        policy.Tick(onUsb: true, connected: true);
        Assert.Equal(ConnectionAdvice.Unplugged, policy.Tick(onUsb: false, connected: true));
        Assert.Equal(ConnectionAdvice.Wait, policy.Tick(onUsb: false, connected: false));
        Assert.Contains(ConnectionAdvice.Restart, Ticks(policy, 10, onUsb: true, connected: false));
    }

    [Fact]
    public void Werkt_het_apparaat_zonder_dat_we_het_op_usb_herkennen_dan_blijven_we_eraf() =>
        Assert.All(Ticks(new ReconnectPolicy(false), 20, onUsb: false, connected: true), a => Assert.Equal(ConnectionAdvice.Wait, a));

    [Fact]
    [SupportedOSPlatform("windows")]
    public void Windows_geeft_de_schermen_met_hun_taakbalk()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Alleen op Windows");
        var primary = Monitors.Find(null);
        Assert.NotNull(primary);
        Assert.True(primary.IsPrimary);
        Assert.StartsWith(@"\\.\DISPLAY", primary.Name);
        Assert.Equal(primary, Monitors.Find(primary.Name));
        Assert.Equal(primary, Monitors.Find("een scherm dat er niet is"));
        Assert.InRange(primary.Taskbar!.Value.Height, 20, 100);
        Assert.Equal(primary.Bounds.Right, primary.Taskbar.Value.Right);
        Assert.NotNull(Monitors.UnderCursor(out _));
        Monitors.HasFullScreen(primary);
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void Windows_geeft_usb_en_midi_lijsten_zonder_fout()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Alleen op Windows");
        Assert.All(Usb.DeviceIds(), id => Assert.StartsWith(@"USB\", id, StringComparison.OrdinalIgnoreCase));
        Assert.False(Usb.HasNanoKontrol2());
        Assert.NotNull(NanoKontrolDevice.InputNames());
    }
}
