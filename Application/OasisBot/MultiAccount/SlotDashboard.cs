using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RSBot.MultiAccount;

/// <summary>
///     Simple bar used for health / mana.
/// </summary>
public sealed class GaugeBar : Control
{
    private int _value;
    private int _maximum = 100;
    private string _caption = string.Empty;
    private Color _barColor = Theme.Accent;

    public GaugeBar()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint,
            true
        );
        Height = 22;
    }

    public Color BarColor
    {
        get => _barColor;
        set
        {
            _barColor = value;
            Invalidate();
        }
    }

    public void SetValue(int value, int maximum, string caption)
    {
        _value = value;
        _maximum = maximum <= 0 ? 1 : maximum;
        _caption = caption ?? string.Empty;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.WindowBack);

        var track = new Rectangle(0, 4, Width - 1, Height - 9);

        using (var trackBrush = new SolidBrush(Theme.SurfaceAlt))
            g.FillRectangle(trackBrush, track);

        var ratio = (double)_value / _maximum;
        if (ratio < 0)
            ratio = 0;

        if (ratio > 1)
            ratio = 1;

        var filled = new Rectangle(track.X, track.Y, (int)(track.Width * ratio), track.Height);
        using (var barBrush = new SolidBrush(_barColor))
            g.FillRectangle(barBrush, filled);

        TextRenderer.DrawText(
            g,
            _caption,
            Theme.SmallFont,
            track,
            Theme.Fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
        );
    }
}

/// <summary>
///     Main body of an account tab: character overview, gauges and the live log.
/// </summary>
public sealed class SlotDashboard : UserControl
{
    private readonly Label _title;
    private readonly Label _subtitle;
    private readonly Label _state;
    private readonly GaugeBar _hp;
    private readonly GaugeBar _mp;
    private readonly ListBox _log;

    private readonly Label _charValue;
    private readonly Label _levelValue;
    private readonly Label _expValue;
    private readonly Label _goldValue;
    private readonly Label _positionValue;
    private readonly Label _regionValue;
    private readonly Label _botValue;
    private readonly Label _connectionValue;

    private const int MaxLogLines = 500;
    private readonly object _logLock = new object();
    private readonly Queue<SlotLogLine> _pending = new Queue<SlotLogLine>();

    public SlotDashboard()
    {
        BackColor = Theme.WindowBack;
        Dock = DockStyle.Fill;

        _log = new ListBox
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            ForeColor = Theme.Fore,
            BorderStyle = BorderStyle.None,
            Font = Theme.MonoFont,
            IntegralHeight = false,
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 16,
        };
        _log.DrawItem += Log_DrawItem;

        _hp = new GaugeBar { Dock = DockStyle.Top, BarColor = Color.FromArgb(210, 70, 70), Margin = new Padding(0) };
        _mp = new GaugeBar { Dock = DockStyle.Top, BarColor = Color.FromArgb(70, 120, 220) };

        var gaugePanel = new Panel { Dock = DockStyle.Top, Height = 58, Padding = new Padding(16, 2, 16, 6) };
        gaugePanel.Controls.Add(_mp);
        gaugePanel.Controls.Add(_hp);

        var logHeader = new Label
        {
            Dock = DockStyle.Top,
            Height = 26,
            Text = "  Live log",
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.ForeDim,
            Font = Theme.SmallFont,
            BackColor = Theme.WindowBack,
        };

        var header = new Panel { Dock = DockStyle.Top, Height = 76, Padding = new Padding(16, 12, 16, 0) };
        _title = new Label
        {
            Text = "Account",
            Font = Theme.TitleFont,
            ForeColor = Theme.Fore,
            AutoSize = true,
            Location = new Point(16, 12),
        };
        _subtitle = new Label
        {
            Text = string.Empty,
            Font = Theme.SmallFont,
            ForeColor = Theme.ForeDim,
            AutoSize = true,
            Location = new Point(16, 42),
        };
        _state = new Label
        {
            Text = "stopped",
            Font = Theme.BoldFont,
            ForeColor = Theme.ForeDim,
            AutoSize = false,
            Width = 160,
            Height = 22,
            TextAlign = ContentAlignment.MiddleRight,
            Anchor = AnchorStyles.Top | AnchorStyles.Right,
        };
        header.Controls.Add(_title);
        header.Controls.Add(_subtitle);
        header.Controls.Add(_state);

        var cards = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 150,
            ColumnCount = 4,
            RowCount = 2,
            Padding = new Padding(10, 0, 10, 6),
        };
        for (var i = 0; i < 4; i++)
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));

        cards.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        cards.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));

        cards.Controls.Add(CreateCard("Character", out _charValue), 0, 0);
        cards.Controls.Add(CreateCard("Level", out _levelValue), 1, 0);
        cards.Controls.Add(CreateCard("Experience", out _expValue), 2, 0);
        cards.Controls.Add(CreateCard("Gold", out _goldValue), 3, 0);
        cards.Controls.Add(CreateCard("Position", out _positionValue), 0, 1);
        cards.Controls.Add(CreateCard("Region", out _regionValue), 1, 1);
        cards.Controls.Add(CreateCard("Bot", out _botValue), 2, 1);
        cards.Controls.Add(CreateCard("Connection", out _connectionValue), 3, 1);

        // Docking order: Fill first, top bars afterwards.
        Controls.Add(_log);
        Controls.Add(logHeader);
        Controls.Add(gaugePanel);
        Controls.Add(cards);
        Controls.Add(header);

        header.Resize += (sender, args) => _state.Location = new Point(header.Width - _state.Width - 18, 16);
    }

    private static Panel CreateCard(string caption, out Label value)
    {
        var panel = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            Margin = new Padding(4),
            Padding = new Padding(10, 8, 10, 8),
        };

        var captionLabel = new Label
        {
            Text = caption.ToUpperInvariant(),
            Font = Theme.SmallFont,
            ForeColor = Theme.ForeDim,
            Dock = DockStyle.Top,
            Height = 16,
        };

        value = new Label
        {
            Text = "-",
            Font = Theme.BoldFont,
            ForeColor = Theme.Fore,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };

        panel.Controls.Add(value);
        panel.Controls.Add(captionLabel);

        return panel;
    }

    public void SetSlot(AccountSlot slot)
    {
        _title.Text = slot.Title;
        _subtitle.Text = "profile: " + slot.Profile + "  |  " + (slot.LaunchClientless ? "clientless" : "client");

        if (slot.Autostart)
            _subtitle.Text += "  |  autostart";
    }

    public void SetState(SlotState state, string detail)
    {
        _state.Text = state.ToString().ToLowerInvariant();
        _state.ForeColor = Theme.StateColor(state, false);
        if (!string.IsNullOrEmpty(detail))
            _subtitle.Text = detail;
    }

    public void UpdateStatus(SlotStatus status)
    {
        if (status == null)
            return;

        _charValue.Text = string.IsNullOrEmpty(status.Character) ? "not logged in" : status.Character;
        _levelValue.Text = status.PlayerLoaded ? status.Level.ToString() : "-";
        _expValue.Text = status.PlayerLoaded ? FormatNumber(status.Experience) : "-";
        _goldValue.Text = status.PlayerLoaded ? FormatNumber((long)status.Gold) : "-";

        if (status.PlayerLoaded)
        {
            _positionValue.Text = string.Format("{0:0.0}, {1:0.0}", status.X, status.Y);
            _regionValue.Text = status.Region == 0 ? "-" : "0x" + status.Region.ToString("X4");
        }
        else
        {
            _positionValue.Text = "-";
            _regionValue.Text = "-";
        }

        _botValue.Text = status.BotRunning ? "running (" + (status.Botbase ?? "-") + ")" : "stopped";
        _botValue.ForeColor = status.BotRunning ? Theme.Accent : Theme.Fore;

        _connectionValue.Text = status.Connected
            ? (status.Clientless ? "clientless" : "in game")
            : status.ClientRunning
                ? "client started"
                : "offline";
        _connectionValue.ForeColor = status.Connected ? Theme.Accent : Theme.ForeDim;

        _hp.SetValue(status.Health, status.MaxHealth, string.Format("HP {0} / {1}", status.Health, status.MaxHealth));
        _mp.SetValue(status.Mana, status.MaxMana, string.Format("MP {0} / {1}", status.Mana, status.MaxMana));

        _state.Text = status.Stage;
        _state.ForeColor = status.Stage == "error" ? Theme.Danger : Theme.ForeDim;
    }

    public void AppendLog(SlotLogLine line)
    {
        if (line == null)
            return;

        lock (_logLock)
        {
            _pending.Enqueue(line);
            if (_pending.Count > MaxLogLines)
                _pending.Dequeue();
        }
    }

    public void SetLog(IEnumerable<SlotLogLine> lines)
    {
        lock (_logLock)
        {
            _pending.Clear();
            if (lines != null)
            {
                foreach (var line in lines)
                    _pending.Enqueue(line);
            }
        }
    }

    /// <summary>
    ///     Flushes pending log lines into the ListBox. Must be called from the UI thread.
    /// </summary>
    public void FlushLog()
    {
        List<SlotLogLine> lines = null;

        lock (_logLock)
        {
            if (_pending.Count == 0)
                return;

            lines = new List<SlotLogLine>(_pending);
            _pending.Clear();
        }

        _log.BeginUpdate();
        try
        {
            for (var i = 0; i < lines.Count; i++)
            {
                _log.Items.Add(lines[i]);
                if (_log.Items.Count > MaxLogLines)
                    _log.Items.RemoveAt(0);
            }
        }
        finally
        {
            _log.EndUpdate();
        }

        if (_log.Items.Count > 0)
            _log.TopIndex = Math.Max(0, _log.Items.Count - 1);
    }

    private void Log_DrawItem(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _log.Items.Count)
            return;

        var line = _log.Items[e.Index] as SlotLogLine;
        if (line == null)
            return;

        using (var back = new SolidBrush(e.Index % 2 == 0 ? Theme.Surface : Theme.SurfaceAlt))
            e.Graphics.FillRectangle(back, e.Bounds);

        var color = Theme.Fore;
        switch (line.Level)
        {
            case "Warning":
                color = Theme.Warn;
                break;
            case "Error":
            case "Fatal":
                color = Theme.Danger;
                break;
            case "Debug":
                color = Theme.ForeDim;
                break;
        }

        var text = string.Format("{0:HH:mm:ss}  {1}", line.Time, line.Message);
        TextRenderer.DrawText(
            e.Graphics,
            text,
            Theme.MonoFont,
            e.Bounds,
            color,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
        );
    }

    private static string FormatNumber(long value)
    {
        return value.ToString("N0");
    }
}
