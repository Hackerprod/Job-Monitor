namespace JobMonitor.Shared;

public sealed record AgentIdentity(
    string MachineName,
    string WindowsUser,
    string AgentVersion,
    string? DisplayName = null);
