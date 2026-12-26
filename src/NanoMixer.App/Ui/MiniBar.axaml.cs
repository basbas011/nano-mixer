using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using NanoMixer.Core;

namespace NanoMixer.App.Ui;

/// <summary>
/// Kleine icoontjes met schuifjes op de taakbalk. Klik op een icoon om te dempen,
/// het tandwieltje of rechtsklik opent het grote venster.
/// </summary>
public sealed partial class MiniBar : Window
{
    private readonly Dictionary<int, (Control Root, AppIcon Icon, MiniFader Fader, LevelMeter Meter)> _items = [];
    private readonly IMixer _mixer = null!;

    public MiniBar() => InitializeComponent();

    public MiniBar(IMixer mixer, Action open) : this()
    {
        _mixer = mixer;
        for (var i = 0; i < MixerConfig.FaderCount; i++) Add(i);
        OpenKey.Click += (_, _) => open();
        PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed) open();
        };
        var changed = Coalesce.OnUiThread(Refresh);
        _mixer.Changed += changed;
        Closed += (_, _) => _mixer.Changed -= changed;
        LevelFeed.Attach(this, _mixer, levels =>
        {
            foreach (var (channel, item) in _items) item.Meter.Show(levels[channel]);
        });
        Refresh();
    }

    internal Control DragHandle => Grip;

    private void Add(int channel)
    {
        var icon = new AppIcon { Width = 20, Height = 20 };
        var mute = new Button { Content = icon, Padding = new(8, 2), Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center, Focusable = false };
        mute.Click += (_, _) => _mixer.Do(e => e.ToggleMute(channel));
        var fader = new MiniFader { Width = 48, Height = 12, Focusable = false };
        fader.Moved += v => _mixer.Move(channel, v);
        var meter = new LevelMeter { Width = 44, Height = 3 };
        var root = new StackPanel { Children = { mute, fader, meter }, VerticalAlignment = VerticalAlignment.Center };
        _items[channel] = (root, icon, fader, meter);
        Items.Children.Add(root);
    }

    private void Refresh()
    {
        var state = _mixer.Snapshot;
        foreach (var (channel, item) in _items)
        {
            var control = state.Controls[channel];
            item.Root.IsVisible = control.Targets.Count > 0;
            item.Icon.Show(control.Targets.FirstOrDefault(), control.IconPath);
            item.Icon.Opacity = control.Muted ? 0.35 : 1;
            item.Fader.Show(control.Position);
            item.Fader.Dimmed = control.Muted || !control.PositionKnown;
            ToolTip.SetTip(item.Root, control.Muted ? Lang.T($"{control.Label}: muted", $"{control.Label}: gedempt") : $"{control.Label}: {control.Position * 100:0}%");
        }
    }
}
