using JobMonitor.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Pages;

public class WorkersModel : PageModel
{
    private readonly AppDbContext _db;

    public WorkersModel(AppDbContext db) => _db = db;

    public record Row(
        Guid Id,
        string DisplayName,
        string? AvatarPath,
        string WindowsUser,
        string MachineName,
        DateTime FirstSeenUtc,
        DateTime LastSeenUtc,
        bool ScreenshotsEnabled,
        bool IsActive,
        bool OnlineNow,
        bool IdleNow,
        int TodayActiveSeconds,
        int WeekSessionCount,
        double WeekProductivityPct);

    public List<Row> Items { get; private set; } = new();

    [BindProperty(SupportsGet = true)]
    public string? Filter { get; set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var weekStart = DateTime.SpecifyKind(now.Date.AddDays(-6), DateTimeKind.Utc);
        var dayStart = DateTime.SpecifyKind(now.Date, DateTimeKind.Utc);

        var workers = await _db.Workers
            .OrderByDescending(w => w.LastSeenUtc)
            .ToListAsync(ct);

        if (!string.IsNullOrWhiteSpace(Filter))
        {
            var f = Filter.Trim();
            workers = workers.Where(w =>
                w.DisplayName.Contains(f, StringComparison.OrdinalIgnoreCase) ||
                w.MachineName.Contains(f, StringComparison.OrdinalIgnoreCase) ||
                w.WindowsUser.Contains(f, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var activeNow = await _db.Sessions
            .Where(s => s.EndUtc == null)
            .Select(s => new { s.WorkerId, s.CurrentIsIdle })
            .ToListAsync(ct);
        var onlineById = activeNow.GroupBy(x => x.WorkerId).ToDictionary(g => g.Key, g => g.Any(x => !x.CurrentIsIdle) ? (true, false) : (true, true));

        foreach (var w in workers)
        {
            var todaySessions = await _db.Sessions
                .Where(s => s.WorkerId == w.Id && s.StartUtc >= dayStart.AddDays(-1))
                .Select(s => new { s.StartUtc, s.EndUtc, s.ActiveSeconds })
                .ToListAsync(ct);
            var todayActive = todaySessions.Sum(s => s.ActiveSeconds);

            var weekSessions = await _db.Sessions
                .Where(s => s.WorkerId == w.Id && s.StartUtc >= weekStart)
                .Select(s => new { s.ActiveSeconds, s.IdleSeconds, s.DisconnectedSeconds })
                .ToListAsync(ct);

            var weekActive = weekSessions.Sum(s => (long)s.ActiveSeconds);
            var weekTotal = weekActive
                            + weekSessions.Sum(s => (long)s.IdleSeconds)
                            + weekSessions.Sum(s => (long)s.DisconnectedSeconds);
            var pct = weekTotal == 0 ? 0 : Math.Round(weekActive * 100.0 / weekTotal, 1);

            var (online, idle) = onlineById.TryGetValue(w.Id, out var t) ? t : (false, false);

            Items.Add(new Row(
                w.Id, w.DisplayName, w.AvatarPath, w.WindowsUser, w.MachineName,
                w.FirstSeenUtc, w.LastSeenUtc, w.ScreenshotsEnabled, w.IsActive,
                online, idle,
                todayActive, weekSessions.Count, pct));
        }
    }

    public async Task<IActionResult> OnPostToggleScreenshotsAsync(Guid id, CancellationToken ct)
    {
        var w = await _db.Workers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (w is not null)
        {
            w.ScreenshotsEnabled = !w.ScreenshotsEnabled;
            await _db.SaveChangesAsync(ct);
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostToggleActiveAsync(Guid id, CancellationToken ct)
    {
        var w = await _db.Workers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (w is not null)
        {
            w.IsActive = !w.IsActive;
            await _db.SaveChangesAsync(ct);
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRenameAsync(Guid id, string displayName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(displayName)) return RedirectToPage();
        var w = await _db.Workers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (w is not null)
        {
            w.DisplayName = displayName.Trim();
            await _db.SaveChangesAsync(ct);
        }
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(Guid id, IWebHostEnvironment env, CancellationToken ct)
    {
        var w = await _db.Workers.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (w is null) return RedirectToPage();
        var avatarPath = w.AvatarPath;
        _db.Workers.Remove(w);
        await _db.SaveChangesAsync(ct);

        try
        {
            var dir = Path.Combine(env.WebRootPath, "screenshots", id.ToString());
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            if (!string.IsNullOrEmpty(avatarPath))
            {
                var fp = Path.Combine(env.WebRootPath, avatarPath.Replace('/', Path.DirectorySeparatorChar));
                if (System.IO.File.Exists(fp)) System.IO.File.Delete(fp);
            }
        }
        catch { }
        return RedirectToPage();
    }
}
