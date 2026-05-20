namespace JobMonitor.Shared;

public enum EventKind
{
    SessionStarted = 0,
    SessionEnded = 1,
    IdleStarted = 2,
    IdleEnded = 3,
    WindowChanged = 4,
    Paused = 5,
    Resumed = 6,
    Heartbeat = 7
}

public enum SessionEndReason
{
    Running = 0,
    UserClosed = 1,
    Timeout = 2,
    Crash = 3,
    DayBoundary = 4
}
