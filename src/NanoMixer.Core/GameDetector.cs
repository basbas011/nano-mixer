namespace NanoMixer.Core;

/// <summary>Bepaalt of een programma een game is, aan de hand van naam en installatiemap.</summary>
public sealed class GameDetector
{
    // Mappen waarin winkels hun games installeren.
    private static readonly string[] GameFolderParts =
    [
        @"\steamapps\common\", @"\epic games\", @"\xboxgames\", @"\gog games\", @"\gog galaxy\games\",
        @"\riot games\", @"\ea games\", @"\origin games\", @"\ubisoft game launcher\games\",
        @"\rockstar games\", @"\roblox\versions\", @"\battlestate games\", @"\amazon games\library\",
        @"\overwatch\_retail_\", @"\world of warcraft\", @"\diablo iv\", @"\call of duty\", @"\hearthstone\",
        @"\.minecraft\runtime\", @"\minecraft launcher\runtime\",
        @"\packages\microsoft.4297127d64ec6_8wekyb3d8bbwe\localcache\local\runtime\",
    ];

    // Staan wel in zo'n map (of in de gamelijst van Windows), maar zijn geen game.
    private static readonly HashSet<string> NeverGames =
    [
        "steam.exe", "steamwebhelper.exe", "steamservice.exe", "gameoverlayui.exe", "gameoverlayui64.exe",
        "epicgameslauncher.exe", "epicwebhelper.exe", "unrealcefsubprocess.exe", "eosoverlayrenderer-win64-shipping.exe",
        "riotclientservices.exe", "riotclientux.exe", "riotclientuxrender.exe", "riot client.exe", "leagueclient.exe", "leagueclientux.exe",
        "eadesktop.exe", "ealauncher.exe", "origin.exe", "upc.exe", "ubisoftconnect.exe", "uplaywebcore.exe",
        "launcher.exe", "rockstarservice.exe", "socialclubhelper.exe", "battle.net.exe", "galaxyclient.exe", "minecraftlauncher.exe",
        "robloxstudiobeta.exe", "bsglauncher.exe",
        "wallpaper32.exe", "wallpaper64.exe", "soundpad.exe", "vrserver.exe", "vrmonitor.exe", "vrcompositor.exe", "vrdashboard.exe",
        "obs64.exe", "blender.exe", "aseprite.exe",
        "chrome.exe", "msedge.exe", "firefox.exe", "opera.exe", "brave.exe", "discord.exe", "spotify.exe", "vlc.exe",
        "explorer.exe", "ms-teams.exe",
    ];

    private readonly HashSet<string> _always;
    private readonly HashSet<string> _never;
    private readonly string[] _folders;
    private readonly HashSet<string> _windowsGames;

    /// <param name="windowsGamePaths">Volledige paden die de Xbox Game Bar van Windows als game kent.</param>
    public GameDetector(MixerConfig config, IEnumerable<string>? windowsGamePaths = null)
    {
        _always = [.. config.GameExes.Select(AppNames.Normalize)];
        _never = [.. config.NotGameExes.Select(AppNames.Normalize)];
        _folders = [.. config.GameFolders.Select(f => Clean(f).TrimEnd('\\') + "\\")];
        _windowsGames = [.. (windowsGamePaths ?? []).Select(Clean)];
    }

    public bool IsGame(string exe, string? path)
    {
        exe = AppNames.Normalize(exe);
        if (_never.Contains(exe)) return false;
        if (_always.Contains(exe)) return true;
        if (NeverGames.Contains(exe) || string.IsNullOrEmpty(path)) return false;
        path = Clean(path);
        return _folders.Any(f => path.StartsWith(f, StringComparison.Ordinal))
            || GameFolderParts.Any(p => path.Contains(p, StringComparison.Ordinal))
            || _windowsGames.Contains(path);
    }

    private static string Clean(string path) => path.Trim().Replace('/', '\\').ToLowerInvariant();
}
