using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JobMonitor.Agent.Tray.UI;

public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(0x0a, 0x0a, 0x0c);
    public static readonly Color Surface = Color.FromArgb(0x12, 0x12, 0x14);
    public static readonly Color SurfaceAlt = Color.FromArgb(0x1c, 0x1c, 0x1f);
    public static readonly Color Border = Color.FromArgb(0x2a, 0x2a, 0x2e);
    public static readonly Color Text = Color.FromArgb(0xe2, 0xe8, 0xf0);
    public static readonly Color TextDim = Color.FromArgb(0x94, 0xa3, 0xb8);
    public static readonly Color TextMuted = Color.FromArgb(0x64, 0x74, 0x8b);

    public static readonly Color Primary = Color.FromArgb(0x3b, 0x82, 0xf6);
    public static readonly Color PrimaryHover = Color.FromArgb(0x25, 0x63, 0xeb);
    public static readonly Color Secondary = Color.FromArgb(0x10, 0xb9, 0x81);
    public static readonly Color Warning = Color.FromArgb(0xf5, 0x9e, 0x0b);
    public static readonly Color Danger = Color.FromArgb(0xef, 0x44, 0x44);
    public static readonly Color DangerHover = Color.FromArgb(0xdc, 0x26, 0x26);

    public static Font Heading(float size = 18) => SafeFont(size, FontStyle.Bold);
    public static Font Body(float size = 10) => SafeFont(size, FontStyle.Regular);
    public static Font Mono(float size = 11) => new Font("Consolas", size, FontStyle.Regular);
    public static Font MonoBold(float size = 13) => new Font("Consolas", size, FontStyle.Bold);
    public static Font Bold(float size = 10) => SafeFont(size, FontStyle.Bold);
    public static Font Caps(float size = 8) => SafeFont(size, FontStyle.Bold);

    public static int MeasureHeight(Font font) => TextRenderer.MeasureText("Ay", font).Height + 4;

    public const int CardRadius = 14;
    public const int CardPadding = 20;
    public const int FormPadding = 24;
    public const int RowSpacing = 16;

    private static readonly System.Collections.Generic.HashSet<string> _installedFamilies = LoadFamilies();
    private static System.Collections.Generic.HashSet<string> LoadFamilies()
    {
        var set = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var f in System.Drawing.FontFamily.Families) set.Add(f.Name);
        }
        catch { }
        return set;
    }

    private static Font SafeFont(float size, FontStyle style)
    {
        string family = _installedFamilies.Contains("Inter") ? "Inter"
                      : _installedFamilies.Contains("Segoe UI Variable") ? "Segoe UI Variable"
                      : "Segoe UI";
        return new Font(family, size, style, GraphicsUnit.Point);
    }

    public static void RoundRegion(System.Windows.Forms.Control ctrl, int radius)
    {
        using var path = RoundedPath(ctrl.ClientRectangle, radius);
        ctrl.Region = new Region(path);
    }

    public static GraphicsPath RoundedPath(Rectangle r, int radius)
    {
        var d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}
