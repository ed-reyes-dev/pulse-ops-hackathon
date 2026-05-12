namespace PulseOps.Infrastructure.Options;

public sealed class AiAssistantOptions
{
    public const string SectionName = "AiAssistant";

    public bool Enabled { get; init; } = false;
    public string ProviderMode { get; init; } = "Auto";
    public string Endpoint { get; init; } = "https://api.openai.com/v1/chat/completions";
    public string ApiKey { get; init; } = "";
    public string Model { get; init; } = "gpt-4.1-mini";
    public string AzureDeployment { get; init; } = "";
    public string AzureApiVersion { get; init; } = "2024-10-21";
    public double Temperature { get; init; } = 0.2;
    public int ProbeTimeoutSeconds { get; init; } = 5;
}