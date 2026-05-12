using System.Collections.Concurrent;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Models;
using PulseOps.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace PulseOps.Infrastructure.Telemetry;

public sealed class InMemoryRequestTelemetryStore(IOptions<TelemetryOptions> options) : IRequestTelemetryStore
{
    private readonly ConcurrentQueue<RequestTelemetry> _metrics = new();
    private readonly int _capacity = Math.Max(options.Value.MaxInMemoryMetrics, 1_000);

    public Task AddAsync(RequestTelemetry metric, CancellationToken cancellationToken = default)
    {
        _metrics.Enqueue(metric);

        while (_metrics.Count > _capacity)
        {
            _metrics.TryDequeue(out _);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<RequestTelemetry>> QueryAsync(DateTimeOffset fromUtc, int maxItems, CancellationToken cancellationToken = default)
    {
        var result = _metrics
            .Where(x => x.TimestampUtc >= fromUtc)
            .TakeLast(Math.Max(maxItems, 1))
            .ToArray();

        return Task.FromResult<IReadOnlyCollection<RequestTelemetry>>(result);
    }

    public Task<IReadOnlyCollection<RequestTelemetry>> GetRecentAsync(int maxItems, CancellationToken cancellationToken = default)
    {
        var result = _metrics
            .TakeLast(Math.Max(maxItems, 1))
            .ToArray();

        return Task.FromResult<IReadOnlyCollection<RequestTelemetry>>(result);
    }
}