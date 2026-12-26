using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Avalonia.Threading;
using NanoMixer.App.Audio;
using NanoMixer.App.Midi;
using NanoMixer.App.Platform;
using NanoMixer.App.Ui;
using NanoMixer.Core;

namespace NanoMixer.App;

public sealed class App : Application
{
    private MainWindow? _main;
    private MiniBar? _mini;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (OperatingSystem.IsWindows() && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop) Start(desktop);
        base.OnFrameworkInitializationCompleted();
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private void Start(IClassicDesktopStyleApplicationLifetime desktop)
    {
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        var args = desktop.Args ?? [];
        var controller = new NanoKontrolDevice(alreadyRestarted: args.Contains(Program.Restarted));
        var host = new MixerHost(() => new WindowsAudio(), controller, new WindowsDesktop(), Path.Combine(Log.Folder, "config.json"));
        desktop.Exit += (_, _) => host.Dispose();

        _main = new MainWindow(host);
        _main.Closing += (_, e) =>
        {
            // Het kruisje verbergt alleen het venster; de mixer blijft werken.
            if (e.CloseReason != WindowCloseReason.WindowClosing) return;
            e.Cancel = true;
            _main.Hide();
        };

        var open = new NativeMenuItem(Lang.T("Open", "Openen"));
        open.Click += (_, _) => ShowMain();
        var quit = new NativeMenuItem(Lang.T("Quit", "Afsluiten"));
        quit.Click += (_, _) => desktop.Shutdown();
        var tray = new TrayIcon
        {
            Icon = new WindowIcon(AssetLoader.Open(new Uri("avares://NanoMixer/Assets/icon.ico"))),
            ToolTipText = "Nano mixer",
            Menu = new NativeMenu { Items = { open, new NativeMenuItemSeparator(), quit } },
        };
        tray.Clicked += (_, _) => ShowMain();
        TrayIcon.SetIcons(this, [tray]);

        void Restart() => Dispatcher.UIThread.Post(() =>
        {
            desktop.Exit += (_, _) => Program.StartAgain(hidden: !_main.IsVisible);
            desktop.Shutdown();
        });
        controller.RestartNeeded += Restart;
        Program.RestartRequested += Restart;
        Program.ShowRequested += () => Dispatcher.UIThread.Post(ShowMain);
        Program.QuitRequested += () => Dispatcher.UIThread.Post(() => desktop.Shutdown());
        host.Changed += Coalesce.OnUiThread(() => UpdateMiniBar(host));
        UpdateMiniBar(host);
        var hidden = args.Contains("--tray") || (host.Snapshot.Config.StartMinimized && !args.Contains(Program.Restarted));
        if (!hidden) ShowMain();
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private void UpdateMiniBar(IMixer mixer)
    {
        var wanted = mixer.Snapshot.Config.ShowMiniBar;
        if (wanted && _mini is null)
        {
            _mini = new MiniBar(mixer, ShowMain);
            _ = new TaskbarDock(_mini, mixer);
            _mini.Show();
        }
        else if (!wanted && _mini is not null)
        {
            _mini.Close();
            _mini = null;
        }
    }

    private void ShowMain()
    {
        if (_main is null) return;
        _main.Show();
        if (_main.WindowState == WindowState.Minimized) _main.WindowState = WindowState.Normal;
        _main.Activate();
    }
}
