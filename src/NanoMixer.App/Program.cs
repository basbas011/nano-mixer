using Avalonia;

namespace NanoMixer.App;

public static class Program
{
    /// <summary>Opstartoptie: de app heeft zichzelf opnieuw gestart.</summary>
    public const string Restarted = "--restarted";

    /// <summary>De app is nog een keer gestart; laat het bestaande venster zien.</summary>
    public static event Action? ShowRequested;

    [STAThread]
    public static void Main(string[] args)
    {
        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine("Nano mixer werkt alleen op Windows.");
            return;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write(e.ExceptionObject.ToString() ?? "Onbekende fout");
        // Na een herstart is de vorige app misschien nog aan het afsluiten.
        var patience = DateTime.UtcNow + TimeSpan.FromSeconds(args.Contains(Restarted) ? 15 : 0);
        EventWaitHandle show;
        while (true)
        {
            show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\NanoMixer.Show", out var first);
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
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    internal static void StartAgain(bool hidden)
    {
        if (Environment.ProcessPath is not { } path) return;
        string[] args = hidden ? [Restarted, "--tray"] : [Restarted];
        System.Diagnostics.Process.Start(path, args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
