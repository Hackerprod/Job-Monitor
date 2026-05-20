using JobMonitor.Web.Data;
using JobMonitor.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Api;

public static class AgentConfigEndpoints
{
    public static void MapAgentConfig(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/agent");

        group.MapGet("/config", async (
            string machine,
            string user,
            AppDbContext db,
            CancellationToken ct) =>
        {
            machine = (machine ?? "").Trim();
            user = (user ?? "").Trim();
            var worker = await db.Workers
                .FirstOrDefaultAsync(w => w.MachineName == machine && w.WindowsUser == user, ct);

            if (worker is null)
                return Results.Ok(new AgentConfigDto(true, true));

            return Results.Ok(new AgentConfigDto(
                ScreenshotsEnabled: worker.ScreenshotsEnabled && worker.IsActive,
                IsActive: worker.IsActive));
        });
    }
}

public sealed record AgentConfigDto(bool ScreenshotsEnabled, bool IsActive);
