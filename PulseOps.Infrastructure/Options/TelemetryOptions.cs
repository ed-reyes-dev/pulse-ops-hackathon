namespace PulseOps.Infrastructure.Options;

public sealed class TelemetryOptions
{
    public const string SectionName = "Telemetry";

    public string ServiceName { get; init; } = "pulse-ops-api";
    public string Environment { get; init; } = "dev";
    public int MaxInMemoryMetrics { get; init; } = 25_000;
}