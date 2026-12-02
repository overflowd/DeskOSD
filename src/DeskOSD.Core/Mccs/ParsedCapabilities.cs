namespace DeskOSD.Core.Mccs;

public sealed record ParsedCapabilities(
    string? Model,
    string? MccsVersion,
    IReadOnlyDictionary<byte, IReadOnlyList<ushort>> VcpCodes);
