using Microsoft.Win32;

namespace NanoMixer.App.Platform;

/// <summary>De taal die bij het installeren of bij Instellingen gekozen is: "en" of "nl". Null volgt Windows.</summary>
public static class AppLanguage
{
    private const string Key = @"Software\Nano mixer", ValueName = "Language";

    public static string? Chosen
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return null;
            using var key = Registry.CurrentUser.OpenSubKey(Key);
            return key?.GetValue(ValueName) is string language && language is ("en" or "nl") ? language : null;
        }
        set
        {
            if (!OperatingSystem.IsWindows() || value is null) return;
            using var key = Registry.CurrentUser.CreateSubKey(Key);
            key.SetValue(ValueName, value);
        }
    }
}
