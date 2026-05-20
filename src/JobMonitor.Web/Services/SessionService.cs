using JobMonitor.Shared;
using JobMonitor.Web.Data;
using JobMonitor.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Services;

public class SessionService
{
    private readonly AppDbContext _db;
    private readonly IHubContext<LiveHub> _hub;

    public SessionService(AppDbContext db, IHubContext<LiveHub> hub)
    {
        _db = db;
        _hub = hub;
    }

    public async Task<Session> StartAsync(Worker worker, string agentVersion, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var session = new Session
        {
            Id = Guid.NewGuid(),
            WorkerId = worker.Id,
            StartUtc = now,
            LastHeartbeatUtc = now,
            AgentVersion = agentVersion,
            EndReason = SessionEndReason.Running,
            CurrentIsIdle = false
        };
        _db.Sessions.Add(session);

        _db.Events.Add(new AgentEventLog
        {
            WorkerId = worker.Id,
            SessionId = session.Id,
            TimestampUtc = now,
            Kind = EventKind.SessionStarted
        });

        await _db.SaveChangesAsync(ct);

        await _hub.Clients.All.SendAsync("sessionStarted", new
        {
            sessionId = session.Id,
            workerId = worker.Id,
            displayName = worker.DisplayName,
            startUtc = session.StartUtc
        }, ct);

        return session;
    }

    public async Task<bool> EndAsync(Guid sessionId, DateTime endUtc, SessionEndReason reason, CancellationToken ct)
    {
        var s = await _db.Sessions.FirstOrDefaultAsync(x => x.Id == sessionId, ct);
        if (s is null || s.EndUtc is not null) return false;

        s.EndUtc = endUtc;
        s.EndReason = reason;
        s.CurrentIsIdle = false;

        _db.Events.Add(new AgentEventLog
        {
            WorkerId = s.WorkerId,
            SessionId = s.Id,
            TimestampUtc = endUtc,
            Kind = EventKind.SessionEnded,
            Note = reason.ToString()
        });

        await _db.SaveChangesAsync(ct);

        await _hub.Clients.All.SendAsync("sessionEnded", new
        {
            sessionId = s.Id,
            workerId = s.WorkerId,
            endUtc,
            reason = reason.ToString(),
            activeSeconds = s.ActiveSeconds,
            idleSeconds = s.IdleSeconds,
            disconnectedSeconds = s.DisconnectedSeconds
        }, ct);

        return true;
    }

    public async Task<SessionResumeResponse> ResumeAsync(SessionResumeRequest req, Worker worker, CancellationToken ct)
    {
        var s = await _db.Sessions.FirstOrDefaultAsync(x => x.Id == req.SessionId, ct);
        if (s is null)
            return new SessionResumeResponse(SessionResumeStatus.NotFound, Guid.Empty, worker.Id, 0);

        if (s.WorkerId != worker.Id)
            return new SessionResumeResponse(SessionResumeStatus.NotFound, Guid.Empty, worker.Id, 0);

        if (s.EndUtc is null)
        {
            return new SessionResumeResponse(SessionResumeStatus.StillOpen, s.Id, worker.Id, 0);
        }

        if (s.EndReason == SessionEndReason.UserClosed)
            return new SessionResumeResponse(SessionResumeStatus.UserClosed, Guid.Empty, worker.Id, 0);

        if (s.EndReason == SessionEndReason.DayBoundary)
            return new SessionResumeResponse(SessionResumeStatus.CrossDay, Guid.Empty, worker.Id, 0);

        var now = DateTime.UtcNow;
        var localNow = now.ToLocalTime();
        var startLocal = s.StartUtc.ToLocalTime();
        if (localNow.Date != startLocal.Date)
        {
            return new SessionResumeResponse(SessionResumeStatus.CrossDay, Guid.Empty, worker.Id, 0);
        }

        var gapStart = s.EndUtc.Value;
        var added = (int)Math.Max(0, (now - gapStart).TotalSeconds);

        s.DisconnectedSeconds += added;
        s.EndUtc = null;
        s.EndReason = SessionEndReason.Running;
        s.LastHeartbeatUtc = now;

        _db.Events.Add(new AgentEventLog
        {
            WorkerId = worker.Id,
            SessionId = s.Id,
            TimestampUtc = now,
            Kind = EventKind.SessionStarted,
            Note = $"Resumed (gap {added}s contado como desconectado)"
        });

        await _db.SaveChangesAsync(ct);

        await _hub.Clients.All.SendAsync("sessionStarted", new
        {
            sessionId = s.Id,
            workerId = worker.Id,
            displayName = worker.DisplayName,
            startUtc = s.StartUtc,
            resumed = true,
            disconnectedAdded = added
        }, ct);

        return new SessionResumeResponse(SessionResumeStatus.Resumed, s.Id, worker.Id, added);
    }

    public async Task<bool> HeartbeatAsync(HeartbeatRequest req, CancellationToken ct)
    {
        var s = await _db.Sessions.FirstOrDefaultAsync(x => x.Id == req.SessionId, ct);
        if (s is null || s.EndUtc is not null) return false;

        s.LastHeartbeatUtc = req.TimestampUtc;
        s.ActiveSeconds = req.ActiveSeconds;
        s.IdleSeconds = req.IdleSeconds;
        s.CurrentIsIdle = req.IsIdle;
        s.CurrentProcessName = req.CurrentProcessName;
        s.CurrentWindowTitle = req.CurrentWindowTitle;

        var w = await _db.Workers.FirstOrDefaultAsync(x => x.Id == s.WorkerId, ct);
        if (w is not null) w.LastSeenUtc = req.TimestampUtc;

        await _db.SaveChangesAsync(ct);

        await _hub.Clients.All.SendAsync("heartbeat", new
        {
            sessionId = s.Id,
            workerId = s.WorkerId,
            timestampUtc = req.TimestampUtc,
            isIdle = req.IsIdle,
            activeSeconds = req.ActiveSeconds,
            idleSeconds = req.IdleSeconds,
            currentProcessName = req.CurrentProcessName,
            currentWindowTitle = req.CurrentWindowTitle
        }, ct);

        return true;
    }
}
