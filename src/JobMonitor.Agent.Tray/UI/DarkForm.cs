using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace JobMonitor.Agent.Tray.UI;

public class DarkForm : Form
{
    private Panel? _titleBar;
    private Label? _titleLabel;
    private LogoBadge? _logo;
    protected TitleButton? CloseBtn;
    protected TitleButton? MinBtn;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool ShowCloseButton { get; set; } = true;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool ShowMinimizeButton { get; set; } = true;

    public const int TitleBarHeight = 52;

    public DarkForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Body();
        StartPosition = FormStartPosition.CenterScreen;
        DoubleBuffered = true;
        Padding = new Padding(0);
        AutoScaleMode = AutoScaleMode.Dpi;
        Load += (_, _) => BuildTitleBar();
    }

    protected void SetWindowTitle(string text)
    {
        Text = text;
        if (_titleLabel is not null) _titleLabel.Text = text;
    }

    private void BuildTitleBar()
    {
        _titleBar = new Panel
        {
            Dock = DockStyle.Top,
            Height = TitleBarHeight,
            BackColor = Theme.Surface
        };
        Controls.Add(_titleBar);
        _titleBar.BringToFront();

        _logo = new LogoBadge
        {
            Size = new Size(28, 28),
            Location = new Point(16, (TitleBarHeight - 28) / 2),
            BackColor = Color.Transparent
        };
        _titleBar.Controls.Add(_logo);

        _titleLabel = new Label
        {
            Text = this.Text,
            ForeColor = Theme.Text,
            Font = Theme.Bold(11),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(54, 0),
            Size = new Size(_titleBar.Width - 200, TitleBarHeight),
            Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right,
            BackColor = Color.Transparent
        };
        _titleBar.Controls.Add(_titleLabel);

        _titleBar.MouseDown += TitleBar_MouseDown;
        _titleLabel.MouseDown += TitleBar_MouseDown;
        _logo.MouseDown += TitleBar_MouseDown;

        int btnSize = 36;
        int btnY = (TitleBarHeight - btnSize) / 2;
        int x = _titleBar.Width - 12 - btnSize;
        if (ShowCloseButton)
        {
            CloseBtn = new TitleButton
            {
                Symbol = "✕",
                HoverFill = Theme.Danger,
                HoverFore = Color.White,
                Size = new Size(btnSize, btnSize),
                Location = new Point(x, btnY),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            CloseBtn.Click += (_, _) => OnCloseClicked();
            _titleBar.Controls.Add(CloseBtn);
            x -= (btnSize + 4);
        }
        if (ShowMinimizeButton)
        {
            MinBtn = new TitleButton
            {
                Symbol = "—",
                HoverFill = Theme.SurfaceAlt,
                HoverFore = Theme.Text,
                Size = new Size(btnSize, btnSize),
                Location = new Point(x, btnY),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            MinBtn.Click += (_, _) => WindowState = FormWindowState.Minimized;
            _titleBar.Controls.Add(MinBtn);
        }

        Paint -= DarkForm_Paint;
        Paint += DarkForm_Paint;
    }

    protected virtual void OnCloseClicked()
    {
        Close();
    }

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();
    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

    private void TitleBar_MouseDown(object? sender, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x02, 0);
        }
    }

    private void DarkForm_Paint(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        using var pen = new Pen(Theme.Border, 1);
        g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

public class LogoBadge : Control
{
    public LogoBadge()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                 | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);

        using var bgPath = Theme.RoundedPath(rect, Math.Min(Width, Height) / 4);
        using var bgBrush = new LinearGradientBrush(rect, Theme.Primary, Color.FromArgb(0x6d, 0x28, 0xd9), 135f);
        g.FillPath(bgBrush, bgPath);

        // Draw eye glyph
        int padding = Math.Max(4, Width / 6);
        var eyeRect = new Rectangle(padding, padding + 1, Width - 1 - padding * 2, Height - 2 - padding * 2);
        if (eyeRect.Height < 4) return;

        using var eyePath = new GraphicsPath();
        eyePath.AddArc(eyeRect.X, eyeRect.Y - eyeRect.Height / 2, eyeRect.Width, eyeRect.Height * 2, 30, 120);
        eyePath.AddArc(eyeRect.X, eyeRect.Y + eyeRect.Height / 2, eyeRect.Width, eyeRect.Height * 2, 210, 120);
        eyePath.CloseFigure();

        using var eyePen = new Pen(Color.White, Math.Max(1.5f, Width / 18f));
        g.DrawPath(eyePen, eyePath);

        int pupilSize = Math.Max(3, Width / 5);
        var pupilRect = new Rectangle(
            (Width - pupilSize) / 2,
            (Height - pupilSize) / 2,
            pupilSize,
            pupilSize);
        using var pupilBrush = new SolidBrush(Color.White);
        g.FillEllipse(pupilBrush, pupilRect);
    }
}

public class TitleButton : Control
{
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Symbol { get; set; } = "";
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color HoverFill { get; set; } = Theme.SurfaceAlt;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color HoverFore { get; set; } = Color.White;

    private bool _hover;
    private bool _pressed;

    public TitleButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                 | ControlStyles.SupportsTransparentBackColor, true);
        Size = new Size(36, 36);
        BackColor = Color.Transparent;
        ForeColor = Theme.TextDim;
        Font = Theme.Body(10);
        Cursor = Cursors.Hand;
        TabStop = false;
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (_hover) return;
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_hover && !_pressed) return;
        _hover = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left) return;
        _pressed = true;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_pressed) return;
        _pressed = false;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width, Height);

        if (_hover || _pressed)
        {
            using var path = Theme.RoundedPath(rect, 8);
            var c = _pressed
                ? Color.FromArgb(Math.Min(255, HoverFill.A == 255 ? 180 : HoverFill.A), HoverFill)
                : HoverFill;
            using var brush = new SolidBrush(c);
            g.FillPath(brush, path);
        }

        var color = (_hover || _pressed) ? HoverFore : ForeColor;
        TextRenderer.DrawText(g, Symbol, Font, rect, color,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
}
