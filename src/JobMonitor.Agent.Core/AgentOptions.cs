namespace JobMonitor.Agent.Core;

public class AgentOptions
{
    public IReadOnlyList<string> BackendUrls { get; init; } = new[]
    {
        "http://89.117.17.143:5080",
        "http://127.0.0.1:5080"
    };

    public int IdleThresholdSeconds { get; init; } = 180;
    public int WindowPollSeconds { get; init; } = 2;
    public int HeartbeatSeconds { get; init; } = 30;
    public int ScreenshotIntervalSeconds { get; init; } = 600;
    public int EventFlushSeconds { get; init; } = 15;
    public bool ScreenshotsEnabled { get; init; } = true;
    public string AgentVersion { get; init; } = "0.2.0";
    public string BufferDirectory { get; init; } = "";
}
