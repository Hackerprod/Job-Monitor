namespace JobMonitor.Shared;

public sealed record AgentEvent(
    Guid SessionId,
    DateTime TimestampUtc,
    EventKind Kind,
    string? ProcessName = null,
    string? WindowTitle = null,
    int DurationSeconds = 0,
    string? Note = null);

public sealed record EventBatch(IReadOnlyList<AgentEvent> Events);
