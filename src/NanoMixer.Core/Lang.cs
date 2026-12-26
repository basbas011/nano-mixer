using System.Globalization;

namespace NanoMixer.Core;

/// <summary>Teksten in het Engels of Nederlands. Zonder eigen keuze telt de taal van Windows.</summary>
public static class Lang
{
    public static bool Dutch { get; set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "nl";

    public static string T(string english, string dutch) => Dutch ? dutch : english;
}
