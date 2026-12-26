using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using NanoMixer.Core;

namespace NanoMixer.App.Ui;

/// <summary>Kiest wat een schuif of draaiknop regelt.</summary>
public sealed partial class AssignWindow : Window
{
    private static readonly TargetKind[] Fixed =
        [TargetKind.Master, TargetKind.Games, TargetKind.SystemSounds, TargetKind.OtherApps, TargetKind.Microphone];

    private readonly IMixer _mixer = null!;
    private readonly int _control;
    private readonly List<string> _browsed = [];
    private string _shown = "";
    private bool _refreshing;

    public AssignWindow() => InitializeComponent();

    public AssignWindow(IMixer mixer, int control) : this()
    {
        _mixer = mixer;
        _control = control;
        var isKnob = control >= MixerConfig.FaderCount;
        Title = isKnob ? Lang.T($"Knob {control - MixerConfig.FaderCount + 1}", $"Draaiknop {control - MixerConfig.FaderCount + 1}") : Lang.T($"Fader {control + 1}", $"Schuif {control + 1}");
        Question.Text = Lang.T($"What does {Title.ToLowerInvariant()} control?", $"Wat regelt {Title.ToLowerInvariant()}?");
        Roles.IsVisible = isKnob;
        Hint.IsVisible = !isKnob;

        ChannelBalance.IsCheckedChanged += (_, _) => SetRole(ChannelBalance, ControlRole.ChannelBalance);
        MasterBalance.IsCheckedChanged += (_, _) => SetRole(MasterBalance, ControlRole.MasterBalance);
        Volume.IsCheckedChanged += (_, _) => SetRole(Volume, ControlRole.Volume);
        DoneButton.Click += (_, _) => Close();
        BrowseButton.Click += async (_, _) => await Browse();

        void Changed() => Dispatcher.UIThread.Post(Refresh);
        _mixer.Changed += Changed;
        Closed += (_, _) => _mixer.Changed -= Changed;
        Refresh();
    }

    private void SetRole(RadioButton button, ControlRole role)
    {
        if (_refreshing || button.IsChecked != true) return;
        // De stand van een volume zegt niets over een balans en andersom, dus die begint opnieuw.
        _mixer.Do(e => e.UpdateConfig(e.Config.WithControl(_control, c => c.Role == role ? c : c with { Role = role, Position = null })));
    }

    private void Refresh()
    {
        var state = _mixer.Snapshot;
        var role = state.Controls[_control].Role;
        _refreshing = true;
        ChannelBalance.IsChecked = role == ControlRole.ChannelBalance;
        MasterBalance.IsChecked = role == ControlRole.MasterBalance;
        Volume.IsChecked = role == ControlRole.Volume;
        _refreshing = false;
        Choices.IsVisible = BrowseButton.IsVisible = role == ControlRole.Volume;

        var running = state.Apps.Select(a => a.Exe).ToList();
        var others = state.Controls.SelectMany(c => c.Targets).Where(t => t.Kind == TargetKind.App).Select(t => t.Exe!)
            .Concat(_browsed).Concat(AppNames.Suggestions).Distinct().Where(e => !running.Contains(e)).ToList();
        (string Heading, IEnumerable<Target> Targets)[] groups =
        [
            (Lang.T("Apps playing sound", "Apps met geluid"), running.Select(Target.App)),
            (Lang.T("Built in", "Vast onderdeel"), Fixed.Select(k => new Target(k))),
            (Lang.T("More apps", "Andere apps"), others.Select(Target.App)),
        ];

        var rows = groups.SelectMany(g => g.Targets).Select(t => (Target: t, Control: ControlOf(state, t))).ToDictionary(r => r.Target, r => r.Control);
        // Alleen opnieuw opbouwen als er echt iets verandert, anders springt de lijst onder de muis weg.
        var signature = string.Join('|', rows.Select(r => $"{r.Key}{r.Value}"));
        if (signature == _shown) return;
        _shown = signature;
        List.Children.Clear();
        foreach (var (heading, targets) in groups)
        {
            var list = targets.ToList();
            if (list.Count == 0) continue;
            List.Children.Add(new TextBlock { Text = heading, Classes = { "soft" }, Margin = new(0, 12, 0, 4) });
            foreach (var target in list) List.Children.Add(Row(target, rows[target], state));
        }
    }

    private Border Row(Target target, int? control, MixerSnapshot state)
    {
        var here = control == _control;
        var icon = new AppIcon { Width = 20, Height = 20 };
        icon.Show(target, control is { } c && state.Controls[c].Targets.FirstOrDefault() == target ? state.Controls[c].IconPath : null);
        var box = new CheckBox
        {
            IsChecked = here,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Children = { icon, new TextBlock { Text = target.Label, VerticalAlignment = VerticalAlignment.Center } } },
        };
        box.IsCheckedChanged += (_, _) =>
        {
            var wanted = box.IsChecked == true;
            _mixer.Do(e =>
            {
                if (e.Config.Controls[_control].Targets.Contains(target) != wanted) e.ToggleTarget(_control, target);
            });
        };
        var note = new TextBlock
        {
            Classes = { "soft" },
            VerticalAlignment = VerticalAlignment.Center,
            Text = control is null ? state.Apps.Any(a => a.IsGame && a.Exe == target.Exe) ? Lang.T("counts as a game", "telt als game") : ""
                : here ? ""
                : control < MixerConfig.FaderCount ? Lang.T($"now on fader {control + 1}", $"nu op schuif {control + 1}") : Lang.T($"now on knob {control - MixerConfig.FaderCount + 1}", $"nu op draaiknop {control - MixerConfig.FaderCount + 1}"),
        };
        DockPanel.SetDock(note, Dock.Right);
        return new Border
        {
            Background = here ? (IBrush)this.FindResource("Chosen")! : Brushes.Transparent,
            CornerRadius = new(6),
            Padding = new(12, 0),
            Child = new DockPanel { Children = { note, box } },
        };
    }

    private static int? ControlOf(MixerSnapshot state, Target target)
    {
        for (var i = 0; i < state.Controls.Count; i++)
            if (state.Controls[i].Role == ControlRole.Volume && state.Controls[i].Targets.Contains(target)) return i;
        return null;
    }

    private async Task Browse()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Lang.T("Choose a program", "Kies een programma"),
            FileTypeFilter = [new FilePickerFileType(Lang.T("Programs", "Programma's")) { Patterns = ["*.exe"] }],
        });
        if (files.Count == 0) return;
        var target = Target.App(files[0].Name);
        _browsed.Add(target.Exe!);
        _mixer.Do(e =>
        {
            if (!e.Config.Controls[_control].Targets.Contains(target)) e.ToggleTarget(_control, target);
        });
    }
}
