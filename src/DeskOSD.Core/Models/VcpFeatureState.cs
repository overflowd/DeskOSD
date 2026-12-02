namespace DeskOSD.Core.Models;

public sealed record VcpFeatureState(
    byte Code,
    string Name,
    VcpCategory Category,
    VcpControlKind ControlKind,
    ushort CurrentValue,
    ushort MaxValue,
    bool IsReadable,
    bool RequiresConfirmation,
    string? ConfirmationMessage,
    IReadOnlyList<VcpOption> Options,
    bool IsVendorSpecific,
    bool IsFallbackUnverified,
    ushort DefaultWriteValue = 1,
    string? Description = null,
    bool IsProtocolInternal = false);
