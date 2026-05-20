using JobMonitor.Web.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Pages;

public class SettingsModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _cfg;

    public SettingsModel(AppDbContext db, IConfiguration cfg)
    {
        _db = db;
        _cfg = cfg;
    }

    public int ScreenshotMinutes { get; set; } = 10;
    public int IdleMinutes { get; set; } = 3;
    public int HeartbeatSeconds { get; set; } = 30;
    public int SessionTimeoutMinutes { get; set; } = 2;
    public string BackendBaseUrl { get; set; } = "";
    public int WorkersWithScreenshots { get; set; }
    public int TotalWorkers { get; set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        BackendBaseUrl = _cfg["Kestrel:Endpoints:Http:Url"] ?? "http://localhost:5080";
        TotalWorkers = await _db.Workers.CountAsync(ct);
        WorkersWithScreenshots = await _db.Workers.CountAsync(w => w.ScreenshotsEnabled && w.IsActive, ct);
    }
}
