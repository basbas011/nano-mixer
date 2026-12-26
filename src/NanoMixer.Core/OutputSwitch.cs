namespace NanoMixer.Core;

/// <param name="Id">Het vaste nummer dat Windows aan het apparaat geeft.</param>
public sealed record OutputDevice(string Id, string Name);

/// <summary>Kiest naar welke geluidsuitvoer een druk op de knop wisselt.</summary>
public static class OutputSwitch
{
    /// <param name="chosen">De apparaten waartussen de gebruiker wil wisselen; leeg is allemaal.</param>
    /// <returns>Het volgende apparaat, of null als er niets te wisselen valt.</returns>
    public static string? Next(IReadOnlyList<string> active, IReadOnlyList<string> chosen, string? current)
    {
        var wanted = active.Where(chosen.Contains).ToList();
        return After(wanted) ?? After(active);

        string? After(IReadOnlyList<string> ids)
        {
            if (ids.Count == 0) return null;
            var next = ids[(ids.ToList().IndexOf(current ?? "") + 1) % ids.Count];
            return next == current ? null : next;
        }
    }
}
