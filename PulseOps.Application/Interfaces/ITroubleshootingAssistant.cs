using PulseOps.Domain.Models;

namespace PulseOps.Application.Interfaces;

public interface ITroubleshootingAssistant
{
    Task<TroubleshootResult> AnalyzeAsync(string issueDescription, TimeSpan window, CancellationToken cancellationToken = default);
}