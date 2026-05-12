namespace PulseOps.Domain.Models;

public sealed record KpiSnapshot(
    DateTimeOffset WindowStartUtc,
    DateTimeOffset WindowEndUtc,
    int TotalRequests,
    double RequestsPerSecond,
    double ErrorRate,
    double P50LatencyMs,
    double P95LatencyMs,
    double Apdex,
    IReadOnlyCollection<EndpointKpi> TopSlowEndpoints,
    IReadOnlyCollection<EndpointKpi> TopErrorEndpoints);

public sealed record EndpointKpi(
    string Path,
    int TotalRequests,
    int ErrorCount,
    double AvgLatencyMs,
    double P95LatencyMs,
    double ErrorRate);