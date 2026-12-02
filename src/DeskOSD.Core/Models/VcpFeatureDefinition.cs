namespace DeskOSD.Core.Models;

public sealed record VcpFeatureDefinition(
    byte Code,
    string Name,
    VcpCategory Category,
    VcpControlKind ControlKind,
    bool RequiresConfirmation,
    string? ConfirmationMessage,
    IReadOnlyDictionary<ushort, string> KnownValues,
    bool IsUniversalEnum = false,
    ushort DefaultWriteValue = 1,
    string? Description = null,
    bool IsProtocolInternal = false);
