using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using NanoMixer.App.Platform;
using NanoMixer.Core;

namespace NanoMixer.App.Ui;

public sealed partial class SettingsWindow : Window
{
    private static (ButtonActionKind Kind, string Text)[] ChannelActions =>
    [
        (ButtonActionKind.None, Lang.T("Do nothing", "Niets doen")),
        (ButtonActionKind.SoloChannel, Lang.T("Solo this channel", "Alleen dit kanaal (solo)")),
        (ButtonActionKind.MuteChannel, Lang.T("Mute this channel", "Kanaal dempen")),
        (ButtonActionKind.AssignFocusedApp, Lang.T("Assign active app", "Actieve app koppelen")),
    ];

    private static (ButtonActionKind Kind, string Text)[] GeneralActions =>
    [
        (ButtonActionKind.None, Lang.T("Do nothing", "Niets doen")),
        (ButtonActionKind.MediaPlayPause, Lang.T("Play or pause", "Afspelen of pauzeren")),
        (ButtonActionKind.MediaNext, Lang.T("Next track", "Volgende nummer")),
        (ButtonActionKind.MediaPrevious, Lang.T("Previous track", "Vorige nummer")),
        (ButtonActionKind.MediaStop, Lang.T("Stop music", "Muziek stoppen")),
        (ButtonActionKind.MuteMaster, Lang.T("Mute everything", "Alles dempen")),
        (ButtonActionKind.MuteMicrophone, Lang.T("Mute microphone", "Microfoon dempen")),
        (ButtonActionKind.SwitchOutput, Lang.T("Switch output", "Wisselen van uitvoer")),
        (ButtonActionKind.ResetBalance, Lang.T("Center the balance", "Balans naar het midden")),
    ];

    private readonly IMixer _mixer = null!;
    private string _shown = "";
    private List<string?> _midi = [];
    private bool _fillingMidi;
    private IReadOnlyList<OutputDevice>? _outputs;

    public SettingsWindow() => InitializeComponent();

    public SettingsWindow(IMixer mixer) : this()
    {
        _mixer = mixer;
        var config = mixer.Snapshot.Config;

        foreach (var (name, first) in new[] { (Lang.T("S buttons", "S-knoppen"), NanoKontrol2.SoloBase), (Lang.T("M buttons", "M-knoppen"), NanoKontrol2.MuteBase), (Lang.T("R buttons", "R-knoppen"), NanoKontrol2.RecBase) })
            AddButton(name, first, MixerConfig.FaderCount, ChannelActions);
        foreach (var (cc, name) in NanoKontrol2.TransportButtons) AddButton(name, cc, 1, GeneralActions);

        LanguageBox.SelectedIndex = Lang.Dutch ? 1 : 0;
        LanguageBox.SelectionChanged += (_, _) =>
        {
            var dutch = LanguageBox.SelectedIndex == 1;
            if (dutch == Lang.Dutch) return;
            AppLanguage.Chosen = dutch ? "nl" : "en";
            Program.RequestRestart();
        };
        AutostartBox.IsChecked = Autostart.Enabled;
        AutostartBox.IsCheckedChanged += (_, _) => Autostart.Enabled = AutostartBox.IsChecked == true;
        Bind(MinimizedBox, config.StartMinimized, (c, on) => c with { StartMinimized = on });
        Bind(MiniBarBox, config.ShowMiniBar, (c, on) => c with { ShowMiniBar = on });
        Bind(MicrophoneBox, config.MicrophoneMeter, (c, on) => c with { MicrophoneMeter = on });
        Bind(LedBox, config.ControlLeds, (c, on) => c with { ControlLeds = on });
        Bind(CurveBox, config.Curve == VolumeCurve.Natural, (c, on) => c with { Curve = on ? VolumeCurve.Natural : VolumeCurve.Linear });

        AddFolder.Click += async (_, _) => await PickFolder();
        DoneButton.Click += (_, _) => Close();
        MidiBox.SelectionChanged += (_, _) =>
        {
            if (_fillingMidi || MidiBox.SelectedIndex < 0) return;
            var device = _midi[MidiBox.SelectedIndex];
            Edit(c => c with { MidiDevice = device });
        };
        void Changed() => Dispatcher.UIThread.Post(() =>
        {
            RefreshMidi();
            RefreshOutputs();
            RefreshGames();
        });
        _mixer.Changed += Changed;
        Closed += (_, _) => _mixer.Changed -= Changed;
        RefreshMidi();
        RefreshOutputs();
        RefreshGames();
    }

    private void RefreshOutputs()
    {
        var outputs = _mixer.Outputs;
        if (ReferenceEquals(outputs, _outputs)) return;
        _outputs = outputs;
        OutputList.Children.Clear();
        foreach (var (id, name) in outputs)
        {
            var box = new CheckBox { Content = name, IsChecked = _mixer.Snapshot.Config.SwitchOutputs?.Contains(id) == true };
            box.IsCheckedChanged += (_, _) =>
            {
                var on = box.IsChecked == true;
                Edit(c => c with { SwitchOutputs = [.. (c.SwitchOutputs ?? []).Where(o => o != id).Concat(on ? [id] : [])] });
            };
            OutputList.Children.Add(box);
        }
    }

    private void RefreshMidi()
    {
        var devices = _mixer.MidiDevices;
        MidiNote.Text = devices.Count == 0
            ? Lang.T("Windows reports no MIDI devices right now.", "Windows meldt nu geen enkel MIDI-apparaat.")
            : Lang.T("Windows reports: ", "Windows meldt: ") + string.Join(", ", devices) + ".";
        var chosen = _mixer.Snapshot.Config.MidiDevice;
        // Een gekozen apparaat blijft in de lijst staan, ook als het even los is.
        List<string?> options = [null, .. devices.Concat(chosen is null ? [] : [chosen]).Distinct()];
        if (_midi.Count > 0 && options.SequenceEqual(_midi)) return;
        _fillingMidi = true;
        _midi = options;
        MidiBox.ItemsSource = options.Select(o => o ?? Lang.T("Find the nanoKONTROL2 automatically", "Zoek zelf de nanoKONTROL2")).ToList();
        MidiBox.SelectedIndex = options.IndexOf(chosen);
        _fillingMidi = false;
    }

    private void Edit(Func<MixerConfig, MixerConfig> change) => _mixer.Do(e => e.UpdateConfig(change(e.Config)));

    private void Bind(CheckBox box, bool value, Func<MixerConfig, bool, MixerConfig> change)
    {
        box.IsChecked = value;
        box.IsCheckedChanged += (_, _) =>
        {
            var on = box.IsChecked == true;
            Edit(c => change(c, on));
        };
    }

    private void AddButton(string name, int firstCc, int count, (ButtonActionKind Kind, string Text)[] actions)
    {
        var current = _mixer.Snapshot.Config.Buttons.GetValueOrDefault(firstCc)?.Kind ?? ButtonActionKind.None;
        var combo = new ComboBox
        {
            Width = 230,
            Height = 40,
            ItemsSource = actions.Select(a => a.Text).ToList(),
            SelectedIndex = Math.Max(0, Array.FindIndex(actions, a => a.Kind == current)),
        };
        Avalonia.Automation.AutomationProperties.SetName(combo, name);
        combo.SelectionChanged += (_, _) =>
        {
            var kind = actions[combo.SelectedIndex].Kind;
            Edit(c =>
            {
                var buttons = c.Buttons.ToDictionary();
                for (var i = 0; i < count; i++) buttons[firstCc + i] = new ButtonAction(kind, count > 1 ? i : 0);
                return c with { Buttons = buttons };
            });
        };
        DockPanel.SetDock(combo, Dock.Right);
        ButtonGrid.Children.Add(new DockPanel { Children = { combo, new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center } } });
    }

    private void RefreshGames()
    {
        var state = _mixer.Snapshot;
        var apps = state.Apps.Select(a => (a.Exe, a.IsGame))
            .Concat(state.Config.GameExes.Where(e => state.Apps.All(a => a.Exe != e)).Select(e => (Exe: e, IsGame: true))).ToList();
        var signature = string.Join('|', apps) + string.Join('|', state.Config.GameFolders);
        if (signature == _shown) return;
        _shown = signature;

        GameList.Children.Clear();
        if (apps.Count == 0) GameList.Children.Add(new TextBlock { Text = Lang.T("Start a game or app that plays sound and it will show up here.", "Start een game of app met geluid, dan verschijnt hij hier."), Margin = new(0, 8) });
        foreach (var (exe, isGame) in apps)
        {
            var box = new CheckBox { Content = AppNames.Friendly(exe), IsChecked = isGame };
            box.IsCheckedChanged += (_, _) =>
            {
                var game = box.IsChecked == true;
                Edit(c => c with
                {
                    GameExes = [.. c.GameExes.Where(e => e != exe).Concat(game ? [exe] : [])],
                    NotGameExes = [.. c.NotGameExes.Where(e => e != exe).Concat(game ? [] : [exe])],
                });
            };
            GameList.Children.Add(box);
        }

        FolderList.Children.Clear();
        foreach (var folder in state.Config.GameFolders)
        {
            var remove = new Button { Content = Lang.T("Remove", "Weghalen"), Classes = { "flat" }, Height = 36 };
            remove.Click += (_, _) => Edit(c => c with { GameFolders = [.. c.GameFolders.Where(f => f != folder)] });
            DockPanel.SetDock(remove, Dock.Right);
            FolderList.Children.Add(new DockPanel
            {
                Margin = new(0, 6, 0, 0),
                Children = { remove, new TextBlock { Text = folder, VerticalAlignment = VerticalAlignment.Center, TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis } },
            });
        }
    }

    private async Task PickFolder()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Lang.T("Games folder", "Map met games") });
        if (folders.Count == 0 || folders[0].TryGetLocalPath() is not { } path) return;
        Edit(c => c.GameFolders.Contains(path) ? c : c with { GameFolders = [.. c.GameFolders, path] });
    }
}
