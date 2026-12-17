using System.Drawing;
using System.Windows.Forms;

namespace RSBot.MultiAccount;

/// <summary>
///     Colors / fonts of the multi account shell (dark, browser like).
/// </summary>
public static class Theme
{
    public static readonly Color WindowBack = Color.FromArgb(24, 26, 31);
    public static readonly Color Surface = Color.FromArgb(32, 35, 42);
    public static readonly Color SurfaceAlt = Color.FromArgb(39, 43, 51);
    public static readonly Color TabStripBack = Color.FromArgb(18, 20, 24);
    public static readonly Color TabActive = Color.FromArgb(45, 50, 59);
    public static readonly Color TabInactive = Color.FromArgb(28, 31, 37);
    public static readonly Color Border = Color.FromArgb(58, 64, 74);
    public static readonly Color Fore = Color.FromArgb(232, 235, 240);
    public static readonly Color ForeDim = Color.FromArgb(150, 158, 170);
    public static readonly Color Accent = Color.FromArgb(76, 175, 80);
    public static readonly Color AccentBlue = Color.FromArgb(66, 145, 240);
    public static readonly Color Warn = Color.FromArgb(240, 170, 60);
    public static readonly Color Danger = Color.FromArgb(226, 86, 86);

    public static readonly Font BaseFont = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font BoldFont = new Font("Segoe UI", 9F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font TitleFont = new Font("Segoe UI", 12F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font SmallFont = new Font("Segoe UI", 8F, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font MonoFont = new Font("Consolas", 8.25F, FontStyle.Regular, GraphicsUnit.Point);

    public static Color StateColor(SlotState state, bool connected)
    {
        switch (state)
        {
            case SlotState.Starting:
            case SlotState.Booting:
                return Warn;
            case SlotState.Ready:
                return connected ? Accent : AccentBlue;
            case SlotState.Error:
                return Danger;
            default:
                return ForeDim;
        }
    }

    public static Button CreateButton(string text, Color back)
    {
        var button = new Button
        {
            Text = text,
            BackColor = back,
            ForeColor = Fore,
            FlatStyle = FlatStyle.Flat,
            Height = 32,
            Width = 280,
            Font = BaseFont,
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 0, 6),
            UseVisualStyleBackColor = false,
        };
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.BorderSize = 1;

        return button;
    }

    public static Label CreateLabel(string text, Color fore, Font font)
    {
        return new Label
        {
            Text = text,
            ForeColor = fore,
            BackColor = Color.Transparent,
            Font = font ?? BaseFont,
            AutoSize = true,
        };
    }

    public static Label CreateSectionLabel(string text)
    {
        return new Label
        {
            Text = text.ToUpperInvariant(),
            ForeColor = ForeDim,
            BackColor = Color.Transparent,
            Font = SmallFont,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 6),
        };
    }
}
