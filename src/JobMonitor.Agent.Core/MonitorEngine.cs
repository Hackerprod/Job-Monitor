using System.Runtime.Versioning;
using JobMonitor.Agent.Core.Detectors;
using JobMonitor.Agent.Core.Storage;
using JobMonitor.Shared;

namespace JobMonitor.Agent.Core;

[SupportedOSPlatform("windows")]
public class MonitorEngine : IDisposable
{
    private readonly AgentOptions _opts;
    private AgentIdentity _identity;
    private readonly IdleDetector _idle;
    private readonly ForegroundWindowTracker _window;
    private readonly ScreenshotCapturer _shot;
    private readonly LocalBuffer _buffer;
    private readonly BackendClient _client;

    private readonly List<AgentEvent> _eventQueue = new();
    private readonly object _gate = new();

    private Guid? _sessionId;
    private DateTime _sessionStartUtc;
    private DateOnly _sessionStartLocalDay;
    private DateTime _lastShot = DateTime.MinValue;
    private DateTime _lastEventFlush = DateTime.MinValue;
    private DateTime _lastHeartbeat = DateTime.MinValue;
    private DateTime _lastConfigCheck = DateTime.MinValue;

    private bool _isIdle;
    private DateTime _idleStartedUtc;
    private int _activeSecondsAccum;
    private int _idleSecondsAccum;
    private int _disconnectedSecondsAccum;
    private DateTime _lastTick;

    private string _currentProcess = "";
    private string _currentTitle = "";

    private bool _remoteScreenshotsEnabled = true;
    private bool _remoteActive = true;
    private bool _disconnecting;

    public event Action<EngineStatus>? StatusChanged;

    public MonitorEngine(AgentOptions opts, string displayName)
    {
        _opts = opts;
        _identity = new AgentIdentity(Environment.MachineName, Environment.UserName, opts.AgentVersion, displayName);
        _idle = new IdleDetector(TimeSpan.FromSeconds(opts.IdleThresholdSeconds));
        _window = new ForegroundWindowTracker();
        _shot = new ScreenshotCapturer();
        var dir = string.IsNullOrWhiteSpace(opts.BufferDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "JobMonitor", "buffer")
            : opts.BufferDirectory;
        _buffer = new LocalBuffer(dir);
        _client = new BackendClient(opts.BackendUrls);
    }

    public AgentIdentity Identity => _identity;
    public Guid? SessionId => _sessionId;
    public bool HasActiveSession => _sessionId is not null;
    public BackendClient Client => _client;

    public void UpdateDisplayName(string displayName)
    {
        _identity = _identity with { DisplayName = displayName };
    }

    public async Task RunAsync(CancellationToken ct)
    {
        await EnsureSessionAsync(ct);
        _lastTick = DateTime.UtcNow;

        while (!ct.IsCancellationRequested && !_disconnecting)
        {
            var now = DateTime.UtcNow;

            if (_sessionId is null)
            {
                await EnsureSessionAsync(ct);
                if (_sessionId is null)
                {
                    try { await Task.Delay(5000, ct); } catch { break; }
                    continue;
                }
            }

            if (DateOnly.FromDateTime(now.ToLocalTime()) != _sessionStartLocalDay)
            {
                await RotateSessionAsync(ct);
                continue;
            }

            AccumulateTime(now);
            TickIdleTransition(now);
            TickWindowChange(now);

            if (_remoteActive
                && _opts.ScreenshotsEnabled && _remoteScreenshotsEnabled
                && (now - _lastShot).TotalSeconds >= _opts.ScreenshotIntervalSeconds)
            {
                CaptureScreenshot(now);
                _lastShot = now;
            }

            if ((now - _lastEventFlush).TotalSeconds >= _opts.EventFlushSeconds)
            {
                _lastEventFlush = now;
                await FlushEventsAsync(ct);
            }

            if ((now - _lastHeartbeat).TotalSeconds >= _opts.HeartbeatSeconds)
            {
                _lastHeartbeat = now;
                await SendHeartbeatAsync(ct);
            }

            if ((now - _lastConfigCheck).TotalMinutes >= 5)
            {
                _lastConfigCheck = now;
                _ = RefreshConfigAsync(ct);
            }

            await FlushScreenshotBufferAsync(ct);

            try { await Task.Delay(TimeSpan.FromSeconds(_opts.WindowPollSeconds), ct); }
            catch (OperationCanceledException) { break; }
        }

        await ShutdownAsync(_disconnecting ? SessionEndReason.UserClosed : SessionEndReason.Crash);
    }

    public async Task DisconnectAsync()
    {
        _disconnecting = true;
        await ShutdownAsync(SessionEndReason.UserClosed);
    }

    private async Task EnsureSessionAsync(CancellationToken ct)
    {
        var cfg = LocalConfigStore.Load();

        if (cfg.LastSessionId is Guid lastId)
        {
            var resp = await _client.ResumeSessionAsync(new SessionResumeRequest(lastId, _identity), ct);
            if (resp is not null && (resp.Status == SessionResumeStatus.Resumed || resp.Status == SessionResumeStatus.StillOpen))
            {
                _sessionId = resp.SessionId;
                _sessionStartUtc = DateTime.UtcNow;
                _sessionStartLocalDay = DateOnly.FromDateTime(_sessionStartUtc.ToLocalTime());
                if (resp.Status == SessionResumeStatus.Resumed)
                {
                    _disconnectedSecondsAccum += resp.AddedDisconnectedSeconds;
                }
                ResetTickState();
                Emit();
                return;
            }
        }

        await StartFreshSessionAsync(ct);
    }

    private async Task StartFreshSessionAsync(CancellationToken ct)
    {
        var resp = await _client.StartSessionAsync(new SessionStartRequest(_identity), ct);
        if (resp is null) return;

        _sessionId = resp.SessionId;
        _sessionStartUtc = DateTime.UtcNow;
        _sessionStartLocalDay = DateOnly.FromDateTime(_sessionStartUtc.ToLocalTime());
        _activeSecondsAccum = 0;
        _idleSecondsAccum = 0;
        _disconnectedSecondsAccum = 0;
        ResetTickState();

        var cfg = LocalConfigStore.Load();
        cfg.LastSessionId = _sessionId;
        cfg.LastSessionEndedUtc = null;
        if (string.IsNullOrWhiteSpace(cfg.DisplayName) && !string.IsNullOrWhiteSpace(_identity.DisplayName))
            cfg.DisplayName = _identity.DisplayName;
        LocalConfigStore.Save(cfg);

        Emit();
    }

    private async Task RotateSessionAsync(CancellationToken ct)
    {
        if (_sessionId is Guid sid)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await FlushEventsAsync(cts.Token);
                await _client.EndSessionAsync(new SessionEndRequest(sid, DateTime.UtcNow, SessionEndReason.DayBoundary), cts.Token);
            }
            catch { }
        }
        _sessionId = null;
        var cfg = LocalConfigStore.Load();
        cfg.LastSessionId = null;
        cfg.LastSessionEndedUtc = DateTime.UtcNow;
        LocalConfigStore.Save(cfg);
        await StartFreshSessionAsync(ct);
    }

    private void ResetTickState()
    {
        _isIdle = false;
        _currentProcess = "";
        _currentTitle = "";
        _lastTick = DateTime.UtcNow;
    }

    private void AccumulateTime(DateTime now)
    {
        var delta = (int)Math.Clamp((now - _lastTick).TotalSeconds, 0, 60);
        _lastTick = now;
        if (delta == 0) return;
        if (_isIdle) _idleSecondsAccum += delta;
        else _activeSecondsAccum += delta;
    }

    private void TickIdleTransition(DateTime now)
    {
        var reading = _idle.Sample(false);

        if (reading.IsIdle && !_isIdle)
        {
            _isIdle = true;
            _idleStartedUtc = now;
            EnqueueEvent(EventKind.IdleStarted);
        }
        else if (!reading.IsIdle && _isIdle)
        {
            var duration = (int)(now - _idleStartedUtc).TotalSeconds;
            _isIdle = false;
            EnqueueEvent(EventKind.IdleEnded, durationSeconds: duration);
        }
    }

    private void TickWindowChange(DateTime now)
    {
        var ev = _window.Sample();
        if (ev is null) return;
        if (ev.ProcessName == _currentProcess && ev.WindowTitle == _currentTitle) return;
        _currentProcess = ev.ProcessName;
        _currentTitle = ev.WindowTitle;
        EnqueueEvent(EventKind.WindowChanged, ev.ProcessName, ev.WindowTitle);
    }

    private void CaptureScreenshot(DateTime now)
    {
        try
        {
            var bytes = _shot.CaptureJpeg();
            if (bytes.Length > 0) _buffer.EnqueueScreenshot(_sessionId, now, bytes);
        }
        catch { }
    }

    private void EnqueueEvent(EventKind kind, string? processName = null, string? windowTitle = null, int durationSeconds = 0, string? note = null)
    {
        if (_sessionId is null) return;
        var ev = new AgentEvent(_sessionId.Value, DateTime.UtcNow, kind, processName, windowTitle, durationSeconds, note);
        lock (_gate) _eventQueue.Add(ev);
    }

    private async Task FlushEventsAsync(CancellationToken ct)
    {
        List<AgentEvent> events;
        lock (_gate)
        {
            if (_eventQueue.Count == 0) events = new List<AgentEvent>();
            else { events = _eventQueue.ToList(); _eventQueue.Clear(); }
        }

        if (events.Count > 0)
        {
            var batch = new EventBatch(events);
            var ok = await _client.SendEventsAsync(batch, ct);
            if (!ok) _buffer.EnqueueEvents(batch);
        }

        foreach (var (path, pending) in _buffer.ReadPendingEvents())
        {
            if (await _client.SendEventsAsync(pending, ct))
                _buffer.Delete(path);
            else break;
        }
    }

    private async Task SendHeartbeatAsync(CancellationToken ct)
    {
        if (_sessionId is null) return;
        var req = new HeartbeatRequest(
            _sessionId.Value,
            DateTime.UtcNow,
            _isIdle,
            _activeSecondsAccum,
            _idleSecondsAccum,
            string.IsNullOrEmpty(_currentProcess) ? null : _currentProcess,
            string.IsNullOrEmpty(_currentTitle) ? null : _currentTitle);

        var ok = await _client.HeartbeatAsync(req, ct);
        if (!ok)
        {
            _sessionId = null;
        }
        Emit();
    }

    private async Task FlushScreenshotBufferAsync(CancellationToken ct)
    {
        foreach (var (path, sid, captured, bytes) in _buffer.ReadPendingScreenshots())
        {
            if (await _client.SendScreenshotAsync(_identity, sid ?? _sessionId, captured, bytes, ct))
                _buffer.Delete(path);
            else break;
        }
    }

    private async Task RefreshConfigAsync(CancellationToken ct)
    {
        try
        {
            var cfg = await _client.GetConfigAsync(_identity, ct);
            if (cfg is not null)
            {
                _remoteScreenshotsEnabled = cfg.ScreenshotsEnabled;
                _remoteActive = cfg.IsActive;
            }
        }
        catch { }
    }

    private async Task ShutdownAsync(SessionEndReason reason)
    {
        if (_sessionId is null) return;
        var sid = _sessionId.Value;
        _sessionId = null;

        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            await FlushEventsAsync(cts.Token);
            await _client.EndSessionAsync(new SessionEndRequest(sid, DateTime.UtcNow, reason), cts.Token);
        }
        catch { }

        var cfg = LocalConfigStore.Load();
        if (reason == SessionEndReason.UserClosed)
        {
            cfg.LastSessionId = null;
            cfg.LastSessionEndedUtc = DateTime.UtcNow;
        }
        LocalConfigStore.Save(cfg);
    }

    private void Emit()
    {
        StatusChanged?.Invoke(new EngineStatus(
            _identity.MachineName,
            _identity.WindowsUser,
            _identity.DisplayName ?? "",
            DateTime.UtcNow,
            _opts.ScreenshotsEnabled && _remoteScreenshotsEnabled,
            _isIdle,
            _sessionId is null,
            _activeSecondsAccum,
            _idleSecondsAccum,
            _disconnectedSecondsAccum,
            _sessionStartUtc,
            _currentProcess,
            _currentTitle,
            _sessionId));
    }

    public void Dispose() => _client.Dispose();
}

public sealed record EngineStatus(
    string MachineName,
    string WindowsUser,
    string DisplayName,
    DateTime UpdatedUtc,
    bool ScreenshotsEnabled,
    bool IsIdle,
    bool IsDisconnected,
    int ActiveSeconds,
    int IdleSeconds,
    int DisconnectedSeconds,
    DateTime SessionStartUtc,
    string CurrentProcess,
    string CurrentTitle,
    Guid? SessionId);
