using JobMonitor.Shared;
using JobMonitor.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Api;

public static class WorkerEndpoints
{
    public static void MapWorkers(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/workers");

        group.MapPut("/{id:guid}/rename", async (
            Guid id,
            WorkerRenameRequest req,
            AppDbContext db,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(req.DisplayName))
                return Results.BadRequest("DisplayName requerido");

            var w = await db.Workers.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (w is null) return Results.NotFound();

            w.DisplayName = req.DisplayName.Trim();
            await db.SaveChangesAsync(ct);
            return Results.Ok(new WorkerInfo(w.Id, w.DisplayName, w.AvatarPath));
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            AppDbContext db,
            IWebHostEnvironment env,
            CancellationToken ct) =>
        {
            var w = await db.Workers.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (w is null) return Results.NotFound();

            var screenshots = await db.Screenshots
                .Where(s => s.WorkerId == id)
                .Select(s => s.RelativePath)
                .ToListAsync(ct);

            db.Workers.Remove(w);
            await db.SaveChangesAsync(ct);

            try
            {
                var dir = Path.Combine(env.WebRootPath, "screenshots", id.ToString());
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);

                if (!string.IsNullOrEmpty(w.AvatarPath))
                {
                    var fp = Path.Combine(env.WebRootPath, w.AvatarPath.Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(fp)) File.Delete(fp);
                }
            }
            catch { }

            return Results.Ok(new { deleted = id });
        });

        group.MapPost("/{id:guid}/avatar", async (
            Guid id,
            HttpRequest req,
            AppDbContext db,
            IWebHostEnvironment env,
            CancellationToken ct) =>
        {
            if (!req.HasFormContentType) return Results.BadRequest("multipart/form-data requerido");
            var form = await req.ReadFormAsync(ct);
            var file = form.Files["file"];
            if (file is null || file.Length == 0) return Results.BadRequest("file requerido");
            if (file.Length > 2 * 1024 * 1024) return Results.BadRequest("avatar > 2MB");

            var w = await db.Workers.FirstOrDefaultAsync(x => x.Id == id, ct);
            if (w is null) return Results.NotFound();

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp")) ext = ".png";

            var dir = Path.Combine(env.WebRootPath, "avatars");
            Directory.CreateDirectory(dir);
            var name = $"{w.Id}{ext}";
            var full = Path.Combine(dir, name);
            await using (var fs = File.Create(full))
            {
                await file.CopyToAsync(fs, ct);
            }

            w.AvatarPath = $"avatars/{name}";
            await db.SaveChangesAsync(ct);
            return Results.Ok(new WorkerInfo(w.Id, w.DisplayName, w.AvatarPath));
        }).DisableAntiforgery();

        group.MapPost("/by-identity/avatar", async (
            HttpRequest req,
            AppDbContext db,
            IWebHostEnvironment env,
            CancellationToken ct) =>
        {
            if (!req.HasFormContentType) return Results.BadRequest("multipart/form-data requerido");
            var form = await req.ReadFormAsync(ct);
            var machine = form["machine"].ToString();
            var user = form["user"].ToString();
            var displayName = form["displayName"].ToString();
            var file = form.Files["file"];
            if (file is null || file.Length == 0) return Results.BadRequest("file requerido");
            if (file.Length > 2 * 1024 * 1024) return Results.BadRequest("avatar > 2MB");

            var w = await db.Workers.FirstOrDefaultAsync(x => x.MachineName == machine && x.WindowsUser == user, ct);
            if (w is null) return Results.NotFound();

            if (!string.IsNullOrWhiteSpace(displayName))
                w.DisplayName = displayName.Trim();

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp")) ext = ".png";

            var dir = Path.Combine(env.WebRootPath, "avatars");
            Directory.CreateDirectory(dir);
            var name = $"{w.Id}{ext}";
            var full = Path.Combine(dir, name);
            await using (var fs = File.Create(full))
            {
                await file.CopyToAsync(fs, ct);
            }

            w.AvatarPath = $"avatars/{name}";
            await db.SaveChangesAsync(ct);
            return Results.Ok(new WorkerInfo(w.Id, w.DisplayName, w.AvatarPath));
        }).DisableAntiforgery();
    }
}
