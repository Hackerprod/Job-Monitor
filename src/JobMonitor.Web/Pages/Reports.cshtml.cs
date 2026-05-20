using JobMonitor.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Pages;

public class ReportsModel : PageModel
{
    private readonly AppDbContext _db;

    public ReportsModel(AppDbContext db) => _db = db;

    public record DayBucket(DateOnly Day, string Label, long ActiveSec, long IdleSec, long DisconnectedSec);
    public record WorkerSummary(Guid WorkerId, string DisplayName, long ExpectedSec, long ActualActiveSec, double EfficiencyPct, int SessionCount);
    public record SessionRow(Guid SessionId, Guid WorkerId, string DisplayName, DateTime StartUtc, DateTime EndUtc, int ActiveSeconds, int IdleSeconds, int DisconnectedSeconds, string EndReason);
    public record DayGroup(DateOnly Day, List<SessionRow> Sessions, long TotalActiveSeconds);

    public List<DayBucket> Daily { get; private set; } = new();
    public List<WorkerSummary> Summary { get; private set; } = new();
    public List<DayGroup> DayGroups { get; private set; } = new();
    public List<(Guid Id, string DisplayName)> WorkerOptions { get; private set; } = new();

    [BindProperty(SupportsGet = true)] public DateOnly? From { get; set; }
    [BindProperty(SupportsGet = true)] public DateOnly? To { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? WorkerId { get; set; }
    [BindProperty(SupportsGet = true)] public int DaysBack { get; set; } = 7;

    public DateOnly EffectiveFrom { get; private set; }
    public DateOnly EffectiveTo { get; private set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        EffectiveTo = To ?? DateOnly.FromDateTime(DateTime.Now);
        EffectiveFrom = From ?? EffectiveTo.AddDays(-(Math.Max(1, DaysBack) - 1));
        if (EffectiveFrom > EffectiveTo) (EffectiveFrom, EffectiveTo) = (EffectiveTo, EffectiveFrom);

        var fromUtc = DateTime.SpecifyKind(EffectiveFrom.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime();
        var toUtc = DateTime.SpecifyKind(EffectiveTo.AddDays(1).ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime();

        WorkerOptions = await _db.Workers
            .OrderBy(w => w.DisplayName)
            .Select(w => new ValueTuple<Guid, string>(w.Id, w.DisplayName))
            .ToListAsync(ct);

        var query = _db.Sessions
            .Where(s => s.EndUtc != null && s.EndUtc >= fromUtc && s.EndUtc < toUtc);
        if (WorkerId.HasValue) query = query.Where(s => s.WorkerId == WorkerId.Value);

        var sessions = await query
            .Include(s => s.Worker)
            .OrderByDescending(s => s.StartUtc)
            .ToListAsync(ct);

        var byDay = sessions
            .GroupBy(s => DateOnly.FromDateTime(s.StartUtc.ToLocalTime()))
            .ToDictionary(g => g.Key, g => (
                Active: g.Sum(x => (long)x.ActiveSeconds),
                Idle: g.Sum(x => (long)x.IdleSeconds),
                Disc: g.Sum(x => (long)x.DisconnectedSeconds)));

        for (var d = EffectiveFrom; d <= EffectiveTo; d = d.AddDays(1))
        {
            var label = d.ToString("dd/MM");
            if (byDay.TryGetValue(d, out var t))
                Daily.Add(new DayBucket(d, label, t.Active, t.Idle, t.Disc));
            else
                Daily.Add(new DayBucket(d, label, 0, 0, 0));
        }

        var dayCount = (EffectiveTo.DayNumber - EffectiveFrom.DayNumber) + 1;
        var expectedPerDay = TimeSpan.FromHours(8).TotalSeconds;

        Summary = sessions
            .GroupBy(s => new { s.WorkerId, s.Worker!.DisplayName })
            .Select(g =>
            {
                var active = g.Sum(x => (long)x.ActiveSeconds);
                var idle = g.Sum(x => (long)x.IdleSeconds);
                var disc = g.Sum(x => (long)x.DisconnectedSeconds);
                var workingDays = g.Select(x => DateOnly.FromDateTime(x.StartUtc.ToLocalTime())).Distinct().Count();
                var expected = (long)(expectedPerDay * Math.Max(1, workingDays));
                var total = active + idle + disc;
                var eff = total == 0 ? 0 : Math.Round(active * 100.0 / total, 1);
                return new WorkerSummary(g.Key.WorkerId, g.Key.DisplayName, expected, active, eff, g.Count());
            })
            .OrderByDescending(s => s.ActualActiveSec)
            .ToList();

        DayGroups = sessions
            .Select(s => new SessionRow(
                s.Id, s.WorkerId, s.Worker!.DisplayName,
                s.StartUtc, s.EndUtc!.Value,
                s.ActiveSeconds, s.IdleSeconds, s.DisconnectedSeconds,
                s.EndReason.ToString()))
            .GroupBy(r => DateOnly.FromDateTime(r.StartUtc.ToLocalTime()))
            .OrderByDescending(g => g.Key)
            .Select(g => new DayGroup(g.Key, g.OrderByDescending(x => x.StartUtc).ToList(), g.Sum(x => (long)x.ActiveSeconds)))
            .ToList();
    }
}
