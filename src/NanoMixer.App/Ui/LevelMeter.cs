using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace NanoMixer.App.Ui;

/// <summary>Een geluidsmeter: groen, en even rood zodra het geluid de limiet raakt.</summary>
public sealed class LevelMeter : Control
{
    public static readonly StyledProperty<Orientation> OrientationProperty = AvaloniaProperty.Register<LevelMeter, Orientation>(nameof(Orientation));

    private const double FloorDecibels = 50;
    private const float Limit = 0.99f;
    private const double FallPerUpdate = 0.05;
    private const int LimitUpdates = 15;
    private static readonly IBrush Ground = new SolidColorBrush(Color.Parse("#0D0D0F"));
    private static readonly IBrush Good = new SolidColorBrush(Color.Parse("#3FCF7F"));
    private static readonly IBrush Bad = new SolidColorBrush(Color.Parse("#FF2B2F"));
    private int _limitLeft;

    public Orientation Orientation
    {
        get => GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    /// <summary>De getekende lengte, van 0 tot 1.</summary>
    internal double Length { get; private set; }

    internal bool AtLimit => _limitLeft > 0;

    /// <param name="peak">Het hardste punt sinds de vorige keer, waarbij 1 de limiet is.</param>
    public void Show(float peak)
    {
        // In decibel, zoals het oor het hoort; anders beweegt zacht geluid bijna niet. Hij zakt rustig terug.
        var target = peak <= 0 ? 0 : Math.Clamp(1 + 20 * Math.Log10(peak) / FloorDecibels, 0, 1);
        var length = Math.Max(target, Math.Max(0, Length - FallPerUpdate));
        var limitLeft = peak >= Limit ? LimitUpdates : Math.Max(0, _limitLeft - 1);
        if (Math.Abs(length - Length) < 0.002 && limitLeft > 0 == AtLimit)
        {
            _limitLeft = limitLeft;
            return;
        }
        (Length, _limitLeft) = (length, limitLeft);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var (w, h) = (Bounds.Width, Bounds.Height);
        var radius = Math.Min(w, h) / 2;
        context.DrawRectangle(Ground, null, new Rect(0, 0, w, h), radius, radius);
        if (Length <= 0) return;
        var bar = Orientation == Orientation.Horizontal ? new Rect(0, 0, w * Length, h) : new Rect(0, h * (1 - Length), w, h * Length);
        context.DrawRectangle(AtLimit ? Bad : Good, null, bar, radius, radius);
    }
}
