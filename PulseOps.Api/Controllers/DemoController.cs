using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Models;
using PulseOps.Infrastructure.Options;

namespace PulseOps.Api.Controllers;

[ApiController]
[Route("api/demo")]
public sealed class DemoController(
    IRequestTelemetryStore telemetryStore,
    IOptions<TelemetryOptions> telemetryOptions) : ControllerBase
{
    [HttpGet("work/{mode}")]
    public async Task<IActionResult> Simulate([FromRoute] string mode, CancellationToken cancellationToken = default)
    {
        mode = mode.ToLowerInvariant();
        var random = Random.Shared.NextDouble();

        switch (mode)
        {
            case "fast":
                await Task.Delay(Random.Shared.Next(10, 60), cancellationToken);
                return Ok(new { mode, status = "ok", latencyProfile = "fast" });

            case "slow":
                await Task.Delay(Random.Shared.Next(900, 1400), cancellationToken);
                return Ok(new { mode, status = "ok", latencyProfile = "slow" });

            case "flaky":
                await Task.Delay(Random.Shared.Next(150, 450), cancellationToken);
                if (random < 0.35)
                {
                    return StatusCode(503, new { mode, status = "error", reason = "simulated dependency failure" });
                }

                return Ok(new { mode, status = "ok", latencyProfile = "variable" });

            default:
                return BadRequest(new { error = "Unknown mode. Use fast, slow, or flaky." });
        }
    }

    [HttpPost("seed")]
    public async Task<IActionResult> Seed([FromBody] SeedTrafficRequest? request = null, CancellationToken cancellationToken = default)
    {
        var fast = Math.Clamp(request?.Fast ?? 60, 0, 10_000);
        var slow = Math.Clamp(request?.Slow ?? 25, 0, 10_000);
        var flaky = Math.Clamp(request?.Flaky ?? 25, 0, 10_000);
        var failureRate = request?.FlakyFailureRate is null ? 0.35 : Math.Clamp(request.FlakyFailureRate.Value, 0, 1);

        var generated = 0;
        var errors = 0;

        for (var i = 0; i < fast; i++)
        {
            await telemetryStore.AddAsync(CreateMetric("GET", "/api/demo/work/fast", 200, Random.Shared.Next(10, 60)), cancellationToken);
            generated++;
        }

        for (var i = 0; i < slow; i++)
        {
            await telemetryStore.AddAsync(CreateMetric("GET", "/api/demo/work/slow", 200, Random.Shared.Next(900, 1_400)), cancellationToken);
            generated++;
        }

        for (var i = 0; i < flaky; i++)
        {
            var failed = Random.Shared.NextDouble() < failureRate;
            var statusCode = failed ? 503 : 200;
            if (failed)
            {
                errors++;
            }

            await telemetryStore.AddAsync(CreateMetric("GET", "/api/demo/work/flaky", statusCode, Random.Shared.Next(150, 450)), cancellationToken);
            generated++;
        }

        return Ok(new
        {
            seeded = generated,
            errors,
            fast,
            slow,
            flaky,
            flakyFailureRate = failureRate
        });
    }

    private RequestTelemetry CreateMetric(string method, string path, int statusCode, double durationMs)
    {
        var serviceName = telemetryOptions.Value.ServiceName;
        var environment = telemetryOptions.Value.Environment;

        return new RequestTelemetry(
            $"seed-{Guid.NewGuid():N}",
            method,
            path,
            statusCode,
            durationMs,
            DateTimeOffset.UtcNow.Subtract(TimeSpan.FromSeconds(Random.Shared.Next(0, 50))),
            serviceName,
            environment);
    }

    public sealed record SeedTrafficRequest(int Fast = 60, int Slow = 25, int Flaky = 25, double? FlakyFailureRate = null);
}