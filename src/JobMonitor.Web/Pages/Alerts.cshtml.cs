using JobMonitor.Web.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Pages;

public class AlertsModel : PageModel
{
    private readonly AppDbContext _db;

    public AlertsModel(AppDbContext db) => _db = db;

    public record Row(long Id, Guid WorkerId, Guid? SessionId, string DisplayName, string Kind, string Message, DateTime CreatedUtc, bool Acknowledged);

    public List<Row> Items { get; private set; } = new();

    public async Task OnGetAsync(CancellationToken ct)
    {
        Items = await _db.Alerts
            .Include(a => a.Worker)
            .OrderByDescending(a => a.CreatedUtc)
            .Take(100)
            .Select(a => new Row(a.Id, a.WorkerId, a.SessionId, a.Worker!.DisplayName, a.Kind.ToString(), a.Message, a.CreatedUtc, a.Acknowledged))
            .ToListAsync(ct);
    }

    public async Task<IActionResult> OnPostAckAsync(long id, CancellationToken ct)
    {
        var a = await _db.Alerts.FindAsync(new object[] { id }, ct);
        if (a is not null) { a.Acknowledged = true; await _db.SaveChangesAsync(ct); }
        return RedirectToPage();
    }
}
