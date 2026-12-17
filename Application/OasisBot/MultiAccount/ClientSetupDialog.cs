using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using RSBot.Core;
using RSBot.Core.Components;

namespace RSBot.MultiAccount;

/// <summary>
///     Edits the client related settings of a bot profile (Silkroad installation, client type, pk2 key).
/// </summary>
public sealed class ClientSetupDialog : Form
{
    private readonly string _profile;
    private readonly TextBox _sroPath;
    private readonly ComboBox _clientType;
    private readonly TextBox _pk2Key;
    private readonly CheckBox _autoLogin;

    public ClientSetupDialog(string profile)
    {
        _profile = string.IsNullOrWhiteSpace(profile) ? "Default" : profile;

        Text = "Client settings - profile " + _profile;
        Width = 620;
        Height = 300;
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Theme.WindowBack;
        ForeColor = Theme.Fore;
        Font = Theme.BaseFont;

        var lblSro = Theme.CreateLabel("Silkroad folder (sro_client.exe)", Theme.ForeDim, Theme.SmallFont);
        lblSro.Location = new System.Drawing.Point(18, 16);

        Controls.Add(lblSro);

        _sroPath = new TextBox
        {
            Location = new System.Drawing.Point(18, 38),
            Width = 470,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.Fore,
            Text = string.Empty,
        };
        Controls.Add(_sroPath);

        var btnBrowse = Theme.CreateButton("...", Theme.SurfaceAlt);
        btnBrowse.Location = new System.Drawing.Point(496, 36);
        btnBrowse.Width = 90;
        btnBrowse.Click += (sender, args) => Browse();
        Controls.Add(btnBrowse);

        var lblType = Theme.CreateLabel("Client type", Theme.ForeDim, Theme.SmallFont);
        lblType.Location = new System.Drawing.Point(18, 74);
        Controls.Add(lblType);

        _clientType = new ComboBox
        {
            Location = new System.Drawing.Point(18, 96),
            Width = 240,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.Fore,
            FlatStyle = FlatStyle.Flat,
        };
        _clientType.Items.AddRange(Enum.GetNames(typeof(GameClientType)));
        Controls.Add(_clientType);

        var lblKey = Theme.CreateLabel("pk2 key", Theme.ForeDim, Theme.SmallFont);
        lblKey.Location = new System.Drawing.Point(280, 74);
        Controls.Add(lblKey);

        _pk2Key = new TextBox
        {
            Location = new System.Drawing.Point(280, 96),
            Width = 150,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.Fore,
        };
        Controls.Add(_pk2Key);

        _autoLogin = new CheckBox
        {
            Text = "Enable automated login (autologin must be configured once in the bot)",
            Location = new System.Drawing.Point(18, 136),
            Width = 560,
            Height = 24,
            ForeColor = Theme.Fore,
            BackColor = Color.Transparent,
        };
        Controls.Add(_autoLogin);

        var info = Theme.CreateLabel(
            "The settings are stored inside the profile file User\\<profile>.json.",
            Theme.ForeDim,
            Theme.SmallFont
        );
        info.Location = new System.Drawing.Point(18, 166);
        Controls.Add(info);

        var btnOk = Theme.CreateButton("Save", Theme.AccentBlue);
        btnOk.Location = new System.Drawing.Point(400, 205);
        btnOk.Width = 90;
        btnOk.DialogResult = DialogResult.OK;
        btnOk.Click += (sender, args) => Save();

        var btnCancel = Theme.CreateButton("Cancel", Theme.SurfaceAlt);
        btnCancel.Location = new System.Drawing.Point(496, 205);
        btnCancel.Width = 90;
        btnCancel.DialogResult = DialogResult.Cancel;

        Controls.Add(btnOk);
        Controls.Add(btnCancel);

        AcceptButton = btnOk;
        CancelButton = btnCancel;

        LoadSettings();
    }

    private void LoadSettings()
    {
        try
        {
            var config = new Config<GlobalConfig.GlobalConfigProfile>(ProfileManager.GetProfileFile(_profile));
            config.Load();

            _sroPath.Text = config.Data.SilkroadDirectory ?? string.Empty;
            _pk2Key.Text = config.Data.Pk2Key ?? "169841";
            _autoLogin.Checked = config.Data.Bot.EnableAutomatedLogin;

            var typeName = config.Data.Bot.ClientType.ToString();
            if (_clientType.Items.Contains(typeName))
                _clientType.SelectedItem = typeName;
            else
                _clientType.SelectedIndex = 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not load profile", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void Browse()
    {
        using (var dialog = new OpenFileDialog())
        {
            dialog.Title = "Select sro_client.exe";
            dialog.Filter = "Executable (*.exe)|*.exe";

            var current = _sroPath.Text;
            if (!string.IsNullOrEmpty(current) && Directory.Exists(current))
                dialog.InitialDirectory = current;

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            _sroPath.Text = Path.GetDirectoryName(dialog.FileName) ?? string.Empty;
        }
    }

    private void Save()
    {
        try
        {
            var config = new Config<GlobalConfig.GlobalConfigProfile>(ProfileManager.GetProfileFile(_profile));
            config.Load();

            config.Data.SilkroadDirectory = _sroPath.Text.Trim();

            var executable = Path.Combine(config.Data.SilkroadDirectory, "sro_client.exe");
            config.Data.SilkroadExecutable = File.Exists(executable) ? "sro_client.exe" : string.Empty;

            config.Data.Pk2Key = string.IsNullOrWhiteSpace(_pk2Key.Text) ? "169841" : _pk2Key.Text.Trim();
            config.Data.Bot.EnableAutomatedLogin = _autoLogin.Checked;

            if (_clientType.SelectedItem != null)
            {
                if (Enum.TryParse<GameClientType>(_clientType.SelectedItem.ToString(), out var type))
                    config.Data.Bot.ClientType = type;
            }

            config.Save();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save profile", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
