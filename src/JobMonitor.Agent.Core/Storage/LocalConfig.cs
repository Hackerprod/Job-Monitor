using System.Text.Json;

namespace JobMonitor.Agent.Core.Storage;

public class LocalConfig
{
    public string DisplayName { get; set; } = "";
    public string? AvatarLocalPath { get; set; }
    public Guid? LastSessionId { get; set; }
    public DateTime? LastSessionEndedUtc { get; set; }
}

public static class LocalConfigStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    private static string Dir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JobMonitor");

    private static string FilePath => Path.Combine(Dir, "config.json");

    public static LocalConfig Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new LocalConfig();
            return JsonSerializer.Deserialize<LocalConfig>(File.ReadAllText(FilePath), Json) ?? new LocalConfig();
        }
        catch
        {
            return new LocalConfig();
        }
    }

    public static void Save(LocalConfig cfg)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(cfg, Json));
        }
        catch { }
    }

    public static string AvatarStorageDir
    {
        get
        {
            var p = Path.Combine(Dir, "avatar");
            Directory.CreateDirectory(p);
            return p;
        }
    }
}
