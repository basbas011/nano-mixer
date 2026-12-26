using System.Text.Json;
using System.Text.Json.Serialization;

namespace NanoMixer.Core;

public enum TargetKind
{
    Master,
    Microphone,
    App,
    Games,
    SystemSounds,
    OtherApps,
}

/// <summary>Iets waar een schuif of draaiknop het volume van regelt.</summary>
/// <param name="Exe">Alleen voor <see cref="TargetKind.App"/>: de programmanaam, bijvoorbeeld "chrome.exe".</param>
public sealed record Target(TargetKind Kind, string? Exe = null)
{
    public static Target App(string exe) => new(TargetKind.App, AppNames.Normalize(exe));

    [JsonIgnore]
    public string Label => Kind switch
    {
        TargetKind.Master => Lang.T("Master volume", "Hoofdvolume"),
        TargetKind.Microphone => Lang.T("Microphone", "Microfoon"),
        TargetKind.Games => "Games",
        TargetKind.SystemSounds => Lang.T("System sounds", "Windows-geluiden"),
        TargetKind.OtherApps => Lang.T("Other apps", "Overige apps"),
        _ => AppNames.Friendly(Exe ?? "?"),
    };
}

public enum ControlRole
{
    /// <summary>Regelt het volume van de gekozen apps.</summary>
    Volume,

    /// <summary>Alleen voor draaiknoppen: links/rechts van de schuif eronder.</summary>
    ChannelBalance,

    /// <summary>Alleen voor draaiknoppen: links/rechts van al het geluid.</summary>
    MasterBalance,
}

/// <summary>Een schuif (0-7) of draaiknop (8-15).</summary>
/// <param name="Position">Laatst bekende stand, 0-1. Null zolang de schuif nog nooit bewogen is.</param>
public sealed record ControlConfig(IReadOnlyList<Target> Targets, double? Position = null, ControlRole Role = ControlRole.Volume)
{
    [JsonIgnore]
    public string Label => Role == ControlRole.ChannelBalance ? Lang.T("Balance", "Balans")
        : Role == ControlRole.MasterBalance ? Lang.T("Master balance", "Balans alles")
        : Targets.Count == 0 ? Lang.T("Empty", "Leeg")
        : string.Join(" + ", Targets.Select(t => t.Label));
}

public enum ButtonActionKind
{
    None,
    MuteChannel,
    SoloChannel,
    AssignFocusedApp,
    MuteMaster,
    MuteMicrophone,
    MediaPlayPause,
    MediaNext,
    MediaPrevious,
    MediaStop,
    SwitchOutput,
    ResetBalance,
}

/// <param name="Channel">Kanaal 0-7, alleen voor de acties die over een kanaal gaan.</param>
public sealed record ButtonAction(ButtonActionKind Kind, int Channel = 0)
{
    [JsonIgnore]
    public bool UsesChannel => Kind is ButtonActionKind.MuteChannel or ButtonActionKind.SoloChannel or ButtonActionKind.AssignFocusedApp;
}

public enum VolumeCurve { Natural, Linear }

public sealed record MixerConfig
{
    public const int FaderCount = 8;
    public const int ControlCount = 16;

    public IReadOnlyList<ControlConfig> Controls { get; init; } = DefaultControls();

    /// <summary>Knopacties, op MIDI-controllernummer van de knop.</summary>
    public IReadOnlyDictionary<int, ButtonAction> Buttons { get; init; } = DefaultButtons();

    public VolumeCurve Curve { get; init; } = VolumeCurve.Natural;

    /// <summary>Programma's die de gebruiker zelf als game heeft aangemerkt.</summary>
    public IReadOnlyList<string> GameExes { get; init; } = [];

    /// <summary>Programma's die nooit als game mogen tellen.</summary>
    public IReadOnlyList<string> NotGameExes { get; init; } = [];

    /// <summary>Extra mappen waarin alles als game telt.</summary>
    public IReadOnlyList<string> GameFolders { get; init; } = [];

    /// <summary>Zet de nanoKONTROL2 tijdelijk in de stand waarin deze app de lampjes bestuurt.</summary>
    public bool ControlLeds { get; init; } = true;

    /// <summary>Naam van de MIDI-ingang; null zoekt zelf naar de nanoKONTROL2.</summary>
    public string? MidiDevice { get; init; }

    /// <summary>De uitvoerapparaten waartussen de wisselknop wisselt; leeg is allemaal. Null staat in bestanden van vóór versie 0.3.</summary>
    public IReadOnlyList<string>? SwitchOutputs { get; init; }

    /// <summary>Luister zelf naar de microfoon, zodat de meter ook beweegt als geen programma hem gebruikt.</summary>
    public bool MicrophoneMeter { get; init; } = true;

    public bool StartMinimized { get; init; }

    /// <summary>Toont de kleine schuifjes bij de taakbalk.</summary>
    public bool ShowMiniBar { get; init; } = true;

    /// <summary>Afstand van de mini-balk tot de rechterrand van de taakbalk in pixels; null is direct naast de klok.</summary>
    public int? MiniBarOffset { get; init; }

    /// <summary>Het scherm waar de mini-balk op staat, met de naam van Windows; null is het hoofdscherm.</summary>
    public string? MiniBarScreen { get; init; }

    public static IReadOnlyList<ControlConfig> DefaultControls()
    {
        Target[][] faders =
        [
            [new(TargetKind.Master)],
            [new(TargetKind.Games)],
            [Target.App("chrome.exe")],
            [Target.App("spotify.exe")],
            [Target.App("discord.exe")],
            [new(TargetKind.SystemSounds)],
            [new(TargetKind.OtherApps)],
            [],
        ];
        return [.. faders.Select(t => new ControlConfig(t)), .. Enumerable.Range(0, 8).Select(_ => new ControlConfig([], Role: ControlRole.ChannelBalance))];
    }

    public static IReadOnlyDictionary<int, ButtonAction> DefaultButtons()
    {
        var map = new Dictionary<int, ButtonAction>();
        for (var ch = 0; ch < FaderCount; ch++)
        {
            map[NanoKontrol2.SoloBase + ch] = new(ButtonActionKind.SoloChannel, ch);
            map[NanoKontrol2.MuteBase + ch] = new(ButtonActionKind.MuteChannel, ch);
            map[NanoKontrol2.RecBase + ch] = new(ButtonActionKind.AssignFocusedApp, ch);
        }
        map[NanoKontrol2.Play] = new(ButtonActionKind.MediaPlayPause);
        map[NanoKontrol2.Stop] = new(ButtonActionKind.MediaStop);
        map[NanoKontrol2.Rewind] = new(ButtonActionKind.MediaPrevious);
        map[NanoKontrol2.FastForward] = new(ButtonActionKind.MediaNext);
        map[NanoKontrol2.Record] = new(ButtonActionKind.MuteMicrophone);
        map[NanoKontrol2.Cycle] = new(ButtonActionKind.SwitchOutput);
        map[NanoKontrol2.MarkerSet] = new(ButtonActionKind.ResetBalance);
        return map;
    }

    /// <summary>Herstelt een (met de hand bewerkt of ouder) bestand tot iets waar de mixer mee kan werken.</summary>
    public MixerConfig Sanitized()
    {
        var controls = (Controls ?? []).Take(ControlCount)
            .Select((c, i) => c is null ? new ControlConfig([]) : c with
            {
                Role = i >= FaderCount && Enum.IsDefined(c.Role) ? c.Role : ControlRole.Volume,
                Targets = [.. (c.Targets ?? [])
                    .Where(t => t is not null && Enum.IsDefined(t.Kind) && (t.Kind != TargetKind.App || !string.IsNullOrWhiteSpace(t.Exe)))
                    .Select(t => t.Kind == TargetKind.App ? Target.App(t.Exe!) : new Target(t.Kind))
                    .Distinct()],
                Position = c.Position is { } p && double.IsFinite(p) ? Math.Clamp(p, 0, 1) : null,
            }).ToList();
        while (controls.Count < ControlCount) controls.Add(new ControlConfig([]));
        var buttons = (Buttons ?? DefaultButtons())
            .Where(b => b.Value is not null && Enum.IsDefined(b.Value.Kind) && b.Value.Channel is >= 0 and < FaderCount)
            .ToDictionary(b => b.Key, b => b.Value);
        if (SwitchOutputs is null)
        {
            // Knoppen die nog op de oude standaard staan krijgen de nieuwe.
            if (buttons.GetValueOrDefault(NanoKontrol2.Cycle)?.Kind == ButtonActionKind.MuteMaster) buttons[NanoKontrol2.Cycle] = new(ButtonActionKind.SwitchOutput);
            buttons.TryAdd(NanoKontrol2.MarkerSet, new(ButtonActionKind.ResetBalance));
        }
        return this with
        {
            Controls = controls,
            Buttons = buttons,
            SwitchOutputs = [.. (SwitchOutputs ?? []).Where(o => !string.IsNullOrWhiteSpace(o)).Distinct()],
            GameExes = Clean(GameExes),
            NotGameExes = Clean(NotGameExes),
            GameFolders = [.. (GameFolders ?? []).Where(f => !string.IsNullOrWhiteSpace(f))],
        };

        static IReadOnlyList<string> Clean(IReadOnlyList<string>? exes) =>
            [.. (exes ?? []).Where(e => !string.IsNullOrWhiteSpace(e)).Select(AppNames.Normalize).Distinct()];
    }

    public MixerConfig WithControl(int index, Func<ControlConfig, ControlConfig> edit)
    {
        var controls = Controls.ToArray();
        controls[index] = edit(controls[index]);
        return this with { Controls = controls };
    }
}

public static class ConfigStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize(MixerConfig config) => JsonSerializer.Serialize(config, Options);

    public static MixerConfig Deserialize(string json) =>
        (JsonSerializer.Deserialize<MixerConfig>(json, Options) ?? new MixerConfig()).Sanitized();

    /// <summary>Laadt de instellingen. Een onleesbaar bestand wordt opzij gezet in plaats van overschreven.</summary>
    public static MixerConfig Load(string path)
    {
        if (!File.Exists(path)) return new MixerConfig().Sanitized();
        try
        {
            return Deserialize(File.ReadAllText(path));
        }
        catch (JsonException)
        {
            File.Copy(path, path + ".kapot", overwrite: true);
            return new MixerConfig().Sanitized();
        }
    }

    public static void Save(string path, MixerConfig config)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, Serialize(config));
        File.Move(temp, path, overwrite: true);
    }
}
