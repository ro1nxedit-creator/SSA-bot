using System;
using System.Drawing;
using System.Windows.Forms;
using RSBot.Core.Components;

namespace RSBot.MultiAccount;

/// <summary>
///     Creates / edits an account tab.
/// </summary>
public sealed class AccountEditDialog : Form
{
    private readonly TextBox _title;
    private readonly ComboBox _profile;
    private readonly TextBox _accountName;
    private readonly TextBox _characterName;
    private readonly CheckBox _clientless;
    private readonly CheckBox _autostart;
    private readonly CheckBox _autoConnect;
    private readonly CheckBox _startBot;

    public AccountSlot Slot { get; private set; }

    public AccountEditDialog(AccountSlot slot)
    {
        Slot = slot ?? new AccountSlot();

        Text = "Account settings";
        Width = 560;
        Height = 430;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Theme.WindowBack;
        ForeColor = Theme.Fore;
        Font = Theme.BaseFont;

        Controls.Add(Caption("Tab title", 18, 14));
        _title = Input(18, 36, 500);
        _title.Text = Slot.Title;
        Controls.Add(_title);

        Controls.Add(Caption("Profile", 18, 72));
        _profile = new ComboBox
        {
            Location = new Point(18, 94),
            Width = 380,
            DropDownStyle = ComboBoxStyle.DropDown,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.Fore,
            FlatStyle = FlatStyle.Flat,
        };

        try
        {
            foreach (var profile in ProfileManager.Profiles)
                _profile.Items.Add(profile);
        }
        catch
        {
            // ignored
        }

        _profile.Text = Slot.Profile;
        Controls.Add(_profile);

        var btnClient = Theme.CreateButton("Client settings...", Theme.SurfaceAlt);
        btnClient.Location = new Point(408, 92);
        btnClient.Width = 110;
        btnClient.Click += (sender, args) =>
        {
            using (var dialog = new ClientSetupDialog(_profile.Text))
                dialog.ShowDialog(this);
        };
        Controls.Add(btnClient);

        Controls.Add(Caption("Account name (optional)", 18, 130));
        _accountName = Input(18, 152, 240);
        _accountName.Text = Slot.AccountName;
        Controls.Add(_accountName);

        Controls.Add(Caption("Character name (optional)", 278, 130));
        _characterName = Input(278, 152, 240);
        _characterName.Text = Slot.Character;
        Controls.Add(_characterName);

        _clientless = Check("Start clientless (no game client)", 18, 194, Slot.LaunchClientless);
        _autostart = Check("Start this account with the manager", 18, 222, Slot.Autostart);
        _autoConnect = Check("Log in automatically after boot", 18, 250, Slot.AutoConnect);
        _startBot = Check("Start the bot after login", 18, 278, Slot.StartBot);

        var note = Caption(
            "Every tab runs its own bot process with the selected profile, so each account keeps its own settings.",
            18,
            310
        );
        note.Width = 510;
        note.Height = 32;

        var btnOk = Theme.CreateButton("Save", Theme.AccentBlue);
        btnOk.Location = new Point(330, 350);
        btnOk.Width = 90;
        btnOk.DialogResult = DialogResult.OK;
        btnOk.Click += (sender, args) => Apply();

        var btnCancel = Theme.CreateButton("Cancel", Theme.SurfaceAlt);
        btnCancel.Location = new Point(428, 350);
        btnCancel.Width = 90;
        btnCancel.DialogResult = DialogResult.Cancel;

        Controls.Add(btnOk);
        Controls.Add(btnCancel);

        AcceptButton = btnOk;
        CancelButton = btnCancel;
    }

    private static Label Caption(string text, int x, int y)
    {
        var label = Theme.CreateLabel(text, Theme.ForeDim, Theme.SmallFont);
        label.Location = new Point(x, y);

        return label;
    }

    private static TextBox Input(int x, int y, int width)
    {
        return new TextBox
        {
            Location = new Point(x, y),
            Width = width,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.Fore,
            BorderStyle = BorderStyle.FixedSingle,
        };
    }

    private CheckBox Check(string text, int x, int y, bool value)
    {
        var box = new CheckBox
        {
            Text = text,
            Location = new Point(x, y),
            Width = 480,
            Height = 24,
            Checked = value,
            ForeColor = Theme.Fore,
            BackColor = Color.Transparent,
        };

        Controls.Add(box);

        return box;
    }

    private void Apply()
    {
        Slot.Title = string.IsNullOrWhiteSpace(_title.Text) ? "Account" : _title.Text.Trim();
        Slot.Profile = string.IsNullOrWhiteSpace(_profile.Text) ? "Default" : _profile.Text.Trim();
        Slot.AccountName = _accountName.Text.Trim();
        Slot.Character = _characterName.Text.Trim();
        Slot.LaunchClientless = _clientless.Checked;
        Slot.Autostart = _autostart.Checked;
        Slot.AutoConnect = _autoConnect.Checked;
        Slot.StartBot = _startBot.Checked;

        try
        {
            ProfileManager.Add(Slot.Profile);
        }
        catch
        {
            // ignored
        }
    }
}
