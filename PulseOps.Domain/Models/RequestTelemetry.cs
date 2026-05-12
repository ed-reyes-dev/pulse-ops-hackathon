namespace PulseOps.Domain.Models;

public sealed record RequestTelemetry(
    string TraceId,
    string Method,
    string Path,
    int StatusCode,
    double DurationMs,
    DateTimeOffset TimestampUtc,
    string Service,
    string Environment);