using JobMonitor.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Pages;

public class SessionsModel : PageModel
{
    private readonly AppDbContext _db;

    public SessionsModel(AppDbContext db) => _db = db;

    public record SessionCard(
        Guid SessionId,
        string DisplayName,
        string? AvatarPath,
        string WindowsUser,
        string MachineName,
        DateTime StartUtc,
        DateTime LastHeartbeatUtc,
        bool IsIdle,
        string? CurrentProcessName,
        string? CurrentWindowTitle,
        int ActiveSeconds,
        int IdleSeconds,
        string? LastScreenshot,
        DateTime? LastScreenshotUtc);

    public List<SessionCard> Items { get; private set; } = new();

    public async Task OnGetAsync(CancellationToken ct)
    {
        Items = await _db.Sessions
            .Where(s => s.EndUtc == null)
            .OrderByDescending(s => s.LastHeartbeatUtc)
            .Include(s => s.Worker)
            .Select(s => new SessionCard(
                s.Id,
                s.Worker!.DisplayName,
                s.Worker.AvatarPath,
                s.Worker.WindowsUser,
                s.Worker.MachineName,
                s.StartUtc,
                s.LastHeartbeatUtc,
                s.CurrentIsIdle,
                s.CurrentProcessName,
                s.CurrentWindowTitle,
                s.ActiveSeconds,
                s.IdleSeconds,
                _db.Screenshots.Where(x => x.SessionId == s.Id).OrderByDescending(x => x.CapturedUtc).Select(x => x.RelativePath).FirstOrDefault(),
                _db.Screenshots.Where(x => x.SessionId == s.Id).OrderByDescending(x => x.CapturedUtc).Select(x => (DateTime?)x.CapturedUtc).FirstOrDefault()))
            .ToListAsync(ct);
    }
}
