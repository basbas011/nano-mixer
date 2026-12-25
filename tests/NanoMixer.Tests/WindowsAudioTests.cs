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
    }

    /// <summary>De toon heeft een piek van 0,5; de meter moet laten zien wat daar na het volume van overblijft.</summary>
    [SupportedOSPlatform("windows")]
    private static void CheckLevels(WindowsAudio audio, string key)
    {
        Assert.NotNull(audio.ReadEndpoint(Endpoint.Master));
        audio.SetEndpointMute(Endpoint.Master, false);
        var found = new List<float>();
        foreach (var (session, master) in new[] { (1f, 1f), (0.25f, 1f), (1f, 0.5f) })
        {
            audio.SetSessionVolume(key, session);
            audio.SetEndpointVolume(Endpoint.Master, master);
            Thread.Sleep(500);
            // De eerste meting bevat nog geluid van vóór de verandering.
            audio.ReadLevel(key);
            audio.ReadLevel(Endpoint.Master);
            Thread.Sleep(200);
            found.Add(audio.ReadLevel(key));
            found.Add(audio.ReadLevel(Endpoint.Master));
        }
        audio.SetSessionMute(key, true);
        found.Add(audio.ReadLevel(key));
        audio.SetSessionMute(key, false);
        float[] expected = [0.5f, 0.5f, 0.125f, 0.125f, 0.5f, 0.25f, 0];
        Assert.True(expected.Zip(found).All(p => Math.Abs(p.First - p.Second) < 0.03), $"verwacht {string.Join(" ", expected)}, gemeten {string.Join(" ", found)}");
    }
}
