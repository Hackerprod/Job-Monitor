using Microsoft.AspNetCore.SignalR;

namespace JobMonitor.Web.Realtime;

public class LiveHub : Hub
{
}

public sealed record LiveActivityDto(
    Guid WorkerId,
    string DisplayName,
    DateTime TimestampUtc,
    string State,
    int IdleSeconds);

public sealed record LiveWindowDto(
    Guid WorkerId,
    DateTime TimestampUtc,
    string ProcessName,
    string WindowTitle);
