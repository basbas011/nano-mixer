using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace NanoMixer.App.Platform;

/// <summary>Kijkt rechtstreeks bij Windows welke USB-apparaten nu zijn aangesloten, buiten de MIDI-lijst om.</summary>
[SupportedOSPlatform("windows")]
internal static partial class Usb
{
    private const string NanoKontrol2Id = "VID_0944&PID_0117";
    private const uint ByEnumerator = 0x1, PresentOnly = 0x100;

    public static bool HasNanoKontrol2() => DeviceIds().Any(id => id.Contains(NanoKontrol2Id, StringComparison.OrdinalIgnoreCase));

    internal static unsafe string[] DeviceIds()
    {
        const uint flags = ByEnumerator | PresentOnly;
        if (GetListSize(out var length, "USB", flags) != 0 || length == 0) return [];
        var buffer = new char[length];
        fixed (char* p = buffer)
        {
            if (GetList("USB", p, length, flags) != 0) return [];
        }
        return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
    }

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_List_SizeW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint GetListSize(out uint length, string filter, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_ListW", StringMarshalling = StringMarshalling.Utf16)]
    private static unsafe partial uint GetList(string filter, char* buffer, uint length, uint flags);
}
