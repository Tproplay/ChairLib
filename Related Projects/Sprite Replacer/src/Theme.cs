using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace UnitySpriteReplacer;

public enum ThemeMode
{
    System,
    Light,
    Dark,
}

internal sealed record ThemePalette(
    bool IsDark,
    Color PageBg,
    Color PodBg,
    Color PodHeaderBg,
    Color PodBorder,
    Color InputBg,
    Color Accent,
    Color AccentHover,
    Color AccentPressed,
    Color AccentSoft,
    Color AccentSoftBorder,
    Color TextPrimary,
    Color TextSecondary,
    Color PodTitle,
    Color DisabledBg,
    Color DisabledBorder,
    Color DisabledText,
    Color SecondaryHover,
    Color GridLine,
    Color RectOutline,
    Color RectSelectedFill,
    Color CheckerLight,
    Color CheckerDark);

internal static class Theme
{
    public static readonly ThemePalette LightPalette = new(
        IsDark: false,
        PageBg: Color.FromArgb(245, 245, 245),          // #F5F5F5
        PodBg: Color.FromArgb(255, 255, 255),           // #FFFFFF
        PodHeaderBg: Color.FromArgb(250, 251, 252),
        PodBorder: Color.FromArgb(221, 221, 221),       // #DDDDDD
        InputBg: Color.FromArgb(255, 255, 255),         // #FFFFFF
        Accent: Color.FromArgb(249, 105, 50),           // #F96932
        AccentHover: Color.FromArgb(232, 90, 38),
        AccentPressed: Color.FromArgb(210, 78, 30),
        AccentSoft: Color.FromArgb(255, 240, 232),      // #FFF0E8
        AccentSoftBorder: Color.FromArgb(249, 190, 165),
        TextPrimary: Color.FromArgb(51, 51, 51),        // #333333
        TextSecondary: Color.FromArgb(119, 119, 119),   // #777777
        PodTitle: Color.FromArgb(95, 127, 149),         // #5F7F95
        DisabledBg: Color.FromArgb(238, 238, 238),
        DisabledBorder: Color.FromArgb(210, 210, 210),
        DisabledText: Color.FromArgb(136, 136, 136),
        SecondaryHover: Color.FromArgb(240, 242, 245),
        GridLine: Color.FromArgb(236, 236, 236),
        RectOutline: Color.FromArgb(95, 127, 149),      // #5F7F95
        RectSelectedFill: Color.FromArgb(64, 249, 105, 50),
        CheckerLight: Color.FromArgb(255, 255, 255),
        CheckerDark: Color.FromArgb(234, 234, 234));

    public static readonly ThemePalette DarkPalette = new(
        IsDark: true,
        PageBg: Color.FromArgb(26, 26, 28),             // #1A1A1C
        PodBg: Color.FromArgb(36, 36, 39),              // #242427
        PodHeaderBg: Color.FromArgb(42, 42, 46),        // #2A2A2E
        PodBorder: Color.FromArgb(58, 58, 62),          // #3A3A3E
        InputBg: Color.FromArgb(31, 31, 34),            // #1F1F22
        Accent: Color.FromArgb(249, 105, 50),           // #F96932
        AccentHover: Color.FromArgb(255, 126, 76),
        AccentPressed: Color.FromArgb(214, 80, 30),
        AccentSoft: Color.FromArgb(61, 42, 34),         // #3D2A22
        AccentSoftBorder: Color.FromArgb(160, 82, 50),
        TextPrimary: Color.FromArgb(232, 232, 232),     // #E8E8E8
        TextSecondary: Color.FromArgb(160, 160, 166),   // #A0A0A6
        PodTitle: Color.FromArgb(143, 176, 200),        // #8FB0C8
        DisabledBg: Color.FromArgb(46, 46, 50),         // #2E2E32
        DisabledBorder: Color.FromArgb(62, 62, 68),
        DisabledText: Color.FromArgb(122, 122, 128),    // #7A7A80
        SecondaryHover: Color.FromArgb(50, 50, 56),
        GridLine: Color.FromArgb(48, 48, 54),
        RectOutline: Color.FromArgb(143, 176, 200),     // #8FB0C8
        RectSelectedFill: Color.FromArgb(80, 249, 105, 50),
        CheckerLight: Color.FromArgb(46, 46, 52),
        CheckerDark: Color.FromArgb(58, 58, 66));

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "UnitySpriteReplacer",
        "settings.json");

    private sealed class UserSettings
    {
        public string? Theme { get; set; }
        public double? LeftSplitRatio { get; set; }
        public double? RightSplitRatio { get; set; }
        public string? TextureViewMode { get; set; }
        public string? SpriteViewMode { get; set; }
        public int? TextureTileSize { get; set; }
        public int? SpriteTileSize { get; set; }
        public string? LastAuthor { get; set; }
        public int? ChairDialogWidth { get; set; }
        public int? ChairDialogHeight { get; set; }
        public List<string>? RecentBundles { get; set; }
    }

    private static UserSettings _settings = LoadSettings();
    private static ThemeMode _mode = ParseMode(_settings.Theme);
    private static ThemePalette _current = ResolvePalette(_mode);

    public static ThemeMode Mode => _mode;
    public static ThemePalette Current => _current;
    public static bool IsDark => _current.IsDark;
    public static double LeftSplitRatio => Math.Clamp(_settings.LeftSplitRatio ?? 0.40, 0.22, 0.65);
    public static double RightSplitRatio => Math.Clamp(_settings.RightSplitRatio ?? 0.48, 0.22, 0.78);
    public static bool TextureGridMode => string.Equals(_settings.TextureViewMode, "Grid", StringComparison.OrdinalIgnoreCase);
    public static bool SpriteGridMode => string.Equals(_settings.SpriteViewMode, "Grid", StringComparison.OrdinalIgnoreCase);
    public static int TextureTileSize => Math.Clamp(_settings.TextureTileSize ?? 112, 64, 192);
    public static int SpriteTileSize => Math.Clamp(_settings.SpriteTileSize ?? 112, 64, 192);

    public static string LastAuthor => string.IsNullOrWhiteSpace(_settings.LastAuthor) ? Environment.UserName : _settings.LastAuthor!;
    public static Size ChairDialogSize => new(
        Math.Clamp(_settings.ChairDialogWidth ?? 1080, 820, 2400),
        Math.Clamp(_settings.ChairDialogHeight ?? 620, 460, 1600));

    public static void SaveLastAuthor(string author)
    {
        if (string.IsNullOrWhiteSpace(author)) return;
        _settings.LastAuthor = author.Trim();
        SaveSettings();
    }

    public static void SaveChairDialogSize(int width, int height)
    {
        _settings.ChairDialogWidth = Math.Clamp(width, 820, 2400);
        _settings.ChairDialogHeight = Math.Clamp(height, 460, 1600);
        SaveSettings();
    }

    public static IReadOnlyList<string> RecentBundles =>
        (_settings.RecentBundles ?? new List<string>()).Where(File.Exists).Take(5).ToList();

    public static void AddRecentBundle(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        string full = Path.GetFullPath(path);
        var list = _settings.RecentBundles ?? new List<string>();
        list.RemoveAll(p => string.Equals(p, full, StringComparison.OrdinalIgnoreCase));
        list.Insert(0, full);
        if (list.Count > 5)
            list.RemoveRange(5, list.Count - 5);
        _settings.RecentBundles = list;
        SaveSettings();
    }

    public static void SaveSplitRatios(double leftRatio, double rightRatio)
    {
        _settings.LeftSplitRatio = Math.Clamp(leftRatio, 0.22, 0.65);
        _settings.RightSplitRatio = Math.Clamp(rightRatio, 0.22, 0.78);
        SaveSettings();
    }

    public static void SaveTextureView(bool isGrid, int tileSize)
    {
        _settings.TextureViewMode = isGrid ? "Grid" : "Details";
        _settings.TextureTileSize = Math.Clamp(tileSize, 64, 192);
        SaveSettings();
    }

    public static void SaveSpriteView(bool isGrid, int tileSize)
    {
        _settings.SpriteViewMode = isGrid ? "Grid" : "Details";
        _settings.SpriteTileSize = Math.Clamp(tileSize, 64, 192);
        SaveSettings();
    }

    public static event Action? ThemeChanged;

    // Live color accessors
    public static Color PageBg => _current.PageBg;
    public static Color PodBg => _current.PodBg;
    public static Color PodHeaderBg => _current.PodHeaderBg;
    public static Color PodBorder => _current.PodBorder;
    public static Color InputBg => _current.InputBg;

    public static Color Accent => _current.Accent;
    public static Color AccentHover => _current.AccentHover;
    public static Color AccentPressed => _current.AccentPressed;
    public static Color AccentSoft => _current.AccentSoft;
    public static Color AccentSoftBorder => _current.AccentSoftBorder;

    public static Color TextPrimary => _current.TextPrimary;
    public static Color TextSecondary => _current.TextSecondary;
    public static Color PodTitle => _current.PodTitle;

    public static Color DisabledBg => _current.DisabledBg;
    public static Color DisabledBorder => _current.DisabledBorder;
    public static Color DisabledText => _current.DisabledText;

    public static Color SecondaryHover => _current.SecondaryHover;
    public static Color GridLine => _current.GridLine;
    public static Color RectOutline => _current.RectOutline;
    public static Color RectSelectedFill => _current.RectSelectedFill;

    public static Color CheckerLight => _current.CheckerLight;
    public static Color CheckerDark => _current.CheckerDark;

    // Back-compat aliases used by EditorForm / ChairExportDialog
    public static Color Canvas => PageBg;
    public static Color Surface => PodBg;
    public static Color SurfaceAlt => PodHeaderBg;
    public static Color Border => PodBorder;
    public static Color TextMuted => TextSecondary;

    // Typography
    public static readonly Font WordmarkFont = new("Segoe UI", 22f, FontStyle.Bold);
    public static readonly Font TitleFont = new("Segoe UI Semibold", 13.5f, FontStyle.Regular);
    public static readonly Font SubtitleFont = new("Segoe UI", 9.5f, FontStyle.Regular);
    public static readonly Font SearchFont = new("Segoe UI", 12.5f, FontStyle.Regular);
    public static readonly Font EqualsFont = new("Segoe UI", 16f, FontStyle.Bold);
    public static readonly Font PodTitleFont = new("Segoe UI Semibold", 9.5f, FontStyle.Regular);
    public static readonly Font UiFont = new("Segoe UI", 9.5f, FontStyle.Regular);
    public static readonly Font UiBold = new("Segoe UI Semibold", 9.5f, FontStyle.Regular);
    public static readonly Font UiSmall = new("Segoe UI", 8.75f, FontStyle.Regular);
    public static readonly Font MonoFont = new("Consolas", 9f, FontStyle.Regular);

    static Theme()
    {
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (_mode == ThemeMode.System && e.Category == UserPreferenceCategory.General)
            {
                _current = ResolvePalette(_mode);
                ThemeChanged?.Invoke();
            }
        };
    }

    public static void SetMode(ThemeMode mode, bool persist = true)
    {
        _mode = mode;
        _current = ResolvePalette(mode);
        if (persist)
            SaveMode(mode);
        ThemeChanged?.Invoke();
    }

    private static ThemePalette ResolvePalette(ThemeMode mode) => mode switch
    {
        ThemeMode.Light => LightPalette,
        ThemeMode.Dark => DarkPalette,
        _ => DetectSystemIsDark() ? DarkPalette : LightPalette,
    };

    private static bool DetectSystemIsDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            var val = key?.GetValue("AppsUseLightTheme");
            if (val is int intVal)
                return intVal == 0;
        }
        catch
        {
        }
        return false;
    }

    private static ThemeMode ParseMode(string? raw) =>
        Enum.TryParse<ThemeMode>(raw, ignoreCase: true, out var parsed) ? parsed : ThemeMode.System;

    private static UserSettings LoadSettings()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                return JsonSerializer.Deserialize<UserSettings>(json) ?? new UserSettings();
            }
        }
        catch
        {
        }
        return new UserSettings();
    }

    private static void SaveMode(ThemeMode mode)
    {
        _settings.Theme = mode.ToString();
        SaveSettings();
    }

    private static void SaveSettings()
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(_settings, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(SettingsPath, json);
        }
        catch
        {
        }
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? pszSubAppName, string? pszSubIdList);

    public static void EnableDarkTitleBar(Form form) => ApplyTitleBar(form);

    public static void ApplyTitleBar(Form form)
    {
        if (form.IsHandleCreated)
            ApplyTitleBarNow(form);

        if (form.Tag is string tag && tag.Contains("theme-titlebar", StringComparison.Ordinal))
            return;
        form.Tag = $"{form.Tag}|theme-titlebar";
        form.HandleCreated += (_, _) => ApplyTitleBarNow(form);
    }

    private static void ApplyTitleBarNow(Form form)
    {
        int useDark = IsDark ? 1 : 0;
        _ = DwmSetWindowAttribute(form.Handle, 20, ref useDark, sizeof(int));
        // Attribute 35 (DWMWA_CAPTION_COLOR) supported on Windows 11 22000+
        int captionColor = ColorTranslator.ToWin32(PodBg);
        _ = DwmSetWindowAttribute(form.Handle, 35, ref captionColor, sizeof(int));
        int textColor = ColorTranslator.ToWin32(TextPrimary);
        _ = DwmSetWindowAttribute(form.Handle, 36, ref textColor, sizeof(int));
    }

    public static void ApplyScrollbarTheme(Control control)
    {
        if (!control.IsHandleCreated)
        {
            control.HandleCreated += (_, _) => ApplyScrollbarThemeNow(control);
            return;
        }
        ApplyScrollbarThemeNow(control);
    }

    private static void ApplyScrollbarThemeNow(Control control)
    {
        try
        {
            string themeName = IsDark ? "DarkMode_Explorer" : "Explorer";
            _ = SetWindowTheme(control.Handle, themeName, null);
            foreach (Control child in control.Controls)
            {
                if (child is ScrollBar)
                    _ = SetWindowTheme(child.Handle, themeName, null);
            }
        }
        catch
        {
        }
    }

    public static void StylePrimaryButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.MouseOverBackColor = AccentHover;
        btn.FlatAppearance.MouseDownBackColor = AccentPressed;
        btn.Font = UiBold;
        btn.AutoSize = true;
        btn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        btn.MinimumSize = new Size(88, 32);
        btn.Padding = new Padding(14, 0, 14, 0);
        btn.UseVisualStyleBackColor = false;

        AttachButtonStyling(btn, isPrimary: true);
        SyncButtonColors(btn, isPrimary: true);
    }

    public static void StyleSecondaryButton(Button btn)
    {
        btn.FlatStyle = FlatStyle.Flat;
        btn.FlatAppearance.BorderSize = 1;
        btn.FlatAppearance.MouseOverBackColor = SecondaryHover;
        btn.FlatAppearance.MouseDownBackColor = AccentSoft;
        btn.Font = UiFont;
        btn.AutoSize = true;
        btn.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        btn.MinimumSize = new Size(84, 32);
        btn.Padding = new Padding(12, 0, 12, 0);
        btn.UseVisualStyleBackColor = false;

        AttachButtonStyling(btn, isPrimary: false);
        SyncButtonColors(btn, isPrimary: false);
    }

    private static void SyncButtonColors(Button btn, bool isPrimary)
    {
        btn.FlatAppearance.MouseOverBackColor = isPrimary ? AccentHover : SecondaryHover;
        btn.FlatAppearance.MouseDownBackColor = isPrimary ? AccentPressed : AccentSoft;

        if (btn.Enabled)
        {
            btn.BackColor = isPrimary ? Accent : PodBg;
            btn.ForeColor = isPrimary ? Color.White : TextPrimary;
            btn.FlatAppearance.BorderColor = isPrimary ? Accent : PodBorder;
            btn.Cursor = Cursors.Hand;
        }
        else
        {
            btn.BackColor = DisabledBg;
            btn.ForeColor = DisabledText;
            btn.FlatAppearance.BorderColor = DisabledBorder;
            btn.Cursor = Cursors.Default;
        }
        btn.Invalidate();
    }

    private static void AttachButtonStyling(Button btn, bool isPrimary)
    {
        if (btn.Tag is string tag && tag.Contains("theme-styled", StringComparison.Ordinal))
            return;
        btn.Tag = $"{btn.Tag}|theme-styled";

        btn.EnabledChanged += (_, _) => SyncButtonColors(btn, isPrimary);
        btn.Paint += (_, e) =>
        {
            if (btn.Enabled) return;
            e.Graphics.Clear(DisabledBg);
            using var pen = new Pen(DisabledBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, btn.Width - 1, btn.Height - 1);
            TextRenderer.DrawText(
                e.Graphics,
                btn.Text,
                btn.Font,
                btn.ClientRectangle,
                DisabledText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
    }

    public static void StyleTextBox(TextBox tb)
    {
        tb.BackColor = InputBg;
        tb.ForeColor = TextPrimary;
        tb.BorderStyle = tb.BorderStyle == BorderStyle.None ? BorderStyle.None : BorderStyle.FixedSingle;
        tb.Font = UiFont;
        ApplyScrollbarTheme(tb);
    }

    public static void StyleGrid(DataGridView grid)
    {
        grid.BorderStyle = BorderStyle.None;
        grid.BackgroundColor = PodBg;
        grid.ForeColor = TextPrimary;
        grid.GridColor = GridLine;
        grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        grid.EnableHeadersVisualStyles = false;
        grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        grid.ColumnHeadersHeight = 34;
        if (grid.RowTemplate.Height < 30)
            grid.RowTemplate.Height = 30;

        var cellStyle = new DataGridViewCellStyle
        {
            BackColor = PodBg,
            ForeColor = TextPrimary,
            Font = UiFont,
            SelectionBackColor = AccentSoft,
            SelectionForeColor = TextPrimary,
            Padding = new Padding(8, 0, 8, 0),
            WrapMode = DataGridViewTriState.False,
        };

        grid.DefaultCellStyle = cellStyle;
        grid.AlternatingRowsDefaultCellStyle = cellStyle.Clone();
        grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = PodHeaderBg,
            ForeColor = PodTitle,
            Font = UiBold,
            SelectionBackColor = PodHeaderBg,
            SelectionForeColor = PodTitle,
            Padding = new Padding(8, 0, 8, 0),
        };

        ApplyScrollbarTheme(grid);
        grid.Invalidate();
    }

    public static void StyleMenu(ContextMenuStrip menu)
    {
        menu.BackColor = PodBg;
        menu.ForeColor = TextPrimary;
        menu.Font = UiFont;
        menu.Renderer = new ThemedMenuRenderer();
        menu.ShowImageMargin = false;
    }

    public static void StyleToolTip(ToolTip tip)
    {
        tip.OwnerDraw = true;
        tip.BackColor = PodBg;
        tip.ForeColor = TextPrimary;
        tip.Draw += (_, e) =>
        {
            e.Graphics.Clear(PodBg);
            using var pen = new Pen(PodBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, e.Bounds.Width - 1, e.Bounds.Height - 1);
            TextRenderer.DrawText(
                e.Graphics,
                e.ToolTipText,
                UiSmall,
                new Rectangle(e.Bounds.X + 4, e.Bounds.Y + 2, e.Bounds.Width - 8, e.Bounds.Height - 4),
                TextPrimary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        };
    }

    /// <summary>
    /// Creates a height-matched bordered container hosting a borderless vertically centered TextBox.
    /// </summary>
    public static Panel CreateInputBoxFrame(TextBox textBox, int height, Color? borderColorOverride = null, int borderWidth = 1)
    {
        textBox.BorderStyle = BorderStyle.None;
        textBox.BackColor = InputBg;
        textBox.ForeColor = TextPrimary;

        var host = new Panel
        {
            Height = height,
            BackColor = InputBg,
            Padding = new Padding(borderWidth),
        };

        var inner = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = InputBg,
            Padding = new Padding(10, 0, 10, 0),
        };

        void CenterTextBox()
        {
            int tbH = textBox.PreferredHeight;
            textBox.SetBounds(
                inner.Padding.Left,
                Math.Max(0, (inner.ClientSize.Height - tbH) / 2),
                Math.Max(20, inner.ClientSize.Width - inner.Padding.Horizontal),
                tbH);
        }

        inner.Controls.Add(textBox);
        inner.Resize += (_, _) => CenterTextBox();
        textBox.FontChanged += (_, _) => CenterTextBox();
        host.Controls.Add(inner);

        host.Paint += (_, e) =>
        {
            var color = borderColorOverride ?? PodBorder;
            using var pen = new Pen(color, borderWidth);
            float half = borderWidth / 2f;
            e.Graphics.DrawRectangle(pen, half, half, host.Width - borderWidth, host.Height - borderWidth);
        };

        host.Tag = "input-frame";
        return host;
    }

    public static void RefreshInputFrameTheme(Panel host, TextBox textBox)
    {
        host.BackColor = InputBg;
        foreach (Control child in host.Controls)
            child.BackColor = InputBg;
        textBox.BackColor = InputBg;
        textBox.ForeColor = TextPrimary;
        ApplyScrollbarTheme(textBox);
        host.Invalidate();
    }

    public static Panel WrapInCard(Control child, string? header = null)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = PodBg,
            Padding = new Padding(1),
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(PodBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        if (header == null)
        {
            card.Controls.Add(child);
            return card;
        }

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, BackColor = PodBg };
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var hdr = new Label
        {
            Text = header,
            UseMnemonic = false,
            Font = PodTitleFont,
            ForeColor = PodTitle,
            BackColor = PodHeaderBg,
            Dock = DockStyle.Top,
            Padding = new Padding(12, 8, 12, 8),
            AutoSize = true,
        };
        hdr.Paint += (_, e) =>
        {
            using var pen = new Pen(GridLine);
            e.Graphics.DrawLine(pen, 0, hdr.Height - 1, hdr.Width, hdr.Height - 1);
        };
        layout.Controls.Add(hdr, 0, 0);
        layout.Controls.Add(child, 0, 1);
        card.Controls.Add(layout);
        return card;
    }

    private sealed class ThemedMenuRenderer : ToolStripProfessionalRenderer
    {
        public ThemedMenuRenderer() : base(new ThemedColorTable()) { }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? TextPrimary : DisabledText;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using var pen = new Pen(PodBorder);
            e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(PodBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
        }
    }

    private sealed class ThemedColorTable : ProfessionalColorTable
    {
        public override Color MenuBorder => PodBorder;
        public override Color MenuItemBorder => AccentSoftBorder;
        public override Color MenuItemSelected => AccentSoft;
        public override Color ToolStripDropDownBackground => PodBg;
        public override Color ImageMarginGradientBegin => PodBg;
        public override Color ImageMarginGradientMiddle => PodBg;
        public override Color ImageMarginGradientEnd => PodBg;
        public override Color SeparatorDark => PodBorder;
        public override Color SeparatorLight => PodBg;
    }
}
