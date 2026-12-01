namespace DeskOSD.Core.Models;

public sealed record MonitorInfo(
    string Id,
    string FriendlyName,
    string RawDescription,
    string DeviceName,
    bool IsPrimary,
    string? CapabilitiesRaw = null,
    string? ModelName = null,
    string? MccsVersion = null,
    bool SupportsDdcCi = true,
    bool IsFallbackMode = false,
    string? ErrorMessage = null);
