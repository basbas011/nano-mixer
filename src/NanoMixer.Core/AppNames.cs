namespace NanoMixer.Core;

public static class AppNames
{
    private static readonly Dictionary<string, string> Known = new()
    {
        ["chrome.exe"] = "Chrome",
        ["msedge.exe"] = "Edge",
        ["firefox.exe"] = "Firefox",
        ["opera.exe"] = "Opera",
        ["brave.exe"] = "Brave",
        ["spotify.exe"] = "Spotify",
        ["discord.exe"] = "Discord",
        ["steam.exe"] = "Steam",
        ["steamwebhelper.exe"] = Lang.T("Steam (web view)", "Steam (webvenster)"),
        ["ms-teams.exe"] = "Teams",
        ["vlc.exe"] = "VLC",
        ["obs64.exe"] = "OBS",
        ["whatsapp.exe"] = "WhatsApp",
    };

    /// <summary>Apps die je kunt kiezen, ook als ze nu niet draaien.</summary>
    public static IReadOnlyList<string> Suggestions { get; } =
        ["chrome.exe", "spotify.exe", "discord.exe", "steam.exe", "msedge.exe", "firefox.exe", "vlc.exe", "obs64.exe"];

    /// <summary>Brengt een pad of programmanaam terug tot "programma.exe" in kleine letters.</summary>
    public static string Normalize(string exeOrPath)
    {
        var name = exeOrPath.Trim().Trim('"');
        name = name[(name.LastIndexOfAny(['\\', '/']) + 1)..].ToLowerInvariant();
        return name.EndsWith(".exe", StringComparison.Ordinal) ? name : name + ".exe";
    }

    public static string Friendly(string exe)
    {
        var name = Normalize(exe);
        if (Known.TryGetValue(name, out var known)) return known;
        name = name[..^4];
        return name.Length == 0 ? exe : char.ToUpperInvariant(name[0]) + name[1..];
    }
}
