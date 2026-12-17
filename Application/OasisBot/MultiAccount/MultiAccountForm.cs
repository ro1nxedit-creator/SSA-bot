using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using RSBot.Core;
using RSBot.Core.Components;

namespace RSBot.MultiAccount;

/// <summary>
///     The multi account shell: browser like tabs on top (one tab per account), the account panel in
///     the middle and the bot control sidebar on the right side. Every tab is backed by a hidden
///     worker process of the very same executable, so each account has its own kernel, profile and
///     game connection while the user only sees one window.
/// </summary>
public sealed class MultiAccountForm : Form
{
    private readonly List<SlotRuntime> _slots = new List<SlotRuntime>();
    private readonly AccountTabStrip _tabs;
    private readonly Panel _content;
    private readonly SlotSidebar _sidebar;
    private readonly ToolStripStatusLabel _statusLabel;
    private readonly System.Windows.Forms.Timer _timer;

    private SlotRuntime _active;
    private bool _refreshing;
    private bool _shuttingDown;

    public MultiAccountForm()
    {
        Text = "SSA Bot  -  Multi Account Manager";
        Width = 1400;
        Height = 900;
        MinimumSize = new Size(1024, 640);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.WindowBack;
        ForeColor = Theme.Fore;
        Font = Theme.BaseFont;

        try
        {
            Icon = Properties.Resources.app_icon;
        }
        catch
        {
            // ignored
        }

        _tabs = new AccountTabStrip();
        _content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.WindowBack };
        _sidebar = new SlotSidebar();

        var toolbar = BuildToolbar();

        var statusStrip = new StatusStrip
        {
            BackColor = Theme.TabStripBack,
            ForeColor = Theme.ForeDim,
            SizingGrip = false,
        };

        _statusLabel = new ToolStripStatusLabel("ready") { ForeColor = Theme.ForeDim };
        statusStrip.Items.Add(_statusLabel);

        Controls.Add(_content);
        Controls.Add(_sidebar);
        Controls.Add(statusStrip);
        Controls.Add(toolbar);
        Controls.Add(_tabs);

        WireSidebar();

        _tabs.TabSelected += OnTabSelected;
        _tabs.TabCloseRequested += OnTabCloseRequested;
        _tabs.NewTabRequested += CreateNewSlot;

        _timer = new System.Windows.Forms.Timer { Interval = 1000 };
        _timer.Tick += OnTimerTick;

        LoadSlots();

        FormClosing += OnFormClosingEvent;
    }

    private Control BuildToolbar()
    {
        var panel = new Panel
        {
            Dock = DockStyle.Top,
            Height = 46,
            BackColor = Theme.Surface,
            Padding = new Padding(10, 7, 10, 7),
        };

        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Theme.Surface,
        };

        flow.Controls.Add(ToolButton("+  New account", Theme.AccentBlue, (sender, args) => CreateNewSlot()));
        flow.Controls.Add(ToolButton("Start selected", Color.FromArgb(46, 110, 58), async (sender, args) =>
        {
            if (_active != null)
                await StartSlotAsync(_active);
        }));
        flow.Controls.Add(ToolButton("Start all", Color.FromArgb(46, 110, 58), async (sender, args) =>
        {
            foreach (var runtime in _slots.ToArray())
                await StartSlotAsync(runtime);
        }));
        flow.Controls.Add(ToolButton("Stop all", Color.FromArgb(110, 52, 52), async (sender, args) =>
        {
            foreach (var runtime in _slots.ToArray())
                await runtime.StopProcessAsync();
        }));
        flow.Controls.Add(ToolButton("Account settings", Theme.SurfaceAlt, (sender, args) => EditActiveSlot()));
        flow.Controls.Add(ToolButton("Open tabs folder", Theme.SurfaceAlt, (sender, args) => OpenConfigFolder()));

        panel.Controls.Add(flow);

        return panel;
    }

    private static Button ToolButton(string text, Color back, EventHandler onClick)
    {
        var button = Theme.CreateButton(text, back);
        button.Width = TextRenderer.MeasureText(text, Theme.BaseFont).Width + 30;
        button.Margin = new Padding(0, 0, 8, 0);
        button.Click += onClick;

        return button;
    }

    private void WireSidebar()
    {
        _sidebar.ConnectRequested += async mode => await SendAsync("connect", Args("mode", mode), "connect");
        _sidebar.DisconnectRequested += async () => await SendAsync("disconnect", null, "disconnect");
        _sidebar.StartBotRequested += async () => await SendAsync("startbot", null, "start bot");
        _sidebar.StopBotRequested += async () => await SendAsync("stopbot", null, "stop bot");
        _sidebar.BotbaseRequested += async name => await SendAsync("botbase", Args("name", name), "change botbase");
        _sidebar.CommandRequested += async text => await SendAsync("command", Args("text", text), "command");
        _sidebar.ShowWindowRequested += async () => await SendAsync("show", null, "open window");
        _sidebar.EditRequested += EditActiveSlot;
        _sidebar.RestartRequested += async () => await RestartSlotAsync(_active);
        _sidebar.ShutdownRequested += async () =>
        {
            if (_active != null)
                await _active.StopProcessAsync();
        };
    }

    private static Dictionary<string, string> Args(string key, string value)
    {
        return new Dictionary<string, string> { { key, value } };
    }

    private void LoadSlots()
    {
        foreach (var slot in SlotStore.Load())
        {
            var runtime = new SlotRuntime(slot);
            _slots.Add(runtime);
        }

        RefreshTabs();

        if (_slots.Count > 0)
            Activate(_slots[0]);

        _timer.Start();

        // Autostart accounts (the window handle must exist before we spawn workers).
        Shown += async (sender, args) =>
        {
            foreach (var runtime in _slots.ToArray())
            {
                if (runtime.Slot.Autostart && !_shuttingDown)
                    await StartSlotAsync(runtime);
            }
        };
    }

    private void RefreshTabs()
    {
        var items = new List<AccountTabStrip.TabItem>(_slots.Count);

        foreach (var runtime in _slots)
        {
            var status = runtime.Status ?? new SlotStatus();

            var subtitle = runtime.State == SlotState.Error
                ? "error"
                : !string.IsNullOrEmpty(status.Character)
                    ? status.Character + "  Lv " + status.Level
                    : runtime.Detail;

            items.Add(new AccountTabStrip.TabItem
            {
                Id = runtime.Slot.Id,
                Title = runtime.Slot.Title,
                Subtitle = subtitle ?? string.Empty,
                State = runtime.State,
                Connected = status.Connected,
                Attention = runtime.State == SlotState.Error,
            });
        }

        _tabs.SetItems(items);

        if (_active != null)
            _tabs.SetSelectedSilently(_active.Slot.Id);
        else if (_slots.Count > 0)
            _tabs.SetSelectedSilently(_slots[0].Slot.Id);
    }

    private void Activate(SlotRuntime runtime)
    {
        _active = runtime;
        if (runtime == null)
            return;

        _content.SuspendLayout();
        _content.Controls.Clear();
        runtime.Dashboard.Dock = DockStyle.Fill;
        _content.Controls.Add(runtime.Dashboard);
        _content.ResumeLayout();

        _sidebar.Bind(runtime.Slot);
        _sidebar.UpdateStatus(runtime.Status);

        if (runtime.BotbasesLoaded)
            _sidebar.SetBotbases(runtime.Botbases, runtime.Status.Botbase);

        _tabs.SetSelectedSilently(runtime.Slot.Id);
        runtime.Dashboard.FlushLog();
        UpdateStatusBar();
    }

    private void OnTabSelected(string slotId)
    {
        var runtime = _slots.FirstOrDefault(slot => slot.Slot.Id == slotId);
        if (runtime != null)
            Activate(runtime);
    }

    private async void OnTabCloseRequested(string slotId)
    {
        var runtime = _slots.FirstOrDefault(slot => slot.Slot.Id == slotId);
        if (runtime == null)
            return;

        var result = MessageBox.Show(
            this,
            "Close the tab and stop the worker process of \"" + runtime.Slot.Title + "\"?",
            "Close account",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question
        );

        if (result != DialogResult.Yes)
            return;

        await runtime.StopProcessAsync();
        _slots.Remove(runtime);

        if (_active == runtime)
            _active = null;

        runtime.Dispose();

        if (_slots.Count > 0)
            Activate(_slots[0]);
        else
        {
            _content.Controls.Clear();
            _sidebar.Bind(null);
        }

        RefreshTabs();
        Persist();
    }

    private void CreateNewSlot()
    {
        using (var dialog = new AccountEditDialog(new AccountSlot()))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            // Every account should own its own profile, otherwise two workers would write into
            // the same configuration file.
            dialog.Slot.Profile = SuggestProfile(dialog.Slot);
            ProfileManager.Add(dialog.Slot.Profile);

            var runtime = new SlotRuntime(dialog.Slot);
            _slots.Add(runtime);

            RefreshTabs();
            Activate(runtime);
            Persist();
        }
    }

    /// <summary>
    ///     Builds a profile name that is not used by any other tab or profile.
    /// </summary>
    private string SuggestProfile(AccountSlot slot)
    {
        var baseName = string.IsNullOrWhiteSpace(slot.Title) ? "Account" : slot.Title.Trim().Replace(' ', '_');

        foreach (var invalid in Path.GetInvalidFileNameChars())
            baseName = baseName.Replace(invalid, '_');

        var name = baseName;
        var index = 2;

        while (ProfileManager.ProfileExists(name) || _slots.Exists(runtime => runtime.Slot.Profile == name))
        {
            name = baseName + "_" + index;
            index++;
        }

        return name;
    }

    private void EditActiveSlot()
    {
        if (_active == null)
            return;

        using (var dialog = new AccountEditDialog(_active.Slot))
        {
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            _active.Dashboard.SetSlot(_active.Slot);
            RefreshTabs();
            Activate(_active);
            Persist();
        }
    }

    private void OpenConfigFolder()
    {
        try
        {
            Directory.CreateDirectory(SlotStore.ConfigDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = SlotStore.ConfigDirectory,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not open folder", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private bool IsClientConfigured(AccountSlot slot)
    {
        try
        {
            var config = new Config<GlobalConfig.GlobalConfigProfile>(ProfileManager.GetProfileFile(slot.Profile));
            config.Load();

            var directory = config.Data.SilkroadDirectory;
            return !string.IsNullOrEmpty(directory) &&
                   File.Exists(Path.Combine(directory, "media.pk2")) &&
                   File.Exists(Path.Combine(directory, "data.pk2"));
        }
        catch
        {
            return false;
        }
    }

    private async Task StartSlotAsync(SlotRuntime runtime)
    {
        if (runtime == null || _shuttingDown)
            return;

        if (!IsClientConfigured(runtime.Slot))
        {
            MessageBox.Show(
                this,
                "The profile \"" + runtime.Slot.Profile + "\" has no Silkroad folder configured yet.\n" +
                "Please select the folder that contains sro_client.exe, media.pk2 and data.pk2.",
                "Client settings required",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );

            using (var dialog = new ClientSetupDialog(runtime.Slot.Profile))
                dialog.ShowDialog(this);

            if (!IsClientConfigured(runtime.Slot))
                return;
        }

        if (runtime.IsProcessRunning)
        {
            await SetStatusAsync("account is already running");
            return;
        }

        if (_slots.Exists(other => !ReferenceEquals(other, runtime) &&
                                   other.IsProcessRunning &&
                                   string.Equals(other.Slot.Profile, runtime.Slot.Profile, StringComparison.OrdinalIgnoreCase)))
        {
            MessageBox.Show(
                this,
                "The profile \"" + runtime.Slot.Profile + "\" is already used by another running account.\n" +
                "Please give this account its own profile (Account settings), otherwise the two accounts\n" +
                "will overwrite each other's settings.",
                "Profile already in use",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );

            return;
        }

        SetStatus("starting " + runtime.Slot.Title + "...");
        runtime.StartProcess();

        var connected = await runtime.EnsureConnectedAsync(90, 500);
        if (!connected)
        {
            runtime.SetState(SlotState.Error, "worker did not answer (see User/Logs)");
            RefreshTabs();
            return;
        }

        SetStatus(runtime.Slot.Title + " connected");
        RefreshTabs();
    }

    private async Task RestartSlotAsync(SlotRuntime runtime)
    {
        if (runtime == null)
            return;

        await runtime.StopProcessAsync();
        await Task.Delay(500);
        await StartSlotAsync(runtime);
    }

    private async void OnTimerTick(object sender, EventArgs e)
    {
        if (_refreshing || _shuttingDown)
            return;

        _refreshing = true;

        try
        {
            foreach (var runtime in _slots.ToArray())
            {
                if (!runtime.IsProcessRunning)
                {
                    if (runtime.State != SlotState.Stopped)
                    {
                        runtime.SetState(SlotState.Stopped, "process exited");
                        runtime.Client.ClosePipe();
                    }

                    continue;
                }

                if (!runtime.Client.IsConnected)
                {
                    if (!await runtime.EnsureConnectedAsync(2, 400))
                        continue;
                }

                var reply = await runtime.Client.SendAsync("status", null, 8000);
                if (!reply.Ok)
                {
                    // A timeout can simply mean that the worker is still loading the game data, so
                    // only a closed pipe is treated as a hard error.
                    if (reply.Error == "pipe closed")
                        runtime.SetState(SlotState.Error, "worker stopped responding");

                    continue;
                }

                runtime.ApplyStatus(reply.Status);
                runtime.ApplyLogs(reply.Logs);

                await RunSlotAutomationAsync(runtime);

                if (runtime == _active)
                {
                    _sidebar.UpdateStatus(runtime.Status);
                    runtime.Dashboard.FlushLog();
                }
            }

            RefreshTabs();
            UpdateStatusBar();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
        finally
        {
            _refreshing = false;
        }
    }

    private async Task RunSlotAutomationAsync(SlotRuntime runtime)
    {
        var status = runtime.Status;

        if (!runtime.BotbasesLoaded && string.Equals(status.Stage, "ready", StringComparison.OrdinalIgnoreCase))
        {
            var reply = await runtime.Client.SendAsync("bots", null, 8000);
            if (reply.Ok && reply.Items != null)
            {
                runtime.Botbases.Clear();
                runtime.Botbases.AddRange(reply.Items);
                runtime.BotbasesLoaded = true;

                if (runtime == _active)
                    _sidebar.SetBotbases(runtime.Botbases, status.Botbase);
            }
        }

        if (!runtime.AutoConnectDone &&
            runtime.Slot.AutoConnect &&
            string.Equals(status.Stage, "ready", StringComparison.OrdinalIgnoreCase) &&
            !status.Connected &&
            !status.ClientRunning)
        {
            runtime.AutoConnectDone = true;
            await runtime.Client.SendAsync(
                "connect",
                Args("mode", runtime.Slot.LaunchClientless ? "clientless" : "client"),
                30000
            );
            SetStatus(runtime.Slot.Title + ": login requested");
            return;
        }

        if (!runtime.StartBotDone && runtime.Slot.StartBot && status.PlayerLoaded && !status.BotRunning)
        {
            runtime.StartBotDone = true;
            await runtime.Client.SendAsync("startbot", null, 15000);
            SetStatus(runtime.Slot.Title + ": bot started");
        }
    }

    private async Task SendAsync(string command, Dictionary<string, string> args, string label)
    {
        var runtime = _active;
        if (runtime == null)
        {
            SetStatus("no account selected");
            return;
        }

        if (!runtime.IsProcessRunning)
        {
            SetStatus("start the account first");
            return;
        }

        if (!runtime.Client.IsConnected && !await runtime.EnsureConnectedAsync(4, 400))
        {
            SetStatus("worker is not reachable");
            return;
        }

        SetStatus(label + " ...");

        var reply = await runtime.Client.SendAsync(command, args, 30000);
        SetStatus(reply.Ok ? label + ": ok" : label + ": " + reply.Error);

        if (reply.Ok && reply.Text.Length > 0)
            SetStatus(label + ": " + reply.Text);
    }

    private async Task SetStatusAsync(string text)
    {
        SetStatus(text);
        await Task.Yield();
    }

    private void SetStatus(string text)
    {
        if (IsDisposed)
            return;

        _statusLabel.Text = text;
    }

    private void UpdateStatusBar()
    {
        var running = _slots.Count(slot => slot.IsProcessRunning);
        var online = _slots.Count(slot => slot.Status != null && slot.Status.Connected);
        var bots = _slots.Count(slot => slot.Status != null && slot.Status.BotRunning);

        _statusLabel.Text = string.Format(
            "accounts: {0}   |   processes: {1}   |   in game: {2}   |   bots running: {3}",
            _slots.Count,
            running,
            online,
            bots
        );
    }

    private void Persist()
    {
        SlotStore.Save(_slots.Select(runtime => runtime.Slot));
    }

    private async void OnFormClosingEvent(object sender, FormClosingEventArgs e)
    {
        if (_shuttingDown)
            return;

        e.Cancel = true;
        _shuttingDown = true;
        _timer.Stop();
        Persist();

        _statusLabel.Text = "stopping workers...";

        foreach (var runtime in _slots.ToArray())
        {
            try
            {
                await runtime.StopProcessAsync();
            }
            catch
            {
                // ignored
            }
        }

        foreach (var runtime in _slots)
            runtime.Dispose();

        Close();
    }
}
