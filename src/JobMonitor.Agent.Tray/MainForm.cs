using System.Drawing;
using System.Windows.Forms;
using JobMonitor.Agent.Core;
using JobMonitor.Agent.Tray.UI;

namespace JobMonitor.Agent.Tray;

public class MainForm : DarkForm
{
    private readonly MonitorEngine _engine;
    private readonly System.Windows.Forms.Timer _tick;

    private readonly AvatarBox _avatar;
    private readonly Label _lblName, _lblIdent, _lblStatePill, _lblWindowProc, _lblWindowTitle;
    private readonly Label _lblSession, _lblActive, _lblIdle, _lblDisc;
    private readonly Label _lblHbStatus;
    private readonly RoundedButton _btnSettings;
    private readonly RoundedButton _btnDisconnect;

    private EngineStatus? _last;
    private bool _allowClose;
    private string? _avatarLocalPath;

    public event Func<Task>? DisconnectRequested;
    public event Action? SettingsRequested;

    private const int PAD = 28;

    public MainForm(MonitorEngine engine, string? initialAvatarPath)
    {
        _engine = engine;
        _avatarLocalPath = initialAvatarPath;
        Size = new Size(640, 680);
        ShowMinimizeButton = true;
        ShowCloseButton = true;
        SetWindowTitle("JobMonitor");
        StartPosition = FormStartPosition.CenterScreen;

        int contentTop = 48 + 16;
        int contentLeft = PAD;
        int contentWidth = Width - PAD * 2;

        // === Header card (avatar + nombre + state pill) ===
        var header = new CardPanel
        {
            Bounds = new Rectangle(contentLeft, contentTop, contentWidth, 130)
        };
        Controls.Add(header);

        _avatar = new AvatarBox
        {
            Size = new Size(80, 80),
            Location = new Point(22, 25),
            BackColor = Color.Transparent,
            Initial = engine.Identity.DisplayName ?? "?"
        };
        header.Controls.Add(_avatar);
        _avatar.LoadFromFile(_avatarLocalPath);

        _lblName = new Label
        {
            Text = engine.Identity.DisplayName ?? "—",
            Font = Theme.Heading(16),
            ForeColor = Theme.Text,
            AutoSize = false,
            Size = new Size(header.Width - 130, 34),
            Location = new Point(118, 22),
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        header.Controls.Add(_lblName);

        _lblIdent = new Label
        {
            Text = engine.Identity.WindowsUser + "@" + engine.Identity.MachineName,
            Font = Theme.Body(9),
            ForeColor = Theme.TextDim,
            AutoSize = false,
            Size = new Size(header.Width - 130, 22),
            Location = new Point(118, 58),
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        header.Controls.Add(_lblIdent);

        _lblStatePill = new Label
        {
            Text = "  Conectando…",
            Font = Theme.Bold(9),
            ForeColor = Theme.Secondary,
            BackColor = Color.FromArgb(20, 16, 185, 129),
            AutoSize = false,
            Size = new Size(150, 28),
            Location = new Point(118, 88),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 10, 0)
        };
        header.Controls.Add(_lblStatePill);

        // === Window card ===
        var windowCard = new CardPanel
        {
            Bounds = new Rectangle(contentLeft, header.Bottom + 14, contentWidth, 100)
        };
        Controls.Add(windowCard);

        var lblWindowCaption = new Label
        {
            Text = "VENTANA EN PRIMER PLANO",
            Font = Theme.Caps(7),
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(20, 14),
            BackColor = Color.Transparent
        };
        windowCard.Controls.Add(lblWindowCaption);

        _lblWindowProc = new Label
        {
            Text = "—",
            Font = Theme.Bold(12),
            ForeColor = Theme.Text,
            AutoSize = false,
            Size = new Size(windowCard.Width - 40, 26),
            Location = new Point(20, 32),
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        windowCard.Controls.Add(_lblWindowProc);

        _lblWindowTitle = new Label
        {
            Text = "",
            Font = Theme.Body(9),
            ForeColor = Theme.TextDim,
            AutoSize = false,
            Size = new Size(windowCard.Width - 40, 22),
            Location = new Point(20, 62),
            BackColor = Color.Transparent,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft
        };
        windowCard.Controls.Add(_lblWindowTitle);

        // === Stats card ===
        var stats = new CardPanel
        {
            Bounds = new Rectangle(contentLeft, windowCard.Bottom + 14, contentWidth, 170)
        };
        Controls.Add(stats);

        var lblStats = new Label
        {
            Text = "MI SESIÓN",
            Font = Theme.Caps(7),
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(20, 14),
            BackColor = Color.Transparent
        };
        stats.Controls.Add(lblStats);

        int colWidth = (stats.Width - 40) / 4;
        int statRowY = 44;

        var col1 = MakeStatColumn("SESIÓN", "00:00:00", out _lblSession, Theme.Text, colWidth);
        col1.Location = new Point(20, statRowY);
        stats.Controls.Add(col1);

        var col2 = MakeStatColumn("ACTIVO", "00:00:00", out _lblActive, Theme.Secondary, colWidth);
        col2.Location = new Point(20 + colWidth, statRowY);
        stats.Controls.Add(col2);

        var col3 = MakeStatColumn("INACTIVO", "00:00:00", out _lblIdle, Theme.Warning, colWidth);
        col3.Location = new Point(20 + colWidth * 2, statRowY);
        stats.Controls.Add(col3);

        var col4 = MakeStatColumn("DESCONECT.", "00:00:00", out _lblDisc, Theme.Danger, colWidth);
        col4.Location = new Point(20 + colWidth * 3, statRowY);
        stats.Controls.Add(col4);

        // Heartbeat status bar at bottom of stats card
        var hbLine = new Panel
        {
            BackColor = Theme.Border,
            Size = new Size(stats.Width - 40, 1),
            Location = new Point(20, 124),
        };
        stats.Controls.Add(hbLine);

        _lblHbStatus = new Label
        {
            Text = "",
            Font = Theme.Body(8),
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Size = new Size(stats.Width - 40, 20),
            Location = new Point(20, 134),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = Color.Transparent
        };
        stats.Controls.Add(_lblHbStatus);

        // === Action buttons ===
        int actionsTop = stats.Bottom + 24;
        int gap = 14;
        int btnW = (contentWidth - gap) / 2;

        _btnSettings = new RoundedButton
        {
            Text = "⚙   Configuración",
            Size = new Size(btnW, 50),
            Location = new Point(contentLeft, actionsTop),
            BackColor = Theme.Surface,
            ForeColor = Theme.Text,
            HoverColor = Theme.SurfaceAlt,
            Outline = true,
            Font = Theme.Bold(10)
        };
        _btnSettings.Click += (_, _) => SettingsRequested?.Invoke();
        Controls.Add(_btnSettings);

        _btnDisconnect = new RoundedButton
        {
            Text = "Desconectar",
            Size = new Size(btnW, 50),
            Location = new Point(contentLeft + btnW + gap, actionsTop),
            BackColor = Theme.Danger,
            HoverColor = Theme.DangerHover,
            Font = Theme.Bold(11)
        };
        _btnDisconnect.Click += async (_, _) => await OnDisconnect();
        Controls.Add(_btnDisconnect);

        // === Footer note ===
        var info = new Label
        {
            Text = "Tu jornada se cierra desde el botón Desconectar.\nCerrar la ventana solo la oculta en la bandeja.",
            Font = Theme.Body(8),
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Size = new Size(contentWidth, 36),
            Location = new Point(contentLeft, actionsTop + 62),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent
        };
        Controls.Add(info);

        _tick = new System.Windows.Forms.Timer { Interval = 1000 };
        _tick.Tick += (_, _) => Repaint();
        _tick.Start();
        engine.StatusChanged += s => { _last = s; SafeRepaint(); };

        FormClosing += (s, e) =>
        {
            if (_allowClose) return;
            e.Cancel = true;
            HideToTray();
        };
    }

    public void UpdateProfile(string name, string? avatarLocalPath)
    {
        _lblName.Text = name;
        _avatar.Initial = name;
        _avatarLocalPath = avatarLocalPath;
        _avatar.LoadFromFile(avatarLocalPath);
    }

    private Panel MakeStatColumn(string label, string value, out Label valueLabel, Color valueColor, int width)
    {
        var p = new Panel { Size = new Size(width, 74), BackColor = Color.Transparent };
        var l = new Label
        {
            Text = label,
            Font = Theme.Caps(7),
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Size = new Size(width, 16),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent
        };
        var v = new Label
        {
            Text = value,
            Font = Theme.MonoBold(14),
            ForeColor = valueColor,
            AutoSize = false,
            Size = new Size(width, 44),
            Location = new Point(0, 22),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent,
            UseCompatibleTextRendering = false
        };
        p.Controls.Add(l);
        p.Controls.Add(v);
        valueLabel = v;
        return p;
    }

    private void SafeRepaint()
    {
        try { if (!IsDisposed) BeginInvoke(new Action(Repaint)); } catch { }
    }

    private void Repaint()
    {
        var s = _last;
        if (s is null) return;

        _lblWindowProc.Text = string.IsNullOrEmpty(s.CurrentProcess) ? "—" : s.CurrentProcess;
        _lblWindowTitle.Text = s.CurrentTitle ?? "";

        var sessionElapsed = (int)(DateTime.UtcNow - s.SessionStartUtc).TotalSeconds;
        _lblSession.Text = FmtHms(sessionElapsed);
        _lblActive.Text = FmtHms(s.ActiveSeconds);
        _lblIdle.Text = FmtHms(s.IdleSeconds);
        _lblDisc.Text = FmtHms(s.DisconnectedSeconds);

        if (s.IsDisconnected)
        {
            _lblStatePill.Text = "  ⚠  Sin conexión";
            _lblStatePill.ForeColor = Theme.Warning;
            _lblStatePill.BackColor = Color.FromArgb(20, 245, 158, 11);
            _lblHbStatus.Text = "El backend no responde. Los datos se guardan localmente y se reenviarán al reconectar.";
        }
        else if (s.IsIdle)
        {
            _lblStatePill.Text = "  •  Inactivo";
            _lblStatePill.ForeColor = Theme.Warning;
            _lblStatePill.BackColor = Color.FromArgb(20, 245, 158, 11);
            _lblHbStatus.Text = "Mueve el mouse o teclea para volver a activo.";
        }
        else
        {
            _lblStatePill.Text = "  ●  Activo";
            _lblStatePill.ForeColor = Theme.Secondary;
            _lblStatePill.BackColor = Color.FromArgb(20, 16, 185, 129);
            _lblHbStatus.Text = "";
        }
    }

    private async Task OnDisconnect()
    {
        var res = MessageBox.Show(this,
            "¿Quieres terminar tu jornada y cerrar la sesión actual?",
            "Desconectar",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (res != DialogResult.Yes) return;

        _btnDisconnect.Enabled = false;
        _btnDisconnect.Text = "Cerrando sesión…";

        if (DisconnectRequested is not null)
        {
            try { await DisconnectRequested.Invoke(); } catch { }
        }

        _allowClose = true;
        Application.Exit();
    }

    protected override void OnCloseClicked()
    {
        HideToTray();
    }

    private void HideToTray()
    {
        Hide();
    }

    private static string FmtHms(int seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
    }
}
