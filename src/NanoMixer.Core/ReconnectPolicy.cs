namespace NanoMixer.Core;

public enum ConnectionAdvice
{
    /// <summary>Niets bijzonders; gewoon blijven zoeken.</summary>
    Wait,

    /// <summary>Het apparaat is losgekoppeld; de open poort is niets meer waard.</summary>
    Unplugged,

    /// <summary>De app moet opnieuw starten om het apparaat te zien.</summary>
    Restart,

    /// <summary>Ook een verse start hielp niet; er is iets met het stuurprogramma.</summary>
    DriverProblem,
}

/// <summary>
/// Het stuurprogramma van Korg geeft een draaiend programma geen nieuwe lijst met apparaten: wat na het starten
/// wordt aangesloten, blijft onzichtbaar. We kijken daarom zelf op de USB-bus en herstarten de app als dat nodig is,
/// hooguit één keer per keer aansluiten.
/// </summary>
public sealed class ReconnectPolicy(bool alreadyRestarted)
{
    // Windows heeft na het aansluiten even nodig om de MIDI-poort aan te maken.
    private const int PatienceTicks = 5;
    private bool _mayRestart = !alreadyRestarted;
    private bool _seen;
    private int _ticksWithoutPort;

    /// <summary>Eén keer per seconde aanroepen.</summary>
    /// <param name="onUsb">Zit het apparaat in een USB-poort?</param>
    /// <param name="connected">Is de MIDI-poort open?</param>
    public ConnectionAdvice Tick(bool onUsb, bool connected)
    {
        if (!onUsb)
        {
            _ticksWithoutPort = 0;
            _mayRestart = true;
            // Nooit op USB gezien, maar wel verbonden: dan herkennen we het apparaat daar niet en blijven we eraf.
            if (!_seen) return ConnectionAdvice.Wait;
            _seen = false;
            return ConnectionAdvice.Unplugged;
        }
        _seen = true;
        if (connected)
        {
            _ticksWithoutPort = 0;
            return ConnectionAdvice.Wait;
        }
        if (++_ticksWithoutPort < PatienceTicks) return ConnectionAdvice.Wait;
        if (!_mayRestart) return ConnectionAdvice.DriverProblem;
        _mayRestart = false;
        return ConnectionAdvice.Restart;
    }
}
