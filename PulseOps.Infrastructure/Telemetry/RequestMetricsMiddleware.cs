using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using PulseOps.Application.Interfaces;
using PulseOps.Domain.Models;
using PulseOps.Infrastructure.Options;

namespace PulseOps.Infrastructure.Telemetry;

public sealed class RequestMetricsMiddleware(
    RequestDelegate next,
    IRequestTelemetryStore telemetryStore,
    IOptions<TelemetryOptions> options)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var start = Stopwatch.GetTimestamp();

        try
        {
            await next(context);
        }
        finally
        {
            var elapsedMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

            var telemetry = new RequestTelemetry(
                traceId,
                context.Request.Method,
                context.Request.Path.Value ?? "unknown",
                context.Response.StatusCode,
                elapsedMs,
                DateTimeOffset.UtcNow,
                options.Value.ServiceName,
                options.Value.Environment);

            await telemetryStore.AddAsync(telemetry);
        }
    }
}