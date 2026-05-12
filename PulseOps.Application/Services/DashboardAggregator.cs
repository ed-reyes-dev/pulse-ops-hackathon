using PulseOps.Application.Interfaces;
using PulseOps.Domain.Models;

namespace PulseOps.Application.Services;

public sealed class DashboardAggregator(
    IRequestTelemetryStore telemetryStore,
    IKpiAggregator kpiAggregator) : IDashboardAggregator
{
    public async Task<DashboardSnapshot> GetSnapshotAsync(TimeSpan window, int bucketSeconds, bool includeInternal = false, CancellationToken cancellationToken = default)
    {
        bucketSeconds = Math.Clamp(bucketSeconds, 5, 300);

        var now = DateTimeOffset.UtcNow;
        var from = now.Subtract(window);
        var kpis = await kpiAggregator.GetSnapshotAsync(window, includeInternal, cancellationToken);
        var rawMetrics = await telemetryStore.QueryAsync(from, maxItems: 50_000, cancellationToken);
        var metrics = includeInternal ? rawMetrics : TelemetryPathFilter.ExcludeInternal(rawMetrics);

        var bucketCount = Math.Max(1, (int)Math.Ceiling(window.TotalSeconds / bucketSeconds));
        var bucketSpan = TimeSpan.FromSeconds(bucketSeconds);

        var groupedByBucket = metrics
            .GroupBy(metric =>
            {
                var delta = metric.TimestampUtc - from;
                var index = (int)(delta.TotalSeconds / bucketSeconds);
                return Math.Clamp(index, 0, bucketCount - 1);
            })
            .ToDictionary(group => group.Key, group => group.ToArray());

        var timeseries = new List<DashboardTimeBucket>(bucketCount);
        for (var bucket = 0; bucket < bucketCount; bucket++)
        {
            var bucketStart = from.AddSeconds(bucket * bucketSeconds);
            if (!groupedByBucket.TryGetValue(bucket, out var values) || values.Length == 0)
            {
                timeseries.Add(new DashboardTimeBucket(bucketStart, 0, 0, 0, 0));
                continue;
            }

            var sortedLatencies = values.Select(x => x.DurationMs).OrderBy(x => x).ToArray();
            var errorCount = values.Count(x => x.StatusCode >= 500);
            timeseries.Add(new DashboardTimeBucket(
                bucketStart,
                values.Length,
                errorCount / (double)values.Length,
                values.Average(x => x.DurationMs),
                Percentile(sortedLatencies, 95)));
        }

        return new DashboardSnapshot(
            from,
            now,
            bucketSeconds,
            kpis,
            timeseries,
            kpis.TopSlowEndpoints,
            kpis.TopErrorEndpoints);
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