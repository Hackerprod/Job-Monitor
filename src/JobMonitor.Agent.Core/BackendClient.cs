using System.Net.Http.Json;
using JobMonitor.Shared;

namespace JobMonitor.Agent.Core;

public class BackendClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly List<string> _urls;
    private int _preferredIndex;

    public BackendClient(IEnumerable<string> baseUrls)
    {
        _urls = baseUrls.Select(u => u.TrimEnd('/')).Where(u => u.Length > 0).ToList();
        if (_urls.Count == 0) throw new ArgumentException("Se requiere al menos una URL");
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
    }

    public Task<SessionStartResponse?> StartSessionAsync(SessionStartRequest req, CancellationToken ct) =>
        PostJsonAsync<SessionStartRequest, SessionStartResponse>("/api/sessions/start", req, ct);

    public Task<bool> EndSessionAsync(SessionEndRequest req, CancellationToken ct) =>
        PostJsonOkAsync("/api/sessions/end", req, ct);

    public Task<SessionResumeResponse?> ResumeSessionAsync(SessionResumeRequest req, CancellationToken ct) =>
        PostJsonAsync<SessionResumeRequest, SessionResumeResponse>("/api/sessions/resume", req, ct);

    public async Task<WorkerInfo?> UploadAvatarAsync(AgentIdentity agent, string localPath, CancellationToken ct)
    {
        if (!File.Exists(localPath)) return null;
        for (int i = 0; i < _urls.Count; i++)
        {
            var idx = (_preferredIndex + i) % _urls.Count;
            try
            {
                using var content = new MultipartFormDataContent();
                content.Add(new StringContent(agent.MachineName), "machine");
                content.Add(new StringContent(agent.WindowsUser), "user");
                content.Add(new StringContent(agent.DisplayName ?? ""), "displayName");
                var bytes = await File.ReadAllBytesAsync(localPath, ct);
                var part = new ByteArrayContent(bytes);
                var ext = Path.GetExtension(localPath).TrimStart('.').ToLowerInvariant();
                part.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/" + (ext == "jpg" ? "jpeg" : ext));
                content.Add(part, "file", "avatar" + Path.GetExtension(localPath));

                var res = await _http.PostAsync($"{_urls[idx]}/api/workers/by-identity/avatar", content, ct);
                if (res.IsSuccessStatusCode)
                {
                    _preferredIndex = idx;
                    return await res.Content.ReadFromJsonAsync<WorkerInfo>(cancellationToken: ct);
                }
            }
            catch { }
        }
        return null;
    }

    public Task<bool> HeartbeatAsync(HeartbeatRequest req, CancellationToken ct) =>
        PostJsonOkAsync("/api/sessions/heartbeat", req, ct);

    public Task<bool> SendEventsAsync(EventBatch batch, CancellationToken ct) =>
        PostJsonOkAsync("/api/events/batch", batch, ct);

    public Task<RemoteConfig?> GetConfigAsync(AgentIdentity agent, CancellationToken ct) =>
        TryGetAsync<RemoteConfig>(baseUrl =>
            $"{baseUrl}/api/agent/config?machine={Uri.EscapeDataString(agent.MachineName)}&user={Uri.EscapeDataString(agent.WindowsUser)}", ct);

    public async Task<bool> SendScreenshotAsync(AgentIdentity agent, Guid? sessionId, DateTime capturedUtc, byte[] jpeg, CancellationToken ct)
    {
        for (int i = 0; i < _urls.Count; i++)
        {
            var idx = (_preferredIndex + i) % _urls.Count;
            try
            {
                using var content = new MultipartFormDataContent();
                content.Add(new StringContent(agent.MachineName), "machine");
                content.Add(new StringContent(agent.WindowsUser), "user");
                content.Add(new StringContent(agent.AgentVersion), "version");
                if (sessionId.HasValue) content.Add(new StringContent(sessionId.Value.ToString()), "sessionId");
                content.Add(new StringContent(capturedUtc.ToString("O")), "capturedUtc");
                var imgPart = new ByteArrayContent(jpeg);
                imgPart.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
                content.Add(imgPart, "file", "shot.jpg");

                var res = await _http.PostAsync($"{_urls[idx]}/api/screenshots", content, ct);
                if (res.IsSuccessStatusCode)
                {
                    _preferredIndex = idx;
                    return true;
                }
            }
            catch { }
        }
        return false;
    }

    private async Task<TResp?> PostJsonAsync<TReq, TResp>(string path, TReq body, CancellationToken ct) where TResp : class
    {
        for (int i = 0; i < _urls.Count; i++)
        {
            var idx = (_preferredIndex + i) % _urls.Count;
            try
            {
                var res = await _http.PostAsJsonAsync($"{_urls[idx]}{path}", body, ct);
                if (res.IsSuccessStatusCode)
                {
                    _preferredIndex = idx;
                    return await res.Content.ReadFromJsonAsync<TResp>(cancellationToken: ct);
                }
            }
            catch { }
        }
        return null;
    }

    private async Task<bool> PostJsonOkAsync<TReq>(string path, TReq body, CancellationToken ct)
    {
        for (int i = 0; i < _urls.Count; i++)
        {
            var idx = (_preferredIndex + i) % _urls.Count;
            try
            {
                var res = await _http.PostAsJsonAsync($"{_urls[idx]}{path}", body, ct);
                if (res.IsSuccessStatusCode)
                {
                    _preferredIndex = idx;
                    return true;
                }
            }
            catch { }
        }
        return false;
    }

    private async Task<T?> TryGetAsync<T>(Func<string, string> urlBuilder, CancellationToken ct) where T : class
    {
        for (int i = 0; i < _urls.Count; i++)
        {
            var idx = (_preferredIndex + i) % _urls.Count;
            try
            {
                var res = await _http.GetAsync(urlBuilder(_urls[idx]), ct);
                if (res.IsSuccessStatusCode)
                {
                    _preferredIndex = idx;
                    return await res.Content.ReadFromJsonAsync<T>(cancellationToken: ct);
                }
            }
            catch { }
        }
        return null;
    }

    public void Dispose() => _http.Dispose();
}

public sealed record RemoteConfig(bool ScreenshotsEnabled, bool IsActive);
