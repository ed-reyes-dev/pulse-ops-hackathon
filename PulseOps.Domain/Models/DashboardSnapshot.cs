namespace PulseOps.Domain.Models;

public sealed record DashboardSnapshot(
    DateTimeOffset WindowStartUtc,
    DateTimeOffset WindowEndUtc,
    int BucketSeconds,
    KpiSnapshot Kpis,
    IReadOnlyCollection<DashboardTimeBucket> Timeseries,
    IReadOnlyCollection<EndpointKpi> TopSlowEndpoints,
    IReadOnlyCollection<EndpointKpi> TopErrorEndpoints);

public sealed record DashboardTimeBucket(
    DateTimeOffset BucketStartUtc,
    int Requests,
    double ErrorRate,
    double AvgLatencyMs,
    double P95LatencyMs);