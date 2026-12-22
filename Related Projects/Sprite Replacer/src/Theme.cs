using System.Runtime.InteropServices;

namespace UnitySpriteReplacer;

internal static class Theme
{
    public static readonly Color Canvas = Color.FromArgb(22, 22, 24);
    public static readonly Color Surface = Color.FromArgb(30, 31, 34);
    public static readonly Color SurfaceAlt = Color.FromArgb(39, 40, 44);
    public static readonly Color InputBg = Color.FromArgb(24, 25, 28);
    public static readonly Color Border = Color.FromArgb(53, 55, 61);

    public static readonly Color Accent = Color.FromArgb(242, 101, 34);       // WolframAlpha Orange
    public static readonly Color AccentHover = Color.FromArgb(255, 122, 58);
    public static readonly Color AccentSoft = Color.FromArgb(58, 36, 25);

    public static readonly Color TextPrimary = Color.White;
    public static readonly Color TextMuted = Color.FromArgb(200, 204, 212);

    public static readonly Font UiFont = new("Segoe UI", 9.5f);
    public static readonly Font UiBold = new("Segoe UI Semibold", 9.5f);
    public static readonly Font TitleFont = new("Segoe UI Semibold", 13.5f);
    public static readonly Font MonoFont = new("Consolas", 9f);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void EnableDarkTitleBar(Form form)
    {
        form.HandleCreated += (_, _) =>
        {
            int useDark = 1;
            _ = DwmSetWindowAttribute(form.Handle, 20, ref useDark, sizeof(int));
        };
    }

    public static void StylePrimaryButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 0;
        btn.FlatAppearance.MouseOverBackColor = AccentHover;
        btn.BackColor = Accent;
        btn.ForeColor = Color.White;
        btn.Font = UiBold;
        btn.Cursor = Cursors.Hand;
        btn.AutoSize = true;
        btn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        btn.MinimumSize = new Size(84, 32);
        btn.Padding = new Padding(12, 0, 12, 0);
    }

    public static void StyleSecondaryButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.BorderColor = Border;
        btn.FlatAppearance.MouseOverBackColor = AccentSoft;
        btn.BackColor = SurfaceAlt;
        btn.ForeColor = TextPrimary;
        btn.Font = UiFont;
        btn.Cursor = Cursors.Hand;
        btn.AutoSize = true;
        btn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        btn.MinimumSize = new Size(84, 32);
        btn.Padding = new Padding(12, 0, 12, 0);
    }

    public static void StyleTextBox(TextBox tb)
    {
        tb.BackColor = InputBg;
        tb.ForeColor = TextPrimary;
        tb.BorderStyle = BorderStyle.FixedSingle;
    }

    public static void StyleGrid(DataGridView grid)
    {
        grid.BorderStyle = BorderStyle.None;
        grid.BackgroundColor = Surface;
        grid.ForeColor = TextPrimary;
        grid.GridColor = Border;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 32;
        grid.RowTemplate.Height = 28;

        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = SurfaceAlt,
            ForeColor = TextMuted,
            Font = UiBold,
            SelectionBackColor = SurfaceAlt,
            SelectionForeColor = TextMuted,
            Padding = new Padding(6, 0, 6, 0),
        };

        grid.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Surface,
            ForeColor = TextPrimary,
            Font = UiFont,
            SelectionBackColor = AccentSoft,
            SelectionForeColor = TextPrimary,
            Padding = new Padding(6, 0, 6, 0),
        };
    }

    public static Panel WrapInCard(Control child, string? header = null)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Surface,
            Padding = new Padding(1),
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(Border);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        if (header == null)
        {
            card.Controls.Add(child);
            return card;
        }

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = Surface };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var hdr = new Label
        {
            Text = header,
            UseMnemonic = false,
            Font = UiBold,
            ForeColor = TextMuted,
            BackColor = SurfaceAlt,
            Dock = DockStyle.Top,
            Padding = new Padding(10, 7, 10, 7),
            AutoSize = true,
        };
        layout.Controls.Add(hdr, 0, 0);
        layout.Controls.Add(child, 0, 1);
        card.Controls.Add(layout);
        return card;
    }
}
