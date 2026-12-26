using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace NanoMixer.App.Audio;

/// <summary>
/// Kiest de standaarduitvoer van Windows. Microsoft biedt daar geen officiële functie voor;
/// dit is dezelfde interne functie die andere geluidsprogramma's al sinds Windows 7 gebruiken.
/// </summary>
[SupportedOSPlatform("windows")]
internal static partial class DefaultOutput
{
    private static readonly Guid PolicyConfigClass = new("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9");
    private static readonly Guid PolicyConfigInterface = new("F8679F50-850A-41CF-9C72-430F290290C8");
    private const int ReleaseSlot = 2, SetDefaultEndpointSlot = 13;
    private const uint AllServers = 0x17;

    // Gewoon geluid, multimedia en gesprekken gaan samen mee, net als in het geluidsmenu van Windows.
    private const int RoleCount = 3;

    public static unsafe void Set(string deviceId)
    {
        Marshal.ThrowExceptionForHR(CoCreateInstance(PolicyConfigClass, 0, AllServers, PolicyConfigInterface, out var policy));
        var methods = *(void***)policy;
        try
        {
            fixed (char* id = deviceId)
            {
                for (var role = 0; role < RoleCount; role++)
                    Marshal.ThrowExceptionForHR(((delegate* unmanaged[Stdcall]<nint, char*, int, int>)methods[SetDefaultEndpointSlot])(policy, id, role));
            }
        }
        finally
        {
            ((delegate* unmanaged[Stdcall]<nint, uint>)methods[ReleaseSlot])(policy);
        }
    }

    [LibraryImport("ole32.dll")]
    private static partial int CoCreateInstance(in Guid classId, nint outer, uint context, in Guid interfaceId, out nint instance);
}
