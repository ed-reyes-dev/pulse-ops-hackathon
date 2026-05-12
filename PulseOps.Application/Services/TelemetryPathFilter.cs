using PulseOps.Domain.Models;

namespace PulseOps.Application.Services;

public static class TelemetryPathFilter
{
    public static bool IsInternalPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return path.StartsWith("/api/observability", StringComparison.OrdinalIgnoreCase)
               || path.Equals("/dashboard", StringComparison.OrdinalIgnoreCase)
               || path.Equals("/dashboard.html", StringComparison.OrdinalIgnoreCase)
               || path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase);
    }

    public static IReadOnlyCollection<RequestTelemetry> ExcludeInternal(IReadOnlyCollection<RequestTelemetry> metrics)
    {
        return metrics.Where(x => !IsInternalPath(x.Path)).ToArray();
    }
}