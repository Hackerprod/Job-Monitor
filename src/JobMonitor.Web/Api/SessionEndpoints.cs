using JobMonitor.Shared;
using JobMonitor.Web.Data;
using JobMonitor.Web.Realtime;
using JobMonitor.Web.Services;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Api;

public static class SessionEndpoints
{
    public static void MapSessions(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/sessions");

        group.MapPost("/start", async (
            SessionStartRequest req,
            AppDbContext db,
            WorkerService workers,
            SessionService sessions,
            CancellationToken ct) =>
        {
            if (req.Agent is null) return Results.BadRequest("Agent identity required");

            var worker = await workers.GetOrCreateAsync(req.Agent, ct);
            await db.SaveChangesAsync(ct);

            var session = await sessions.StartAsync(worker, req.Agent.AgentVersion ?? "", ct);
            return Results.Ok(new SessionStartResponse(session.Id, worker.Id, DateTime.UtcNow));
        });

        group.MapPost("/end", async (
            SessionEndRequest req,
            SessionService sessions,
            CancellationToken ct) =>
        {
            var ok = await sessions.EndAsync(req.SessionId, req.TimestampUtc, req.Reason, ct);
            return ok ? Results.Ok() : Results.NotFound();
        });

        group.MapPost("/heartbeat", async (
            HeartbeatRequest req,
            SessionService sessions,
            CancellationToken ct) =>
        {
            var ok = await sessions.HeartbeatAsync(req, ct);
            return ok ? Results.Ok() : Results.NotFound();
        });

        group.MapPost("/resume", async (
            SessionResumeRequest req,
            AppDbContext db,
            WorkerService workers,
            SessionService sessions,
            CancellationToken ct) =>
        {
            if (req.Agent is null) return Results.BadRequest("Agent identity required");
            var worker = await workers.GetOrCreateAsync(req.Agent, ct);
            await db.SaveChangesAsync(ct);

            var resp = await sessions.ResumeAsync(req, worker, ct);
            return Results.Ok(resp);
        });
    }
}
