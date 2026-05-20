using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JobMonitor.Agent.Tray.UI;

public class CardPanel : Panel
{
    [Category("Appearance"), DefaultValue(12)]
    public int CornerRadius { get; set; } = 12;

    [Category("Appearance"), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Theme.Border;

    public CardPanel()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        ForeColor = Theme.Text;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = Theme.RoundedPath(rect, CornerRadius);
        using var brush = new SolidBrush(BackColor);
        g.FillPath(brush, path);
        using var pen = new Pen(BorderColor, 1);
        g.DrawPath(pen, path);
    }
}
