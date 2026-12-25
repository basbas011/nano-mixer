using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Input;
using Avalonia.Threading;
using NanoMixer.App.Ui;

namespace NanoMixer.App.Platform;

/// <summary>
/// Houdt de mini-balk op zijn plek over de taakbalk. Windows 11 laat apps niet meer echt in de taakbalk
/// zetten, dus dit is een eigen venster dat erboven zweeft en verdwijnt zodra iets schermvullend draait.
/// </summary>
[SupportedOSPlatform("windows")]
internal sealed partial class TaskbarDock
{
    private const int Gap = 8;
    private readonly MiniBar _bar;
    private readonly IMixer _mixer;
    private readonly DispatcherTimer _timer;
    private int? _dragOffset;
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
            _grabX = e.GetPosition(bar).X;
            _dragOffset = _mixer.Snapshot.Config.MiniBarOffset ?? 0;
            e.Pointer.Capture(bar.DragHandle);
        };
        bar.DragHandle.PointerMoved += (_, e) => Drag(e);
        bar.DragHandle.PointerReleased += (_, e) =>
        {
            e.Pointer.Capture(null);
            if (_dragOffset is not { } offset) return;
            _dragOffset = null;
            _mixer.Do(engine => engine.UpdateConfig(engine.Config with { MiniBarOffset = offset }));
        };
    }

    private nint Handle => _bar.TryGetPlatformHandle()?.Handle ?? 0;

    private int Width => (int)Math.Ceiling(_bar.Bounds.Width * _bar.RenderScaling);

    private void Drag(PointerEventArgs e)
    {
        if (_dragOffset is null || Taskbar() is not { } taskbar) return;
        var x = _bar.PointToScreen(e.GetPosition(_bar)).X - (int)(_grabX * _bar.RenderScaling);
        x = Math.Clamp(x, taskbar.Left, Math.Max(taskbar.Left, taskbar.Right - Width));
        _dragOffset = taskbar.Right - Width - x;
        _bar.Position = new PixelPoint(x, _bar.Position.Y);
    }

    private void Place()
    {
        if (_dragOffset is not null) return;
        if (Handle is not (var handle and not 0)) return;
        // Een liggende taakbalk die in beeld is; bij automatisch verbergen schuift hij bijna helemaal van het scherm.
        var visible = Taskbar() is { } bar && bar.Right - bar.Left > bar.Bottom - bar.Top && !IsHidden(bar) && !FullScreen();
        if (!visible)
        {
            ShowWindow(handle, 0);
            return;
        }
        var taskbar = Taskbar()!.Value;
        var offset = _mixer.Snapshot.Config.MiniBarOffset ?? DefaultOffset(taskbar);
        var height = (int)(_bar.Bounds.Height * _bar.RenderScaling);
        var position = new PixelPoint(
            Math.Max(taskbar.Left, taskbar.Right - Width - offset),
            taskbar.Top + (taskbar.Bottom - taskbar.Top - height) / 2);
        if (_bar.Position != position) _bar.Position = position;
        // De taakbalk zet zichzelf bij een klik bovenop; daarom steeds opnieuw vooraan, zonder focus te pakken.
        const uint noSize = 1, noMove = 2, noActivate = 0x10, show = 0x40;
        SetWindowPos(handle, -1, 0, 0, 0, 0, noSize | noMove | noActivate | show);
    }

    private static int DefaultOffset(Rect taskbar)
    {
        var tray = FindWindowEx(FindWindow("Shell_TrayWnd", null), 0, "TrayNotifyWnd", null);
        return tray != 0 && GetWindowRect(tray, out var r) && r.Left > taskbar.Left ? taskbar.Right - r.Left + Gap : 300;
    }

    private static Rect? Taskbar() =>
        FindWindow("Shell_TrayWnd", null) is var window and not 0 && GetWindowRect(window, out var rect) ? rect : null;

    private static bool IsHidden(Rect taskbar)
    {
        const uint nearest = 2;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(MonitorFromWindow(FindWindow("Shell_TrayWnd", null), nearest), ref info)) return false;
        return Math.Min(taskbar.Bottom, info.Monitor.Bottom) - Math.Max(taskbar.Top, info.Monitor.Top) < (taskbar.Bottom - taskbar.Top) / 2;
    }

    /// <summary>Draait er een schermvullende app, game of presentatie?</summary>
    private static bool FullScreen() => SHQueryUserNotificationState(out var state) == 0 && state is (2 or 3 or 4);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect Monitor, Work;
        public uint Flags;
    }

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string className, string? title);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowEx(nint parent, nint after, string className, string? title);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out Rect rect);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint window, uint flags);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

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

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out int state);
}
