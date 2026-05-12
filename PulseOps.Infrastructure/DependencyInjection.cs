using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PulseOps.Application.Interfaces;
using PulseOps.Application.Services;
using PulseOps.Infrastructure.Ai;
using PulseOps.Infrastructure.Options;
using PulseOps.Infrastructure.Telemetry;

namespace PulseOps.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddPulseOpsInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<TelemetryOptions>(configuration.GetSection(TelemetryOptions.SectionName));
        services.Configure<AiAssistantOptions>(configuration.GetSection(AiAssistantOptions.SectionName));

        services.AddSingleton<IRequestTelemetryStore, InMemoryRequestTelemetryStore>();
        services.AddSingleton<IKpiAggregator, KpiAggregator>();
        services.AddSingleton<IDashboardAggregator, DashboardAggregator>();
        services.AddSingleton<RuleBasedTroubleshootingAssistant>();
        services.AddHttpClient<OpenAiTroubleshootingAssistant>();
        services.AddHttpClient<IAiProviderHealthProbe, AiProviderHealthProbe>();
        services.AddSingleton<ITroubleshootingAssistant, OpenAiTroubleshootingAssistant>();
        services.AddTransient<RequestMetricsMiddleware>();

        return services;
    }
}