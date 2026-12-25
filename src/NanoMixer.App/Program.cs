using Avalonia;

namespace NanoMixer.App;

public static class Program
{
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
        using var show = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\NanoMixer.Show", out var first);
        if (!first)
        {
            show.Set();
            return;
        }
        ThreadPool.RegisterWaitForSingleObject(show, (_, _) => ShowRequested?.Invoke(), null, Timeout.Infinite, executeOnlyOnce: false);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
