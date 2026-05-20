using System.Drawing;
using System.Windows.Forms;
using JobMonitor.Agent.Tray.UI;

namespace JobMonitor.Agent.Tray;

public class WelcomeForm : DarkForm
{
    private readonly DarkTextBox _txtName;
    public string DisplayName => _txtName.Text.Trim();

    public WelcomeForm(string suggestedName)
    {
        ShowMinimizeButton = false;
        ShowCloseButton = false;
        Size = new Size(520, 480);
        SetWindowTitle("JobMonitor");
        BackColor = Theme.Bg;

        int x = Theme.FormPadding;
        int y = 72;
        int w = Width - Theme.FormPadding * 2;

        var avatar = new AvatarBox
        {
            Size = new Size(80, 80),
            Initial = string.IsNullOrEmpty(suggestedName) ? "?" : suggestedName,
            Location = new Point(x + (w - 80) / 2, y),
            BackColor = Color.Transparent
        };
        Controls.Add(avatar);

        y = avatar.Bottom + 16;
        var title = new Label
        {
            Text = "¡Bienvenido!",
            Font = Theme.Heading(20),
            ForeColor = Theme.Text,
            AutoSize = false,
            Size = new Size(w, 36),
            Location = new Point(x, y),
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = Color.Transparent
        };
        Controls.Add(title);

        y = title.Bottom + 8;
        var sub = new Label
        {
            Text = "Antes de empezar, dinos cómo te llamas.\nEste nombre aparecerá en el panel de tu equipo.",
            Font = Theme.Body(10),
            ForeColor = Theme.TextDim,
            AutoSize = false,
            Size = new Size(w, 48),
            Location = new Point(x, y),
            TextAlign = ContentAlignment.TopCenter,
            BackColor = Color.Transparent
        };
        Controls.Add(sub);

        y = sub.Bottom + 20;
        var lbl = new Label
        {
            Text = "TU NOMBRE",
            Font = Theme.Caps(8),
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(x + 4, y),
            BackColor = Color.Transparent
        };
        Controls.Add(lbl);

        y = lbl.Bottom + 4;
        _txtName = new DarkTextBox
        {
            Location = new Point(x, y),
            Size = new Size(w, 48),
            Text = suggestedName
        };
        Controls.Add(_txtName);

        y = _txtName.Bottom + 20;
        var btnOk = new RoundedButton
        {
            Text = "Continuar →",
            Size = new Size(w, 50),
            Location = new Point(x, y),
            BackColor = Theme.Primary,
            HoverColor = Theme.PrimaryHover,
            Font = Theme.Bold(11)
        };
        btnOk.Click += (_, _) => Submit();
        Controls.Add(btnOk);

        _txtName.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Submit(); }
        };

        Shown += (_, _) => _txtName.Inner.Focus();
    }

    private void Submit()
    {
        if (string.IsNullOrWhiteSpace(_txtName.Text))
        {
            _txtName.MarkError();
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnCloseClicked() { }
}
