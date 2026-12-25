using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using NanoMixer.App.Platform;
using NanoMixer.Core;

namespace NanoMixer.App.Ui;

/// <summary>Het icoon van een app, of een eigen tekentje voor dingen als hoofdvolume en games.</summary>
public sealed class AppIcon : Control
{
    private static readonly Dictionary<string, Bitmap?> Cache = [];
    private static readonly IPen Line = new Pen(Brushes.White, 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    private static readonly IBrush LetterGround = new SolidColorBrush(Color.Parse("#4A4A52"));

    // Getekend op een vlak van 24 bij 24.
    private static readonly Dictionary<TargetKind, Geometry> Glyphs = new()
    {
        [TargetKind.Master] = Geometry.Parse("M4,9 L8,9 L13,5 L13,19 L8,15 L4,15 Z M16.5,9 A4,4 0 0 1 16.5,15 M19,6 A8,8 0 0 1 19,18"),
        [TargetKind.Microphone] = Geometry.Parse("M9,6 A3,3 0 0 1 15,6 L15,11 A3,3 0 0 1 9,11 Z M6,11 A6,6 0 0 0 18,11 M12,17 L12,21 M9,21 L15,21"),
        [TargetKind.Games] = Geometry.Parse("M7,7 L17,7 A5,5 0 0 1 21.5,13 L21,17 A2,2 0 0 1 17.5,18 L15,15 L9,15 L6.5,18 A2,2 0 0 1 3,17 L2.5,13 A5,5 0 0 1 7,7 M8,9.5 L8,12.5 M6.5,11 L9.5,11 M16,11 L16.1,11"),
        [TargetKind.SystemSounds] = Geometry.Parse("M6,16 L6,11 A6,6 0 0 1 18,11 L18,16 L20,18 L4,18 Z M10,21 L14,21"),
        [TargetKind.OtherApps] = Geometry.Parse("M4,4 L10,4 L10,10 L4,10 Z M14,4 L20,4 L20,10 L14,10 Z M4,14 L10,14 L10,20 L4,20 Z M14,14 L20,14 L20,20 L14,20 Z"),
    };

    private Target? _target;
    private string? _path;

    public void Show(Target? target, string? path)
    {
        if (_target == target && _path == path) return;
        (_target, _path) = (target, path);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (_target is null) return;
        var size = Math.Min(Bounds.Width, Bounds.Height);
        if (_target.Kind != TargetKind.App)
        {
            using (context.PushTransform(Matrix.CreateScale(size / 24, size / 24))) context.DrawGeometry(null, Line, Glyphs[_target.Kind]);
            return;
        }
        if (Load(_target.Exe!, _path) is { } bitmap)
        {
            using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
                context.DrawImage(bitmap, new Rect(0, 0, size, size));
            return;
        }
        context.DrawRectangle(LetterGround, null, new Rect(0, 0, size, size), 5, 5);
        var letter = new FormattedText(_target.Label[..1], System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(Avalonia.Controls.Documents.TextElement.GetFontFamily(this), weight: FontWeight.SemiBold), size * 0.62, Brushes.White);
        context.DrawText(letter, new Point((size - letter.Width) / 2, (size - letter.Height) / 2));
    }

    private static Bitmap? Load(string exe, string? path)
    {
        if (Cache.TryGetValue(exe, out var known) && (known is not null || path is null)) return known;
        if (path is null || !OperatingSystem.IsWindows()) return null;
        return Cache[exe] = ExeIcons.Load(path);
    }
}
