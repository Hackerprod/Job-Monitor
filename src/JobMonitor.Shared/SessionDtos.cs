namespace JobMonitor.Shared;

public sealed record SessionStartRequest(AgentIdentity Agent);

public sealed record SessionStartResponse(
    Guid SessionId,
    Guid WorkerId,
    DateTime ServerTimeUtc);

public sealed record SessionEndRequest(
    Guid SessionId,
    DateTime TimestampUtc,
    SessionEndReason Reason);

public sealed record HeartbeatRequest(
    Guid SessionId,
    DateTime TimestampUtc,
    bool IsIdle,
    int ActiveSeconds,
    int IdleSeconds,
    string? CurrentProcessName,
    string? CurrentWindowTitle);

public sealed record SessionResumeRequest(Guid SessionId, AgentIdentity Agent);

public enum SessionResumeStatus
{
    Resumed = 0,
    StillOpen = 1,
    NotFound = 2,
    UserClosed = 3,
    CrossDay = 4
}

public sealed record SessionResumeResponse(
    SessionResumeStatus Status,
    Guid SessionId,
    Guid WorkerId,
    int AddedDisconnectedSeconds);
