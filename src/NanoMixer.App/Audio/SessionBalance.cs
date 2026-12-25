using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using NAudio.CoreAudioApi;

namespace NanoMixer.App.Audio;

[GeneratedComInterface]
[Guid("1C158861-B533-4B30-B1CF-E853E51C59B8")]
internal partial interface IChannelAudioVolume
{
    void GetChannelCount(out uint count);
    void SetChannelVolume(uint index, float level, in Guid context);
    void GetChannelVolume(uint index, out float level);
}

/// <summary>Links/rechts van één app. NAudio biedt dit niet aan, dus vragen we het zelf aan Windows.</summary>
public static class SessionBalance
{
    // Een privéveld van NAudio; de versie staat daarom vast in het project en een test bewaakt de naam.
    internal static readonly FieldInfo? SessionField =
        typeof(AudioSessionControl).GetField("audioSessionControlInterface", BindingFlags.Instance | BindingFlags.NonPublic);

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    public static void Set(AudioSessionControl session, float balance)
    {
        if (SessionField?.GetValue(session) is not IChannelAudioVolume channels) return;
        channels.GetChannelCount(out var count);
        if (count < 2) return;
        var (left, right) = Factors(balance);
        channels.SetChannelVolume(0, left, Guid.Empty);
        channels.SetChannelVolume(1, right, Guid.Empty);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    internal static (float Left, float Right)? Get(AudioSessionControl session)
    {
        if (SessionField?.GetValue(session) is not IChannelAudioVolume channels) return null;
        channels.GetChannelCount(out var count);
        if (count < 2) return null;
        channels.GetChannelVolume(0, out var left);
        channels.GetChannelVolume(1, out var right);
        return (left, right);
    }

    public static (float Left, float Right) Factors(float balance) => (Math.Min(1, 1 - balance), Math.Min(1, 1 + balance));
}
