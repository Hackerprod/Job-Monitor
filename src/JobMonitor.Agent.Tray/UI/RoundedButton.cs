using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace JobMonitor.Agent.Tray.UI;

/// <summary>
/// Botón plano, cuadrado. El hover/press lo maneja el Button nativo de WinForms
/// vía FlatAppearance.MouseOverBackColor / MouseDownBackColor (sin custom painting).
/// </summary>
public class RoundedButton : Button
{
    // Compat: ya no se usa pintado redondeado.
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int CornerRadius { get; set; }

    private Color _hoverColor = Color.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color HoverColor
    {
        get => _hoverColor;
        set { _hoverColor = value; SyncFlatColors(); }
    }

    private Color _pressColor = Color.Empty;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color PressColor
    {
        get => _pressColor;
        set { _pressColor = value; SyncFlatColors(); }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color OutlineHoverBorder { get; set; } = Color.Empty;

    private bool _outline;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Outline
    {
        get => _outline;
        set { _outline = value; ApplyBorder(); }
    }

    private Color _outlineBorder = Theme.Border;
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color OutlineBorder
    {
        get => _outlineBorder;
        set { _outlineBorder = value; ApplyBorder(); }
    }

    public RoundedButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        BackColor = Theme.Primary;
        ForeColor = Color.White;
        Font = Theme.Bold(10);
        Cursor = Cursors.Hand;
        TabStop = false;
        TextImageRelation = TextImageRelation.ImageBeforeText;
        SyncFlatColors();
    }

    private void SyncFlatColors()
    {
        var hover = _hoverColor.IsEmpty ? Shift(BackColor, 0.10f) : _hoverColor;
        var press = _pressColor.IsEmpty ? Darken(hover, 0.12f) : _pressColor;
        FlatAppearance.MouseOverBackColor = hover;
        FlatAppearance.MouseDownBackColor = press;
    }

    private void ApplyBorder()
    {
        FlatAppearance.BorderSize = _outline ? 1 : 0;
        FlatAppearance.BorderColor = _outline ? _outlineBorder : BackColor;
    }

    protected override void OnBackColorChanged(EventArgs e)
    {
        base.OnBackColorChanged(e);
        SyncFlatColors();
        ApplyBorder();
    }

    /// <summary>Aclara colores oscuros / oscurece colores claros, para un hover sutil.</summary>
    private static Color Shift(Color c, float ratio)
    {
        var brightness = (c.R + c.G + c.B) / 3;
        return brightness < 128 ? Lighten(c, ratio) : Darken(c, ratio);
    }

    private static Color Lighten(Color c, float ratio)
    {
        int r = (int)Math.Clamp(c.R + (255 - c.R) * ratio, 0, 255);
        int g = (int)Math.Clamp(c.G + (255 - c.G) * ratio, 0, 255);
        int b = (int)Math.Clamp(c.B + (255 - c.B) * ratio, 0, 255);
        return Color.FromArgb(c.A, r, g, b);
    }

    private static Color Darken(Color c, float ratio)
    {
        int r = (int)Math.Clamp(c.R * (1 - ratio), 0, 255);
        int g = (int)Math.Clamp(c.G * (1 - ratio), 0, 255);
        int b = (int)Math.Clamp(c.B * (1 - ratio), 0, 255);
        return Color.FromArgb(c.A, r, g, b);
    }
}
