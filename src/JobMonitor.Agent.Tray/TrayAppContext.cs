using System.Drawing;
using System.Windows.Forms;
using JobMonitor.Agent.Core;
using JobMonitor.Agent.Core.Storage;

namespace JobMonitor.Agent.Tray;

public class TrayAppContext : ApplicationContext
{
    private readonly MonitorEngine _engine;
    private readonly NotifyIcon _icon;
    private readonly MainForm _mainForm;
    private readonly CancellationTokenSource _cts = new();
    private LocalConfig _config;
    private string? _avatarLocalPath;

    public TrayAppContext(AgentOptions opts, LocalConfig config)
    {
        _config = config;
        _avatarLocalPath = ResolveAvatarLocal(config.AvatarLocalPath);

        _engine = new MonitorEngine(opts, config.DisplayName);

        _mainForm = new MainForm(_engine, _avatarLocalPath);
        _mainForm.DisconnectRequested += OnDisconnectRequested;
        _mainForm.SettingsRequested += OnSettingsRequested;

        var menu = new ContextMenuStrip();
        var openItem = new ToolStripMenuItem("Abrir JobMonitor", null, (_, _) => ShowMain());
        var settingsItem = new ToolStripMenuItem("Configuración…", null, (_, _) => OnSettingsRequested());
        var disconnectItem = new ToolStripMenuItem("Desconectar", null, async (_, _) => await DisconnectFromTray());
        menu.Items.Add(openItem);
        menu.Items.Add(settingsItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(disconnectItem);

        _icon = new NotifyIcon
        {
            Icon = SystemIcons.Application,
            Visible = true,
            Text = "JobMonitor · activo",
            ContextMenuStrip = menu
        };
        _icon.DoubleClick += (_, _) => ShowMain();

        _engine.StatusChanged += s =>
        {
            try { _mainForm.BeginInvoke(new Action(() => UpdateTooltip(s))); } catch { }
        };

        ShowMain();
        _ = Task.Run(() => _engine.RunAsync(_cts.Token));
    }

    private string? ResolveAvatarLocal(string? p) =>
        string.IsNullOrEmpty(p) || !File.Exists(p) ? null : p;

    private void ShowMain()
    {
        if (!_mainForm.Visible)
        {
            _mainForm.Show();
        }
        _mainForm.WindowState = FormWindowState.Normal;
        _mainForm.Activate();
        _mainForm.BringToFront();
    }

    private void OnSettingsRequested()
    {
        DialogResult result;
        SettingsForm dlg;
        _mainForm.Hide();
        try
        {
            dlg = new SettingsForm(_config.DisplayName, _avatarLocalPath);
            result = dlg.ShowDialog();
        }
        finally
        {
            ShowMain();
        }

        if (result != DialogResult.OK) { dlg.Dispose(); return; }

        var newName = dlg.DisplayName;
        var nameChanged = newName != _config.DisplayName;
        _config.DisplayName = newName;
        _engine.UpdateDisplayName(newName);

        if (dlg.NewAvatarLocalPath is string src)
        {
            try
            {
                var ext = Path.GetExtension(src).ToLowerInvariant();
                if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp")) ext = ".png";
                var dest = Path.Combine(LocalConfigStore.AvatarStorageDir, "avatar" + ext);
                File.Copy(src, dest, overwrite: true);
                _config.AvatarLocalPath = dest;
                _avatarLocalPath = dest;

                _ = Task.Run(async () =>
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                    await _engine.Client.UploadAvatarAsync(_engine.Identity, dest, cts.Token);
                });
            }
            catch { }
        }
        else if (dlg.NewAvatarLocalPath is null && !string.IsNullOrEmpty(_config.AvatarLocalPath) && _avatarLocalPath is null)
        {
            // user cleared via "Quitar"
            _config.AvatarLocalPath = null;
        }

        LocalConfigStore.Save(_config);
        _mainForm.UpdateProfile(newName, _avatarLocalPath);

        if (nameChanged)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                    await _engine.Client.UploadAvatarAsync(_engine.Identity, _avatarLocalPath ?? "", cts.Token);
                }
                catch { }
            });
        }

        dlg.Dispose();
    }

    private async Task OnDisconnectRequested()
    {
        await _engine.DisconnectAsync();
        _cts.Cancel();
    }

    private async Task DisconnectFromTray()
    {
        var res = MessageBox.Show("¿Terminar tu jornada y cerrar la sesión actual?",
            "JobMonitor", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (res != DialogResult.Yes) return;
        await OnDisconnectRequested();
        Application.Exit();
    }

    private void UpdateTooltip(EngineStatus s)
    {
        string state = s.IsDisconnected ? "sin conexión" : s.IsIdle ? "inactivo" : "activo";
        var t = TimeSpan.FromSeconds(s.ActiveSeconds);
        var text = $"JobMonitor · {state}\nHoy activo {(int)t.TotalHours:00}:{t.Minutes:00}";
        if (text.Length > 63) text = text[..63];
        try { _icon.Text = text; } catch { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _cts.Cancel();
            _icon.Visible = false;
            _icon.Dispose();
            _engine.Dispose();
        }
        base.Dispose(disposing);
    }
}
