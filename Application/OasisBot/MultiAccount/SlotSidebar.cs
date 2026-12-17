using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RSBot.MultiAccount;

/// <summary>
///     Right hand side bar. Every control inside it is wired to the currently selected account,
///     so switching a tab switches the whole control set.
/// </summary>
public sealed class SlotSidebar : UserControl
{
    private readonly Label _header;
    private readonly Label _headerSub;
    private readonly Button _btnClientless;
    private readonly Button _btnClient;
    private readonly Button _btnDisconnect;
    private readonly Button _btnStartBot;
    private readonly Button _btnStopBot;
    private readonly ComboBox _botbaseCombo;
    private readonly TextBox _commandBox;
    private readonly Label _hint;

    public SlotSidebar()
    {
        BackColor = Theme.Surface;
        Width = 340;
        Dock = DockStyle.Right;
        Padding = new Padding(12, 10, 12, 10);

        _header = new Label
        {
            Text = "no account selected",
            Font = Theme.TitleFont,
            ForeColor = Theme.Fore,
            AutoSize = false,
            Height = 26,
            Dock = DockStyle.Top,
            TextAlign = ContentAlignment.MiddleLeft,
        };

        _headerSub = new Label
        {
            Text = string.Empty,
            Font = Theme.SmallFont,
            ForeColor = Theme.ForeDim,
            AutoSize = false,
            Height = 30,
            Dock = DockStyle.Top,
            TextAlign = ContentAlignment.TopLeft,
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            BackColor = Theme.Surface,
            Padding = new Padding(0, 4, 0, 4),
        };

        flow.Controls.Add(Theme.CreateSectionLabel("Connection / الاتصال"));

        _btnClientless = Theme.CreateButton("Start clientless", Theme.SurfaceAlt);
        _btnClientless.Click += (sender, args) => Raise(ConnectRequested, "clientless");
        flow.Controls.Add(_btnClientless);

        _btnClient = Theme.CreateButton("Start with client", Theme.SurfaceAlt);
        _btnClient.Click += (sender, args) => Raise(ConnectRequested, "client");
        flow.Controls.Add(_btnClient);

        _btnDisconnect = Theme.CreateButton("Disconnect", Theme.SurfaceAlt);
        _btnDisconnect.Click += (sender, args) => Raise(DisconnectRequested);
        flow.Controls.Add(_btnDisconnect);

        flow.Controls.Add(Theme.CreateSectionLabel("Bot / البوت"));

        _btnStartBot = Theme.CreateButton("Start bot", Color.FromArgb(46, 110, 58));
        _btnStartBot.Click += (sender, args) => Raise(StartBotRequested);
        flow.Controls.Add(_btnStartBot);

        _btnStopBot = Theme.CreateButton("Stop bot", Color.FromArgb(110, 52, 52));
        _btnStopBot.Click += (sender, args) => Raise(StopBotRequested);
        flow.Controls.Add(_btnStopBot);

        _botbaseCombo = new ComboBox
        {
            Width = 280,
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.Fore,
            FlatStyle = FlatStyle.Flat,
            Margin = new Padding(0, 0, 0, 6),
        };
        flow.Controls.Add(_botbaseCombo);

        var btnApplyBotbase = Theme.CreateButton("Apply botbase", Theme.SurfaceAlt);
        btnApplyBotbase.Click += (sender, args) =>
        {
            if (_botbaseCombo.SelectedItem != null)
                Raise(BotbaseRequested, _botbaseCombo.SelectedItem.ToString());
        };
        flow.Controls.Add(btnApplyBotbase);

        flow.Controls.Add(Theme.CreateSectionLabel("Command / أمر"));

        _commandBox = new TextBox
        {
            Width = 280,
            BackColor = Theme.SurfaceAlt,
            ForeColor = Theme.Fore,
            BorderStyle = BorderStyle.FixedSingle,
            Margin = new Padding(0, 0, 0, 6),
        };
        _commandBox.KeyDown += (sender, args) =>
        {
            if (args.KeyCode != Keys.Enter)
                return;

            args.SuppressKeyPress = true;
            SendCommand();
        };
        flow.Controls.Add(_commandBox);

        var btnSend = Theme.CreateButton("Send command", Theme.SurfaceAlt);
        btnSend.Click += (sender, args) => SendCommand();
        flow.Controls.Add(btnSend);

        _hint = new Label
        {
            Text = "e.g.  start , stop , status",
            Font = Theme.SmallFont,
            ForeColor = Theme.ForeDim,
            AutoSize = false,
            Width = 280,
            Height = 22,
            Margin = new Padding(0, 0, 0, 6),
        };
        flow.Controls.Add(_hint);

        flow.Controls.Add(Theme.CreateSectionLabel("Account / الحساب"));

        var btnShowWindow = Theme.CreateButton("Open bot window", Theme.SurfaceAlt);
        btnShowWindow.Click += (sender, args) => Raise(ShowWindowRequested);
        flow.Controls.Add(btnShowWindow);

        var btnRestart = Theme.CreateButton("Restart account", Theme.SurfaceAlt);
        btnRestart.Click += (sender, args) => Raise(RestartRequested);
        flow.Controls.Add(btnRestart);

        var btnEdit = Theme.CreateButton("Edit account", Theme.SurfaceAlt);
        btnEdit.Click += (sender, args) => Raise(EditRequested);
        flow.Controls.Add(btnEdit);

        var btnShutdown = Theme.CreateButton("Close account process", Color.FromArgb(110, 52, 52));
        btnShutdown.Click += (sender, args) => Raise(ShutdownRequested);
        flow.Controls.Add(btnShutdown);

        Controls.Add(flow);
        Controls.Add(_headerSub);
        Controls.Add(_header);
    }

    public event Action<string> ConnectRequested;
    public event Action DisconnectRequested;
    public event Action StartBotRequested;
    public event Action StopBotRequested;
    public event Action<string> BotbaseRequested;
    public event Action<string> CommandRequested;
    public event Action ShowWindowRequested;
    public event Action RestartRequested;
    public event Action EditRequested;
    public event Action ShutdownRequested;

    private static void Raise(Action handler)
    {
        if (handler != null)
            handler();
    }

    private static void Raise(Action<string> handler, string argument)
    {
        if (handler != null)
            handler(argument);
    }

    private void SendCommand()
    {
        var text = _commandBox.Text;
        if (string.IsNullOrWhiteSpace(text))
            return;

        _commandBox.Clear();

        if (CommandRequested != null)
            CommandRequested(text.Trim());
    }

    public void Bind(AccountSlot slot)
    {
        if (slot == null)
        {
            _header.Text = "no account selected";
            _headerSub.Text = string.Empty;
            return;
        }

        _header.Text = slot.Title;
        _headerSub.Text = "profile: " + slot.Profile;
        _botbaseCombo.Items.Clear();
    }

    public void UpdateStatus(SlotStatus status)
    {
        if (status == null)
            return;

        var stage = status.Stage;
        if (!string.IsNullOrEmpty(status.Error))
            stage += " - " + status.Error;

        _headerSub.Text = BuildSubtitle(status);

        _btnStartBot.Enabled = true;
        _btnStopBot.Enabled = true;
        _btnClientless.Enabled = status.Connected == false || !status.Clientless;
        _btnDisconnect.Enabled = status.Connected || status.ClientRunning;
        _hint.Text = string.IsNullOrEmpty(stage) ? string.Empty : stage;
    }

    public void SetStageText(string text)
    {
        _headerSub.Text = text ?? string.Empty;
    }

    public void SetBotbases(IEnumerable<string> names, string current)
    {
        if (names == null)
            return;

        _botbaseCombo.BeginUpdate();
        _botbaseCombo.Items.Clear();
        foreach (var name in names)
            _botbaseCombo.Items.Add(name);

        if (!string.IsNullOrEmpty(current) && _botbaseCombo.Items.Contains(current))
            _botbaseCombo.SelectedItem = current;
        else if (_botbaseCombo.Items.Count > 0)
            _botbaseCombo.SelectedIndex = 0;

        _botbaseCombo.EndUpdate();
    }

    private static string BuildSubtitle(SlotStatus status)
    {
        if (!string.IsNullOrEmpty(status.Error))
            return status.Error;

        if (status.PlayerLoaded)
            return string.Format(
                "{0}  |  Lv {1}  |  {2}",
                status.Character,
                status.Level,
                status.BotRunning ? "bot running" : "bot idle"
            );

        if (status.ClientRunning)
            return "client launched, waiting for login...";

        return status.StatusText ?? string.Empty;
    }
}
