using JobMonitor.Shared;

namespace JobMonitor.Web.Data;

public class Worker
{
    public Guid Id { get; set; }
    public string MachineName { get; set; } = "";
    public string WindowsUser { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? AvatarPath { get; set; }
    public DateTime FirstSeenUtc { get; set; }
    public DateTime LastSeenUtc { get; set; }
    public bool ScreenshotsEnabled { get; set; } = true;
    public bool IsActive { get; set; } = true;

    public List<Session> Sessions { get; set; } = new();
    public List<AgentEventLog> Events { get; set; } = new();
    public List<Screenshot> Screenshots { get; set; } = new();
    public List<Alert> Alerts { get; set; } = new();
}

public class Session
{
    public Guid Id { get; set; }
    public Guid WorkerId { get; set; }
    public Worker? Worker { get; set; }

    public DateTime StartUtc { get; set; }
    public DateTime? EndUtc { get; set; }
    public DateTime LastHeartbeatUtc { get; set; }

    public int ActiveSeconds { get; set; }
    public int IdleSeconds { get; set; }
    public int DisconnectedSeconds { get; set; }

    public SessionEndReason EndReason { get; set; } = SessionEndReason.Running;
    public string AgentVersion { get; set; } = "";

    public string? CurrentProcessName { get; set; }
    public string? CurrentWindowTitle { get; set; }
    public bool CurrentIsIdle { get; set; }

    public List<AgentEventLog> Events { get; set; } = new();
    public List<Screenshot> Screenshots { get; set; } = new();
}

public class AgentEventLog
{
    public long Id { get; set; }
    public Guid WorkerId { get; set; }
    public Guid SessionId { get; set; }
    public Worker? Worker { get; set; }
    public Session? Session { get; set; }

    public DateTime TimestampUtc { get; set; }
    public EventKind Kind { get; set; }
    public string? ProcessName { get; set; }
    public string? WindowTitle { get; set; }
    public int DurationSeconds { get; set; }
    public string? Note { get; set; }
}

public class Screenshot
{
    public long Id { get; set; }
    public Guid WorkerId { get; set; }
    public Guid? SessionId { get; set; }
    public Worker? Worker { get; set; }
    public Session? Session { get; set; }

    public DateTime CapturedUtc { get; set; }
    public string RelativePath { get; set; } = "";
    public long SizeBytes { get; set; }
}

public enum AlertKind
{
    LongIdle = 0,
    SessionTimeout = 1,
    LowDailyHours = 2
}

public class Alert
{
    public long Id { get; set; }
    public Guid WorkerId { get; set; }
    public Worker? Worker { get; set; }
    public Guid? SessionId { get; set; }
    public Session? Session { get; set; }

    public AlertKind Kind { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string Message { get; set; } = "";
    public bool Acknowledged { get; set; }
}
