using Avalonia;
using NanoMixer.App.Platform;
using NanoMixer.Core;

namespace NanoMixer.App;

public static class Program
{
    /// <summary>Opstartoptie: de app heeft zichzelf opnieuw gestart.</summary>
    public const string Restarted = "--restarted";

    /// <summary>Opstartoptie voor het installatieprogramma: sluit de draaiende app netjes af.</summary>
    private const string Quit = "--quit";
    private const string ShowEvent = @"Local\NanoMixer.Show", QuitEvent = @"Local\NanoMixer.Quit";

    /// <summary>De app is nog een keer gestart; laat het bestaande venster zien.</summary>
    public static event Action? ShowRequested;

    public static event Action? QuitRequested;

    /// <summary>De app moet opnieuw starten, bijvoorbeeld voor een andere taal.</summary>
    public static event Action? RestartRequested;

    internal static void RequestRestart() => RestartRequested?.Invoke();

    [STAThread]
    public static void Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("Nano mixer only runs on Windows.");
            return;
        }

        if (args.Contains(Quit))
        {
            QuitRunning();
            return;
        }

        if (AppLanguage.Chosen is { } language) Lang.Dutch = language == "nl";
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write(e.ExceptionObject.ToString() ?? "Unknown error");
        // Na een herstart is de vorige app misschien nog aan het afsluiten.
        var patience = DateTime.UtcNow + TimeSpan.FromSeconds(args.Contains(Restarted) ? 15 : 0);
        EventWaitHandle show;
        while (true)
        {
            show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEvent, out var first);
            if (first) break;
            if (DateTime.UtcNow >= patience)
            {
                show.Set();
                show.Dispose();
                return;
            }
            show.Dispose();
            Thread.Sleep(200);
        }
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => ShowRequested?.Invoke(), null, Timeout.Infinite, executeOnlyOnce: false);
        using var keep = show;
        using var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEvent);
        ThreadPool.RegisterWaitForSingleObject(quit, (_, _) => QuitRequested?.Invoke(), null, Timeout.Infinite, executeOnlyOnce: false);
        Autostart.Repair();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static void QuitRunning()
    {
        if (!EventWaitHandle.TryOpenExisting(QuitEvent, out var quit)) return;
        using (quit) quit.Set();
        for (var i = 0; i < 50; i++)
        {
            if (!EventWaitHandle.TryOpenExisting(ShowEvent, out var running)) return;
            running.Dispose();
            Thread.Sleep(100);
        }
    }

    internal static void StartAgain(bool hidden)
    {
        if (Environment.ProcessPath is not { } path) return;
        string[] args = hidden ? [Restarted, "--tray"] : [Restarted];
        System.Diagnostics.Process.Start(path, args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
