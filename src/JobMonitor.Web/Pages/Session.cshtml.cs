using JobMonitor.Shared;
using JobMonitor.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Pages;

public class SessionModel : PageModel
{
    private readonly AppDbContext _db;

    public SessionModel(AppDbContext db) => _db = db;

    public Session? Session { get; private set; }
    public Worker? Worker { get; private set; }

    public List<AgentEventLog> Events { get; private set; } = new();
    public List<Screenshot> Screenshots { get; private set; } = new();
    public List<HourBucket> HourBuckets { get; private set; } = new();

    public record HourBucket(int Hour, int ActiveSeconds, int IdleSeconds);

    public bool IsLive => Session?.EndUtc is null;

    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken ct)
    {
        Session = await _db.Sessions
            .Include(s => s.Worker)
            .FirstOrDefaultAsync(s => s.Id == id, ct);
        if (Session is null) return NotFound();
        Worker = Session.Worker;

        Events = await _db.Events
            .Where(e => e.SessionId == id)
            .OrderBy(e => e.TimestampUtc)
            .ToListAsync(ct);

        Screenshots = await _db.Screenshots
            .Where(s => s.SessionId == id)
            .OrderByDescending(s => s.CapturedUtc)
            .ToListAsync(ct);

        HourBuckets = BuildHourBuckets(Events, Session.StartUtc, Session.EndUtc ?? DateTime.UtcNow);

        return Page();
    }

    private static List<HourBucket> BuildHourBuckets(List<AgentEventLog> events, DateTime start, DateTime end)
    {
        var buckets = new Dictionary<int, (int active, int idle)>();
        var local = start.ToLocalTime();
        var endLocal = end.ToLocalTime();
        for (int h = local.Hour; h <= endLocal.Hour && h < 24; h++) buckets[h] = (0, 0);

        bool isIdle = false;
        DateTime lastTransition = start;

        foreach (var e in events.OrderBy(e => e.TimestampUtc))
        {
            if (e.Kind == EventKind.IdleStarted)
            {
                AddSpan(buckets, lastTransition, e.TimestampUtc, isIdle);
                lastTransition = e.TimestampUtc;
                isIdle = true;
            }
            else if (e.Kind == EventKind.IdleEnded)
            {
                AddSpan(buckets, lastTransition, e.TimestampUtc, isIdle);
                lastTransition = e.TimestampUtc;
                isIdle = false;
            }
        }
        AddSpan(buckets, lastTransition, end, isIdle);

        return buckets
            .OrderBy(k => k.Key)
            .Select(k => new HourBucket(k.Key, k.Value.active, k.Value.idle))
            .ToList();
    }

    private static void AddSpan(Dictionary<int, (int active, int idle)> buckets, DateTime fromUtc, DateTime toUtc, bool idle)
    {
        if (toUtc <= fromUtc) return;
        var from = fromUtc.ToLocalTime();
        var to = toUtc.ToLocalTime();
        var cursor = from;
        while (cursor < to)
        {
            var nextHour = new DateTime(cursor.Year, cursor.Month, cursor.Day, cursor.Hour, 0, 0, DateTimeKind.Local).AddHours(1);
            var sliceEnd = to < nextHour ? to : nextHour;
            var seconds = (int)(sliceEnd - cursor).TotalSeconds;
            var hour = cursor.Hour;
            if (!buckets.ContainsKey(hour)) buckets[hour] = (0, 0);
            var cur = buckets[hour];
            buckets[hour] = idle ? (cur.active, cur.idle + seconds) : (cur.active + seconds, cur.idle);
            cursor = sliceEnd;
        }
    }
}
