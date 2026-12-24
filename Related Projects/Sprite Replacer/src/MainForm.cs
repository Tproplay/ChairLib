namespace UnitySpriteReplacer;

public sealed class MainForm : Form
{
    private const int MaxLandingWidth = 960;
    private const int CompactTopHeight = 104;
    private const int TextureRowHeight = 44;
    private const int LogExpandedHeight = 136;

    // Shared ToolTip
    private readonly ToolTip _toolTip = new();

    // Shared interactive controls (reparented between landing & compact header)
    private readonly Label _wordmarkLabel = new() { Text = "UnitySpriteReplacer", Font = Theme.WordmarkFont, ForeColor = Theme.TextPrimary, AutoSize = true, TextAlign = ContentAlignment.MiddleCenter };
    private readonly Label _subtitleLabel = new() { Text = "Replace sprites & textures in data.unity3d, auto-fix mesh cutouts, and export reusable packs.", UseMnemonic = false, Font = Theme.SubtitleFont, ForeColor = Theme.TextSecondary, AutoSize = true, TextAlign = ContentAlignment.MiddleCenter };
    private readonly ThemeSelector _themeSelector = new();

    private readonly Panel _searchFrame = new() { Height = 44, BackColor = Theme.InputBg, Padding = new Padding(2) };
    private readonly Panel _searchBoxHost = new() { Dock = DockStyle.Fill, BackColor = Theme.InputBg, Padding = new Padding(10, 0, 6, 0) };
    private readonly TextBox _searchBox = new() { BorderStyle = BorderStyle.None, BackColor = Theme.InputBg, ForeColor = Theme.TextPrimary, Font = Theme.SearchFont, PlaceholderText = "Search textures or sprites..." };
    private readonly Button _searchEqualsBtn = new() { Text = "=", FlatStyle = FlatStyle.Flat, BackColor = Theme.Accent, ForeColor = Color.White, Font = Theme.EqualsFont, Width = 48, Cursor = Cursors.Hand, UseVisualStyleBackColor = false };
    private readonly ChipToggle _tightOnlyChip = new("Tight mesh only");
    private readonly ChipToggle _modifiedOnlyChip = new("Modified only");

    private readonly Label _bundleLbl = new() { Text = "Bundle", Font = Theme.UiBold, ForeColor = Theme.PodTitle, AutoSize = true, Anchor = AnchorStyles.Left };
    private readonly TextBox _bundlePathBox = new() { PlaceholderText = "Select data.unity3d...", ReadOnly = true, Cursor = Cursors.Hand };
    private Panel _bundlePathFrame = null!;
    private readonly Button _browseBtn = new() { Text = "Browse..." };
    private readonly Button _loadBtn = new() { Text = "Load Bundle" };
    private readonly Button _patchMenuBtn = new() { Text = "Patch packs ▾" };
    private readonly ContextMenuStrip _patchMenu = new();
    private readonly ToolStripMenuItem _applyPackItem = new("Apply Patch Pack...");
    private readonly ToolStripMenuItem _exportPackItem = new("Export Patch Pack...");
    private readonly ToolStripMenuItem _exportChairItem = new("Export .chair...");

    // Mode 1: Centered Landing Page (before bundle loads)
    private readonly Panel _landingHost = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.PageBg };
    private readonly Panel _landingColumn = new() { BackColor = Theme.PageBg, Padding = new Padding(20, 28, 20, 24) };
    private readonly Panel _landingBundleCard = new() { Height = 52, BackColor = Theme.PodBg, Padding = new Padding(1) };
    private readonly FlowLayoutPanel _landingChipsRow = new() { AutoSize = true, WrapContents = true, BackColor = Theme.PageBg };
    private readonly PodPanel _emptyPod;
    private readonly FlowLayoutPanel _recentBundlesPanel = new() { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0, 6, 0, 0) };

    // Mode 2: Compact Top Header + Full-Width 3-Pane Workspace (after bundle loads)
    private readonly Panel _compactTopHost = new() { Dock = DockStyle.Top, Height = CompactTopHeight, BackColor = Theme.PodBg, Visible = false, Padding = new Padding(14, 8, 14, 8) };
    private readonly TableLayoutPanel _compactRow1 = new() { Dock = DockStyle.Top, Height = 44, BackColor = Theme.PodBg };
    private readonly TableLayoutPanel _compactRow2 = new() { Dock = DockStyle.Top, Height = 40, BackColor = Theme.PodBg };
    private readonly Panel _workspaceHost = new() { Dock = DockStyle.Fill, BackColor = Theme.PageBg, Visible = false, Padding = new Padding(10, 10, 10, 6) };
    private readonly SplitContainer _mainSplit = new() { Dock = DockStyle.Fill, Orientation = Orientation.Vertical, SplitterWidth = 8, BackColor = Theme.PageBg };
    private readonly SplitContainer _rightSplit = new() { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterWidth = 8, BackColor = Theme.PageBg };

    // Left pane: Textures pod
    private readonly Panel _textureViewHost = new() { Dock = DockStyle.Fill };
    private readonly DataGridView _textureGrid = new() { Dock = DockStyle.Fill };
    private readonly VirtualTileView _textureTiles = new() { Dock = DockStyle.Fill };
    private readonly ViewModeStrip _textureViewStrip = new(Theme.TextureGridMode, Theme.TextureTileSize);
    private readonly Button _showAllSpritesBtn = new() { Text = "Show all sprites" };
    private readonly PodPanel _texturesPod;
    private Label _texturesFooterHint = null!;

    // Right top pane: Preview pod
    private readonly TexturePreviewControl _previewControl = new() { Dock = DockStyle.Fill };
    private Label _previewHintLabel = null!;
    private readonly PodPanel _previewPod;

    // Right bottom pane: Sprites pod
    private readonly Panel _spriteViewHost = new() { Dock = DockStyle.Fill };
    private readonly DataGridView _spriteGrid = new() { Dock = DockStyle.Fill };
    private readonly VirtualTileView _spriteTiles = new() { Dock = DockStyle.Fill };
    private readonly Panel _noSpritesOverlay = new() { Dock = DockStyle.Fill, Visible = false };
    private readonly Button _noSpritesEditBtn = new() { Text = "Edit Texture Sheet..." };
    private readonly ViewModeStrip _spriteViewStrip = new(Theme.SpriteGridMode, Theme.SpriteTileSize);
    private readonly Button _exportPngBtn = new() { Text = "Export PNG...", Enabled = false };
    private readonly Button _editTextureBtn = new() { Text = "Edit Texture Sheet...", Enabled = false };
    private readonly Button _editDataBtn = new() { Text = "Edit Data...", Enabled = false };
    private Label _spritesHintLabel = null!;
    private readonly PodPanel _spritesPod;

    // Collapsible Activity log strip (above bottom bar)
    private readonly Panel _logHost = new() { Dock = DockStyle.Bottom, BackColor = Theme.PageBg, Padding = new Padding(10, 0, 10, 6), Height = 42 };
    private readonly TextBox _logBox = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = Theme.PodBg, ForeColor = Theme.TextPrimary, Font = Theme.MonoFont };
    private readonly PodPanel _logPod;

    // Fixed bottom bar
    private readonly Panel _bottomBar = new() { Dock = DockStyle.Bottom, Height = 52, BackColor = Theme.PodBg, Padding = new Padding(16, 8, 16, 8) };
    private readonly TableLayoutPanel _bottomLayout = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, BackColor = Theme.PodBg, Margin = Padding.Empty };
    private readonly Label _statusLabel = new() { Text = "Ready. Select data.unity3d and click Load Bundle.", AutoEllipsis = true, ForeColor = Theme.TextSecondary, Font = Theme.UiFont, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Label _pendingLabel = new() { Text = "No bundle loaded", AutoSize = true, ForeColor = Theme.TextPrimary, Font = Theme.UiBold, Anchor = AnchorStyles.Right, Margin = new Padding(12, 0, 14, 0) };
    private readonly Button _saveBtn = new() { Text = "Save Bundle", Enabled = false };

    // State
    private BundleSession? _session;
    private string _fullBundlePath = "";
    private Dictionary<long, List<SpriteEntry>> _spritesByTexture = new();
    private List<TextureEntry> _visibleTextures = new();
    private List<SpriteEntry> _visibleSprites = new();
    private long? _selectedTextureId;
    private long? _previewTextureId;
    private bool _syncingSelection;
    private bool _isLoadedMode;
    private bool _restoringSplits;
    private bool _splitsInitialized;

    private string _textureSortColumn = "Name";
    private bool _textureSortAscending = true;
    private string _spriteSortColumn = "Name";
    private bool _spriteSortAscending = true;
    private long? _selectedSpriteId;

    private readonly System.Windows.Forms.Timer _searchDebounce = new() { Interval = 180 };
    private readonly ThumbnailCache _thumbCache = new();
    private CancellationTokenSource? _previewCts;
    private Bitmap? _thumbPlaceholder;

    public MainForm(string? initialBundlePath = null)
    {
        Text = "UnitySpriteReplacer";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Width = 1280;
        Height = 820;
        MinimumSize = new Size(960, 620);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.PageBg;
        ForeColor = Theme.TextPrimary;
        Font = Theme.UiFont;
        KeyPreview = true;

        Theme.EnableDarkTitleBar(this);
        Theme.StyleToolTip(_toolTip);
        Theme.StyleTextBox(_bundlePathBox);
        Theme.StyleSecondaryButton(_browseBtn);
        Theme.StylePrimaryButton(_loadBtn);
        Theme.StyleSecondaryButton(_patchMenuBtn);
        Theme.StylePrimaryButton(_noSpritesEditBtn);
        Theme.StyleSecondaryButton(_showAllSpritesBtn);
        Theme.StyleSecondaryButton(_exportPngBtn);
        Theme.StyleSecondaryButton(_editTextureBtn);
        Theme.StyleSecondaryButton(_editDataBtn);
        Theme.StylePrimaryButton(_saveBtn);
        Theme.StyleGrid(_textureGrid);
        Theme.StyleGrid(_spriteGrid);
        Theme.StyleMenu(_patchMenu);

        _searchEqualsBtn.Text = "";
        _searchEqualsBtn.Padding = Padding.Empty;
        _searchEqualsBtn.FlatAppearance.BorderSize = 0;
        _searchEqualsBtn.FlatAppearance.MouseOverBackColor = Theme.AccentHover;
        _searchEqualsBtn.FlatAppearance.MouseDownBackColor = Theme.AccentPressed;
        _searchEqualsBtn.Paint += (_, e) =>
        {
            TextRenderer.DrawText(
                e.Graphics,
                "=",
                Theme.EqualsFont,
                _searchEqualsBtn.ClientRectangle,
                Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        };

        _bundlePathFrame = Theme.CreateInputBoxFrame(_bundlePathBox, height: 32);

        _textureTiles.TileSize = Theme.TextureTileSize;
        _spriteTiles.TileSize = Theme.SpriteTileSize;
        _textureViewHost.Controls.Add(_textureGrid);
        _textureViewHost.Controls.Add(_textureTiles);
        _spriteViewHost.Controls.Add(_spriteGrid);
        _spriteViewHost.Controls.Add(_spriteTiles);
        BuildNoSpritesOverlay();
        _spriteViewHost.Controls.Add(_noSpritesOverlay);
        ApplyViewModeVisibility(scrollToSelection: false);
        AllowDrop = true;

        _emptyPod = BuildEmptyPod();
        _texturesPod = new PodPanel("Textures", _textureViewHost, footer: BuildTexturesFooter(), fillBody: true, headerExtra: _textureViewStrip);
        _previewPod = new PodPanel("Preview", _previewControl, footer: BuildPreviewFooter(), fillBody: true);
        _spritesPod = new PodPanel("Sprites", _spriteViewHost, footer: BuildSpritesFooter(), fillBody: true, headerExtra: _spriteViewStrip);
        _logPod = new PodPanel("Activity log", _logBox, collapsible: true, startCollapsed: true, bodyHeight: LogExpandedHeight);
        _logPod.MetaText = "No messages yet.";

        ConfigureTextureGrid();
        ConfigureSpriteGrid();
        BuildPatchMenu();
        BuildLayout();
        WireEvents();

        Theme.ThemeChanged += OnThemeChanged;
        ApplyTheme();

        SetModeLoaded(false);
        UpdateActionButtons();

        if (!string.IsNullOrWhiteSpace(initialBundlePath) && File.Exists(initialBundlePath))
        {
            SetBundlePath(initialBundlePath);
            Shown += async (_, _) => await LoadBundleAsync();
        }
        else
        {
            var defaultData = Path.Combine(Environment.CurrentDirectory, "Data", "data.unity3d");
            if (File.Exists(defaultData))
                SetBundlePath(defaultData);
        }
    }

    private PodPanel BuildEmptyPod()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Padding = new Padding(24, 24, 24, 24),
            BackColor = Theme.PodBg,
        };

        var title = new Label
        {
            Text = "No bundle loaded yet",
            Font = Theme.TitleFont,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 6),
        };
        var body = new Label
        {
            Text = "Choose a Unity bundle (data.unity3d) above — or drop it anywhere onto this window — and click Load Bundle.",
            Font = Theme.UiFont,
            ForeColor = Theme.TextSecondary,
            AutoSize = true,
            MaximumSize = new Size(680, 0),
            Margin = new Padding(0, 0, 0, 12),
        };

        panel.Controls.Add(title);
        panel.Controls.Add(body);
        panel.Controls.Add(_recentBundlesPanel);
        RefreshRecentBundles();
        return new PodPanel("Getting started", panel);
    }

    private void RefreshRecentBundles()
    {
        _recentBundlesPanel.Controls.Clear();
        var recents = Theme.RecentBundles;
        if (recents.Count == 0) return;

        var header = new Label
        {
            Text = "Recent bundles",
            Font = Theme.UiBold,
            ForeColor = Theme.PodTitle,
            AutoSize = true,
            Margin = new Padding(0, 2, 0, 6),
        };
        _recentBundlesPanel.Controls.Add(header);

        foreach (var path in recents)
        {
            string captured = path;
            var link = new LinkLabel
            {
                Text = $"{Path.GetFileName(path)}  —  {Path.GetDirectoryName(path)}",
                AutoSize = true,
                Font = Theme.UiFont,
                LinkColor = Theme.Accent,
                ActiveLinkColor = Theme.AccentHover,
                VisitedLinkColor = Theme.Accent,
                LinkBehavior = LinkBehavior.HoverUnderline,
                Margin = new Padding(0, 0, 0, 4),
            };
            link.LinkClicked += async (_, _) =>
            {
                SetBundlePath(captured);
                await LoadBundleAsync();
            };
            _toolTip.SetToolTip(link, captured);
            _recentBundlesPanel.Controls.Add(link);
        }
    }

    private void BuildNoSpritesOverlay()
    {
        var stack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Theme.PodBg,
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        stack.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        var msg = new Label
        {
            Text = "This texture has no linked Sprite assets.",
            Font = Theme.UiFont,
            ForeColor = Theme.TextSecondary,
            AutoSize = true,
            Anchor = AnchorStyles.None,
            Margin = new Padding(0, 0, 0, 12),
        };
        _noSpritesEditBtn.Anchor = AnchorStyles.None;
        _noSpritesEditBtn.Margin = Padding.Empty;
        stack.Controls.Add(msg, 0, 1);
        stack.Controls.Add(_noSpritesEditBtn, 0, 2);
        _noSpritesOverlay.Controls.Add(stack);
    }

    private Control BuildTexturesFooter()
    {
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.PodHeaderBg,
            Margin = Padding.Empty,
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _texturesFooterHint = new Label
        {
            Text = "Double-click a texture to edit its sheet.",
            ForeColor = Theme.TextSecondary,
            Font = Theme.UiSmall,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 6, 8, 0),
        };
        _showAllSpritesBtn.Margin = Padding.Empty;
        footer.Controls.Add(_texturesFooterHint, 0, 0);
        footer.Controls.Add(_showAllSpritesBtn, 1, 0);
        return footer;
    }

    private Control BuildPreviewFooter()
    {
        _previewHintLabel = new Label
        {
            Text = "Wheel zoom · Drag pan · Double-click preview to reset · Click a rectangle to select its sprite",
            ForeColor = Theme.TextSecondary,
            Font = Theme.UiSmall,
            AutoSize = false,
            AutoEllipsis = true,
            Dock = DockStyle.Fill,
            Height = 20,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty,
        };
        return _previewHintLabel;
    }

    private Control BuildSpritesFooter()
    {
        var footer = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 4,
            RowCount = 1,
            BackColor = Theme.PodHeaderBg,
            Margin = Padding.Empty,
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _spritesHintLabel = new Label
        {
            Text = "Double-click a sprite to edit data.",
            ForeColor = Theme.TextSecondary,
            Font = Theme.UiSmall,
            AutoSize = false,
            AutoEllipsis = true,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 0, 10, 0),
        };
        _exportPngBtn.Margin = new Padding(0, 0, 8, 0);
        _editTextureBtn.Margin = new Padding(0, 0, 8, 0);
        _editDataBtn.Margin = Padding.Empty;

        footer.Controls.Add(_spritesHintLabel, 0, 0);
        footer.Controls.Add(_exportPngBtn, 1, 0);
        footer.Controls.Add(_editTextureBtn, 2, 0);
        footer.Controls.Add(_editDataBtn, 3, 0);
        return footer;
    }

    private void BuildPatchMenu()
    {
        _applyPackItem.Enabled = false;
        _exportPackItem.Enabled = false;
        _exportChairItem.Enabled = false;
        _patchMenu.Items.AddRange(new ToolStripItem[]
        {
            _applyPackItem,
            new ToolStripSeparator(),
            _exportPackItem,
            _exportChairItem,
        });
    }

    private void BuildLayout()
    {
        // Search frame (2px orange border drawn cleanly inside reserved Padding)
        _searchFrame.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Accent, 2f);
            e.Graphics.DrawRectangle(pen, 1f, 1f, _searchFrame.Width - 2f, _searchFrame.Height - 2f);
        };
        void CenterSearchText()
        {
            int tbH = _searchBox.PreferredHeight;
            _searchBox.SetBounds(
                _searchBoxHost.Padding.Left,
                Math.Max(0, (_searchBoxHost.ClientSize.Height - tbH) / 2),
                Math.Max(20, _searchBoxHost.ClientSize.Width - _searchBoxHost.Padding.Horizontal),
                tbH);
        }
        _searchBoxHost.Controls.Add(_searchBox);
        _searchBoxHost.Resize += (_, _) => CenterSearchText();
        _searchBox.FontChanged += (_, _) => CenterSearchText();

        var searchInner = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Padding = Padding.Empty,
            Margin = Padding.Empty,
            BackColor = Theme.InputBg,
        };
        searchInner.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchInner.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        searchInner.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _searchBoxHost.Margin = Padding.Empty;
        _searchEqualsBtn.Dock = DockStyle.Fill;
        _searchEqualsBtn.Margin = Padding.Empty;
        searchInner.Controls.Add(_searchBoxHost, 0, 0);
        searchInner.Controls.Add(_searchEqualsBtn, 1, 0);
        _searchFrame.Controls.Add(searchInner);

        // Landing bundle card border
        _landingBundleCard.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.PodBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, _landingBundleCard.Width - 1, _landingBundleCard.Height - 1);
        };

        // Compact top bar (after bundle loads)
        _compactTopHost.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.PodBorder);
            e.Graphics.DrawLine(pen, 0, _compactTopHost.Height - 1, _compactTopHost.Width, _compactTopHost.Height - 1);
        };

        _compactRow1.ColumnCount = 5;
        _compactRow1.RowCount = 1;
        _compactRow1.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // wordmark
        _compactRow1.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); // search
        _compactRow1.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // tight chip
        _compactRow1.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // mod chip
        _compactRow1.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // theme selector
        _compactRow1.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _compactRow2.ColumnCount = 5;
        _compactRow2.RowCount = 1;
        _compactRow2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // "Bundle"
        _compactRow2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); // path frame
        _compactRow2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Browse
        _compactRow2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Load
        _compactRow2.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));     // Patch packs
        _compactRow2.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _compactTopHost.Controls.Add(_compactRow2);
        _compactTopHost.Controls.Add(_compactRow1);

        // 3-pane workspace (defer PanelMinSize until resized to avoid SplitContainer startup exception)
        _texturesPod.Dock = DockStyle.Fill;
        _texturesPod.Margin = Padding.Empty;
        _previewPod.Dock = DockStyle.Fill;
        _previewPod.Margin = Padding.Empty;
        _spritesPod.Dock = DockStyle.Fill;
        _spritesPod.Margin = Padding.Empty;

        _mainSplit.Panel1.Controls.Add(_texturesPod);
        _rightSplit.Panel1.Controls.Add(_previewPod);
        _rightSplit.Panel2.Controls.Add(_spritesPod);
        _mainSplit.Panel2.Controls.Add(_rightSplit);
        _workspaceHost.Controls.Add(_mainSplit);

        // Activity log host
        _logPod.Dock = DockStyle.Fill;
        _logPod.Margin = Padding.Empty;
        _logHost.Controls.Add(_logPod);

        // Fixed bottom bar
        _bottomBar.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.PodBorder);
            e.Graphics.DrawLine(pen, 0, 0, _bottomBar.Width, 0);
        };
        _bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _bottomLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _bottomLayout.Controls.Add(_statusLabel, 0, 0);
        _bottomLayout.Controls.Add(_pendingLabel, 1, 0);
        _saveBtn.Margin = new Padding(0, 2, 0, 2);
        _bottomLayout.Controls.Add(_saveBtn, 2, 0);
        _bottomBar.Controls.Add(_bottomLayout);

        // Landing column
        _landingColumn.Controls.Add(_emptyPod);
        _landingHost.Controls.Add(_landingColumn);
        _landingHost.Resize += (_, _) => LayoutLanding();
        Load += (_, _) =>
        {
            if (!_isLoadedMode) LayoutLanding();
        };
        Shown += (_, _) =>
        {
            if (!_isLoadedMode) LayoutLanding();
        };

        Controls.Add(_workspaceHost);
        Controls.Add(_landingHost);
        Controls.Add(_compactTopHost);
        Controls.Add(_logHost);
        Controls.Add(_bottomBar);
    }

    private void SetModeLoaded(bool loaded)
    {
        _isLoadedMode = loaded;
        SuspendLayout();

        // Clear transient hosts before reparenting shared controls
        _compactRow1.Controls.Clear();
        _compactRow2.Controls.Clear();
        _landingBundleCard.Controls.Clear();
        _landingChipsRow.Controls.Clear();

        if (!loaded)
        {
            _compactTopHost.Visible = false;
            _workspaceHost.Visible = false;
            _landingHost.Visible = true;
            _logHost.Visible = false;

            _wordmarkLabel.Font = Theme.WordmarkFont;
            _wordmarkLabel.Margin = Padding.Empty;
            _subtitleLabel.Visible = true;
            _searchBox.Font = Theme.SearchFont;
            _searchFrame.Height = 46;
            _searchFrame.Dock = DockStyle.None;
            _searchFrame.Margin = Padding.Empty;
            _tightOnlyChip.Margin = new Padding(0, 0, 8, 0);
            _modifiedOnlyChip.Margin = Padding.Empty;

            _landingChipsRow.Controls.Add(_tightOnlyChip);
            _landingChipsRow.Controls.Add(_modifiedOnlyChip);

            var bundleRow = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 5,
                RowCount = 1,
                BackColor = Theme.PodBg,
                Padding = new Padding(12, 9, 12, 9),
                Margin = Padding.Empty,
            };
            bundleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bundleRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bundleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bundleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bundleRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bundleRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            AttachBundleControls(bundleRow);
            _landingBundleCard.Controls.Add(bundleRow);

            _landingColumn.Controls.Add(_themeSelector);
            _landingColumn.Controls.Add(_wordmarkLabel);
            _landingColumn.Controls.Add(_subtitleLabel);
            _landingColumn.Controls.Add(_searchFrame);
            _landingColumn.Controls.Add(_landingChipsRow);
            _landingColumn.Controls.Add(_landingBundleCard);

            LayoutLanding();
        }
        else
        {
            _landingHost.Visible = false;
            _compactTopHost.Visible = true;
            _workspaceHost.Visible = true;
            _logHost.Visible = true;

            _wordmarkLabel.Font = Theme.TitleFont;
            _wordmarkLabel.Anchor = AnchorStyles.Left;
            _wordmarkLabel.Margin = new Padding(0, 0, 14, 0);
            _subtitleLabel.Visible = false;

            _searchBox.Font = Theme.UiFont;
            _searchFrame.Height = 36;
            _searchFrame.Dock = DockStyle.Fill;
            _searchFrame.Margin = new Padding(0, 4, 10, 4);

            _tightOnlyChip.Anchor = AnchorStyles.Left;
            _tightOnlyChip.Margin = new Padding(0, 0, 6, 0);
            _modifiedOnlyChip.Anchor = AnchorStyles.Left;
            _modifiedOnlyChip.Margin = new Padding(0, 0, 12, 0);

            _themeSelector.Anchor = AnchorStyles.Right;
            _themeSelector.Margin = Padding.Empty;

            _compactRow1.Controls.Add(_wordmarkLabel, 0, 0);
            _compactRow1.Controls.Add(_searchFrame, 1, 0);
            _compactRow1.Controls.Add(_tightOnlyChip, 2, 0);
            _compactRow1.Controls.Add(_modifiedOnlyChip, 3, 0);
            _compactRow1.Controls.Add(_themeSelector, 4, 0);

            AttachBundleControls(_compactRow2);
            UpdateLogHostHeight();
            RestoreSplitPositions();
        }

        ResumeLayout(true);
    }

    private void AttachBundleControls(TableLayoutPanel target)
    {
        _bundleLbl.Margin = new Padding(0, 0, 10, 0);
        _bundlePathFrame.Dock = DockStyle.Fill;
        _bundlePathFrame.Margin = new Padding(0, 0, 8, 0);
        _browseBtn.Anchor = AnchorStyles.Left;
        _loadBtn.Anchor = AnchorStyles.Left;
        _patchMenuBtn.Anchor = AnchorStyles.Left;
        _browseBtn.Margin = new Padding(0, 0, 8, 0);
        _loadBtn.Margin = new Padding(0, 0, 8, 0);
        _patchMenuBtn.Margin = Padding.Empty;

        target.Controls.Add(_bundleLbl, 0, 0);
        target.Controls.Add(_bundlePathFrame, 1, 0);
        target.Controls.Add(_browseBtn, 2, 0);
        target.Controls.Add(_loadBtn, 3, 0);
        target.Controls.Add(_patchMenuBtn, 4, 0);
    }

    private void LayoutLanding()
    {
        if (_isLoadedMode) return;

        int available = Math.Max(480, _landingHost.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 8);
        int colWidth = Math.Min(MaxLandingWidth, available);
        int colX = Math.Max(0, (_landingHost.ClientSize.Width - colWidth) / 2);

        _landingColumn.SuspendLayout();
        _landingColumn.Left = colX;
        _landingColumn.Top = 0;
        _landingColumn.Width = colWidth;

        int innerWidth = Math.Max(360, colWidth - _landingColumn.Padding.Horizontal);
        int y = _landingColumn.Padding.Top;

        _themeSelector.Location = new Point(_landingColumn.Padding.Left + innerWidth - _themeSelector.Width, y + 4);
        _wordmarkLabel.Location = new Point(_landingColumn.Padding.Left + (innerWidth - _wordmarkLabel.PreferredWidth) / 2, y);
        y += _wordmarkLabel.PreferredHeight + 4;

        _subtitleLabel.Location = new Point(_landingColumn.Padding.Left + Math.Max(0, (innerWidth - _subtitleLabel.PreferredWidth) / 2), y);
        y += _subtitleLabel.PreferredHeight + 20;

        int searchW = Math.Min(720, innerWidth);
        _searchFrame.SetBounds(_landingColumn.Padding.Left + (innerWidth - searchW) / 2, y, searchW, 46);
        y += _searchFrame.Height + 10;

        var chipsSize = _landingChipsRow.GetPreferredSize(new Size(innerWidth, 0));
        _landingChipsRow.SetBounds(_landingColumn.Padding.Left + Math.Max(0, (innerWidth - chipsSize.Width) / 2), y, chipsSize.Width, chipsSize.Height);
        y += chipsSize.Height + 18;

        _landingBundleCard.SetBounds(_landingColumn.Padding.Left, y, innerWidth, 52);
        y += _landingBundleCard.Height + 16;

        _emptyPod.Width = innerWidth;
        int eh = _emptyPod.MeasureDesiredHeight();
        _emptyPod.SetBounds(_landingColumn.Padding.Left, y, innerWidth, eh);
        y += eh + _landingColumn.Padding.Bottom;

        _landingColumn.Height = y;
        _landingColumn.ResumeLayout();
    }

    private void UpdateLogHostHeight()
    {
        int headerH = Math.Max(40, _logPod.MeasureDesiredHeight());
        _logHost.Height = headerH + _logHost.Padding.Vertical;
    }

    private void RestoreSplitPositions()
    {
        if (_mainSplit.Width < 700 || _rightSplit.Height < 380)
            return;

        _restoringSplits = true;
        try
        {
            const int mainP1Min = 260;
            const int mainP2Min = 420;
            _mainSplit.Panel1MinSize = 25;
            _mainSplit.Panel2MinSize = 25;
            int leftMax = _mainSplit.Width - mainP2Min - _mainSplit.SplitterWidth;
            int leftDist = Math.Clamp((int)Math.Round(_mainSplit.Width * Theme.LeftSplitRatio), mainP1Min, Math.Max(mainP1Min, leftMax));
            _mainSplit.SplitterDistance = leftDist;
            _mainSplit.Panel1MinSize = mainP1Min;
            _mainSplit.Panel2MinSize = mainP2Min;

            const int rightP1Min = 180;
            const int rightP2Min = 180;
            _rightSplit.Panel1MinSize = 25;
            _rightSplit.Panel2MinSize = 25;
            int topMax = _rightSplit.Height - rightP2Min - _rightSplit.SplitterWidth;
            int topDist = Math.Clamp((int)Math.Round(_rightSplit.Height * Theme.RightSplitRatio), rightP1Min, Math.Max(rightP1Min, topMax));
            _rightSplit.SplitterDistance = topDist;
            _rightSplit.Panel1MinSize = rightP1Min;
            _rightSplit.Panel2MinSize = rightP2Min;

            _splitsInitialized = true;
        }
        finally
        {
            _restoringSplits = false;
        }
    }

    private void SaveCurrentSplitPositions()
    {
        if (_restoringSplits || !_splitsInitialized || !_workspaceHost.Visible)
            return;
        if (_mainSplit.Width < 400 || _rightSplit.Height < 240)
            return;

        double leftRatio = (double)_mainSplit.SplitterDistance / _mainSplit.Width;
        double rightRatio = (double)_rightSplit.SplitterDistance / _rightSplit.Height;
        Theme.SaveSplitRatios(leftRatio, rightRatio);
    }

    private void SetBundlePath(string fullPath)
    {
        _fullBundlePath = fullPath;
        _bundlePathBox.Text = FormatShortPath(fullPath);
        _toolTip.SetToolTip(_bundlePathBox, fullPath);
        _toolTip.SetToolTip(_bundlePathFrame, fullPath);
    }

    private static string FormatShortPath(string fullPath)
    {
        if (string.IsNullOrWhiteSpace(fullPath)) return "";
        try
        {
            var fileName = Path.GetFileName(fullPath);
            var parent = Path.GetFileName(Path.GetDirectoryName(fullPath) ?? "");
            return string.IsNullOrEmpty(parent) ? fileName : $"{parent}\\{fileName}";
        }
        catch
        {
            return fullPath;
        }
    }

    private void ConfigureTextureGrid()
    {
        _textureGrid.VirtualMode = true;
        _textureGrid.AllowUserToAddRows = false;
        _textureGrid.AllowUserToDeleteRows = false;
        _textureGrid.AllowUserToResizeRows = false;
        _textureGrid.AllowUserToResizeColumns = true;
        _textureGrid.ReadOnly = true;
        _textureGrid.MultiSelect = false;
        _textureGrid.RowHeadersVisible = false;
        _textureGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _textureGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _textureGrid.RowTemplate.Height = TextureRowHeight;

        _textureGrid.Columns.Add(new DataGridViewImageColumn
        {
            Name = "Thumb",
            HeaderText = "",
            Width = 52,
            MinimumWidth = 52,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            ImageLayout = DataGridViewImageCellLayout.Zoom,
        });
        _textureGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Texture Name", FillWeight = 70, MinimumWidth = 180, SortMode = DataGridViewColumnSortMode.Programmatic });
        _textureGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Size", HeaderText = "Dimensions", FillWeight = 18, MinimumWidth = 90, SortMode = DataGridViewColumnSortMode.Programmatic });
        _textureGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Sprites", HeaderText = "Sprites", FillWeight = 12, MinimumWidth = 60, SortMode = DataGridViewColumnSortMode.Programmatic });

        _textureGrid.ColumnHeaderMouseClick += (_, e) =>
        {
            var colName = _textureGrid.Columns[e.ColumnIndex].Name;
            if (colName == "Thumb") return;
            if (string.Equals(_textureSortColumn, colName, StringComparison.Ordinal))
                _textureSortAscending = !_textureSortAscending;
            else
            {
                _textureSortColumn = colName;
                _textureSortAscending = true;
            }
            foreach (DataGridViewColumn col in _textureGrid.Columns)
                col.HeaderCell.SortGlyphDirection = col.Name == _textureSortColumn
                    ? (_textureSortAscending ? SortOrder.Ascending : SortOrder.Descending)
                    : SortOrder.None;
            PopulateTextures();
        };

        _textureTiles.ItemProvider = idx =>
        {
            if (_session == null || idx < 0 || idx >= _visibleTextures.Count)
                return new TileItemData("", null, false);
            var tex = _visibleTextures[idx];
            return new TileItemData(tex.Name, _thumbCache.GetOrRequest(tex.PathId), _session.IsTexturePending(tex.PathId));
        };

        _textureGrid.CellValueNeeded += (_, e) =>
        {
            if (_session == null || e.RowIndex < 0 || e.RowIndex >= _visibleTextures.Count) return;
            var tex = _visibleTextures[e.RowIndex];
            int count = _spritesByTexture.TryGetValue(tex.PathId, out var list) ? list.Count : 0;

            e.Value = e.ColumnIndex switch
            {
                0 => _thumbCache.GetOrRequest(tex.PathId) ?? GetThumbPlaceholder(),
                1 => tex.Name,
                2 => $"{tex.Width} × {tex.Height}",
                3 => count.ToString("N0"),
                _ => null,
            };
        };

        // Draw an orange "Modified" badge directly in the Texture Name column when changed (no Status column)
        _textureGrid.CellPainting += (_, e) =>
        {
            if (_session == null || e.RowIndex < 0 || e.ColumnIndex != 1 || e.RowIndex >= _visibleTextures.Count)
                return;

            var tex = _visibleTextures[e.RowIndex];
            if (!_session.IsTexturePending(tex.PathId))
                return;

            e.PaintBackground(e.CellBounds, (e.State & DataGridViewElementStates.Selected) != 0);

            const string badge = "Modified";
            var badgeSize = TextRenderer.MeasureText(badge, Theme.UiSmall);
            int bw = badgeSize.Width + 10;
            int bh = badgeSize.Height + 2;
            int bx = e.CellBounds.Right - bw - 8;
            int by = e.CellBounds.Top + (e.CellBounds.Height - bh) / 2;

            var textRect = new Rectangle(e.CellBounds.Left + 8, e.CellBounds.Top, Math.Max(20, bx - e.CellBounds.Left - 14), e.CellBounds.Height);
            TextRenderer.DrawText(
                e.Graphics!,
                tex.Name,
                Theme.UiFont,
                textRect,
                Theme.TextPrimary,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

            var badgeRect = new Rectangle(bx, by, bw, bh);
            using (var bg = new SolidBrush(Theme.Accent))
                e.Graphics!.FillRectangle(bg, badgeRect);
            TextRenderer.DrawText(
                e.Graphics!,
                badge,
                Theme.UiSmall,
                badgeRect,
                Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            e.Handled = true;
        };
    }

    private void ConfigureSpriteGrid()
    {
        _spriteGrid.VirtualMode = true;
        _spriteGrid.AllowUserToAddRows = false;
        _spriteGrid.AllowUserToDeleteRows = false;
        _spriteGrid.AllowUserToResizeRows = false;
        _spriteGrid.AllowUserToResizeColumns = true;
        _spriteGrid.ReadOnly = true;
        _spriteGrid.MultiSelect = false;
        _spriteGrid.RowHeadersVisible = false;
        _spriteGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _spriteGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _spriteGrid.RowTemplate.Height = TextureRowHeight;

        _spriteGrid.Columns.Add(new DataGridViewImageColumn
        {
            Name = "Thumb",
            HeaderText = "",
            Width = 52,
            MinimumWidth = 52,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            ImageLayout = DataGridViewImageCellLayout.Zoom,
        });
        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Sprite Name", FillWeight = 28, MinimumWidth = 140, SortMode = DataGridViewColumnSortMode.Programmatic });
        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Texture", HeaderText = "Texture2D", FillWeight = 22, MinimumWidth = 120, SortMode = DataGridViewColumnSortMode.Programmatic });
        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Rect", HeaderText = "Texture Rect", FillWeight = 18, MinimumWidth = 130, SortMode = DataGridViewColumnSortMode.Programmatic });
        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Mesh", HeaderText = "Mesh", FillWeight = 10, MinimumWidth = 76, SortMode = DataGridViewColumnSortMode.Programmatic });
        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 14, MinimumWidth = 104, SortMode = DataGridViewColumnSortMode.Programmatic });

        _spriteGrid.CellValueNeeded += (_, e) =>
        {
            if (_session == null || e.RowIndex < 0 || e.RowIndex >= _visibleSprites.Count) return;
            var s = _visibleSprites[e.RowIndex];
            e.Value = e.ColumnIndex switch
            {
                0 => _thumbCache.GetOrRequestSprite(s.PathId, s.TextureId, new RectangleF(s.RectX, s.RectY, s.RectW, s.RectH)) ?? GetThumbPlaceholder(),
                1 => s.Name,
                2 => s.TextureName,
                3 => s.RectDisplay,
                4 => s.MeshDisplay,
                5 => GetSpriteStatus(s),
                _ => null,
            };
        };

        _spriteTiles.ItemProvider = idx =>
        {
            if (_session == null || idx < 0 || idx >= _visibleSprites.Count)
                return new TileItemData("", null, false);
            var s = _visibleSprites[idx];
            bool isMod = _session.IsTexturePending(s.TextureId) || _session.IsSpriteFixPending(s.PathId);
            var thumb = _thumbCache.GetOrRequestSprite(s.PathId, s.TextureId, new RectangleF(s.RectX, s.RectY, s.RectW, s.RectH));
            return new TileItemData(s.Name, thumb, isMod);
        };

        _spriteGrid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 5) return;
            var status = e.Value?.ToString() ?? "";
            if (status.StartsWith("Pending", StringComparison.Ordinal) || status == "Texture Edited")
            {
                e.CellStyle!.ForeColor = Theme.Accent;
                e.CellStyle.Font = Theme.UiBold;
            }
            else if (status == "Tight Mesh")
            {
                e.CellStyle!.ForeColor = Theme.PodTitle;
            }
        };

        _spriteGrid.ColumnHeaderMouseClick += (_, e) =>
        {
            var colName = _spriteGrid.Columns[e.ColumnIndex].Name;
            if (string.Equals(_spriteSortColumn, colName, StringComparison.Ordinal))
                _spriteSortAscending = !_spriteSortAscending;
            else
            {
                _spriteSortColumn = colName;
                _spriteSortAscending = true;
            }

            foreach (DataGridViewColumn col in _spriteGrid.Columns)
                col.HeaderCell.SortGlyphDirection = col.Name == _spriteSortColumn
                    ? (_spriteSortAscending ? SortOrder.Ascending : SortOrder.Descending)
                    : SortOrder.None;

            RefreshSpriteGrid(clearSelection: false);
        };
    }

    private string GetSpriteStatus(SpriteEntry s)
    {
        if (_session == null) return "";
        if (_session.IsSpriteFixPending(s.PathId)) return "Pending (4v/6i)";
        if (_session.IsTexturePending(s.TextureId)) return "Texture Edited";
        return s.IsRectangleMesh ? "Rect (4v/6i)" : "Tight Mesh";
    }

    private Bitmap GetThumbPlaceholder()
    {
        if (_thumbPlaceholder != null) return _thumbPlaceholder;
        _thumbPlaceholder = new Bitmap(36, 36);
        using var g = Graphics.FromImage(_thumbPlaceholder);
        g.Clear(Theme.CheckerLight);
        using var brush = new SolidBrush(Theme.CheckerDark);
        g.FillRectangle(brush, 0, 0, 18, 18);
        g.FillRectangle(brush, 18, 18, 18, 18);
        using var pen = new Pen(Theme.PodBorder);
        g.DrawRectangle(pen, 0, 0, 35, 35);
        return _thumbPlaceholder;
    }

    private void WireEvents()
    {
        _browseBtn.Click += (_, _) => BrowseForBundle();
        _bundlePathBox.Click += (_, _) => BrowseForBundle();
        _loadBtn.Click += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(_fullBundlePath) || !File.Exists(_fullBundlePath))
                BrowseForBundle();
            if (!string.IsNullOrWhiteSpace(_fullBundlePath) && File.Exists(_fullBundlePath))
                await LoadBundleAsync();
        };
        _noSpritesEditBtn.Click += (_, _) => OpenTextureEditor();

        DragEnter += (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0 &&
                (string.Equals(Path.GetExtension(files[0]), ".unity3d", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(Path.GetFileName(files[0]), "data.unity3d", StringComparison.OrdinalIgnoreCase)))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        };
        DragDrop += async (_, e) =>
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0 && File.Exists(files[0]))
            {
                SetBundlePath(files[0]);
                await LoadBundleAsync();
            }
        };

        _patchMenuBtn.Click += (_, _) =>
        {
            UpdateActionButtons();
            _patchMenu.Show(_patchMenuBtn, new Point(0, _patchMenuBtn.Height));
        };
        _applyPackItem.Click += (_, _) => ImportPatchPack();
        _exportPackItem.Click += (_, _) => ExportPatchPack();
        _exportChairItem.Click += (_, _) => ExportChairPack();

        _searchDebounce.Tick += (_, _) =>
        {
            _searchDebounce.Stop();
            ApplyFilters();
        };
        _searchBox.TextChanged += (_, _) =>
        {
            _searchDebounce.Stop();
            _searchDebounce.Start();
        };
        _searchBox.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                _searchDebounce.Stop();
                ApplyFilters();
                e.SuppressKeyPress = true;
            }
        };
        _searchEqualsBtn.Click += (_, _) =>
        {
            _searchDebounce.Stop();
            ApplyFilters();
        };

        _tightOnlyChip.CheckedChanged += (_, _) =>
        {
            RefreshSpriteGrid(clearSelection: false);
            UpdateTexturesHeader();
        };
        _modifiedOnlyChip.CheckedChanged += (_, _) => ApplyFilters();

        _showAllSpritesBtn.Click += (_, _) => ShowAllSprites();

        _textureGrid.SelectionChanged += (_, _) =>
        {
            if (_syncingSelection || _session == null) return;
            var rowIdx = _textureGrid.CurrentRow?.Index ?? -1;
            if (rowIdx < 0 || rowIdx >= _visibleTextures.Count || _textureGrid.SelectedRows.Count == 0)
                return;

            _selectedTextureId = _visibleTextures[rowIdx].PathId;
            RefreshSpriteGrid(clearSelection: true);
            UpdatePreviewForCurrentSelection();
            UpdateActionButtons();
        };
        _textureGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) OpenTextureEditor();
        };

        _textureTiles.SelectedIndexChanged += (_, _) =>
        {
            if (_syncingSelection || _session == null) return;
            int idx = _textureTiles.SelectedIndex;
            if (idx < 0 || idx >= _visibleTextures.Count) return;

            _selectedTextureId = _visibleTextures[idx].PathId;
            _selectedSpriteId = null;
            SyncGridSelection(_textureGrid, idx, scrollIntoView: false);
            RefreshSpriteGrid(clearSelection: true);
            UpdatePreviewForCurrentSelection();
            UpdateActionButtons();
        };
        _textureTiles.ItemActivated += (_, idx) =>
        {
            if (idx >= 0 && idx < _visibleTextures.Count) OpenTextureEditor();
        };

        _textureViewStrip.ViewModeChanged += (_, _) =>
        {
            Theme.SaveTextureView(_textureViewStrip.IsGrid, _textureViewStrip.TileSize);
            ApplyViewModeVisibility(scrollToSelection: true);
        };
        _textureViewStrip.TileSizeChanged += (_, _) =>
        {
            _textureTiles.TileSize = _textureViewStrip.TileSize;
            Theme.SaveTextureView(_textureViewStrip.IsGrid, _textureViewStrip.TileSize);
        };

        _spriteGrid.SelectionChanged += (_, _) =>
        {
            if (_syncingSelection) return;
            var rowIdx = _spriteGrid.CurrentRow?.Index ?? -1;
            if (_spriteGrid.SelectedRows.Count == 0 || rowIdx < 0 || rowIdx >= _visibleSprites.Count)
            {
                _selectedSpriteId = null;
                if (!_selectedTextureId.HasValue) ClearPreview();
                else _previewControl.SetSelectedSprite(null);
                UpdateActionButtons();
                return;
            }
            var spr = _visibleSprites[rowIdx];
            _selectedSpriteId = spr.PathId;
            _syncingSelection = true;
            try { _spriteTiles.SelectedIndex = rowIdx; }
            finally { _syncingSelection = false; }

            if (_previewTextureId != spr.TextureId)
                _ = LoadPreviewAsync(spr.TextureId, spr.PathId);
            else
                _previewControl.SetSelectedSprite(spr.PathId, scrollIntoView: true);
            UpdateActionButtons();
        };
        _spriteGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) OpenSpriteEditor();
        };

        _spriteTiles.SelectedIndexChanged += (_, _) =>
        {
            if (_syncingSelection) return;
            int idx = _spriteTiles.SelectedIndex;
            if (idx < 0 || idx >= _visibleSprites.Count)
            {
                _selectedSpriteId = null;
                if (!_selectedTextureId.HasValue) ClearPreview();
                else _previewControl.SetSelectedSprite(null);
                UpdateActionButtons();
                return;
            }
            var spr = _visibleSprites[idx];
            _selectedSpriteId = spr.PathId;
            SyncGridSelection(_spriteGrid, idx, scrollIntoView: false);
            if (_previewTextureId != spr.TextureId)
                _ = LoadPreviewAsync(spr.TextureId, spr.PathId);
            else
                _previewControl.SetSelectedSprite(spr.PathId, scrollIntoView: true);
            UpdateActionButtons();
        };
        _spriteTiles.ItemActivated += (_, idx) =>
        {
            if (idx >= 0 && idx < _visibleSprites.Count) OpenSpriteEditor();
        };

        _spriteViewStrip.ViewModeChanged += (_, _) =>
        {
            Theme.SaveSpriteView(_spriteViewStrip.IsGrid, _spriteViewStrip.TileSize);
            ApplyViewModeVisibility(scrollToSelection: true);
        };
        _spriteViewStrip.TileSizeChanged += (_, _) =>
        {
            _spriteTiles.TileSize = _spriteViewStrip.TileSize;
            Theme.SaveSpriteView(_spriteViewStrip.IsGrid, _spriteViewStrip.TileSize);
        };

        _previewControl.SpriteClicked += (_, spriteId) => SelectSpriteRow(spriteId);

        _exportPngBtn.Click += (_, _) => ExportSelectedPng();
        _editTextureBtn.Click += (_, _) => OpenTextureEditor();
        _editDataBtn.Click += (_, _) =>
        {
            if (GetSelectedSprite() != null) OpenSpriteEditor();
            else OpenTextureEditor();
        };
        _saveBtn.Click += async (_, _) => await SaveBundleAsync();

        _logPod.CollapsedChanged += (_, _) => UpdateLogHostHeight();
        _mainSplit.SplitterMoved += (_, _) => SaveCurrentSplitPositions();
        _rightSplit.SplitterMoved += (_, _) => SaveCurrentSplitPositions();
        _workspaceHost.SizeChanged += (_, _) =>
        {
            if (!_splitsInitialized && _workspaceHost.Visible)
                RestoreSplitPositions();
        };

        _thumbCache.ThumbnailReady += (isSprite, pathId) =>
        {
            if (IsDisposed || !IsHandleCreated) return;
            BeginInvoke(() =>
            {
                if (IsDisposed) return;
                if (isSprite)
                {
                    for (int i = 0; i < _visibleSprites.Count; i++)
                    {
                        if (_visibleSprites[i].PathId == pathId)
                        {
                            if (_spriteGrid.Visible) _spriteGrid.InvalidateRow(i);
                            if (_spriteTiles.Visible) _spriteTiles.InvalidateItem(i);
                            break;
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < _visibleTextures.Count; i++)
                    {
                        if (_visibleTextures[i].PathId == pathId)
                        {
                            if (_textureGrid.Visible) _textureGrid.InvalidateRow(i);
                            if (_textureTiles.Visible) _textureTiles.InvalidateItem(i);
                            break;
                        }
                    }
                }
            });
        };

        KeyDown += (_, e) =>
        {
            if (e.Control && e.KeyCode == Keys.F)
            {
                _searchBox.Focus();
                _searchBox.SelectAll();
                e.SuppressKeyPress = true;
            }
            else if (e.Control && e.KeyCode == Keys.S)
            {
                if (_saveBtn.Enabled)
                    _ = SaveBundleAsync();
                e.SuppressKeyPress = true;
            }
        };

        FormClosing += (_, e) =>
        {
            if (_session?.HasPendingChanges == true)
            {
                var res = MessageBox.Show(
                    this,
                    "You have unsaved texture/sprite changes. Discard and exit?",
                    "Unsaved Changes",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);
                if (res != DialogResult.Yes)
                    e.Cancel = true;
            }
        };
    }

    private void BrowseForBundle()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Select Unity Bundle (data.unity3d)",
            Filter = "Unity Bundle (*.unity3d)|*.unity3d|All Files (*.*)|*.*",
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            SetBundlePath(dlg.FileName);
    }

    private async Task LoadBundleAsync()
    {
        var path = _fullBundlePath.Trim();
        if (string.IsNullOrEmpty(path)) return;

        SetBusy(true, "Loading bundle...");
        try
        {
            _previewCts?.Cancel();
            _thumbCache.AttachSession(null);
            _session?.Dispose();
            _session = null;
            _selectedTextureId = null;
            _previewTextureId = null;

            var progress = new Progress<string>(msg => _statusLabel.Text = msg);
            _session = await Task.Run(() => BundleSession.Open(path, "resources.assets", progress));
            _spritesByTexture = _session.Sprites
                .GroupBy(s => s.TextureId)
                .ToDictionary(g => g.Key, g => g.ToList());

            _thumbCache.AttachSession(_session);
            Theme.AddRecentBundle(path);
            RefreshRecentBundles();
            SetModeLoaded(true);
            ApplyFilters();

            AppendLog($"Loaded {Path.GetFileName(path)} (Unity {_session.UnityVersion}): {_session.Textures.Count:N0} textures, {_session.Sprites.Count:N0} sprites.");
            _statusLabel.Text = $"Loaded {_session.Textures.Count:N0} textures, {_session.Sprites.Count:N0} sprites.";
        }
        catch (Exception ex)
        {
            AppendLog($"ERROR: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Failed to load bundle", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _statusLabel.Text = "Load failed.";
            SetModeLoaded(false);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void ApplyViewModeVisibility(bool scrollToSelection)
    {
        bool texGrid = _textureViewStrip.IsGrid;
        _textureGrid.Visible = !texGrid;
        _textureTiles.Visible = texGrid;

        bool sprGrid = _spriteViewStrip.IsGrid;
        bool showEmptySprites = _session != null && _selectedTextureId.HasValue && _visibleSprites.Count == 0
            && string.IsNullOrEmpty(_searchBox.Text.Trim()) && !_tightOnlyChip.Checked && !_modifiedOnlyChip.Checked;
        _noSpritesOverlay.Visible = showEmptySprites;
        _spriteGrid.Visible = !showEmptySprites && !sprGrid;
        _spriteTiles.Visible = !showEmptySprites && sprGrid;
        if (showEmptySprites) _noSpritesOverlay.BringToFront();

        if (!scrollToSelection) return;

        int texIdx = _selectedTextureId.HasValue
            ? _visibleTextures.FindIndex(t => t.PathId == _selectedTextureId.Value)
            : -1;
        if (texIdx >= 0)
        {
            if (texGrid) _textureTiles.EnsureVisible(texIdx);
            else SyncGridSelection(_textureGrid, texIdx, scrollIntoView: true);
        }

        int sprIdx = _selectedSpriteId.HasValue
            ? _visibleSprites.FindIndex(s => s.PathId == _selectedSpriteId.Value)
            : -1;
        if (sprIdx >= 0)
        {
            if (sprGrid) _spriteTiles.EnsureVisible(sprIdx);
            else SyncGridSelection(_spriteGrid, sprIdx, scrollIntoView: true);
        }
    }

    private void SyncGridSelection(DataGridView grid, int idx, bool scrollIntoView)
    {
        if (idx < 0 || idx >= grid.RowCount) return;
        _syncingSelection = true;
        try
        {
            grid.ClearSelection();
            grid.Rows[idx].Selected = true;
            grid.CurrentCell = grid.Rows[idx].Cells[1];
            if (scrollIntoView)
                grid.FirstDisplayedScrollingRowIndex = Math.Max(0, Math.Min(idx, grid.RowCount - 1));
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private void ShowAllSprites()
    {
        _syncingSelection = true;
        try
        {
            _selectedTextureId = null;
            _selectedSpriteId = null;
            _textureGrid.ClearSelection();
            _textureGrid.CurrentCell = null;
            _textureTiles.SelectedIndex = -1;
        }
        finally
        {
            _syncingSelection = false;
        }

        RefreshSpriteGrid(clearSelection: true);
        ClearPreview();
        UpdateTexturesHeader();
        UpdateActionButtons();
    }

    private void ApplyFilters()
    {
        PopulateTextures();
        RefreshSpriteGrid(clearSelection: !_selectedTextureId.HasValue);
        UpdateTexturesHeader();
        UpdatePreviewForCurrentSelection();
    }

    private void PopulateTextures()
    {
        _syncingSelection = true;
        try
        {
            _visibleTextures = new List<TextureEntry>();
            if (_session == null)
            {
                _textureGrid.RowCount = 0;
                _textureTiles.ItemCount = 0;
                return;
            }

            var query = _searchBox.Text.Trim();
            var modOnly = _modifiedOnlyChip.Checked;

            foreach (var tex in _session.Textures)
            {
                bool pending = _session.IsTexturePending(tex.PathId);
                if (modOnly && !pending) continue;

                _spritesByTexture.TryGetValue(tex.PathId, out var texSprites);
                if (!string.IsNullOrEmpty(query)
                    && !tex.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                    && !tex.PathId.ToString().Contains(query, StringComparison.OrdinalIgnoreCase)
                    && (texSprites == null || !texSprites.Any(s => s.Name.Contains(query, StringComparison.OrdinalIgnoreCase))))
                    continue;

                _visibleTextures.Add(tex);
            }

            _visibleTextures = SortTextures(_visibleTextures).ToList();
            _textureGrid.RowCount = _visibleTextures.Count;
            _textureTiles.ItemCount = _visibleTextures.Count;
            _textureGrid.ClearSelection();
            _textureTiles.SelectedIndex = -1;

            if (_selectedTextureId.HasValue)
            {
                int found = _visibleTextures.FindIndex(t => t.PathId == _selectedTextureId.Value);
                if (found >= 0)
                {
                    _textureGrid.Rows[found].Selected = true;
                    _textureGrid.CurrentCell = _textureGrid.Rows[found].Cells[1];
                    _textureTiles.SelectedIndex = found;
                }
                else
                {
                    _selectedTextureId = null;
                }
            }

            _textureGrid.Invalidate();
            _textureTiles.Invalidate();
        }
        finally
        {
            _syncingSelection = false;
        }
    }

    private IEnumerable<TextureEntry> SortTextures(IEnumerable<TextureEntry> items)
    {
        return (_textureSortColumn, _textureSortAscending) switch
        {
            ("Name", true) => items.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase),
            ("Name", false) => items.OrderByDescending(t => t.Name, StringComparer.OrdinalIgnoreCase),
            ("Size", true) => items.OrderBy(t => (long)t.Width * t.Height),
            ("Size", false) => items.OrderByDescending(t => (long)t.Width * t.Height),
            ("Sprites", true) => items.OrderBy(t => _spritesByTexture.TryGetValue(t.PathId, out var list) ? list.Count : 0),
            ("Sprites", false) => items.OrderByDescending(t => _spritesByTexture.TryGetValue(t.PathId, out var list) ? list.Count : 0),
            _ => items,
        };
    }

    private void RefreshSpriteGrid(bool clearSelection)
    {
        if (_session == null)
        {
            _visibleSprites = new();
            _selectedSpriteId = null;
            _spriteGrid.RowCount = 0;
            _spriteTiles.ItemCount = 0;
            UpdateActionButtons();
            return;
        }

        var query = _searchBox.Text.Trim();
        var tightOnly = _tightOnlyChip.Checked;
        var modOnly = _modifiedOnlyChip.Checked;

        IEnumerable<SpriteEntry> source = _selectedTextureId.HasValue
            ? (_spritesByTexture.TryGetValue(_selectedTextureId.Value, out var list) ? list : Enumerable.Empty<SpriteEntry>())
            : _session.Sprites;

        var filtered = source.Where(s =>
        {
            if (tightOnly && s.IsRectangleMesh)
                return false;
            bool isMod = _session.IsTexturePending(s.TextureId) || _session.IsSpriteFixPending(s.PathId);
            if (modOnly && !isMod)
                return false;
            if (!string.IsNullOrEmpty(query)
                && !s.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                && !s.TextureName.Contains(query, StringComparison.OrdinalIgnoreCase)
                && !s.PathId.ToString().Contains(query, StringComparison.OrdinalIgnoreCase))
                return false;
            return true;
        });

        long? prevSelectedId = clearSelection ? null : _selectedSpriteId;
        _visibleSprites = SortSprites(filtered).ToList();

        _syncingSelection = true;
        try
        {
            _spriteGrid.RowCount = _visibleSprites.Count;
            _spriteTiles.ItemCount = _visibleSprites.Count;
            _spriteGrid.ClearSelection();
            _spriteGrid.CurrentCell = null;
            _spriteTiles.SelectedIndex = -1;
            _selectedSpriteId = null;

            if (prevSelectedId.HasValue)
            {
                int restoreIdx = _visibleSprites.FindIndex(s => s.PathId == prevSelectedId.Value);
                if (restoreIdx >= 0)
                {
                    _selectedSpriteId = prevSelectedId.Value;
                    _spriteGrid.Rows[restoreIdx].Selected = true;
                    _spriteGrid.CurrentCell = _spriteGrid.Rows[restoreIdx].Cells[1];
                    _spriteTiles.SelectedIndex = restoreIdx;
                }
            }

            _spriteGrid.Invalidate();
            _spriteTiles.Invalidate();
        }
        finally
        {
            _syncingSelection = false;
        }

        _spritesPod.MetaText = _selectedTextureId.HasValue
            ? $"{_visibleSprites.Count:N0} sprite(s) in selected texture"
            : $"{_visibleSprites.Count:N0} sprite(s) across all textures";
        ApplyViewModeVisibility(scrollToSelection: false);
        UpdateActionButtons();
    }

    private IEnumerable<SpriteEntry> SortSprites(IEnumerable<SpriteEntry> items)
    {
        return (_spriteSortColumn, _spriteSortAscending) switch
        {
            ("PathId", true) => items.OrderBy(s => s.PathId),
            ("PathId", false) => items.OrderByDescending(s => s.PathId),
            ("Name", true) => items.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase),
            ("Name", false) => items.OrderByDescending(s => s.Name, StringComparer.OrdinalIgnoreCase),
            ("Texture", true) => items.OrderBy(s => s.TextureName, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase),
            ("Texture", false) => items.OrderByDescending(s => s.TextureName, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase),
            ("Rect", true) => items.OrderBy(s => s.RectW * s.RectH),
            ("Rect", false) => items.OrderByDescending(s => s.RectW * s.RectH),
            ("Mesh", true) => items.OrderBy(s => s.VertexCount).ThenBy(s => s.IndexCount),
            ("Mesh", false) => items.OrderByDescending(s => s.VertexCount).ThenByDescending(s => s.IndexCount),
            ("Status", true) => items.OrderBy(GetSpriteStatus, StringComparer.OrdinalIgnoreCase),
            ("Status", false) => items.OrderByDescending(GetSpriteStatus, StringComparer.OrdinalIgnoreCase),
            _ => items,
        };
    }

    private void UpdateTexturesHeader()
    {
        if (_session == null)
        {
            _texturesPod.MetaText = "";
            return;
        }

        var query = _searchBox.Text.Trim();
        var filters = new List<string>();
        if (_tightOnlyChip.Checked) filters.Add("tight mesh");
        if (_modifiedOnlyChip.Checked) filters.Add("modified");
        string suffix = filters.Count > 0 ? $" · [{string.Join(", ", filters)}]" : "";

        _texturesPod.MetaText = string.IsNullOrEmpty(query)
            ? $"{_visibleTextures.Count:N0} / {_session.Textures.Count:N0} · {_session.Sprites.Count:N0} sprites{suffix}"
            : $"matching \"{query}\": {_visibleTextures.Count:N0} · {_visibleSprites.Count:N0} sprites{suffix}";
    }

    private void ClearPreview()
    {
        _previewCts?.Cancel();
        _previewTextureId = null;
        _previewPod.MetaText = "No texture selected";
        _previewControl.SetContent(null, Array.Empty<SpriteEntry>(), null, "Select a texture or sprite row to preview its atlas and bounds.");
    }

    private void UpdatePreviewForCurrentSelection()
    {
        if (_session == null)
        {
            ClearPreview();
            return;
        }

        long? targetTexId = _selectedTextureId ?? GetSelectedSprite()?.TextureId;
        if (!targetTexId.HasValue)
        {
            ClearPreview();
            return;
        }

        _ = LoadPreviewAsync(targetTexId.Value, GetSelectedSprite()?.PathId);
    }

    private async Task LoadPreviewAsync(long textureId, long? selectedSpriteId)
    {
        var session = _session;
        if (session == null) return;

        _previewCts?.Cancel();
        _previewCts = new CancellationTokenSource();
        var token = _previewCts.Token;

        _previewTextureId = textureId;
        var tex = session.Textures.FirstOrDefault(t => t.PathId == textureId);
        var texSprites = _spritesByTexture.TryGetValue(textureId, out var list) ? list : new List<SpriteEntry>();

        _previewPod.MetaText = tex != null ? $"{tex.Name}  ({tex.Width} × {tex.Height}, {texSprites.Count} sprite(s))" : "";
        _previewControl.SetLoading($"Loading preview for {tex?.Name ?? textureId.ToString()}...");

        var (bmp, err) = await _thumbCache.LoadPreviewAsync(session, textureId, token);
        if (token.IsCancellationRequested || IsDisposed || _previewTextureId != textureId)
        {
            bmp?.Dispose();
            return;
        }

        _previewControl.SetContent(bmp, texSprites, selectedSpriteId, err);
    }

    private void SelectSpriteRow(long spriteId)
    {
        int idx = _visibleSprites.FindIndex(s => s.PathId == spriteId);
        if (idx < 0) return;

        _selectedSpriteId = spriteId;
        _syncingSelection = true;
        try
        {
            _spriteGrid.ClearSelection();
            _spriteGrid.Rows[idx].Selected = true;
            _spriteGrid.CurrentCell = _spriteGrid.Rows[idx].Cells[1];
            _spriteGrid.FirstDisplayedScrollingRowIndex = Math.Max(0, Math.Min(idx, _spriteGrid.RowCount - 1));
            _spriteTiles.SelectedIndex = idx;
            if (_spriteTiles.Visible)
                _spriteTiles.EnsureVisible(idx);
        }
        finally
        {
            _syncingSelection = false;
        }

        _previewControl.SetSelectedSprite(spriteId, scrollIntoView: true);
        UpdateActionButtons();
    }

    private SpriteEntry? GetSelectedSprite()
    {
        if (!_selectedSpriteId.HasValue) return null;
        return _visibleSprites.FirstOrDefault(s => s.PathId == _selectedSpriteId.Value);
    }

    private TextureEntry? GetSelectedTexture()
    {
        if (_selectedTextureId.HasValue && _session != null)
            return _session.Textures.FirstOrDefault(t => t.PathId == _selectedTextureId.Value);

        if (GetSelectedSprite() is { } spr && _session != null)
            return _session.Textures.FirstOrDefault(t => t.PathId == spr.TextureId);

        return null;
    }

    private void OpenTextureEditor()
    {
        if (_session == null) return;
        var tex = GetSelectedTexture();
        if (tex == null) return;

        try
        {
            using var editor = EditorForm.ForTexture(_session, tex);
            if (editor.ShowDialog(this) == DialogResult.OK)
            {
                _thumbCache.InvalidateTexture(tex.PathId);
                AppendLog($"Queued Texture2D edit: {tex.Name} ({tex.PathId})");
                ApplyFilters();
            }
        }
        catch (Exception ex)
        {
            AppendLog($"ERROR opening texture {tex.PathId}: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Cannot open texture", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void OpenSpriteEditor()
    {
        if (_session == null || GetSelectedSprite() is not { } sprite) return;

        try
        {
            using var editor = EditorForm.ForSprite(_session, sprite);
            if (editor.ShowDialog(this) == DialogResult.OK)
            {
                _thumbCache.InvalidateTexture(sprite.TextureId);
                AppendLog($"Queued Sprite edit: {sprite.Name} ({sprite.PathId}) on [{sprite.TextureName}]");
                ApplyFilters();
            }
        }
        catch (Exception ex)
        {
            AppendLog($"ERROR opening sprite {sprite.PathId}: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Cannot open sprite", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ExportPatchPack()
    {
        if (_session == null || _session.RecordedEditCount == 0) return;

        using var dlg = new SaveFileDialog
        {
            Title = "Export Reusable Patch Pack",
            Filter = "UnitySpriteReplacer Patch Pack (*.usrpatch)|*.usrpatch|Zip Archive (*.zip)|*.zip",
            FileName = "mod_patch.usrpatch",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            _session.ExportPatchPack(dlg.FileName);
            AppendLog($"Exported patch pack ({_session.RecordedEditCount} edit(s)): {dlg.FileName}");
            MessageBox.Show(
                this,
                $"Saved {_session.RecordedEditCount} edit(s) to:\n{dlg.FileName}\n\nWhen the game updates, open the new data.unity3d and choose Patch packs → Apply Patch Pack.",
                "Patch Pack Exported",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendLog($"ERROR exporting patch pack: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Export failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ExportChairPack()
    {
        if (_session == null) return;

        var pending = _session.GetPendingTextures();
        if (pending.Count == 0) return;

        using var metaDlg = new ChairExportDialog(pending, _thumbCache);
        if (metaDlg.ShowDialog(this) != DialogResult.OK) return;

        using var saveDlg = new SaveFileDialog
        {
            Title = "Save ChairLib Skin Pack (.chair)",
            Filter = "ChairLib Skin Pack (*.chair)|*.chair|Zip Archive (*.zip)|*.zip",
            FileName = "my_skins.chair",
        };
        if (saveDlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            int atlasCount = ChairExportService.ExportChairPack(
                saveDlg.FileName,
                _session,
                metaDlg.Author,
                metaDlg.Version,
                metaDlg.Skins);

            AppendLog($"Exported .chair pack ({metaDlg.Skins.Count} skin(s), {atlasCount} atlas(es)): {saveDlg.FileName}");
            MessageBox.Show(
                this,
                $"Saved {metaDlg.Skins.Count} skin(s) ({atlasCount} atlas PNG(s)) to:\n{saveDlg.FileName}\n\nDrop it into <GameRoot>/ChairLib/Skins/ and launch the game.",
                ".chair Pack Exported",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendLog($"ERROR exporting .chair pack: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Export failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ExportSelectedPng()
    {
        if (_session == null) return;

        var selectedSprite = GetSelectedSprite();
        var selectedTex = GetSelectedTexture();
        if (selectedSprite == null && selectedTex == null) return;

        string defaultName = selectedSprite != null
            ? $"{selectedSprite.Name}.png"
            : $"{selectedTex!.Name}.png";

        using var dlg = new SaveFileDialog
        {
            Title = selectedSprite != null ? "Export Sprite PNG" : "Export Texture2D PNG",
            Filter = "PNG Image (*.png)|*.png",
            FileName = defaultName,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            if (selectedSprite != null)
            {
                using var sheet = _session.GetEffectiveTextureBitmap(selectedSprite.TextureId);
                using var cropped = BundleSession.CropSpriteFromSheet(sheet, selectedSprite);
                cropped.Save(dlg.FileName, System.Drawing.Imaging.ImageFormat.Png);
                AppendLog($"Exported Sprite PNG: {selectedSprite.Name} ({cropped.Width}×{cropped.Height}) -> {dlg.FileName}");
            }
            else
            {
                using var sheet = _session.GetEffectiveTextureBitmap(selectedTex!.PathId);
                sheet.Save(dlg.FileName, System.Drawing.Imaging.ImageFormat.Png);
                AppendLog($"Exported Texture2D PNG: {selectedTex.Name} ({sheet.Width}×{sheet.Height}) -> {dlg.FileName}");
            }

            _statusLabel.Text = $"Exported PNG: {Path.GetFileName(dlg.FileName)}";
        }
        catch (Exception ex)
        {
            AppendLog($"ERROR exporting PNG: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Export PNG failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ImportPatchPack()
    {
        if (_session == null) return;

        using var dlg = new OpenFileDialog
        {
            Title = "Apply Reusable Patch Pack",
            Filter = "UnitySpriteReplacer Patch Pack (*.usrpatch;*.zip)|*.usrpatch;*.zip|All Files (*.*)|*.*",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var result = _session.ImportPatchPack(dlg.FileName);
            foreach (var msg in result.Messages)
                AppendLog(msg);

            foreach (var pending in _session.GetPendingTextures())
                _thumbCache.InvalidateTexture(pending.PathId);

            ApplyFilters();
            _statusLabel.Text = $"Patch pack applied: {result.Applied} matched, {result.Skipped} skipped. Click Save Bundle to write.";
            MessageBox.Show(
                this,
                $"Applied {result.Applied} edit(s) ({result.Skipped} skipped).\n\nClick 'Save Bundle' to write changes to data.unity3d.",
                "Patch Pack Applied",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendLog($"ERROR applying patch pack: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Apply failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task SaveBundleAsync()
    {
        if (_session == null || !_session.HasPendingChanges) return;

        var confirm = MessageBox.Show(
            this,
            $"Save {_session.PendingTextureCount} modified texture(s) and {_session.PendingSpriteFixCount} sprite mask fix(es)?\n\nA timestamped .bak backup will be created next to:\n{_session.BundlePath}",
            "Confirm Save Bundle",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Question);
        if (confirm != DialogResult.Yes) return;

        SetBusy(true, "Encoding textures and saving bundle...");
        try
        {
            var progress = new Progress<string>(msg => _statusLabel.Text = msg);
            var report = await Task.Run(() => _session.SaveAllPending(progress));

            foreach (var item in report.Items)
            {
                var tag = item.Success ? "OK  " : "FAIL";
                AppendLog($"{tag} {item.PathId,10}: {item.Name} [{item.TextureName}] — {item.Message}");
            }

            AppendLog($"Saved {report.TexturesSaved} texture(s), {report.SpritesSucceeded} sprite mask(s). Backup: {report.BackupPath}");
            MessageBox.Show(
                this,
                $"Saved {report.TexturesSaved} texture(s) and {report.SpritesSucceeded} sprite mask(s).\n\nBackup:\n{report.BackupPath}",
                "Bundle Saved",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            await LoadBundleAsync();
        }
        catch (Exception ex)
        {
            AppendLog($"ERROR saving bundle: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Save failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _statusLabel.Text = "Save failed.";
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void UpdateActionButtons()
    {
        if (_session == null)
        {
            _pendingLabel.Text = "No bundle loaded";
            _showAllSpritesBtn.Enabled = false;
            _exportPngBtn.Enabled = false;
            _editTextureBtn.Enabled = false;
            _editDataBtn.Enabled = false;
            _saveBtn.Enabled = false;
            _applyPackItem.Enabled = false;
            _exportPackItem.Enabled = false;
            _exportChairItem.Enabled = false;
            return;
        }

        _pendingLabel.Text = _session.HasPendingChanges
            ? $"{_session.PendingTextureCount} texture(s) · {_session.PendingSpriteFixCount} mask fix(es) pending"
            : "No pending changes";

        bool hasTex = GetSelectedTexture() != null;
        bool hasSpr = GetSelectedSprite() != null;

        _showAllSpritesBtn.Enabled = _selectedTextureId.HasValue;
        _exportPngBtn.Enabled = hasTex || hasSpr;
        _editTextureBtn.Enabled = hasTex;
        _editDataBtn.Enabled = hasSpr;
        _saveBtn.Enabled = _session.HasPendingChanges;
        _applyPackItem.Enabled = true;
        _exportPackItem.Enabled = _session.RecordedEditCount > 0;
        _exportChairItem.Enabled = _session.PendingTextureCount > 0;
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _loadBtn.Enabled = !busy;
        _browseBtn.Enabled = !busy;
        _patchMenuBtn.Enabled = !busy;
        _showAllSpritesBtn.Enabled = !busy && _selectedTextureId.HasValue;
        _exportPngBtn.Enabled = !busy && (GetSelectedTexture() != null || GetSelectedSprite() != null);
        _editTextureBtn.Enabled = !busy && GetSelectedTexture() != null;
        _editDataBtn.Enabled = !busy && GetSelectedSprite() != null;
        _saveBtn.Enabled = !busy && _session?.HasPendingChanges == true;
        UseWaitCursor = busy;
        if (status != null) _statusLabel.Text = status;
    }

    private void AppendLog(string line)
    {
        var stamped = $"[{DateTime.Now:HH:mm:ss}] {line}";
        _logBox.AppendText(stamped + Environment.NewLine);
        _logPod.MetaText = stamped;
    }

    private void OnThemeChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
            BeginInvoke(ApplyTheme);
        else
            ApplyTheme();
    }

    private void ApplyTheme()
    {
        SuspendLayout();
        Theme.ApplyTitleBar(this);

        BackColor = Theme.PageBg;
        ForeColor = Theme.TextPrimary;
        _landingHost.BackColor = Theme.PageBg;
        _landingColumn.BackColor = Theme.PageBg;
        _landingChipsRow.BackColor = Theme.PageBg;
        _landingBundleCard.BackColor = Theme.PodBg;
        _compactTopHost.BackColor = Theme.PodBg;
        _compactRow1.BackColor = Theme.PodBg;
        _compactRow2.BackColor = Theme.PodBg;
        _workspaceHost.BackColor = Theme.PageBg;
        _mainSplit.BackColor = Theme.PageBg;
        _rightSplit.BackColor = Theme.PageBg;
        _logHost.BackColor = Theme.PageBg;
        Theme.ApplyScrollbarTheme(_landingHost);

        _wordmarkLabel.ForeColor = Theme.TextPrimary;
        _subtitleLabel.ForeColor = Theme.TextSecondary;
        _bundleLbl.ForeColor = Theme.PodTitle;
        _themeSelector.Invalidate();

        // Search bar
        _searchFrame.BackColor = Theme.InputBg;
        _searchBoxHost.BackColor = Theme.InputBg;
        _searchBox.BackColor = Theme.InputBg;
        _searchBox.ForeColor = Theme.TextPrimary;
        foreach (Control c in _searchFrame.Controls)
            c.BackColor = Theme.InputBg;
        _searchFrame.Invalidate();
        _searchEqualsBtn.BackColor = Theme.Accent;
        _searchEqualsBtn.FlatAppearance.MouseOverBackColor = Theme.AccentHover;
        _searchEqualsBtn.FlatAppearance.MouseDownBackColor = Theme.AccentPressed;
        _tightOnlyChip.Invalidate();
        _modifiedOnlyChip.Invalidate();

        // Bundle input
        Theme.RefreshInputFrameTheme(_bundlePathFrame, _bundlePathBox);
        _landingBundleCard.Invalidate();
        _compactTopHost.Invalidate();

        // Buttons & menu
        Theme.StyleSecondaryButton(_browseBtn);
        Theme.StylePrimaryButton(_loadBtn);
        Theme.StyleSecondaryButton(_patchMenuBtn);
        Theme.StylePrimaryButton(_noSpritesEditBtn);
        Theme.StyleSecondaryButton(_showAllSpritesBtn);
        Theme.StyleSecondaryButton(_exportPngBtn);
        Theme.StyleSecondaryButton(_editTextureBtn);
        Theme.StyleSecondaryButton(_editDataBtn);
        Theme.StylePrimaryButton(_saveBtn);
        Theme.StyleMenu(_patchMenu);

        // Pods & footer labels
        _texturesFooterHint.ForeColor = Theme.TextSecondary;
        _previewHintLabel.ForeColor = Theme.TextSecondary;
        _spritesHintLabel.ForeColor = Theme.TextSecondary;
        _textureViewStrip.ApplyTheme();
        _spriteViewStrip.ApplyTheme();
        _logBox.BackColor = Theme.PodBg;
        _logBox.ForeColor = Theme.TextPrimary;
        Theme.ApplyScrollbarTheme(_logBox);

        foreach (var pod in new[] { _emptyPod, _texturesPod, _previewPod, _spritesPod, _logPod })
            pod.ApplyTheme();
        foreach (Control c in _emptyPod.Controls)
            UpdateSubtreeBg(c);
        _noSpritesOverlay.BackColor = Theme.PodBg;
        foreach (Control c in _noSpritesOverlay.Controls)
            UpdateSubtreeBg(c);
        RefreshRecentBundles();

        // Grids, tile views & preview
        Theme.StyleGrid(_textureGrid);
        Theme.StyleGrid(_spriteGrid);
        _textureTiles.ApplyTheme();
        _spriteTiles.ApplyTheme();
        _previewControl.ApplyTheme();

        _thumbPlaceholder?.Dispose();
        _thumbPlaceholder = null;
        _textureGrid.Invalidate();
        _spriteGrid.Invalidate();

        // Fixed bottom bar
        _bottomBar.BackColor = Theme.PodBg;
        _bottomLayout.BackColor = Theme.PodBg;
        _statusLabel.ForeColor = Theme.TextSecondary;
        _pendingLabel.ForeColor = Theme.TextPrimary;
        _bottomBar.Invalidate();

        ResumeLayout(true);
    }

    private static void UpdateSubtreeBg(Control control)
    {
        if (control is FlowLayoutPanel or TableLayoutPanel or Panel)
            control.BackColor = Theme.PodBg;
        else if (control is Label lbl)
            lbl.ForeColor = lbl.Font == Theme.TitleFont ? Theme.TextPrimary : Theme.TextSecondary;
        foreach (Control child in control.Controls)
            UpdateSubtreeBg(child);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.ThemeChanged -= OnThemeChanged;
            _previewCts?.Cancel();
            _previewCts?.Dispose();
            _searchDebounce.Dispose();
            _thumbCache.Dispose();
            _thumbPlaceholder?.Dispose();
            _patchMenu.Dispose();
            _toolTip.Dispose();
            _session?.Dispose();
        }
        base.Dispose(disposing);
    }
}
