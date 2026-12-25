using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using NanoMixer.Core;

namespace NanoMixer.App.Ui;

/// <summary>
/// Kleine icoontjes met schuifjes op de taakbalk. Klik op een icoon om te dempen,
/// rechtsklik om het grote venster te openen.
/// </summary>
public sealed partial class MiniBar : Window
{
    private readonly Dictionary<int, (Control Root, AppIcon Icon, MiniFader Fader)> _items = [];
    private readonly IMixer _mixer = null!;

    public MiniBar() => InitializeComponent();

    public MiniBar(IMixer mixer, Action open) : this()
    {
        _mixer = mixer;
        for (var i = 0; i < MixerConfig.FaderCount; i++) Add(i);
        PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed) open();
        };
        void Changed() => Dispatcher.UIThread.Post(Refresh);
        _mixer.Changed += Changed;
        Closed += (_, _) => _mixer.Changed -= Changed;
        Refresh();
    }

    internal Control DragHandle => Grip;

    private void Add(int channel)
    {
        var icon = new AppIcon { Width = 20, Height = 20 };
        var mute = new Button { Content = icon, Padding = new(8, 2), Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Center, Focusable = false };
        mute.Click += (_, _) => _mixer.Do(e => e.ToggleMute(channel));
        var fader = new MiniFader { Width = 48, Height = 16, Focusable = false };
        fader.Moved += v => _mixer.Do(e => e.SetPosition(channel, v));
        var root = new StackPanel { Children = { mute, fader }, VerticalAlignment = VerticalAlignment.Center };
        _items[channel] = (root, icon, fader);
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
            ToolTip.SetTip(item.Root, control.Muted ? $"{control.Label}: gedempt" : $"{control.Label}: {control.Position * 100:0}%");
        }
    }
}
