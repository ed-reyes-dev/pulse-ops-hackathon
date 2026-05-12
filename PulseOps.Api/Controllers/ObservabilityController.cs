using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PulseOps.Application.Contracts;
using PulseOps.Application.Interfaces;
using PulseOps.Application.Services;
using PulseOps.Domain.Models;
using PulseOps.Infrastructure.Ai;
using PulseOps.Infrastructure.Options;
using System.Diagnostics;

namespace PulseOps.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ObservabilityController(
    IKpiAggregator kpiAggregator,
    IDashboardAggregator dashboardAggregator,
    IRequestTelemetryStore telemetryStore,
    ITroubleshootingAssistant troubleshootingAssistant,
    IOptions<AiAssistantOptions> aiOptions,
    IOptions<TelemetryOptions> telemetryOptions,
    IAiProviderHealthProbe aiProviderHealthProbe,
    IHttpClientFactory httpClientFactory) : ControllerBase
{
    [HttpGet("kpi")]
    public async Task<IActionResult> GetKpis(
        [FromQuery] int windowMinutes = 5,
        [FromQuery] bool includeInternal = false,
        CancellationToken cancellationToken = default)
    {
        windowMinutes = Math.Clamp(windowMinutes, 1, 60);
        var snapshot = await kpiAggregator.GetSnapshotAsync(TimeSpan.FromMinutes(windowMinutes), includeInternal, cancellationToken);
        return Ok(snapshot);
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> GetDashboard(
        [FromQuery] int windowMinutes = 15,
        [FromQuery] int bucketSeconds = 30,
        [FromQuery] bool includeInternal = false,
        CancellationToken cancellationToken = default)
    {
        windowMinutes = Math.Clamp(windowMinutes, 1, 60);
        bucketSeconds = Math.Clamp(bucketSeconds, 5, 300);

        var snapshot = await dashboardAggregator.GetSnapshotAsync(
            TimeSpan.FromMinutes(windowMinutes),
            bucketSeconds,
            includeInternal,
            cancellationToken);

        return Ok(snapshot);
    }

    [HttpGet("requests/recent")]
    public async Task<IActionResult> GetRecentRequests(
        [FromQuery] int count = 100,
        [FromQuery] bool includeInternal = false,
        CancellationToken cancellationToken = default)
    {
        count = Math.Clamp(count, 1, 500);

        if (includeInternal)
        {
            var requests = await telemetryStore.GetRecentAsync(count, cancellationToken);
            return Ok(requests);
        }

        var fetchSize = Math.Clamp(count * 20, 500, 5_000);
        var recent = await telemetryStore.GetRecentAsync(fetchSize, cancellationToken);
        var filtered = recent
            .Where(x => !TelemetryPathFilter.IsInternalPath(x.Path))
            .TakeLast(count)
            .ToArray();

        return Ok(filtered);
    }

    [HttpPost("troubleshoot")]
    public async Task<IActionResult> Troubleshoot([FromBody] TroubleshootRequest request, CancellationToken cancellationToken = default)
    {
        var minutes = Math.Clamp(request.WindowMinutes, 1, 60);
        var result = await troubleshootingAssistant.AnalyzeAsync(request.IssueDescription, TimeSpan.FromMinutes(minutes), cancellationToken);
        return Ok(result);
    }

    [HttpPost("external/probe")]
    public async Task<IActionResult> ProbeExternal([FromQuery] string url, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return BadRequest(new { error = "Provide a valid absolute http/https URL via ?url=." });
        }

        var statusCode = 599;
        string? error = null;
        var started = Stopwatch.GetTimestamp();

        try
        {
            var client = httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(20);
            using var response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            statusCode = (int)response.StatusCode;
        }
        catch (TaskCanceledException)
        {
            statusCode = 504;
            error = "Request timed out.";
        }
        catch (Exception ex)
        {
            statusCode = 599;
            error = ex.Message;
        }

        var elapsedMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        var telemetry = new RequestTelemetry(
            TraceId: $"external-{Guid.NewGuid():N}",
            Method: "GET",
            Path: $"/external/{uri.Host}{uri.AbsolutePath}",
            StatusCode: statusCode,
            DurationMs: elapsedMs,
            TimestampUtc: DateTimeOffset.UtcNow,
            Service: telemetryOptions.Value.ServiceName,
            Environment: telemetryOptions.Value.Environment);

        await telemetryStore.AddAsync(telemetry, cancellationToken);

        return Ok(new
        {
            url,
            statusCode,
            durationMs = elapsedMs,
            capturedPath = telemetry.Path,
            error
        });
    }

    [HttpGet("ai-health")]
    public async Task<IActionResult> GetAiHealth([FromQuery] bool probe = false, CancellationToken cancellationToken = default)
    {
        var settings = aiOptions.Value;
        var resolvedProvider = AiProviderResolver.ResolveProviderMode(settings);
        var endpoint = AiProviderResolver.ResolveEndpoint(settings, resolvedProvider);
        var configured = AiProviderResolver.HasRequiredConfiguration(settings, resolvedProvider);
        var probeResult = probe
            ? await aiProviderHealthProbe.ProbeAsync(cancellationToken)
            : new AiProviderProbeResult(false, false, null, 0, null);

        return Ok(new
        {
            enabled = settings.Enabled,
            providerMode = settings.ProviderMode,
            resolvedProvider,
            configured,
            usingFallback = !configured,
            endpoint,
            hasApiKey = !string.IsNullOrWhiteSpace(settings.ApiKey),
            probe = new
            {
                attempted = probeResult.Attempted,
                reachable = probeResult.Reachable,
                statusCode = probeResult.StatusCode,
                durationMs = probeResult.DurationMs,
                error = probeResult.Error
            }
        });
    }
}