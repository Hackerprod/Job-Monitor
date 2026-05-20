using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JobMonitor.Agent.Tray.UI;

public class AvatarBox : Control
{
    private Image? _image;
    private string _initial = "";

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Image? Image
    {
        get => _image;
        set { _image = value; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Initial
    {
        get => _initial;
        set { _initial = value ?? ""; Invalidate(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color GradientStart { get; set; } = Color.FromArgb(0x3b, 0x82, 0xf6);
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color GradientEnd { get; set; } = Color.FromArgb(0x8b, 0x5c, 0xf6);

    public AvatarBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                 | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw
                 | ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
        Size = new Size(72, 72);
    }

    public void LoadFromFile(string? path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            _image = null;
            Invalidate();
            return;
        }
        try
        {
            using var fs = File.OpenRead(path);
            _image = System.Drawing.Image.FromStream(fs);
        }
        catch { _image = null; }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;

        var rect = new Rectangle(0, 0, Width - 1, Height - 1);

        using var path = new GraphicsPath();
        path.AddEllipse(rect);
        var prevClip = g.Clip;
        g.SetClip(path);

        if (_image is not null)
        {
            // center crop to square
            var src = _image;
            var size = Math.Min(src.Width, src.Height);
            var sx = (src.Width - size) / 2;
            var sy = (src.Height - size) / 2;
            g.DrawImage(src, rect, sx, sy, size, size, GraphicsUnit.Pixel);
        }
        else
        {
            using var brush = new LinearGradientBrush(rect, GradientStart, GradientEnd, 135f);
            g.FillEllipse(brush, rect);

            var ch = string.IsNullOrEmpty(_initial) ? "" : _initial[..1].ToUpperInvariant();
            if (ch.Length > 0)
            {
                var fontSize = Math.Max(10f, Width * 0.42f);
                using var font = Theme.Bold(fontSize);
                var size = g.MeasureString(ch, font);
                var tx = (Width - size.Width) / 2f;
                var ty = (Height - size.Height) / 2f - 1f;
                g.DrawString(ch, font, Brushes.White, tx, ty);
            }
        }

        g.ResetClip();
        g.Clip = prevClip;

        using var border = new Pen(Color.FromArgb(40, 255, 255, 255), 1);
        g.DrawEllipse(border, rect);
    }
}
