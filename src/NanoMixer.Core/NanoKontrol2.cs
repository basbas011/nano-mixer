namespace NanoMixer.Core;

/// <summary>MIDI-indeling van de Korg nanoKONTROL2 in de fabrieksstand (CC-mode).</summary>
public static class NanoKontrol2
{
    public const string DeviceName = "nanoKONTROL2";

    public const int FaderBase = 0;
    public const int KnobBase = 16;
    public const int SoloBase = 32;
    public const int MuteBase = 48;
    public const int RecBase = 64;

    public const int Play = 41;
    public const int Stop = 42;
    public const int Rewind = 43;
    public const int FastForward = 44;
    public const int Record = 45;
    public const int Cycle = 46;
    public const int TrackLeft = 58;
    public const int TrackRight = 59;
    public const int MarkerSet = 60;
    public const int MarkerLeft = 61;
    public const int MarkerRight = 62;

    public static IReadOnlyList<(int Cc, string Name)> TransportButtons =>
    [
        (Play, "Play"), (Stop, "Stop"), (Rewind, Lang.T("Rewind", "Terugspoelen")), (FastForward, Lang.T("Fast forward", "Vooruitspoelen")),
        (Record, Lang.T("Record (circle)", "Opnemen (rondje)")), (Cycle, "Cycle"),
        (TrackLeft, Lang.T("Track left", "Track links")), (TrackRight, Lang.T("Track right", "Track rechts")),
        (MarkerSet, "Marker Set"), (MarkerLeft, Lang.T("Marker left", "Marker links")), (MarkerRight, Lang.T("Marker right", "Marker rechts")),
    ];

    /// <summary>Kiest de MIDI-ingang: de naam die de gebruiker koos, of anders de eerste die op een nanoKONTROL2 lijkt.</summary>
    public static int? FindInput(IReadOnlyList<string?> names, string? chosen) => IndexOf(names, n => chosen is null ? IsNanoKontrol2(n) : n == chosen);

    /// <summary>Kiest de uitgang voor de lampjes die bij de ingang hoort.</summary>
    public static int? FindOutput(IReadOnlyList<string?> names, string input) =>
        IndexOf(names, n => n == input) ?? (IsNanoKontrol2(input) ? IndexOf(names, IsNanoKontrol2) : null);

    private static bool IsNanoKontrol2(string name) => name.Contains(DeviceName, StringComparison.OrdinalIgnoreCase);

    private static int? IndexOf(IReadOnlyList<string?> names, Func<string, bool> match)
    {
        for (var i = 0; i < names.Count; i++)
            if (names[i] is { } name && match(name)) return i;
        return null;
    }

    /// <summary>Schuif 0-7 of draaiknop 8-15 bij een controllernummer, of null als het een knop is.</summary>
    public static int? ControlIndex(int cc) => cc switch
    {
        >= FaderBase and < FaderBase + 8 => cc - FaderBase,
        >= KnobBase and < KnobBase + 8 => cc - KnobBase + 8,
        _ => null,
    };

    public static bool IsButton(int cc) =>
        cc is >= SoloBase and < SoloBase + 8 or >= MuteBase and < MuteBase + 8 or >= RecBase and < RecBase + 8
        || TransportButtons.Any(b => b.Cc == cc);

    // Sysex. De scène staat in 339 bytes, verpakt als 388 MIDI-bytes: telkens 1 byte met de
    // hoogste bits, gevolgd door 7 databytes. Scène-byte 2 is de LED-stand (0 = intern, 1 = extern).
    private const int SceneMessageLength = 402;
    private const int LedModeOffset = 13 + 1 + 2;

    public static byte[] SceneDumpRequest(int midiChannel = 0) =>
        [0xF0, 0x42, (byte)(0x40 | midiChannel), 0x00, 0x01, 0x13, 0x00, 0x1F, 0x10, 0x00, 0xF7];

    /// <summary>
    /// Maakt van een ontvangen scène hetzelfde bericht met de gevraagde LED-stand. Teruggestuurd
    /// verandert dit alleen het werkgeheugen; na opnieuw aansluiten is de oude stand terug.
    /// Geeft null als het geen scène van een nanoKONTROL2 is.
    /// </summary>
    public static byte[]? WithLedMode(ReadOnlySpan<byte> sceneDump, bool external)
    {
        if (sceneDump.Length != SceneMessageLength || sceneDump[^1] != 0xF7) return null;
        if (!sceneDump[..2].SequenceEqual((ReadOnlySpan<byte>)[0xF0, 0x42]) || (sceneDump[2] & 0xF0) != 0x40) return null;
        if (!sceneDump[3..13].SequenceEqual((ReadOnlySpan<byte>)[0x00, 0x01, 0x13, 0x00, 0x7F, 0x7F, 0x02, 0x03, 0x05, 0x40])) return null;
        var result = sceneDump.ToArray();
        result[LedModeOffset] = external ? (byte)1 : (byte)0;
        return result;
    }
}
