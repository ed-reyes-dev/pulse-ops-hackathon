using PulseOps.Domain.Models;

namespace PulseOps.Application.Interfaces;

public interface IRequestTelemetryStore
{
    Task AddAsync(RequestTelemetry metric, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<RequestTelemetry>> QueryAsync(DateTimeOffset fromUtc, int maxItems, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<RequestTelemetry>> GetRecentAsync(int maxItems, CancellationToken cancellationToken = default);
}