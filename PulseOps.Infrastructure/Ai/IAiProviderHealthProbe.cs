namespace PulseOps.Infrastructure.Ai;

public interface IAiProviderHealthProbe
{
    Task<AiProviderProbeResult> ProbeAsync(CancellationToken cancellationToken = default);
}

public sealed record AiProviderProbeResult(
    bool Attempted,
    bool Reachable,
    int? StatusCode,
    double DurationMs,
    string? Error);