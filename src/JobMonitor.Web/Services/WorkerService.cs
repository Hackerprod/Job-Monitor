using JobMonitor.Shared;
using JobMonitor.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Services;

public class WorkerService
{
    private readonly AppDbContext _db;

    public WorkerService(AppDbContext db) => _db = db;

    public async Task<Worker> GetOrCreateAsync(AgentIdentity id, CancellationToken ct)
    {
        var machine = (id.MachineName ?? "").Trim();
        var user = (id.WindowsUser ?? "").Trim();

        var worker = await _db.Workers
            .FirstOrDefaultAsync(w => w.MachineName == machine && w.WindowsUser == user, ct);

        var now = DateTime.UtcNow;
        if (worker is null)
        {
            var name = string.IsNullOrWhiteSpace(id.DisplayName) ? $"{user}@{machine}" : id.DisplayName.Trim();
            worker = new Worker
            {
                Id = Guid.NewGuid(),
                MachineName = machine,
                WindowsUser = user,
                DisplayName = name,
                FirstSeenUtc = now,
                LastSeenUtc = now,
                ScreenshotsEnabled = true,
                IsActive = true
            };
            _db.Workers.Add(worker);
        }
        else
        {
            worker.LastSeenUtc = now;
            if (!string.IsNullOrWhiteSpace(id.DisplayName))
            {
                var incoming = id.DisplayName.Trim();
                if (worker.DisplayName != incoming)
                    worker.DisplayName = incoming;
            }
        }
        return worker;
    }
}
