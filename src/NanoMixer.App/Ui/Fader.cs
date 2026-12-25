using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace NanoMixer.App.Ui;

/// <summary>Een regelaar van 0 tot 1 die je met muis, muiswiel en pijltjestoetsen bedient.</summary>
public abstract class Dial : Control
{
    private const double WheelStep = 0.04;
    private double _value;
    private bool _dimmed;
    private Point _last;

    static Dial() => FocusableProperty.OverrideDefaultValue<Dial>(true);

    protected Dial() => Cursor = new Cursor(StandardCursorType.Hand);

    /// <summary>De gebruiker heeft de regelaar bewogen.</summary>
    public event Action<double>? Moved;

    public bool Dragging { get; private set; }

    public double Value => _value;

    public bool Dimmed
    {
        get => _dimmed;
        set
        {
            if (_dimmed == value) return;
            _dimmed = value;
            InvalidateVisual();
        }
    }

    /// <summary>Neemt een stand van de mixer over. Tijdens het slepen wint de muis.</summary>
    public void Show(double value)
    {
        if (Dragging || Math.Abs(_value - value) < 0.0005) return;
        _value = value;
        InvalidateVisual();
    }

    internal void Move(double value)
    {
        value = Math.Clamp(value, 0, 1);
        if (value == _value) return;
        _value = value;
        InvalidateVisual();
        Moved?.Invoke(value);
    }

    protected abstract double Drag(Point from, Point to);

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        Dragging = true;
        _last = e.GetPosition(this);
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!Dragging) return;
        var position = e.GetPosition(this);
        Move(Drag(_last, position));
        _last = position;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        Dragging = false;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        Dragging = false;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        Move(_value + e.Delta.Y * WheelStep);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        double? value = e.Key switch
        {
            Key.Up or Key.Right => _value + 0.02,
            Key.Down or Key.Left => _value - 0.02,
            Key.PageUp => _value + 0.1,
            Key.PageDown => _value - 0.1,
            Key.Home => 0,
            Key.End => 1,
            _ => null,
        };
        if (value is not { } v) return;
        Move(v);
        e.Handled = true;
    }

    protected override void OnGotFocus(FocusChangedEventArgs e)
    {
        base.OnGotFocus(e);
        InvalidateVisual();
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        base.OnLostFocus(e);
        InvalidateVisual();
    }

    protected bool ShowFocus => IsFocused && !Dragging;

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer(Dial owner) : ControlAutomationPeer(owner), IRangeValueProvider
    {
        public bool IsReadOnly => false;
        public double Minimum => 0;
        public double Maximum => 100;
        public double Value => owner.Value * 100;
        public double LargeChange => 10;
        public double SmallChange => 2;
        public void SetValue(double value) => owner.Move(value / 100);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
    }
}

/// <summary>De verticale schuif uit het ontwerp.</summary>
public sealed class Fader : Dial
{
    private const double CapHeight = 28;
    private static readonly IBrush Track = new SolidColorBrush(Color.Parse("#0D0D0F"));
    private static readonly IBrush Fill = new SolidColorBrush(Color.Parse("#FF4A4D"));
    private static readonly IBrush Quiet = new SolidColorBrush(Color.Parse("#6B6B73"));
    private static readonly IPen FocusRing = new Pen(Brushes.White, 2);
    private static readonly IBrush Shadow = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0));
    private static readonly IBrush Cap = new LinearGradientBrush
    {
        StartPoint = RelativePoint.TopLeft,
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = { new(Color.Parse("#5E5E66"), 0), new(Color.Parse("#47474E"), 0.5), new(Color.Parse("#36363B"), 1) },
    };

    private double Travel => Math.Max(1, Bounds.Height - CapHeight);

    protected override double Drag(Point from, Point to) => 1 - (to.Y - CapHeight / 2) / Travel;

    public override void Render(DrawingContext context)
    {
        var (w, h) = (Bounds.Width, Bounds.Height);
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var y = CapHeight / 2 + (1 - Value) * Travel;
        context.DrawRectangle(Track, null, new Rect(w / 2 - 3, 0, 6, h), 3, 3);
        context.DrawRectangle(Dimmed ? Quiet : Fill, null, new Rect(w / 2 - 3, y, 6, h - y), 3, 3);
        var cap = new Rect(0, y - CapHeight / 2, w, CapHeight);
        context.DrawRectangle(Shadow, null, cap.Translate(new Vector(0, 3)), 5, 5);
        context.DrawRectangle(Cap, ShowFocus ? FocusRing : null, cap, 5, 5);
        context.FillRectangle(Brushes.White, new Rect(0, y - 1, w, 2));
    }
}

/// <summary>De draaiknop; slepen omhoog draait naar rechts, dubbelklikken zet hem in het midden.</summary>
public sealed class Knob : Dial
{
    private const double Sweep = 270;
    private static readonly IBrush Rim = new SolidColorBrush(Color.Parse("#131315"));
    private static readonly IBrush Face = new SolidColorBrush(Color.Parse("#3A3A40"));
    private static readonly IPen FocusRing = new Pen(Brushes.White, 2);
    private static readonly IPen Mark = new Pen(Brushes.White, 3, lineCap: PenLineCap.Round);
    private static readonly IPen QuietMark = new Pen(new SolidColorBrush(Color.Parse("#7A7A82")), 3, lineCap: PenLineCap.Round);

    public Knob() => DoubleTapped += (_, _) => Move(0.5);

    protected override double Drag(Point from, Point to) => Value + (from.Y - to.Y + to.X - from.X) / 150;

    public override void Render(DrawingContext context)
    {
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var radius = Math.Min(Bounds.Width, Bounds.Height) / 2 - 2;
        context.DrawEllipse(Rim, ShowFocus ? FocusRing : null, center, radius, radius);
        context.DrawEllipse(Face, null, center, radius - 5, radius - 5);
        var angle = (Value - 0.5) * Sweep * Math.PI / 180;
        var direction = new Vector(Math.Sin(angle), -Math.Cos(angle));
        context.DrawLine(Dimmed ? QuietMark : Mark, center + direction * (radius - 18), center + direction * (radius - 8));
    }
}

/// <summary>Een liggend schuifje voor bij de taakbalk.</summary>
public sealed class MiniFader : Dial
{
    private static readonly IBrush Track = new SolidColorBrush(Color.Parse("#55555C"));
    private static readonly IBrush Fill = new SolidColorBrush(Color.Parse("#FF4A4D"));
    private static readonly IBrush Quiet = new SolidColorBrush(Color.Parse("#8A8A92"));

    protected override double Drag(Point from, Point to) => (to.X - 4) / Math.Max(1, Bounds.Width - 8);

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        var y = Bounds.Height / 2;
        var x = 4 + Value * (Bounds.Width - 8);
        context.DrawRectangle(Track, null, new Rect(2, y - 1.5, Bounds.Width - 4, 3), 1.5, 1.5);
        context.DrawRectangle(Dimmed ? Quiet : Fill, null, new Rect(2, y - 1.5, x - 2, 3), 1.5, 1.5);
        context.DrawEllipse(Brushes.White, null, new Point(x, y), 4, 4);
    }
}
