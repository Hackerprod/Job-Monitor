# Job Monitor

Consent-based work-time monitoring system for remote workers on Windows. A lightweight
desktop agent reports session activity to an ASP.NET Core backend, where an administrator
reviews worked hours, activity and screenshots from a web dashboard.

> Monitoring is **consented** by the workers. The agent shows a visible window with the
> current session state and the only way to stop a session is the explicit **Disconnect**
> button — there is no hidden or silent mode.

## Architecture

| Project | Type | Responsibility |
|---|---|---|
| `JobMonitor.Shared` | Class library | DTOs shared between agent and backend (sessions, events, heartbeat) |
| `JobMonitor.Agent.Core` | Class library (`net10.0-windows`) | Monitoring logic: idle detection, foreground window tracking, screenshot capture, offline buffer, backend client |
| `JobMonitor.Agent.Tray` | WinForms app | Worker-facing dark-themed UI: live session stats, profile settings, Disconnect button |
| `JobMonitor.Web` | ASP.NET Core Razor Pages | Ingestion API, real-time dashboard (SignalR), EF Core + SQLite storage |

## Features

**Agent**
- First-run prompt for the worker's display name; editable name and avatar from Settings.
- Idle / active detection via `GetLastInputInfo`.
- Foreground window tracking via Win32 P/Invoke.
- Periodic screenshots (every 10 minutes, JPEG).
- Discrete event reporting: idle started/ended, window changed.
- Heartbeat every 30 s with accumulated active / idle time.
- Offline buffer: events and screenshots are persisted locally and resent on reconnect.
- Session resume: if the connection drops and the backend closes the session by timeout,
  reconnecting with the same session id resumes it and counts the gap as disconnected time.
- A session never spans two calendar days — it rotates automatically at local midnight.

**Backend**
- Session lifecycle endpoints: start / heartbeat / end / resume.
- `SessionWatcher` background service closes sessions with no heartbeat (PC shut down,
  network loss) and rotates sessions that cross midnight.
- Web dashboard: live sessions, workers management, reports, alerts.
- Screenshots open in an in-page lightbox.
- Worker management: rename and delete (cascade) from the UI.

## Tech stack

- .NET 10
- ASP.NET Core Razor Pages + SignalR
- Entity Framework Core (SQLite)
- Windows Forms (agent)
- Tailwind CSS + Chart.js (dashboard, via CDN)

## Running locally

**Backend**

```bash
dotnet run --project src/JobMonitor.Web
```

The dashboard is served at `http://localhost:5080`. The SQLite database
(`jobmonitor.db`) is created automatically on first run.

**Agent**

```bash
dotnet run --project src/JobMonitor.Agent.Tray
```

On first launch the agent asks for the worker's name, then starts reporting.
The backend URLs the agent connects to are configured in
`src/JobMonitor.Agent.Core/AgentOptions.cs`.

## Packaging the agent

Publish a portable single-file executable that workers can run directly:

```bash
dotnet publish src/JobMonitor.Agent.Tray -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```
