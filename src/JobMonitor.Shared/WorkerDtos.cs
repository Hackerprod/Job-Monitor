namespace JobMonitor.Shared;

public sealed record WorkerRenameRequest(string DisplayName);
public sealed record WorkerInfo(Guid Id, string DisplayName, string? AvatarPath);
