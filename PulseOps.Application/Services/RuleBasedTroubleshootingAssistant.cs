using PulseOps.Application.Interfaces;
using PulseOps.Domain.Models;

namespace PulseOps.Application.Services;

public sealed class RuleBasedTroubleshootingAssistant(
    IKpiAggregator kpiAggregator,
    IRequestTelemetryStore telemetryStore) : ITroubleshootingAssistant
{
    public async Task<TroubleshootResult> AnalyzeAsync(string issueDescription, TimeSpan window, CancellationToken cancellationToken = default)
    {
        var snapshot = await kpiAggregator.GetSnapshotAsync(window, includeInternal: false, cancellationToken: cancellationToken);
        var recent = await telemetryStore.QueryAsync(DateTimeOffset.UtcNow.Subtract(window), 5_000, cancellationToken);
        var issue = issueDescription.Trim();

        var causes = new List<string>();
        var actions = new List<string>();
        var severity = "low";

        if (snapshot.ErrorRate >= 0.1)
        {
            severity = "high";
            causes.Add("Elevated 5xx error rate indicates unstable dependencies or unhandled exceptions.");
            actions.Add("Inspect top failing endpoint owners and exception logs for correlated trace IDs.");
            actions.Add("Enable temporary circuit breaker/fallback path for the worst offending dependency.");
        }

        if (snapshot.P95LatencyMs >= 1_000)
        {
            severity = severity == "high" ? "high" : "medium";
            causes.Add("High P95 latency suggests downstream saturation, thread-pool starvation, or expensive queries.");
            actions.Add("Check DB and HTTP dependency durations for slow spans around the same timestamps.");
            actions.Add("Scale out replicas or tune connection pools to reduce queueing pressure.");
        }

        if (snapshot.Apdex < 0.85)
        {
            severity = severity == "high" ? "high" : "medium";
            causes.Add("Low Apdex indicates degraded user experience even for successful responses.");
            actions.Add("Prioritize optimization for the top slow endpoints from KPI output.");
        }

        if (issue.Contains("timeout", StringComparison.OrdinalIgnoreCase))
        {
            causes.Add("Issue description mentions timeouts; likely contention or retry storm in a dependency.");
            actions.Add("Lower timeout slightly below upstream timeout and add jittered retries with idempotency checks.");
        }

        if (issue.Contains("database", StringComparison.OrdinalIgnoreCase) || issue.Contains("sql", StringComparison.OrdinalIgnoreCase))
        {
            causes.Add("Issue description points to database bottlenecks or blocking.");
            actions.Add("Capture slow query plans and verify index/selectivity for hot read paths.");
        }

        var topFailing = recent
            .Where(x => x.StatusCode >= 500)
            .GroupBy(x => x.Path)
            .OrderByDescending(g => g.Count())
            .Take(3)
            .Select(g => $"{g.Key} ({g.Count()} errors)")
            .ToArray();

        if (topFailing.Length > 0)
        {
            causes.Add($"Most failing endpoints in current window: {string.Join(", ", topFailing)}.");
            actions.Add("Start incident mitigation with the highest-error endpoint first to maximize recovery impact.");
        }

        if (causes.Count == 0)
        {
            causes.Add("No strong anomaly pattern detected in current window.");
            actions.Add("Expand time window to 15-30 minutes and compare with baseline traffic profile.");
        }

        return new TroubleshootResult(
            severity,
            $"Analyzed {snapshot.TotalRequests} requests across the last {window.TotalMinutes:0} minutes.",
            causes.Distinct().ToArray(),
            actions.Distinct().ToArray());
    }
}