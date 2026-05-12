using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PulseOps.Application.Interfaces;
using PulseOps.Application.Services;
using PulseOps.Domain.Models;
using PulseOps.Infrastructure.Options;

namespace PulseOps.Infrastructure.Ai;

public sealed class OpenAiTroubleshootingAssistant(
    HttpClient httpClient,
    IOptions<AiAssistantOptions> options,
    IKpiAggregator kpiAggregator,
    IRequestTelemetryStore telemetryStore,
    RuleBasedTroubleshootingAssistant fallbackAssistant,
    ILogger<OpenAiTroubleshootingAssistant> logger) : ITroubleshootingAssistant
{
    public async Task<TroubleshootResult> AnalyzeAsync(string issueDescription, TimeSpan window, CancellationToken cancellationToken = default)
    {
        var fallback = await fallbackAssistant.AnalyzeAsync(issueDescription, window, cancellationToken);
        var settings = options.Value;
        var provider = AiProviderResolver.ResolveProviderMode(settings);

        if (!AiProviderResolver.HasRequiredConfiguration(settings, provider))
        {
            return fallback;
        }

        try
        {
            var snapshot = await kpiAggregator.GetSnapshotAsync(window, includeInternal: false, cancellationToken: cancellationToken);
            var recent = await telemetryStore.GetRecentAsync(500, cancellationToken);

            var topErrors = recent
                .Where(x => x.StatusCode >= 500)
                .GroupBy(x => x.Path)
                .OrderByDescending(g => g.Count())
                .Take(5)
                .Select(g => new { path = g.Key, errors = g.Count() })
                .ToArray();

            var request = BuildChatRequest(settings, provider, issueDescription, window, snapshot, fallback, topErrors);
            var endpoint = AiProviderResolver.ResolveEndpoint(settings, provider);
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);

            if (provider == "AzureOpenAI")
            {
                httpRequest.Headers.Add("api-key", settings.ApiKey);
            }
            else
            {
                httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
            }

            httpRequest.Content = new StringContent(request, Encoding.UTF8, "application/json");

            using var response = await httpClient.SendAsync(httpRequest, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("AI assistant call failed with status code {StatusCode}.", response.StatusCode);
                return fallback;
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            var parsed = TryParseResponse(content);
            return parsed ?? fallback;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "AI assistant failed; using fallback assistant.");
            return fallback;
        }
    }

    private static string BuildChatRequest(
        AiAssistantOptions settings,
        string provider,
        string issueDescription,
        TimeSpan window,
        KpiSnapshot snapshot,
        TroubleshootResult fallback,
        object[] topErrors)
    {
        var prompt = $$"""
You are an SRE assistant for an ASP.NET Core APM system.
Return STRICT JSON with fields:
- severity: one of low|medium|high
- summary: short string
- probableCauses: string[]
- recommendedActions: string[]

Context:
- Issue: {{issueDescription}}
- WindowMinutes: {{window.TotalMinutes:0}}
- TotalRequests: {{snapshot.TotalRequests}}
- RequestsPerSecond: {{snapshot.RequestsPerSecond:F2}}
- ErrorRate: {{snapshot.ErrorRate:P2}}
- P50LatencyMs: {{snapshot.P50LatencyMs:F2}}
- P95LatencyMs: {{snapshot.P95LatencyMs:F2}}
- Apdex: {{snapshot.Apdex:F2}}
- TopSlowEndpoints: {{JsonSerializer.Serialize(snapshot.TopSlowEndpoints)}}
- TopErrorEndpoints: {{JsonSerializer.Serialize(snapshot.TopErrorEndpoints)}}
- RecentTopErrors: {{JsonSerializer.Serialize(topErrors)}}
- BaselineHeuristicSummary: {{fallback.Summary}}
- BaselineHeuristicCauses: {{JsonSerializer.Serialize(fallback.ProbableCauses)}}
- BaselineHeuristicActions: {{JsonSerializer.Serialize(fallback.RecommendedActions)}}
""";

        var messages = new object[]
        {
            new
            {
                role = "system",
                content = "You are a concise production incident assistant. Return JSON only."
            },
            new
            {
                role = "user",
                content = prompt
            }
        };

        object payload;
        if (provider == "AzureOpenAI")
        {
            payload = new
            {
                temperature = settings.Temperature,
                messages
            };
        }
        else
        {
            payload = new
            {
                model = settings.Model,
                temperature = settings.Temperature,
                messages
            };
        }

        return JsonSerializer.Serialize(payload);
    }

    private static TroubleshootResult? TryParseResponse(string responseJson)
    {
        using var outerDoc = JsonDocument.Parse(responseJson);
        if (!outerDoc.RootElement.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0)
        {
            return null;
        }

        var content = choices[0].GetProperty("message").GetProperty("content").GetString();
        if (string.IsNullOrWhiteSpace(content))
        {
            return null;
        }

        var normalized = content.Trim();
        if (normalized.StartsWith("```", StringComparison.Ordinal))
        {
            normalized = normalized
                .Replace("```json", "", StringComparison.OrdinalIgnoreCase)
                .Replace("```", "", StringComparison.Ordinal)
                .Trim();
        }

        using var doc = JsonDocument.Parse(normalized);
        var root = doc.RootElement;

        var severity = root.TryGetProperty("severity", out var severityNode)
            ? severityNode.GetString() ?? "medium"
            : "medium";
        var summary = root.TryGetProperty("summary", out var summaryNode)
            ? summaryNode.GetString() ?? "AI analysis completed."
            : "AI analysis completed.";
        var causes = root.TryGetProperty("probableCauses", out var causesNode) && causesNode.ValueKind == JsonValueKind.Array
            ? causesNode.EnumerateArray().Select(x => x.GetString() ?? string.Empty).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray()
            : [];
        var actions = root.TryGetProperty("recommendedActions", out var actionsNode) && actionsNode.ValueKind == JsonValueKind.Array
            ? actionsNode.EnumerateArray().Select(x => x.GetString() ?? string.Empty).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray()
            : [];

        return new TroubleshootResult(severity, summary, causes, actions);
    }
}