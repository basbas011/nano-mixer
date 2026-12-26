using System.Runtime.Versioning;
using NanoMixer.App.Audio;
using NanoMixer.Core;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Xunit;

namespace NanoMixer.Tests;

/// <summary>Regelt een echte geluidsstroom van dit testproces. Verandert het hoofdvolume, dus alleen met NANOMIXER_AUDIO=1.</summary>
public sealed class WindowsAudioTests
{
    [Fact]
    [SupportedOSPlatform("windows")]
    public void Volume_dempen_en_balans_komen_echt_aan_in_windows()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("NANOMIXER_AUDIO") == "1", "Alleen op Windows met NANOMIXER_AUDIO=1");

        using var player = new WaveOut();
        player.Init(new SignalGenerator(48000, 2) { Type = SignalGeneratorType.Sin, Frequency = 440, Gain = 0.5 }.ToWaveProvider());
        player.Play();
        Thread.Sleep(500);

        using var audio = new WindowsAudio();
        var exe = AppNames.Normalize(Environment.ProcessPath!);
        var session = audio.ReadSessions().First(s => s.Exe == exe);
        Assert.NotNull(session.Path);
        CheckLevels(audio, session.Key);
        audio.SetSessionVolume(session.Key, 0.3f);
        audio.SetSessionMute(session.Key, true);
        audio.SetSessionBalance(session.Key, -0.5f);

        var master = audio.ReadEndpoint(Endpoint.Master);
        Assert.NotNull(master);
        Assert.NotEmpty(master.Value.Name);
        audio.SetEndpointVolume(Endpoint.Master, 0.5f);
        audio.SetMasterBalance(0.5f);
        Assert.Equal(session, audio.ReadSessions().First(s => s.Key == session.Key));

        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        var sessions = device.AudioSessionManager.Sessions;
        using var seen = Enumerable.Range(0, sessions.Count).Select(i => sessions[i]).First(s => s.GetProcessID == Environment.ProcessId);
        Assert.Equal(0.3f, seen.SimpleAudioVolume.Volume, 2);
        Assert.True(seen.SimpleAudioVolume.Mute);
        Assert.Equal((1f, 0.5f), SessionBalance.Get(seen));

        var volume = device.AudioEndpointVolume;
        Assert.Equal(0.5f, volume.MasterVolumeLevelScalar, 1);
        Assert.True(volume.Channels.Count < 2 || volume.Channels[0].VolumeLevelScalar < volume.Channels[1].VolumeLevelScalar);
        audio.SetSessionMute(session.Key, false);
        Assert.False(seen.SimpleAudioVolume.Mute);
        CheckSwitching(audio);
        CheckMicrophone(audio);
    }

    [SupportedOSPlatform("windows")]
    private static void CheckSwitching(WindowsAudio audio)
    {
        var original = audio.ReadEndpoint(Endpoint.Master)!.Value.Id;
        TestContext.Current.SendDiagnosticMessage("Uitvoer: " + string.Join(", ", audio.Outputs.Select(o => o.Name)));
        Assert.Contains(audio.Outputs, o => o.Id == original);
        foreach (var output in audio.Outputs.Where(o => o.Id != original).Append(audio.Outputs.First(o => o.Id == original)))
        {
            audio.SetDefaultOutput(output.Id);
            Assert.True(SpinWait.SpinUntil(() => audio.ReadEndpoint(Endpoint.Master)?.Id == output.Id, 3000), output.Name);
        }
    }

    /// <summary>De nep-geluidskaart geeft de toon door aan zijn eigen microfoon.</summary>
    [SupportedOSPlatform("windows")]
    private static void CheckMicrophone(WindowsAudio audio)
    {
        audio.SetSessionVolume(audio.ReadSessions().First(s => s.Exe == AppNames.Normalize(Environment.ProcessPath!)).Key, 1);
        audio.SetEndpointVolume(Endpoint.Master, 1);
        Assert.NotNull(audio.ReadEndpoint(Endpoint.Microphone));
        audio.SetEndpointMute(Endpoint.Microphone, false);
        Assert.InRange(audio.ReadLevel(Endpoint.Microphone), 0, 0.001f);
        audio.ListenToMicrophone(true);
        Assert.True(SpinWait.SpinUntil(() => audio.ReadLevel(Endpoint.Microphone) > 0.05f, 5000), "De microfoonmeter blijft stil");
        audio.ListenToMicrophone(false);
    }

    /// <summary>De toon heeft een piek van 0,5; de meter moet laten zien wat daar na het volume van overblijft.</summary>
    [SupportedOSPlatform("windows")]
    private static void CheckLevels(WindowsAudio audio, string key)
    {
        Assert.NotNull(audio.ReadEndpoint(Endpoint.Master));
        audio.SetEndpointMute(Endpoint.Master, false);
        foreach (var (session, master, expectedSession, expectedMaster) in new[] { (1f, 1f, 0.5f, 0.5f), (0.25f, 1f, 0.125f, 0.125f), (1f, 0.5f, 0.5f, 0.25f) })
        {
            audio.SetSessionVolume(key, session);
            audio.SetEndpointVolume(Endpoint.Master, master);
            // Windows laat de meter van het hoofdvolume langzaam zakken.
            WaitForLevel(() => audio.ReadLevel(key), expectedSession);
            WaitForLevel(() => audio.ReadLevel(Endpoint.Master), expectedMaster);
        }
        audio.SetSessionMute(key, true);
        WaitForLevel(() => audio.ReadLevel(key), 0);
        audio.SetSessionMute(key, false);
    }

    private static void WaitForLevel(Func<float> read, float expected)
    {
        var level = 0f;
        for (var i = 0; i < 100; i++)
        {
            Thread.Sleep(50);
            level = read();
            if (Math.Abs(level - expected) < 0.03) return;
        }
        Assert.Fail($"verwacht {expected}, gemeten {level}");
    }
}
