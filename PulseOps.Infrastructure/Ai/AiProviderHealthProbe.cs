using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using PulseOps.Infrastructure.Options;

namespace PulseOps.Infrastructure.Ai;

public sealed class AiProviderHealthProbe(
    HttpClient httpClient,
    IOptions<AiAssistantOptions> options) : IAiProviderHealthProbe
{
    public async Task<AiProviderProbeResult> ProbeAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        var provider = AiProviderResolver.ResolveProviderMode(settings);
        var configured = AiProviderResolver.HasRequiredConfiguration(settings, provider);
        if (!configured)
        {
            return new AiProviderProbeResult(false, false, null, 0, "AI provider is not fully configured.");
        }

        var endpoint = AiProviderResolver.ResolveEndpoint(settings, provider);
        var timeoutSeconds = Math.Clamp(settings.ProbeTimeoutSeconds, 1, 30);
        httpClient.Timeout = TimeSpan.FromSeconds(timeoutSeconds);

        var payload = BuildProbePayload(settings, provider);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        if (provider == "AzureOpenAI")
        {
            request.Headers.Add("api-key", settings.ApiKey);
        }
        else
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        }

        request.Content = new StringContent(payload, Encoding.UTF8, "application/json");

        var sw = Stopwatch.StartNew();
        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            sw.Stop();

            return new AiProviderProbeResult(
                true,
                response.IsSuccessStatusCode,
                (int)response.StatusCode,
                sw.Elapsed.TotalMilliseconds,
                response.IsSuccessStatusCode ? null : "Provider returned a non-success status code.");
        }
        catch (Exception ex)
        {
            sw.Stop();
            return new AiProviderProbeResult(true, false, null, sw.Elapsed.TotalMilliseconds, ex.Message);
        }
    }

    private static string BuildProbePayload(AiAssistantOptions settings, string provider)
    {
        var messages = new object[]
        {
            new
            {
                role = "system",
                content = "Respond with JSON only."
            },
            new
            {
                role = "user",
                content = "Return exactly this JSON: {\"ok\":true}"
            }
        };

        object payload;
        if (provider == "AzureOpenAI")
        {
            payload = new
            {
                temperature = 0,
                max_tokens = 20,
                messages
            };
        }
        else
        {
            payload = new
            {
                model = settings.Model,
                temperature = 0,
                max_tokens = 20,
                messages
            };
        }

        return JsonSerializer.Serialize(payload);
    }
}