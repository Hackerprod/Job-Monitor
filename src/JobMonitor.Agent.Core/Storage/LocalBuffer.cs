using System.Text.Json;
using JobMonitor.Shared;

namespace JobMonitor.Agent.Core.Storage;

public class LocalBuffer
{
    private readonly string _dir;
    private readonly object _gate = new();
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };

    public LocalBuffer(string directory)
    {
        _dir = directory;
        Directory.CreateDirectory(_dir);
    }

    public void EnqueueEvents(EventBatch batch)
    {
        lock (_gate)
        {
            var name = $"events_{DateTime.UtcNow:yyyyMMddHHmmssfff}_{Guid.NewGuid():N}.json";
            File.WriteAllText(Path.Combine(_dir, name), JsonSerializer.Serialize(batch, Json));
        }
    }

    public void EnqueueScreenshot(Guid? sessionId, DateTime capturedUtc, byte[] jpeg)
    {
        lock (_gate)
        {
            var sid = sessionId?.ToString("N") ?? "none";
            var name = $"shot_{capturedUtc:yyyyMMddHHmmssfff}_{sid}.jpg";
            File.WriteAllBytes(Path.Combine(_dir, name), jpeg);
        }
    }

    public List<(string Path, EventBatch Batch)> ReadPendingEvents(int max = 20)
    {
        lock (_gate)
        {
            var files = Directory.GetFiles(_dir, "events_*.json").OrderBy(f => f).Take(max);
            var list = new List<(string, EventBatch)>();
            foreach (var f in files)
            {
                try
                {
                    var b = JsonSerializer.Deserialize<EventBatch>(File.ReadAllText(f), Json);
                    if (b is not null) list.Add((f, b));
                }
                catch { File.Delete(f); }
            }
            return list;
        }
    }

    public List<(string Path, Guid? SessionId, DateTime CapturedUtc, byte[] Bytes)> ReadPendingScreenshots(int max = 5)
    {
        lock (_gate)
        {
            var files = Directory.GetFiles(_dir, "shot_*.jpg").OrderBy(f => f).Take(max);
            var list = new List<(string, Guid?, DateTime, byte[])>();
            foreach (var f in files)
            {
                try
                {
                    var name = Path.GetFileNameWithoutExtension(f);
                    var parts = name.Split('_');
                    var dt = DateTime.SpecifyKind(DateTime.ParseExact(parts[1], "yyyyMMddHHmmssfff", null), DateTimeKind.Utc);
                    Guid? sid = parts.Length >= 3 && Guid.TryParseExact(parts[2], "N", out var g) ? g : null;
                    list.Add((f, sid, dt, File.ReadAllBytes(f)));
                }
                catch { File.Delete(f); }
            }
            return list;
        }
    }

    public void Delete(string path)
    {
        lock (_gate)
        {
            try { File.Delete(path); } catch { }
        }
    }
}
