using PulseOps.Infrastructure.Options;

namespace PulseOps.Infrastructure.Ai;

public static class AiProviderResolver
{
    public static string ResolveProviderMode(AiAssistantOptions settings)
    {
        if (settings.ProviderMode.Equals("OpenAI", StringComparison.OrdinalIgnoreCase))
        {
            return "OpenAI";
        }

        if (settings.ProviderMode.Equals("AzureOpenAI", StringComparison.OrdinalIgnoreCase))
        {
            return "AzureOpenAI";
        }

        if (settings.Endpoint.Contains("openai.azure.com", StringComparison.OrdinalIgnoreCase) ||
            settings.Endpoint.Contains("/openai/", StringComparison.OrdinalIgnoreCase))
        {
            return "AzureOpenAI";
        }

        return "OpenAI";
    }

    public static string ResolveEndpoint(AiAssistantOptions settings, string provider)
    {
        if (provider == "OpenAI")
        {
            return settings.Endpoint;
        }

        var endpoint = settings.Endpoint.TrimEnd('/');
        if (endpoint.Contains("/openai/deployments/", StringComparison.OrdinalIgnoreCase))
        {
            return EnsureApiVersion(endpoint, settings.AzureApiVersion);
        }

        if (string.IsNullOrWhiteSpace(settings.AzureDeployment))
        {
            return EnsureApiVersion(endpoint, settings.AzureApiVersion);
        }

        var deploymentEndpoint = $"{endpoint}/openai/deployments/{settings.AzureDeployment}/chat/completions";
        return EnsureApiVersion(deploymentEndpoint, settings.AzureApiVersion);
    }

    public static bool HasRequiredConfiguration(AiAssistantOptions settings, string provider)
    {
        if (!settings.Enabled || string.IsNullOrWhiteSpace(settings.ApiKey) || string.IsNullOrWhiteSpace(settings.Endpoint))
        {
            return false;
        }

        if (provider == "AzureOpenAI")
        {
            var endpointContainsDeployment = settings.Endpoint.Contains("/openai/deployments/", StringComparison.OrdinalIgnoreCase);
            return endpointContainsDeployment || !string.IsNullOrWhiteSpace(settings.AzureDeployment);
        }

        return !string.IsNullOrWhiteSpace(settings.Model);
    }

    private static string EnsureApiVersion(string endpoint, string apiVersion)
    {
        if (string.IsNullOrWhiteSpace(apiVersion) || endpoint.Contains("api-version=", StringComparison.OrdinalIgnoreCase))
        {
            return endpoint;
        }

        var separator = endpoint.Contains('?') ? "&" : "?";
        return $"{endpoint}{separator}api-version={Uri.EscapeDataString(apiVersion)}";
    }
}