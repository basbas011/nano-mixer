using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace NanoMixer.App.Platform;

[StructLayout(LayoutKind.Sequential)]
internal struct PixelArea
{
    public int Left, Top, Right, Bottom;

    public readonly int Width => Right - Left;
    public readonly int Height => Bottom - Top;
}

/// <summary>Een beeldscherm met de strook waar de taakbalk zit, of zou zitten.</summary>
/// <param name="Name">De naam die Windows geeft, zoals \\.\DISPLAY2.</param>
/// <param name="Taskbar">Null als de taakbalk nu verborgen is of rechtop staat.</param>
internal sealed record Monitor(nint Handle, string Name, bool IsPrimary, PixelArea Bounds, PixelArea? Taskbar);

[SupportedOSPlatform("windows")]
internal static partial class Monitors
{
    private const string PrimaryTaskbar = "Shell_TrayWnd", SecondaryTaskbar = "Shell_SecondaryTrayWnd";
    private const uint Nearest = 2;
    private const double TaskbarHeight = 48;

    /// <summary>Het gekozen scherm, of het hoofdscherm als dat er niet (meer) is.</summary>
    public static Monitor? Find(string? name)
    {
        var all = Handles().Select(Describe).OfType<Monitor>().ToList();
        return all.Find(m => m.Name == name) ?? all.Find(m => m.IsPrimary) ?? all.FirstOrDefault();
    }

    public static Monitor? UnderCursor(out int cursorX)
    {
        GetCursorPos(out var cursor);
        cursorX = cursor.X;
        return Describe(MonitorFromPoint(cursor, Nearest));
    }

    /// <summary>De ruimte rechts op de hoofdtaakbalk die de klok en het systeemvak innemen.</summary>
    public static int TrayWidth(PixelArea taskbar)
    {
        var tray = FindWindowEx(FindWindowEx(0, 0, PrimaryTaskbar, null), 0, "TrayNotifyWnd", null);
        return tray != 0 && GetWindowRect(tray, out var r) && r.Left > taskbar.Left && r.Left < taskbar.Right ? taskbar.Right - r.Left : 300;
    }

    /// <summary>Vult een game, film of presentatie dit scherm? Op een ander scherm maakt dat niet uit.</summary>
    public static unsafe bool HasFullScreen(Monitor monitor)
    {
        if (SHQueryUserNotificationState(out var state) == 0 && state is (3 or 4) && MonitorFromWindow(GetForegroundWindow(), Nearest) == monitor.Handle) return true;

        const uint root = 2;
        var b = monitor.Bounds;
        var window = GetAncestor(WindowFromPoint(new Point { X = b.Left + b.Width / 2, Y = b.Top + b.Height / 2 }), root);
        // Een gemaximaliseerd venster vult een scherm zonder taakbalk ook, maar is geen schermvullende app.
        if (window == 0 || IsZoomed(window) || !GetWindowRect(window, out var r)) return false;
        if (r.Left > b.Left || r.Top > b.Top || r.Right < b.Right || r.Bottom < b.Bottom) return false;
        var buffer = stackalloc char[64];
        var name = new string(buffer, 0, GetClassName(window, buffer, 64));
        return name is not ("Progman" or "WorkerW");
    }

    private static unsafe List<nint> Handles()
    {
        var found = new List<nint>();
        var list = GCHandle.Alloc(found);
        try
        {
            EnumDisplayMonitors(0, 0, &Add, GCHandle.ToIntPtr(list));
        }
        finally
        {
            list.Free();
        }
        return found;

        [UnmanagedCallersOnly]
        static int Add(nint monitor, nint context, nint area, nint data)
        {
            ((List<nint>)GCHandle.FromIntPtr(data).Target!).Add(monitor);
            return 1;
        }
    }

    private static unsafe Monitor? Describe(nint handle)
    {
        var info = new MonitorInfo { Size = sizeof(MonitorInfo) };
        if (!GetMonitorInfo(handle, &info)) return null;
        return new Monitor(handle, new string(info.Name), (info.Flags & 1) != 0, info.Bounds, Taskbar(handle, info.Bounds));
    }

    private static PixelArea? Taskbar(nint monitor, PixelArea bounds)
    {
        foreach (var className in new[] { PrimaryTaskbar, SecondaryTaskbar })
        {
            for (nint window = 0; (window = FindWindowEx(0, window, className, null)) != 0;)
            {
                if (MonitorFromWindow(window, Nearest) != monitor || !GetWindowRect(window, out var bar)) continue;
                // Bij automatisch verbergen schuift hij bijna helemaal van het scherm.
                var inView = Math.Min(bar.Bottom, bounds.Bottom) - Math.Max(bar.Top, bounds.Top) >= bar.Height / 2;
                return bar.Width > bar.Height && inView ? bar : null;
            }
        }
        // Dit scherm heeft geen taakbalk; dan onderaan, op dezelfde hoogte als waar hij zou zitten.
        var dpi = GetDpiForMonitor(monitor, 0, out var x, out _) == 0 ? x : 96;
        return bounds with { Top = bounds.Bottom - (int)(TaskbarHeight * dpi / 96) };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct MonitorInfo
    {
        public int Size;
        public PixelArea Bounds, Work;
        public uint Flags;
        public fixed char Name[32];
    }

    [LibraryImport("user32.dll")]
    private static unsafe partial int EnumDisplayMonitors(nint context, nint clip, delegate* unmanaged<nint, nint, nint, nint, int> callback, nint data);

    [LibraryImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool GetMonitorInfo(nint monitor, MonitorInfo* info);

    [LibraryImport("shcore.dll")]
    private static partial int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromWindow(nint window, uint flags);

    [LibraryImport("user32.dll")]
    private static partial nint MonitorFromPoint(Point point, uint flags);

    [LibraryImport("user32.dll")]
    private static partial nint WindowFromPoint(Point point);

    [LibraryImport("user32.dll")]
    private static partial nint GetAncestor(nint window, uint flags);

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool IsZoomed(nint window);

    [LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static unsafe partial int GetClassName(nint window, char* name, int length);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Point point);

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowEx(nint parent, nint after, string className, string? title);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(nint window, out PixelArea rect);

    [LibraryImport("shell32.dll")]
    private static partial int SHQueryUserNotificationState(out int state);
}
