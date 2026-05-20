using Microsoft.EntityFrameworkCore;

namespace JobMonitor.Web.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Worker> Workers => Set<Worker>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<AgentEventLog> Events => Set<AgentEventLog>();
    public DbSet<Screenshot> Screenshots => Set<Screenshot>();
    public DbSet<Alert> Alerts => Set<Alert>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Worker>(e =>
        {
            e.HasIndex(x => new { x.MachineName, x.WindowsUser }).IsUnique();
            e.Property(x => x.MachineName).HasMaxLength(128);
            e.Property(x => x.WindowsUser).HasMaxLength(128);
            e.Property(x => x.DisplayName).HasMaxLength(128);
            e.Property(x => x.AvatarPath).HasMaxLength(512);
        });

        b.Entity<Session>(e =>
        {
            e.HasIndex(x => new { x.WorkerId, x.StartUtc });
            e.HasIndex(x => new { x.WorkerId, x.EndUtc });
            e.HasIndex(x => x.LastHeartbeatUtc);
            e.Property(x => x.AgentVersion).HasMaxLength(32);
            e.Property(x => x.CurrentProcessName).HasMaxLength(256);
            e.Property(x => x.CurrentWindowTitle).HasMaxLength(512);
            e.HasOne(x => x.Worker).WithMany(w => w.Sessions).HasForeignKey(x => x.WorkerId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AgentEventLog>(e =>
        {
            e.HasIndex(x => new { x.SessionId, x.TimestampUtc });
            e.HasIndex(x => new { x.WorkerId, x.TimestampUtc });
            e.Property(x => x.ProcessName).HasMaxLength(256);
            e.Property(x => x.WindowTitle).HasMaxLength(512);
            e.Property(x => x.Note).HasMaxLength(256);
            e.HasOne(x => x.Worker).WithMany(w => w.Events).HasForeignKey(x => x.WorkerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Session).WithMany(s => s.Events).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Screenshot>(e =>
        {
            e.HasIndex(x => new { x.WorkerId, x.CapturedUtc });
            e.HasIndex(x => x.SessionId);
            e.Property(x => x.RelativePath).HasMaxLength(512);
            e.HasOne(x => x.Worker).WithMany(w => w.Screenshots).HasForeignKey(x => x.WorkerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Session).WithMany(s => s.Screenshots).HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Alert>(e =>
        {
            e.HasIndex(x => new { x.WorkerId, x.CreatedUtc });
            e.Property(x => x.Message).HasMaxLength(512);
            e.HasOne(x => x.Worker).WithMany(w => w.Alerts).HasForeignKey(x => x.WorkerId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
