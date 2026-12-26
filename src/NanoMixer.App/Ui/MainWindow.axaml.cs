using Avalonia.Controls;
using Avalonia.Media;
using NanoMixer.Core;

namespace NanoMixer.App.Ui;

public sealed partial class MainWindow : Window
{
    private static readonly IBrush Good = new SolidColorBrush(Color.Parse("#6FD39A"));
    private static readonly IBrush Bad = new SolidColorBrush(Color.Parse("#FFB02E"));
    private readonly IMixer _mixer = null!;
    private readonly List<StripView> _strips = [];

    public MainWindow() => InitializeComponent();

    public MainWindow(IMixer mixer) : this()
    {
        _mixer = mixer;
        for (var i = 0; i < MixerConfig.FaderCount; i++) _strips.Add(new StripView(mixer, i, Assign));
        Strips.Children.AddRange(_strips);

        SettingsButton.Click += (_, _) => new SettingsWindow(_mixer).ShowDialog(this);
        StatusButton.Click += (_, _) => _mixer.Reconnect();
        PreviousKey.Click += (_, _) => _mixer.Press(ButtonActionKind.MediaPrevious);
        NextKey.Click += (_, _) => _mixer.Press(ButtonActionKind.MediaNext);
        StopKey.Click += (_, _) => _mixer.Press(ButtonActionKind.MediaStop);
        PlayKey.Click += (_, _) => _mixer.Press(ButtonActionKind.MediaPlayPause);
        MasterMute.Click += (_, _) => _mixer.Press(ButtonActionKind.MuteMaster);
        OutputKey.Click += (_, _) => _mixer.Press(ButtonActionKind.SwitchOutput);
        MicrophoneMute.Click += (_, _) => _mixer.Press(ButtonActionKind.MuteMicrophone);

        Opened += (_, _) =>
        {
            FitToScreen();
            Refresh();
        };
        _mixer.Changed += Coalesce.OnUiThread(() =>
        {
            // Verborgen in het systeemvak hoeft er niets getekend te worden.
            if (IsVisible) Refresh();
        });
        LevelFeed.Attach(this, _mixer, levels =>
        {
            for (var i = 0; i < _strips.Count; i++) _strips[i].ShowLevel(levels[i]);
            MicrophoneMeter.Show(_mixer.MicrophoneLevel);
        }, _mixer.ShowMicrophone);
        Refresh();
    }

    /// <summary>Op een klein scherm past het venster niet; dan wordt het kleiner.</summary>
    private void FitToScreen()
    {
        if (Screens.ScreenFromWindow(this) is not { } screen) return;
        const double titleBar = 40;
        var area = screen.WorkingArea.ToRect(screen.Scaling);
        if (Width <= area.Width && Height + titleBar <= area.Height) return;
        Width = Math.Min(Width, area.Width);
        Height = Math.Min(Height, area.Height - titleBar);
        Position = screen.WorkingArea.Position;
    }

    private void Assign(int control) => new AssignWindow(_mixer, control).ShowDialog(this);

    private void Refresh()
    {
        var state = _mixer.Snapshot;
        var anySolo = state.Controls.Any(c => c.Solo);
        for (var i = 0; i < _strips.Count; i++) _strips[i].Update(state.Controls[i], state.Controls[i + MixerConfig.FaderCount], anySolo);

        StatusText.Text = _mixer.Controller.Text;
        StatusDot.Fill = _mixer.Controller.Connected ? Good : Bad;
        MasterMute.Classes.Set("on", state.MasterMuted);
        MicrophoneMute.Classes.Set("on", state.MicrophoneMuted);
        OutputText.Text = state.OutputName is { } output ? Lang.T($"Output: {output}", $"Uitvoer: {output}") : Lang.T("No output found", "Geen uitvoer gevonden");

        var games = state.Apps.Where(a => a.IsGame).ToList();
        GameText.Text = games.Count == 0 ? Lang.T("No game detected", "Geen game herkend")
            : Lang.T("Game detected: ", "Game herkend: ") + string.Join(", ", games.Select(g => AppNames.Friendly(g.Exe) + g.Control switch
            {
                null => "",
                < MixerConfig.FaderCount => Lang.T($" (fader {g.Control + 1})", $" (schuif {g.Control + 1})"),
                _ => Lang.T($" (knob {g.Control - MixerConfig.FaderCount + 1})", $" (draaiknop {g.Control - MixerConfig.FaderCount + 1})"),
            }));
    }
}
