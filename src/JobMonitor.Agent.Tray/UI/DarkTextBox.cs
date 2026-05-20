using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JobMonitor.Agent.Tray.UI;

public class DarkTextBox : Panel
{
    private readonly TextBox _inner;
    private bool _focused;

    [Category("Appearance"), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; } = 8;

    [Browsable(true)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => _inner.Text;
        set => _inner.Text = value ?? "";
    }

    public TextBox Inner => _inner;

    public event EventHandler? TextValueChanged;
    public new event KeyEventHandler? KeyDown
    {
        add => _inner.KeyDown += value;
        remove => _inner.KeyDown -= value;
    }

    public DarkTextBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.SurfaceAlt;
        ForeColor = Theme.Text;
        Padding = new Padding(14, 10, 14, 10);
        Height = 40;

        _inner = new TextBox
        {
            BorderStyle = BorderStyle.None,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.Text,
            Font = Theme.Body(10),
            Dock = DockStyle.Fill
        };
        _inner.GotFocus += (_, _) => { _focused = true; Invalidate(); };
        _inner.LostFocus += (_, _) => { _focused = false; Invalidate(); };
        _inner.TextChanged += (_, e) => TextValueChanged?.Invoke(this, e);
        Controls.Add(_inner);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedPath(rect, CornerRadius);
        using var bg = new SolidBrush(BackColor);
        g.FillPath(bg, path);
        using var pen = new Pen(_focused ? Theme.Primary : Theme.Border, _focused ? 1.5f : 1f);
        g.DrawPath(pen, path);
    }

    public void MarkError()
    {
        var orig = BackColor;
        BackColor = Color.FromArgb(0x2a, 0x0f, 0x0f);
        Invalidate();
        var t = new System.Windows.Forms.Timer { Interval = 600 };
        t.Tick += (s, _) => { BackColor = orig; Invalidate(); t.Stop(); t.Dispose(); };
        t.Start();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        _inner.Focus();
    }
}
