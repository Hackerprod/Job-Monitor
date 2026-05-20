using JobMonitor.Shared;
using JobMonitor.Web.Data;
using JobMonitor.Web.Realtime;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Services;

public class SessionWatcher : BackgroundService
{
    private readonly IServiceProvider _sp;
    private readonly ILogger<SessionWatcher> _log;
    private readonly TimeSpan _timeout = TimeSpan.FromMinutes(2);
    private readonly TimeSpan _scanEvery = TimeSpan.FromSeconds(30);
    private readonly TimeSpan _longIdle = TimeSpan.FromMinutes(60);

    public SessionWatcher(IServiceProvider sp, ILogger<SessionWatcher> log)
    {
        _sp = sp;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ScanAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "SessionWatcher failed");
            }
            try { await Task.Delay(_scanEvery, stoppingToken); }
            catch (OperationCanceledException) { }
        }
    }

    private async Task ScanAsync(CancellationToken ct)
    {
        using var scope = _sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var hub = scope.ServiceProvider.GetRequiredService<IHubContext<LiveHub>>();

        var now = DateTime.UtcNow;
        var cutoff = now - _timeout;

        var openSessions = await db.Sessions
            .Where(s => s.EndUtc == null)
            .ToListAsync(ct);

        var crossDay = new List<Session>();
        foreach (var s in openSessions)
        {
            var startLocal = s.StartUtc.ToLocalTime();
            var nowLocal = now.ToLocalTime();
            if (nowLocal.Date != startLocal.Date)
                crossDay.Add(s);
        }

        foreach (var s in crossDay)
        {
            var startLocal = s.StartUtc.ToLocalTime();
            var midnightLocal = startLocal.Date.AddDays(1);
            var endUtc = midnightLocal.ToUniversalTime().AddSeconds(-1);
            if (endUtc > now) endUtc = now;

            s.EndUtc = endUtc;
            s.EndReason = SessionEndReason.DayBoundary;

            db.Events.Add(new AgentEventLog
            {
                WorkerId = s.WorkerId,
                SessionId = s.Id,
                TimestampUtc = endUtc,
                Kind = EventKind.SessionEnded,
                Note = "DayBoundary"
            });

            await hub.Clients.All.SendAsync("sessionEnded", new
            {
                sessionId = s.Id,
                workerId = s.WorkerId,
                endUtc,
                reason = "DayBoundary",
                activeSeconds = s.ActiveSeconds,
                idleSeconds = s.IdleSeconds,
                disconnectedSeconds = s.DisconnectedSeconds
            }, ct);
        }

        var stale = openSessions
            .Where(s => !crossDay.Contains(s) && s.LastHeartbeatUtc < cutoff)
            .ToList();

        foreach (var s in stale)
        {
            var endUtc = s.LastHeartbeatUtc.Add(_timeout);
            if (endUtc > now) endUtc = now;
            s.EndUtc = endUtc;
            s.EndReason = SessionEndReason.Timeout;
            s.DisconnectedSeconds = (int)(endUtc - s.LastHeartbeatUtc).TotalSeconds;

            db.Events.Add(new AgentEventLog
            {
                WorkerId = s.WorkerId,
                SessionId = s.Id,
                TimestampUtc = endUtc,
                Kind = EventKind.SessionEnded,
                Note = "Timeout"
            });

            await hub.Clients.All.SendAsync("sessionEnded", new
            {
                sessionId = s.Id,
                workerId = s.WorkerId,
                endUtc,
                reason = "Timeout",
                activeSeconds = s.ActiveSeconds,
                idleSeconds = s.IdleSeconds,
                disconnectedSeconds = s.DisconnectedSeconds
            }, ct);
        }

        var alertThreshold = now - _longIdle;
        var idleSessions = await db.Sessions
            .Include(s => s.Worker)
            .Where(s => s.EndUtc == null && s.CurrentIsIdle)
            .ToListAsync(ct);

        foreach (var s in idleSessions)
        {
            var lastIdleStart = await db.Events
                .Where(e => e.SessionId == s.Id && e.Kind == EventKind.IdleStarted)
                .OrderByDescending(e => e.TimestampUtc)
                .Select(e => (DateTime?)e.TimestampUtc)
                .FirstOrDefaultAsync(ct);

            if (lastIdleStart is null || lastIdleStart > alertThreshold) continue;

            var already = await db.Alerts.AnyAsync(a =>
                a.SessionId == s.Id
                && a.Kind == AlertKind.LongIdle
                && !a.Acknowledged
                && a.CreatedUtc >= lastIdleStart.Value, ct);
            if (already) continue;

            var minutes = (int)(now - lastIdleStart.Value).TotalMinutes;
            var alert = new Alert
            {
                WorkerId = s.WorkerId,
                SessionId = s.Id,
                Kind = AlertKind.LongIdle,
                CreatedUtc = now,
                Message = $"{s.Worker!.DisplayName} lleva {minutes} min sin actividad",
                Acknowledged = false
            };
            db.Alerts.Add(alert);

            await hub.Clients.All.SendAsync("alert", new
            {
                workerId = s.WorkerId,
                sessionId = s.Id,
                displayName = s.Worker.DisplayName,
                kind = alert.Kind.ToString(),
                message = alert.Message,
                createdUtc = alert.CreatedUtc
            }, ct);
        }

        if (stale.Count > 0 || idleSessions.Count > 0 || crossDay.Count > 0)
            await db.SaveChangesAsync(ct);
    }
}
