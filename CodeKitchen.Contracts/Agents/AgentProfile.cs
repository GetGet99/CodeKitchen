namespace CodeKitchen.Contracts.Agents;

public sealed record AgentProfile(
    string Id,
    string DisplayName,
    string ExecutablePath,
    IReadOnlyList<string> Arguments);
