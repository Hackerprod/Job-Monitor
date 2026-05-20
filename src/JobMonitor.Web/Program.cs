using JobMonitor.Web.Api;
using JobMonitor.Web.Data;
using JobMonitor.Web.Realtime;
using JobMonitor.Web.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddSignalR();

var cs = builder.Configuration.GetConnectionString("Default")
         ?? "Data Source=jobmonitor.db";
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlite(cs));

builder.Services.AddScoped<WorkerService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddHostedService<SessionWatcher>();

builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = 25 * 1024 * 1024;
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapRazorPages();
app.MapHub<LiveHub>("/hubs/live");
app.MapSessions();
app.MapEvents();
app.MapScreenshots();
app.MapAgentConfig();
app.MapWorkers();

app.Run();
