using JobMonitor.Shared;
using JobMonitor.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Pages;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;

    public IndexModel(AppDbContext db) => _db = db;

    public int TotalWorkers { get; private set; }
    public int ActiveSessions { get; private set; }
    public int IdleNow { get; private set; }
    public double ProductivityPct { get; private set; }
    public double ProductivityChangePct { get; private set; }

    public List<int> WeeklyActiveHours { get; private set; } = new();
    public List<string> WeeklyLabels { get; private set; } = new();

    public long DistActiveSec { get; private set; }
    public long DistIdleSec { get; private set; }
    public long DistDisconnectedSec { get; private set; }

    public record RecentRow(
        Guid SessionId,
        Guid WorkerId,
        string DisplayName,
        string? AvatarPath,
        string MachineName,
        string WindowsUser,
        bool IsActive,
        bool IsIdle,
        string? CurrentProcessName,
        string? CurrentWindowTitle,
        int ActiveSeconds,
        int IdleSeconds,
        string? LastScreenshot,
        DateTime StartUtc,
        DateTime LastHeartbeatUtc);

    public List<RecentRow> Recent { get; private set; } = new();

    public async Task OnGetAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var todayStart = DateTime.SpecifyKind(now.Date, DateTimeKind.Utc);
        var weekStart = todayStart.AddDays(-6);
        var lastWeekStart = weekStart.AddDays(-7);

        TotalWorkers = await _db.Workers.CountAsync(w => w.IsActive, ct);

        var activeSessions = await _db.Sessions
            .Where(s => s.EndUtc == null)
            .Include(s => s.Worker)
            .ToListAsync(ct);
        ActiveSessions = activeSessions.Count;
        IdleNow = activeSessions.Count(s => s.CurrentIsIdle);

        var thisWeek = await _db.Sessions
            .Where(s => s.StartUtc >= weekStart)
            .Select(s => new { s.StartUtc, s.ActiveSeconds, s.IdleSeconds, s.DisconnectedSeconds })
            .ToListAsync(ct);

        var lastWeek = await _db.Sessions
            .Where(s => s.StartUtc >= lastWeekStart && s.StartUtc < weekStart)
            .Select(s => new { s.ActiveSeconds, s.IdleSeconds, s.DisconnectedSeconds })
            .ToListAsync(ct);

        var thisWeekActive = thisWeek.Sum(x => (long)x.ActiveSeconds);
        var thisWeekIdle = thisWeek.Sum(x => (long)x.IdleSeconds);
        var thisWeekDisc = thisWeek.Sum(x => (long)x.DisconnectedSeconds);
        var thisWeekTotal = thisWeekActive + thisWeekIdle + thisWeekDisc;
        ProductivityPct = thisWeekTotal == 0 ? 0 : Math.Round(thisWeekActive * 100.0 / thisWeekTotal, 1);

        var lastWeekActive = lastWeek.Sum(x => (long)x.ActiveSeconds);
        var lastWeekTotal = lastWeekActive + lastWeek.Sum(x => (long)x.IdleSeconds) + lastWeek.Sum(x => (long)x.DisconnectedSeconds);
        var lastPct = lastWeekTotal == 0 ? 0 : (double)lastWeekActive * 100 / lastWeekTotal;
        ProductivityChangePct = lastPct == 0 ? 0 : Math.Round(ProductivityPct - lastPct, 1);

        var byDay = thisWeek
            .GroupBy(x => DateOnly.FromDateTime(x.StartUtc.ToLocalTime()))
            .ToDictionary(g => g.Key, g => (int)g.Sum(x => x.ActiveSeconds));

        var todayLocal = DateOnly.FromDateTime(DateTime.Now);
        var dayLabels = new[] { "Dom", "Lun", "Mar", "Mie", "Jue", "Vie", "Sab" };
        for (int i = 6; i >= 0; i--)
        {
            var d = todayLocal.AddDays(-i);
            WeeklyLabels.Add(dayLabels[(int)d.DayOfWeek]);
            WeeklyActiveHours.Add(byDay.TryGetValue(d, out var s) ? s / 3600 : 0);
        }

        DistActiveSec = thisWeekActive;
        DistIdleSec = thisWeekIdle;
        DistDisconnectedSec = thisWeek.Sum(x => (long)x.DisconnectedSeconds);

        Recent = await _db.Sessions
            .OrderByDescending(s => s.LastHeartbeatUtc)
            .Take(8)
            .Include(s => s.Worker)
            .Select(s => new RecentRow(
                s.Id,
                s.WorkerId,
                s.Worker!.DisplayName,
                s.Worker.AvatarPath,
                s.Worker.MachineName,
                s.Worker.WindowsUser,
                s.EndUtc == null,
                s.CurrentIsIdle,
                s.CurrentProcessName,
                s.CurrentWindowTitle,
                s.ActiveSeconds,
                s.IdleSeconds,
                _db.Screenshots
                    .Where(x => x.SessionId == s.Id)
                    .OrderByDescending(x => x.CapturedUtc)
                    .Select(x => x.RelativePath)
                    .FirstOrDefault(),
                s.StartUtc,
                s.LastHeartbeatUtc))
            .ToListAsync(ct);
    }
}
