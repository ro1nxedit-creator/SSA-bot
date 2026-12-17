using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace RSBot.MultiAccount;

/// <summary>
///     Browser like tab strip: one tab per account with a status dot and a close button.
/// </summary>
public sealed class AccountTabStrip : Control
{
    public const int TabHeight = 42;
    public const int TabWidth = 210;
    private const int NewTabWidth = 40;
    private const int TopMargin = 5;
    private const int Spacing = 4;

    public sealed class TabItem
    {
        public string Id = string.Empty;
        public string Title = string.Empty;
        public string Subtitle = string.Empty;
        public SlotState State;
        public bool Connected;
        public bool Attention;
    }

    private readonly List<TabItem> _items = new List<TabItem>();
    private string _selectedId = string.Empty;
    private int _hoverTab = -1;
    private bool _hoverClose;
    private bool _hoverNew;
    private int _scrollX;

    public AccountTabStrip()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.UserPaint |
            ControlStyles.ResizeRedraw,
            true
        );

        Height = TabHeight + TopMargin + 6;
        Dock = DockStyle.Top;
        BackColor = Theme.TabStripBack;
        Font = Theme.BaseFont;
    }

    public event Action<string> TabSelected;
    public event Action<string> TabCloseRequested;
    public event Action NewTabRequested;

    public string SelectedId => _selectedId;

    public void SetItems(IEnumerable<TabItem> items)
    {
        _items.Clear();
        _items.AddRange(items);
        Invalidate();
    }

    public void Select(string id, bool notify)
    {
        _selectedId = id ?? string.Empty;
        Invalidate();

        if (notify && TabSelected != null)
            TabSelected(_selectedId);
    }

    public void SetSelectedSilently(string id)
    {
        Select(id, false);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.TabStripBack);

        var x = 6 - _scrollX;
        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var rect = new Rectangle(x, TopMargin, TabWidth, TabHeight);
            var active = item.Id == _selectedId;

            using (var brush = new SolidBrush(active ? Theme.TabActive : Theme.TabInactive))
                g.FillRectangle(brush, rect);

            if (active)
            {
                using (var accent = new SolidBrush(Theme.StateColor(item.State, item.Connected)))
                    g.FillRectangle(accent, new Rectangle(rect.X, rect.Y, rect.Width, 3));
            }

            if (i == _hoverTab)
            {
                using (var pen = new Pen(Theme.Border))
                    g.DrawRectangle(pen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
            }

            var dotColor = Theme.StateColor(item.State, item.Connected);
            using (var dot = new SolidBrush(dotColor))
                g.FillEllipse(dot, rect.X + 12, rect.Y + 12, 9, 9);

            var textRect = new Rectangle(rect.X + 28, rect.Y + 6, rect.Width - 62, 20);
            TextRenderer.DrawText(
                g,
                string.IsNullOrEmpty(item.Title) ? "Account" : item.Title,
                Theme.BoldFont,
                textRect,
                active ? Theme.Fore : Theme.ForeDim,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter
            );

            var subRect = new Rectangle(rect.X + 28, rect.Y + 24, rect.Width - 62, 16);
            TextRenderer.DrawText(
                g,
                item.Subtitle ?? string.Empty,
                Theme.SmallFont,
                subRect,
                Theme.ForeDim,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter
            );

            // close button (visible on the active tab or when hovered)
            if (active || i == _hoverTab)
            {
                var closeRect = CloseRect(i);
                var closeColor = _hoverClose && _hoverTab == i ? Theme.Danger : Theme.ForeDim;
                TextRenderer.DrawText(
                    g,
                    "x",
                    Theme.BoldFont,
                    closeRect,
                    closeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
                );
            }

            if (item.Attention)
            {
                using (var attention = new SolidBrush(Theme.Warn))
                    g.FillEllipse(attention, rect.Right - 14, rect.Y + 6, 6, 6);
            }

            x += TabWidth + Spacing;
        }

        var newRect = NewButtonRect();
        using (var brush = new SolidBrush(_hoverNew ? Theme.TabActive : Theme.TabInactive))
            g.FillRectangle(brush, newRect);

        TextRenderer.DrawText(
            g,
            "+",
            Theme.TitleFont,
            newRect,
            _hoverNew ? Theme.Fore : Theme.ForeDim,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter
        );

        using (var line = new Pen(Theme.Border))
            g.DrawLine(line, 0, Height - 1, Width, Height - 1);
    }

    private Rectangle TabRect(int index)
    {
        return new Rectangle(6 - _scrollX + index * (TabWidth + Spacing), TopMargin, TabWidth, TabHeight);
    }

    private Rectangle CloseRect(int index)
    {
        var tab = TabRect(index);
        return new Rectangle(tab.Right - 24, tab.Y + 12, 18, 18);
    }

    private Rectangle NewButtonRect()
    {
        var x = 6 - _scrollX + _items.Count * (TabWidth + Spacing);
        return new Rectangle(x, TopMargin, NewTabWidth, TabHeight);
    }

    private int HitTestTab(Point location)
    {
        for (var i = 0; i < _items.Count; i++)
        {
            if (TabRect(i).Contains(location))
                return i;
        }

        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);

        var index = HitTestTab(e.Location);
        var close = index >= 0 && CloseRect(index).Contains(e.Location);
        var onNew = NewButtonRect().Contains(e.Location);

        if (index != _hoverTab || close != _hoverClose || onNew != _hoverNew)
        {
            _hoverTab = index;
            _hoverClose = close;
            _hoverNew = onNew;
            Cursor = close || onNew ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverTab = -1;
        _hoverClose = false;
        _hoverNew = false;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);

        if (e.Button == MouseButtons.Middle)
        {
            var middleIndex = HitTestTab(e.Location);
            if (middleIndex >= 0 && TabCloseRequested != null)
                TabCloseRequested(_items[middleIndex].Id);

            return;
        }

        if (e.Button != MouseButtons.Left)
            return;

        if (NewButtonRect().Contains(e.Location))
        {
            if (NewTabRequested != null)
                NewTabRequested();

            return;
        }

        var index = HitTestTab(e.Location);
        if (index < 0)
            return;

        if (CloseRect(index).Contains(e.Location))
        {
            if (TabCloseRequested != null)
                TabCloseRequested(_items[index].Id);

            return;
        }

        Select(_items[index].Id, true);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);

        var contentWidth = _items.Count * (TabWidth + Spacing) + NewTabWidth + 12;
        var maxScroll = Math.Max(0, contentWidth - Width);

        _scrollX -= e.Delta / 2;
        if (_scrollX < 0)
            _scrollX = 0;

        if (_scrollX > maxScroll)
            _scrollX = maxScroll;

        Invalidate();
    }
}
