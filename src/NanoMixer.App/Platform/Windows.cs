using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using NanoMixer.Core;

namespace NanoMixer.App.Platform;

internal static partial class Processes
{
    private const uint QueryLimitedInformation = 0x1000;

    /// <summary>Programmanaam en pad. Het pad ontbreekt als Windows het niet wil geven, zoals bij sommige anti-cheat.</summary>
    public static unsafe (string? Exe, string? Path) Describe(uint pid)
    {
        if (pid == 0) return (null, null);
        var handle = OpenProcess(QueryLimitedInformation, false, pid);
        if (handle != 0)
        {
            try
            {
                var buffer = new char[1024];
                var size = (uint)buffer.Length;
                fixed (char* p = buffer)
                {
                    if (QueryFullProcessImageName(handle, 0, p, ref size))
                    {
                        var path = new string(buffer, 0, (int)size);
                        return (AppNames.Normalize(path), path);
                    }
                }
            }
            finally
            {
                CloseHandle(handle);
            }
        }
        try
        {
            using var process = Process.GetProcessById((int)pid);
            return (AppNames.Normalize(process.ProcessName), null);
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return (null, null);
        }
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool QueryFullProcessImageName(nint process, uint flags, char* name, ref uint size);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}

[SupportedOSPlatform("windows")]
internal sealed partial class WindowsDesktop : IDesktop
{
    private static readonly HashSet<string> NotAssignable = ["explorer.exe", "applicationframehost.exe", "nanomixer.exe"];

    public string? FocusedExe()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out var pid);
        var (exe, _) = Processes.Describe(pid);
        return exe is null || NotAssignable.Contains(exe) ? null : exe;
    }

    /// <summary>De games die de Xbox Game Bar van Windows zelf heeft herkend.</summary>
    public IReadOnlyList<string> WindowsGames()
    {
        using var children = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children");
        if (children is null) return [];
        var paths = new List<string>();
        foreach (var name in children.GetSubKeyNames())
        {
            using var game = children.OpenSubKey(name);
            if (game?.GetValue("MatchedExeFullPath") is string path) paths.Add(path);
        }
        return paths;
    }

    public void MediaKey(ButtonActionKind kind)
    {
        byte? key = kind switch
        {
            ButtonActionKind.MediaNext => 0xB0,
            ButtonActionKind.MediaPrevious => 0xB1,
            ButtonActionKind.MediaStop => 0xB2,
            ButtonActionKind.MediaPlayPause => 0xB3,
            _ => null,
        };
        if (key is not { } k) return;
        const uint extended = 1, up = 2;
        KeybdEvent(k, 0, extended, 0);
        KeybdEvent(k, 0, extended | up, 0);
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint pid);

    [LibraryImport("user32.dll", EntryPoint = "keybd_event")]
    private static partial void KeybdEvent(byte key, byte scan, uint flags, nuint extra);
}

/// <summary>Meestarten met Windows, via de Run-sleutel van de gebruiker.</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "NanoMixer";

    /// <summary>Wijst het meestarten naar deze app, als het nog naar een oudere plek wees.</summary>
    public static void Repair()
    {
        if (Enabled) Enabled = true;
    }

    public static bool Enabled
    {
        get
        {
            if (!OperatingSystem.IsWindows()) return false;
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is not null;
        }
        set
        {
            if (!OperatingSystem.IsWindows()) return;
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
            else key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
