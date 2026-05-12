using PulseOps.Domain.Models;

namespace PulseOps.Application.Interfaces;

public interface IDashboardAggregator
{
    Task<DashboardSnapshot> GetSnapshotAsync(TimeSpan window, int bucketSeconds, bool includeInternal = false, CancellationToken cancellationToken = default);
}