using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using NanoMixer.Core;

namespace NanoMixer.App.Ui;

/// <summary>Een kanaal: draaiknop, naam, schuif en de knoppen S, M en R.</summary>
public sealed partial class StripView : UserControl
{
    public StripView() => InitializeComponent();

    public StripView(IMixer mixer, int channel, Action<int> assign) : this()
    {
        var knob = channel + MixerConfig.FaderCount;
        FaderDial.Moved += v => mixer.Move(channel, v);
        KnobDial.Moved += v => mixer.Move(knob, v);
        SoloKey.Click += (_, _) => mixer.Do(e => e.ToggleSolo(channel));
        MuteKey.Click += (_, _) => mixer.Do(e => e.ToggleMute(channel));
        ResetKey.Click += (_, _) => mixer.Move(knob, 0.5);
        AssignKey.Click += (_, _) => assign(channel);
        FaderName.Click += (_, _) => assign(channel);
        KnobName.Click += (_, _) => assign(knob);
        AutomationProperties.SetName(FaderDial, Lang.T($"Fader {channel + 1}", $"Schuif {channel + 1}"));
        AutomationProperties.SetName(KnobDial, Lang.T($"Knob {channel + 1}", $"Draaiknop {channel + 1}"));
    }

    /// <summary>In een smal venster worden de knoppen en de schuif smaller, zodat de meter er nog naast past.</summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        var narrow = availableSize.Width < 116;
        FaderRow.Spacing = narrow ? 3 : 6;
        FaderDial.Width = narrow ? 32 : 44;
        foreach (var key in new[] { SoloKey, MuteKey, AssignKey }) key.Width = narrow ? 30 : 44;
        return base.MeasureOverride(availableSize);
    }

    public void ShowLevel(float level) => Meter.Show(level);

    public void Update(ControlState fader, ControlState knob, bool anySolo)
    {
        var empty = fader.Targets.Count == 0;
        var silenced = anySolo && !fader.Solo && fader.Targets.Any(t => t.Kind is not (TargetKind.Master or TargetKind.Microphone));
        NameText.Text = empty ? Lang.T("Choose an app", "Kies een app") : fader.Label;
        Icon.Show(fader.Targets.FirstOrDefault(), fader.IconPath);
        Icon.IsVisible = !empty;
        FaderDial.Show(empty ? 0 : fader.Position);
        FaderDial.Dimmed = empty || fader.Muted || silenced || !fader.PositionKnown;
        VolumeText.Text = empty || !fader.PositionKnown ? "–" : fader.Muted ? Lang.T("Muted", "Gedempt") : $"{fader.Position * 100:0}%";
        VolumeText.Opacity = FaderDial.Dimmed ? 0.7 : 1;
        MuteKey.Classes.Set("on", fader.Muted);
        SoloKey.Classes.Set("solo", fader.Solo);

        var balance = knob.Role != ControlRole.Volume;
        KnobText.Text = !balance && knob.Targets.Count == 0 ? Lang.T("Empty", "Leeg") : knob.Label;
        KnobDial.Show(knob.PositionKnown ? knob.Position : balance ? 0.5 : 1);
        ResetKey.IsVisible = balance && knob.PositionKnown && Math.Abs(knob.Position - 0.5) > 0.001;
        KnobDial.Dimmed = !balance && (knob.Targets.Count == 0 || knob.Muted);
    }
}
