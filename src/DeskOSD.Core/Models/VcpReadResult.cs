namespace DeskOSD.Core.Models;

public sealed record VcpReadResult(
    bool Success,
    ushort CurrentValue,
    ushort MaxValue,
    bool IsContinuous,
    string? ErrorMessage = null);
