using JobMonitor.Shared;
using JobMonitor.Web.Data;
using JobMonitor.Web.Services;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Api;

public static class ScreenshotEndpoints
{
    public static void MapScreenshots(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/screenshots", async (
            HttpRequest req,
            AppDbContext db,
            WorkerService workers,
            IWebHostEnvironment env,
            CancellationToken ct) =>
        {
            if (!req.HasFormContentType) return Results.BadRequest("multipart/form-data required");
            var form = await req.ReadFormAsync(ct);

            var machine = form["machine"].ToString();
            var user = form["user"].ToString();
            var version = form["version"].ToString();
            var sessionIdRaw = form["sessionId"].ToString();
            var capturedRaw = form["capturedUtc"].ToString();
            var file = form.Files["file"];
            if (file is null || file.Length == 0) return Results.BadRequest("file required");

            Guid? sessionId = Guid.TryParse(sessionIdRaw, out var sid) ? sid : null;
            if (!DateTime.TryParse(capturedRaw, null,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal,
                out var capturedUtc))
            {
                capturedUtc = DateTime.UtcNow;
            }

            var worker = await workers.GetOrCreateAsync(new AgentIdentity(machine, user, version), ct);
            await db.SaveChangesAsync(ct);

            if (!worker.ScreenshotsEnabled)
                return Results.Ok(new { skipped = true });

            var day = capturedUtc.ToString("yyyy-MM-dd");
            var dir = Path.Combine(env.WebRootPath, "screenshots", worker.Id.ToString(), day);
            Directory.CreateDirectory(dir);

            var name = $"{capturedUtc:HHmmss}_{Guid.NewGuid():N}.jpg";
            var full = Path.Combine(dir, name);
            await using (var fs = File.Create(full))
            {
                await file.CopyToAsync(fs, ct);
            }

            var rel = $"screenshots/{worker.Id}/{day}/{name}";
            db.Screenshots.Add(new Screenshot
            {
                WorkerId = worker.Id,
                SessionId = sessionId,
                CapturedUtc = capturedUtc,
                RelativePath = rel,
                SizeBytes = file.Length
            });
            await db.SaveChangesAsync(ct);

            return Results.Ok(new { workerId = worker.Id, relativePath = rel });
        }).DisableAntiforgery();
    }
}
