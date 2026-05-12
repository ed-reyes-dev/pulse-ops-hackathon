using PulseOps.Application.Interfaces;
using PulseOps.Domain.Models;

namespace PulseOps.Application.Services;

public sealed class KpiAggregator(IRequestTelemetryStore telemetryStore) : IKpiAggregator
{
    public async Task<KpiSnapshot> GetSnapshotAsync(TimeSpan window, bool includeInternal = false, CancellationToken cancellationToken = default)
    {
        var now = DateTimeOffset.UtcNow;
        var from = now.Subtract(window);
        var rawMetrics = await telemetryStore.QueryAsync(from, maxItems: 50_000, cancellationToken);
        var metrics = includeInternal ? rawMetrics : TelemetryPathFilter.ExcludeInternal(rawMetrics);

        if (metrics.Count == 0)
        {
            return new KpiSnapshot(
                from,
                now,
                0,
                0,
                0,
                0,
                0,
                1,
                [],
                []);
        }

        var orderedLatencies = metrics.Select(x => x.DurationMs).OrderBy(x => x).ToArray();
        var errors = metrics.Count(x => x.StatusCode >= 500);
        var topSlow = BuildEndpointKpis(metrics)
            .OrderByDescending(x => x.P95LatencyMs)
            .ThenByDescending(x => x.AvgLatencyMs)
            .Take(5)
            .ToArray();

        var topErrors = BuildEndpointKpis(metrics)
            .OrderByDescending(x => x.ErrorRate)
            .ThenByDescending(x => x.ErrorCount)
            .Take(5)
            .ToArray();

        var apdexSatisfied = metrics.Count(x => x.DurationMs <= 300);
        var apdexTolerating = metrics.Count(x => x.DurationMs > 300 && x.DurationMs <= 1200);
        var apdex = (apdexSatisfied + (apdexTolerating / 2.0)) / metrics.Count;

        return new KpiSnapshot(
            from,
            now,
            metrics.Count,
            metrics.Count / Math.Max(window.TotalSeconds, 1),
            errors / (double)metrics.Count,
            Percentile(orderedLatencies, 50),
            Percentile(orderedLatencies, 95),
            apdex,
            topSlow,
            topErrors);
    }

    private static IReadOnlyCollection<EndpointKpi> BuildEndpointKpis(IReadOnlyCollection<RequestTelemetry> metrics)
    {
        return metrics
            .GroupBy(x => x.Path)
            .Select(group =>
            {
                var endpointLatencies = group.Select(x => x.DurationMs).OrderBy(x => x).ToArray();
                var endpointErrors = group.Count(x => x.StatusCode >= 500);

                return new EndpointKpi(
                    group.Key,
                    group.Count(),
                    endpointErrors,
                    group.Average(x => x.DurationMs),
                    Percentile(endpointLatencies, 95),
                    endpointErrors / (double)group.Count());
            })
            .ToArray();
    }

    private static double Percentile(double[] sortedValues, int percentile)
    {
        if (sortedValues.Length == 0)
        {
            return 0;
        }

        var rank = percentile / 100.0 * (sortedValues.Length - 1);
        var lower = (int)Math.Floor(rank);
        var upper = (int)Math.Ceiling(rank);
        if (lower == upper)
        {
            return sortedValues[lower];
        }

        var weight = rank - lower;
        return sortedValues[lower] + (sortedValues[upper] - sortedValues[lower]) * weight;
    }
}