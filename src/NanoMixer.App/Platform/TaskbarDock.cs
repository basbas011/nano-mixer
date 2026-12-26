using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Input;
using Avalonia.Threading;
using NanoMixer.App.Ui;

namespace NanoMixer.App.Platform;

/// <summary>
/// Houdt de mini-balk op zijn plek over de taakbalk van het gekozen scherm. Windows 11 laat apps niet meer echt in de
/// taakbalk zetten, dus dit is een eigen venster dat erboven zweeft en verdwijnt zodra iets dat scherm vult.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed partial class TaskbarDock
{
    private const int Gap = 8;
    private readonly MiniBar _bar;
    private readonly IMixer _mixer;
    private readonly DispatcherTimer _timer;
    private (string Screen, int Offset)? _dropped;
    private bool _dragging;
    private double _grabX;

    public TaskbarDock(MiniBar bar, IMixer mixer)
    {
        _bar = bar;
        _mixer = mixer;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, (_, _) => Place());
        bar.Opened += (_, _) =>
        {
            if (Handle is var handle and not 0)
            {
                // Niet de focus pakken en niet in Alt+Tab verschijnen.
                const int exStyle = -20;
                const nint noActivate = 0x08000000, toolWindow = 0x80;
                SetWindowLongPtr(handle, exStyle, GetWindowLongPtr(handle, exStyle) | noActivate | toolWindow);
            }
            Place();
            _timer.Start();
        };
        bar.Closed += (_, _) => _timer.Stop();
        bar.SizeChanged += (_, _) => Place();
        bar.DragHandle.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(bar).Properties.IsLeftButtonPressed) return;
            _grabX = e.GetPosition(bar).X;
            _dragging = true;
            e.Pointer.Capture(bar.DragHandle);
        };
        bar.DragHandle.PointerMoved += (_, _) => Drag();
        bar.DragHandle.PointerReleased += (_, e) => e.Pointer.Capture(null);
        bar.DragHandle.PointerCaptureLost += (_, _) =>
        {
            _dragging = false;
            if (_dropped is not { } place) return;
            _dropped = null;
            _mixer.Do(engine => engine.UpdateConfig(engine.Config with { MiniBarScreen = place.Screen, MiniBarOffset = place.Offset }));
        };
    }

    private nint Handle => _bar.TryGetPlatformHandle()?.Handle ?? 0;

    private int Width => (int)Math.Ceiling(_bar.Bounds.Width * _bar.RenderScaling);

    private void Drag()
    {
        // Ook over de rand naar een ander scherm: de muis bepaalt op welk scherm de balk staat.
        if (!_dragging || Monitors.UnderCursor(out var cursorX) is not { Taskbar: { } taskbar } monitor) return;
        var offset = taskbar.Right - Width - (cursorX - (int)(_grabX * _bar.RenderScaling));
        offset = Math.Clamp(offset, 0, Math.Max(0, taskbar.Width - Width));
        _dropped = (monitor.Name, offset);
        MoveTo(taskbar, offset);
    }

    private void Place()
    {
        if (_dragging || Handle is not (var handle and not 0)) return;
        var config = _mixer.Snapshot.Config;
        if (Monitors.Find(config.MiniBarScreen) is not { Taskbar: { } taskbar } monitor || Monitors.HasFullScreen(monitor))
        {
            ShowWindow(handle, 0);
            return;
        }
        MoveTo(taskbar, config.MiniBarOffset ?? Monitors.TrayWidth(taskbar) + Gap);
        // De taakbalk zet zichzelf bij een klik bovenop; daarom steeds opnieuw vooraan, zonder focus te pakken.
        const uint noSize = 1, noMove = 2, noActivate = 0x10, show = 0x40;
        SetWindowPos(handle, -1, 0, 0, 0, 0, noSize | noMove | noActivate | show);
    }

    private void MoveTo(PixelArea taskbar, int offset)
    {
        var height = (int)(_bar.Bounds.Height * _bar.RenderScaling);
        var position = new PixelPoint(Math.Max(taskbar.Left, taskbar.Right - Width - offset), taskbar.Top + (taskbar.Height - height) / 2);
        if (_bar.Position != position) _bar.Position = position;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(nint window, int command);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static partial nint GetWindowLongPtr(nint window, int index);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static partial nint SetWindowLongPtr(nint window, int index, nint value);
}
