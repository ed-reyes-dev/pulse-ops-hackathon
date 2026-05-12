namespace PulseOps.Domain.Models;

public sealed record TroubleshootResult(
    string Severity,
    string Summary,
    IReadOnlyCollection<string> ProbableCauses,
    IReadOnlyCollection<string> RecommendedActions);