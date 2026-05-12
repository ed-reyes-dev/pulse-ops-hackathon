namespace PulseOps.Application.Contracts;

public sealed record TroubleshootRequest(string IssueDescription, int WindowMinutes = 5);