using PulseOps.Domain.Models;

namespace PulseOps.Application.Interfaces;

public interface IKpiAggregator
{
    Task<KpiSnapshot> GetSnapshotAsync(TimeSpan window, bool includeInternal = false, CancellationToken cancellationToken = default);
}