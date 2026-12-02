using DeskOSD.Core.Models;

namespace DeskOSD.Core.Services;

public sealed record MonitorLoadResult(
    MonitorInfo Monitor,
    IReadOnlyList<VcpFeatureState> Features);

public interface IMonitorService : IAsyncDisposable
{
    Task<IReadOnlyList<MonitorInfo>> GetMonitorsAsync(CancellationToken cancellationToken = default);
    Task<MonitorLoadResult> LoadMonitorFeaturesAsync(string monitorId, CancellationToken cancellationToken = default);
    Task<VcpReadResult> ReadRawVcpAsync(string monitorId, byte vcpCode, CancellationToken cancellationToken = default);
    Task<bool> SetVcpAsync(string monitorId, byte vcpCode, ushort value, bool coalesce = false, CancellationToken cancellationToken = default);
    Task<bool> SaveCurrentSettingsAsync(string monitorId, CancellationToken cancellationToken = default);
}
