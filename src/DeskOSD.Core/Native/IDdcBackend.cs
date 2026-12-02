using DeskOSD.Core.Models;

namespace DeskOSD.Core.Native;

public sealed record EnumeratedPhysicalMonitor(
    string Id,
    string FriendlyName,
    string RawDescription,
    string DeviceName,
    bool IsPrimary,
    IntPtr Handle);

public interface IDdcBackend
{
    IReadOnlyList<EnumeratedPhysicalMonitor> EnumerateMonitors();
    void DestroyMonitorHandle(IntPtr handle);
    bool TryGetCapabilitiesString(IntPtr handle, out string capabilities);
    VcpReadResult GetVcpFeature(IntPtr handle, byte vcpCode);
    bool SetVcpFeature(IntPtr handle, byte vcpCode, ushort newValue);
    bool SaveCurrentSettings(IntPtr handle);
}
