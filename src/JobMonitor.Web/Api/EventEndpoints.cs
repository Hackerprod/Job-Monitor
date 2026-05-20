using JobMonitor.Shared;
using JobMonitor.Web.Data;
using JobMonitor.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Api;

public static class EventEndpoints
{
    public static void MapEvents(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/events");

        group.MapPost("/batch", async (
            EventBatch batch,
            AppDbContext db,
            IHubContext<LiveHub> hub,
            CancellationToken ct) =>
        {
            if (batch.Events.Count == 0) return Results.Ok(new { accepted = 0 });

            var sessionIds = batch.Events.Select(e => e.SessionId).Distinct().ToList();
            var sessions = await db.Sessions
                .Include(s => s.Worker)
                .Where(s => sessionIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, ct);

            int accepted = 0;
            foreach (var e in batch.Events)
            {
                if (!sessions.TryGetValue(e.SessionId, out var session)) continue;

                db.Events.Add(new AgentEventLog
                {
                    WorkerId = session.WorkerId,
                    SessionId = session.Id,
                    TimestampUtc = e.TimestampUtc,
                    Kind = e.Kind,
                    ProcessName = e.ProcessName,
                    WindowTitle = e.WindowTitle,
                    DurationSeconds = e.DurationSeconds,
                    Note = e.Note
                });
                accepted++;

                if (e.Kind == EventKind.WindowChanged)
                {
                    session.CurrentProcessName = e.ProcessName;
                    session.CurrentWindowTitle = e.WindowTitle;
                }
                else if (e.Kind == EventKind.IdleStarted)
                {
                    session.CurrentIsIdle = true;
                }
                else if (e.Kind == EventKind.IdleEnded)
                {
                    session.CurrentIsIdle = false;
                }

                await hub.Clients.All.SendAsync("event", new
                {
                    sessionId = session.Id,
                    workerId = session.WorkerId,
                    displayName = session.Worker!.DisplayName,
                    timestampUtc = e.TimestampUtc,
                    kind = e.Kind.ToString(),
                    processName = e.ProcessName,
                    windowTitle = e.WindowTitle,
                    durationSeconds = e.DurationSeconds,
                    note = e.Note
                }, ct);
            }

            await db.SaveChangesAsync(ct);
            return Results.Ok(new { accepted });
        });
    }
}
