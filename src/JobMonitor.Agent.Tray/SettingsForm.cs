using System.Drawing;
using System.Windows.Forms;
using JobMonitor.Agent.Tray.UI;

namespace JobMonitor.Agent.Tray;

public class SettingsForm : DarkForm
{
    private readonly DarkTextBox _txtName;
    private readonly AvatarBox _avatarPreview;
    private readonly Label _avatarStatus;
    private readonly RoundedButton _btnSave;

    public string DisplayName => _txtName.Text.Trim();
    public string? NewAvatarLocalPath { get; private set; }
    public bool AvatarCleared { get; private set; }

    public SettingsForm(string currentName, string? currentAvatarPath)
    {
        Size = new Size(580, 620);
        ShowMinimizeButton = false;
        SetWindowTitle("Configuración");

        int x = Theme.FormPadding;
        int y = 64;
        int w = Width - Theme.FormPadding * 2;

        // Title
        var title = new Label
        {
            Text = "Tu perfil",
            Font = Theme.Heading(18),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(x, y),
            BackColor = Color.Transparent
        };
        Controls.Add(title);

        y = title.Bottom + 8;

        var sub = new Label
        {
            Text = "Tu administrador verá este nombre y avatar en el dashboard.",
            Font = Theme.Body(9),
            ForeColor = Theme.TextDim,
            AutoSize = false,
            Size = new Size(w, 20),
            Location = new Point(x, y),
            BackColor = Color.Transparent
        };
        Controls.Add(sub);

        // Separator
        y = sub.Bottom + 16;
        var sep1 = new Panel
        {
            BackColor = Theme.Border,
            Size = new Size(w, 1),
            Location = new Point(x, y),
        };
        Controls.Add(sep1);

        // Name section
        y = sep1.Bottom + 16;
        var lblName = new Label
        {
            Text = "NOMBRE",
            Font = Theme.Caps(8),
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(x, y),
            BackColor = Color.Transparent
        };
        Controls.Add(lblName);

        y = lblName.Bottom + 4;
        _txtName = new DarkTextBox
        {
            Location = new Point(x, y),
            Size = new Size(w, 48),
            Text = currentName
        };
        Controls.Add(_txtName);

        // Separator
        y = _txtName.Bottom + 16;
        var sep2 = new Panel
        {
            BackColor = Theme.Border,
            Size = new Size(w, 1),
            Location = new Point(x, y),
        };
        Controls.Add(sep2);

        // Avatar section
        y = sep2.Bottom + 16;
        var lblAvatar = new Label
        {
            Text = "AVATAR",
            Font = Theme.Caps(8),
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(x, y),
            BackColor = Color.Transparent
        };
        Controls.Add(lblAvatar);

        y = lblAvatar.Bottom + 4;
        var avatarCard = new CardPanel
        {
            Bounds = new Rectangle(x, y, w, 140),
            BackColor = Theme.Surface
        };
        Controls.Add(avatarCard);

        _avatarPreview = new AvatarBox
        {
            Size = new Size(88, 88),
            Location = new Point(24, 26),
            BackColor = Color.Transparent,
            Initial = currentName
        };
        _avatarPreview.LoadFromFile(currentAvatarPath);
        avatarCard.Controls.Add(_avatarPreview);

        var btnPick = new RoundedButton
        {
            Text = "Elegir imagen",
            Size = new Size(150, 40),
            Location = new Point(128, 30),
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.Text,
            HoverColor = Theme.Border,
            Font = Theme.Bold(9)
        };
        btnPick.Click += (_, _) => PickAvatar();
        avatarCard.Controls.Add(btnPick);

        var btnClear = new RoundedButton
        {
            Text = "Quitar",
            Size = new Size(100, 40),
            Location = new Point(288, 30),
            BackColor = Theme.Surface,
            ForeColor = Theme.TextDim,
            HoverColor = Theme.SurfaceAlt,
            Outline = true,
            Font = Theme.Bold(9)
        };
        avatarCard.Controls.Add(btnClear);

        _avatarStatus = new Label
        {
            Font = Theme.Body(8),
            ForeColor = string.IsNullOrEmpty(currentAvatarPath) ? Theme.TextMuted : Theme.Secondary,
            AutoSize = false,
            Size = new Size(320, 20),
            Location = new Point(128, 78),
            Text = string.IsNullOrEmpty(currentAvatarPath) ? "Sin avatar custom" : "Avatar configurado",
            BackColor = Color.Transparent
        };
        avatarCard.Controls.Add(_avatarStatus);

        var note = new Label
        {
            Text = "JPG, PNG o WEBP · máx 2 MB",
            Font = Theme.Body(8),
            ForeColor = Theme.TextMuted,
            AutoSize = false,
            Size = new Size(320, 18),
            Location = new Point(128, 100),
            BackColor = Color.Transparent
        };
        avatarCard.Controls.Add(note);

        btnClear.Click += (_, _) =>
        {
            NewAvatarLocalPath = null;
            AvatarCleared = true;
            _avatarPreview.Image = null;
            _avatarStatus.Text = "Sin avatar custom";
            _avatarStatus.ForeColor = Theme.TextMuted;
        };

        // Action buttons
        y = avatarCard.Bottom + 24;
        var btnCancel = new RoundedButton
        {
            Text = "Cancelar",
            Size = new Size(130, 48),
            Location = new Point(x + w - 310, y),
            BackColor = Theme.Surface,
            ForeColor = Theme.TextDim,
            HoverColor = Theme.SurfaceAlt,
            Outline = true,
            Font = Theme.Bold(10)
        };
        btnCancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(btnCancel);

        _btnSave = new RoundedButton
        {
            Text = "Guardar",
            Size = new Size(160, 48),
            Location = new Point(x + w - 160, y),
            BackColor = Theme.Primary,
            HoverColor = Theme.PrimaryHover,
            Font = Theme.Bold(11)
        };
        _btnSave.Click += (_, _) => Submit();
        Controls.Add(_btnSave);

        AcceptButton = _btnSave;
        CancelButton = btnCancel;

        _txtName.TextValueChanged += (_, _) =>
        {
            _avatarPreview.Initial = _txtName.Text;
        };
    }

    private void PickAvatar()
    {
        using var dlg = new OpenFileDialog
        {
            Filter = "Imagen (*.jpg;*.jpeg;*.png;*.webp)|*.jpg;*.jpeg;*.png;*.webp",
            Title = "Elige tu avatar"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var info = new FileInfo(dlg.FileName);
        if (info.Length > 2 * 1024 * 1024)
        {
            MessageBox.Show(this, "El avatar no puede pasar de 2 MB.", "JobMonitor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        NewAvatarLocalPath = dlg.FileName;
        AvatarCleared = false;
        _avatarPreview.LoadFromFile(dlg.FileName);
        _avatarStatus.Text = "Listo para subir al guardar";
        _avatarStatus.ForeColor = Theme.Secondary;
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
}
