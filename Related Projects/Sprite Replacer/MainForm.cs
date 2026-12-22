namespace UnitySpriteReplacer;

public sealed class MainForm : Form
{
    private readonly TextBox _bundlePathBox = new() { Anchor = AnchorStyles.Left | AnchorStyles.Right, PlaceholderText = "Select data.unity3d...", BorderStyle = BorderStyle.FixedSingle };
    private readonly Button _browseBtn = new() { Text = "Browse...", Width = 90 };
    private readonly Button _loadBtn = new() { Text = "Load Bundle", Width = 115 };
    private readonly Button _importPackBtn = new() { Text = "Apply Patch Pack...", Width = 145, Enabled = false };
    private readonly Button _exportPackBtn = new() { Text = "Export Patch Pack...", Width = 150, Enabled = false };
    private readonly Button _exportChairBtn = new() { Text = "Export .chair...", Width = 125, Enabled = false };

    private readonly TextBox _searchBox = new() { Width = 280, PlaceholderText = "Filter textures or sprites...", BorderStyle = BorderStyle.FixedSingle };
    private readonly CheckBox _tightOnlyCheck = new() { Text = "Tight mesh only", AutoSize = true, ForeColor = Theme.TextPrimary };
    private readonly CheckBox _modifiedOnlyCheck = new() { Text = "Modified only", AutoSize = true, ForeColor = Theme.TextPrimary };

    private readonly ListBox _textureList = new() { Dock = DockStyle.Fill, IntegralHeight = false, BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.TextPrimary, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 26 };
    private readonly DataGridView _spriteGrid = new() { Dock = DockStyle.Fill };
    private readonly TextBox _logBox = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = Theme.Surface, ForeColor = Theme.TextPrimary, Font = Theme.MonoFont };

    private readonly Label _pendingLabel = new() { Text = "No bundle loaded", AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.TextMuted };
    private readonly Button _exportPngBtn = new() { Text = "Export PNG...", Width = 120, Enabled = false };
    private readonly Button _editTextureBtn = new() { Text = "Edit Texture Sheet...", Width = 150, Enabled = false };
    private readonly Button _editDataBtn = new() { Text = "Edit Data...", Width = 110, Enabled = false };
    private readonly Button _saveBtn = new() { Text = "Save Bundle", Width = 125, Enabled = false };
    private readonly ToolStripStatusLabel _statusLabel = new("Ready. Select data.unity3d and click Load Bundle.") { ForeColor = Theme.TextPrimary };

    private BundleSession? _session;
    private Dictionary<long, List<SpriteEntry>> _spritesByTexture = new();
    private List<TextureEntry> _visibleTextures = new();
    private List<SpriteEntry> _visibleSprites = new();
    private long? _selectedTextureId;
    private readonly System.Windows.Forms.Timer _searchDebounce = new() { Interval = 180 };

    public MainForm(string? initialBundlePath = null)
    {
        Text = "UnitySpriteReplacer";
        Width = 1180;
        Height = 790;
        MinimumSize = new Size(920, 620);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Canvas;
        ForeColor = Theme.TextPrimary;
        Font = Theme.UiFont;

        Theme.EnableDarkTitleBar(this);
        Theme.StyleTextBox(_bundlePathBox);
        Theme.StyleTextBox(_searchBox);
        Theme.StyleSecondaryButton(_browseBtn);
        Theme.StylePrimaryButton(_loadBtn);
        Theme.StyleSecondaryButton(_importPackBtn);
        Theme.StyleSecondaryButton(_exportPackBtn);
        Theme.StyleSecondaryButton(_exportChairBtn);
        Theme.StyleSecondaryButton(_exportPngBtn);
        Theme.StyleSecondaryButton(_editTextureBtn);
        Theme.StyleSecondaryButton(_editDataBtn);
        Theme.StylePrimaryButton(_saveBtn);
        Theme.StyleGrid(_spriteGrid);

        BuildLayout();
        WireEvents();

        if (!string.IsNullOrWhiteSpace(initialBundlePath) && File.Exists(initialBundlePath))
        {
            _bundlePathBox.Text = initialBundlePath;
            Shown += async (_, _) => await LoadBundleAsync();
        }
        else
        {
            var defaultData = Path.Combine(Environment.CurrentDirectory, "Data", "data.unity3d");
            if (File.Exists(defaultData))
                _bundlePathBox.Text = defaultData;
        }
    }

    private void BuildLayout()
    {
        var accentStrip = new Panel { Dock = DockStyle.Top, Height = 4, BackColor = Theme.Accent };

        // Header bar
        var header = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Theme.Surface, Padding = new Padding(16, 8, 16, 8) };
        header.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };
        var titleLbl = new Label
        {
            Text = "UnitySpriteReplacer",
            Font = Theme.TitleFont,
            ForeColor = Theme.TextPrimary,
            AutoSize = true,
            Location = new Point(16, 7),
        };
        var subLbl = new Label
        {
            Text = "Replace sprites & textures in data.unity3d, auto-fix mesh cutouts, and save reusable patch packs.",
            UseMnemonic = false,
            Font = Theme.UiFont,
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Location = new Point(17, 32),
        };
        header.Controls.Add(titleLbl);
        header.Controls.Add(subLbl);

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            Padding = new Padding(14),
            BackColor = Theme.Canvas,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 74));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 26));

        // 1. Bundle & Patch Pack bar
        var bundleBar = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 7, Margin = new Padding(0, 0, 0, 8), BackColor = Theme.Surface, Padding = new Padding(10) };
        bundleBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bundleBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bundleBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bundleBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bundleBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bundleBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bundleBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bundleBar.Controls.Add(new Label { Text = "Bundle:", AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.TextMuted, Font = Theme.UiBold, Margin = new Padding(0, 7, 8, 0) }, 0, 0);
        _bundlePathBox.Margin = new Padding(0, 4, 8, 0);
        _browseBtn.Margin = new Padding(0, 0, 6, 0);
        _loadBtn.Margin = new Padding(0, 0, 12, 0);
        _importPackBtn.Margin = new Padding(0, 0, 6, 0);
        _exportPackBtn.Margin = new Padding(0, 0, 6, 0);
        bundleBar.Controls.Add(_bundlePathBox, 1, 0);
        bundleBar.Controls.Add(_browseBtn, 2, 0);
        bundleBar.Controls.Add(_loadBtn, 3, 0);
        bundleBar.Controls.Add(_importPackBtn, 4, 0);
        bundleBar.Controls.Add(_exportPackBtn, 5, 0);
        bundleBar.Controls.Add(_exportChairBtn, 6, 0);
        root.Controls.Add(Theme.WrapInCard(bundleBar), 0, 0);

        // 2. Filter bar
        var filterBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0, 8, 0, 8) };
        filterBar.Controls.Add(new Label { Text = "Search:", AutoSize = true, ForeColor = Theme.TextMuted, Font = Theme.UiBold, Margin = new Padding(0, 6, 6, 0) });
        _searchBox.Margin = new Padding(0, 3, 10, 0);
        filterBar.Controls.Add(_searchBox);
        _tightOnlyCheck.Margin = new Padding(8, 6, 10, 0);
        _modifiedOnlyCheck.Margin = new Padding(6, 6, 8, 0);
        filterBar.Controls.Add(_tightOnlyCheck);
        filterBar.Controls.Add(_modifiedOnlyCheck);
        root.Controls.Add(filterBar, 0, 1);

        // 3. Main split: Texture2D (left) + Sprite (right)
        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 300, Panel1MinSize = 210, BackColor = Theme.Canvas };
        split.Panel1.Controls.Add(Theme.WrapInCard(_textureList, "TEXTURE2D (DOUBLE-CLICK TO EDIT SHEET)"));

        ConfigureGrid();
        split.Panel2.Controls.Add(Theme.WrapInCard(_spriteGrid, "SPRITES (DOUBLE-CLICK OR EDIT DATA)"));
        root.Controls.Add(split, 0, 2);

        // 4. Action bar
        var actionBar = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 5, Margin = new Padding(0, 10, 0, 10) };
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        actionBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _exportPngBtn.Margin = new Padding(0, 0, 6, 0);
        _editTextureBtn.Margin = new Padding(0, 0, 6, 0);
        _editDataBtn.Margin = new Padding(0, 0, 6, 0);
        actionBar.Controls.Add(_pendingLabel, 0, 0);
        actionBar.Controls.Add(_exportPngBtn, 1, 0);
        actionBar.Controls.Add(_editTextureBtn, 2, 0);
        actionBar.Controls.Add(_editDataBtn, 3, 0);
        actionBar.Controls.Add(_saveBtn, 4, 0);
        root.Controls.Add(actionBar, 0, 3);

        // 5. Log card
        root.Controls.Add(Theme.WrapInCard(_logBox, "ACTIVITY LOG"), 0, 4);

        var statusStrip = new StatusStrip { BackColor = Theme.Surface };
        statusStrip.Items.Add(_statusLabel);

        Controls.Add(root);
        Controls.Add(header);
        Controls.Add(accentStrip);
        Controls.Add(statusStrip);
    }

    private void ConfigureGrid()
    {
        _spriteGrid.VirtualMode = true;
        _spriteGrid.AllowUserToAddRows = false;
        _spriteGrid.AllowUserToDeleteRows = false;
        _spriteGrid.ReadOnly = true;
        _spriteGrid.MultiSelect = false;
        _spriteGrid.RowHeadersVisible = false;
        _spriteGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _spriteGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "PathId", HeaderText = "PathID", FillWeight = 12 });
        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Name", HeaderText = "Sprite Name", FillWeight = 28 });
        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Texture", HeaderText = "Texture2D", FillWeight = 23 });
        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Rect", HeaderText = "Texture Rect", FillWeight = 19 });
        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Mesh", HeaderText = "Mesh", FillWeight = 12 });
        _spriteGrid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "Status", FillWeight = 14 });

        _spriteGrid.CellValueNeeded += (_, e) =>
        {
            if (_session == null || e.RowIndex < 0 || e.RowIndex >= _visibleSprites.Count) return;
            var s = _visibleSprites[e.RowIndex];
            e.Value = e.ColumnIndex switch
            {
                0 => s.PathId,
                1 => s.Name,
                2 => s.TextureName,
                3 => s.RectDisplay,
                4 => s.MeshDisplay,
                5 => _session.IsSpriteFixPending(s.PathId)
                    ? "Pending (4v/6i)"
                    : _session.IsTexturePending(s.TextureId)
                        ? "Texture Edited"
                        : s.IsRectangleMesh ? "Rect (4v/6i)" : "Tight Mesh",
                _ => null,
            };
        };
    }

    private void WireEvents()
    {
        _browseBtn.Click += (_, _) =>
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Select Unity Bundle (data.unity3d)",
                Filter = "Unity Bundle (*.unity3d)|*.unity3d|All Files (*.*)|*.*",
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                _bundlePathBox.Text = dlg.FileName;
        };

        _loadBtn.Click += async (_, _) => await LoadBundleAsync();
        _importPackBtn.Click += (_, _) => ImportPatchPack();
        _exportPackBtn.Click += (_, _) => ExportPatchPack();
        _exportChairBtn.Click += (_, _) => ExportChairPack();
        _exportPngBtn.Click += (_, _) => ExportSelectedPng();

        _searchDebounce.Tick += (_, _) =>
        {
            _searchDebounce.Stop();
            PopulateTextures();
            RefreshSpriteGrid();
        };
        _searchBox.TextChanged += (_, _) =>
        {
            _searchDebounce.Stop();
            _searchDebounce.Start();
        };
        _tightOnlyCheck.CheckedChanged += (_, _) => RefreshSpriteGrid();
        _modifiedOnlyCheck.CheckedChanged += (_, _) =>
        {
            PopulateTextures();
            RefreshSpriteGrid();
        };

        _textureList.DrawItem += DrawTextureListItem;
        _textureList.SelectedIndexChanged += (_, _) =>
        {
            if (_textureList.SelectedItem is TextureListItem item)
            {
                _selectedTextureId = item.Texture?.PathId;
                RefreshSpriteGrid();
            }
            UpdateActionButtons();
        };
        _textureList.DoubleClick += (_, _) => OpenTextureEditor();

        _spriteGrid.SelectionChanged += (_, _) => UpdateActionButtons();
        _spriteGrid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0) OpenSpriteEditor();
        };

        _editTextureBtn.Click += (_, _) => OpenTextureEditor();
        _editDataBtn.Click += (_, _) =>
        {
            if (_spriteGrid.SelectedRows.Count > 0) OpenSpriteEditor();
            else OpenTextureEditor();
        };
        _saveBtn.Click += async (_, _) => await SaveBundleAsync();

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

    private void DrawTextureListItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _textureList.Items.Count) return;

        bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
        var bg = selected ? Theme.AccentSoft : Theme.Surface;
        using var bgBrush = new SolidBrush(bg);
        e.Graphics.FillRectangle(bgBrush, e.Bounds);

        if (selected)
        {
            using var barBrush = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(barBrush, e.Bounds.Left, e.Bounds.Top, 3, e.Bounds.Height);
        }

        var text = _textureList.Items[e.Index]?.ToString() ?? "";
        var isPending = text.StartsWith("* ", StringComparison.Ordinal);
        var textColor = isPending ? Theme.Accent : Theme.TextPrimary;
        TextRenderer.DrawText(
            e.Graphics,
            text,
            isPending ? Theme.UiBold : Theme.UiFont,
            new Rectangle(e.Bounds.Left + 10, e.Bounds.Top, e.Bounds.Width - 14, e.Bounds.Height),
            textColor,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    private async Task LoadBundleAsync()
    {
        var path = _bundlePathBox.Text.Trim();
        if (string.IsNullOrEmpty(path)) return;

        SetBusy(true, "Loading bundle...");
        try
        {
            _session?.Dispose();
            _session = null;
            _selectedTextureId = null;

            var progress = new Progress<string>(msg => _statusLabel.Text = msg);
            _session = await Task.Run(() => BundleSession.Open(path, "resources.assets", progress));
            _spritesByTexture = _session.Sprites
                .GroupBy(s => s.TextureId)
                .ToDictionary(g => g.Key, g => g.ToList());

            PopulateTextures();
            RefreshSpriteGrid();
            AppendLog($"Loaded {Path.GetFileName(path)} (Unity {_session.UnityVersion}): {_session.Textures.Count} textures, {_session.Sprites.Count} sprites.");
            _statusLabel.Text = $"Loaded {_session.Textures.Count} textures, {_session.Sprites.Count} sprites.";
        }
        catch (Exception ex)
        {
            AppendLog($"ERROR: {ex.Message}");
            MessageBox.Show(this, ex.Message, "Failed to load bundle", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _statusLabel.Text = "Load failed.";
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void PopulateTextures()
    {
        _textureList.BeginUpdate();
        _textureList.Items.Clear();
        _visibleTextures = new();

        if (_session != null)
        {
            var query = _searchBox.Text.Trim();
            var modOnly = _modifiedOnlyCheck.Checked;

            _textureList.Items.Add(new TextureListItem(null, $"(All Textures — {_session.Textures.Count})"));

            int restoreIndex = 0;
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
                var count = texSprites?.Count ?? 0;
                var star = pending ? "* " : "";
                var idx = _textureList.Items.Add(new TextureListItem(tex, $"{star}{tex.Name} ({tex.Width}x{tex.Height}, {count} spr)"));
                if (_selectedTextureId == tex.PathId)
                    restoreIndex = idx;
            }

            _textureList.SelectedIndex = restoreIndex;
        }

        _textureList.EndUpdate();
    }

    private void RefreshSpriteGrid()
    {
        if (_session == null)
        {
            _visibleSprites = new();
            _spriteGrid.RowCount = 0;
            UpdateActionButtons();
            return;
        }

        var query = _searchBox.Text.Trim();
        var tightOnly = _tightOnlyCheck.Checked;
        var modOnly = _modifiedOnlyCheck.Checked;

        IEnumerable<SpriteEntry> source = _selectedTextureId.HasValue
            ? (_spritesByTexture.TryGetValue(_selectedTextureId.Value, out var list) ? list : Enumerable.Empty<SpriteEntry>())
            : _session.Sprites;

        _visibleSprites = source.Where(s =>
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
        }).ToList();

        _spriteGrid.RowCount = _visibleSprites.Count;
        _spriteGrid.Invalidate();
        UpdateActionButtons();
    }

    private SpriteEntry? GetSelectedSprite()
    {
        if (_spriteGrid.SelectedRows.Count == 0) return null;
        var idx = _spriteGrid.SelectedRows[0].Index;
        return idx >= 0 && idx < _visibleSprites.Count ? _visibleSprites[idx] : null;
    }

    private void OpenTextureEditor()
    {
        if (_session == null) return;

        TextureEntry? tex = (_textureList.SelectedItem as TextureListItem)?.Texture;
        if (tex == null && GetSelectedSprite() is { } spr)
            tex = _session.Textures.FirstOrDefault(t => t.PathId == spr.TextureId);

        if (tex == null) return;

        try
        {
            using var editor = EditorForm.ForTexture(_session, tex);
            if (editor.ShowDialog(this) == DialogResult.OK)
            {
                AppendLog($"Queued Texture2D edit: {tex.Name} ({tex.PathId})");
                PopulateTextures();
                RefreshSpriteGrid();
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
                AppendLog($"Queued Sprite edit: {sprite.Name} ({sprite.PathId}) on [{sprite.TextureName}]");
                PopulateTextures();
                RefreshSpriteGrid();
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
                $"Saved {_session.RecordedEditCount} edit(s) to:\n{dlg.FileName}\n\nWhen the game updates, open the new data.unity3d and click 'Apply Patch Pack...' to re-apply without needing PathIDs.",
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

        using var metaDlg = new ChairExportDialog(pending);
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
        var selectedTex = (_textureList.SelectedItem as TextureListItem)?.Texture;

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
                AppendLog($"Exported Sprite PNG: {selectedSprite.Name} ({cropped.Width}x{cropped.Height}) -> {dlg.FileName}");
            }
            else
            {
                using var sheet = _session.GetEffectiveTextureBitmap(selectedTex!.PathId);
                sheet.Save(dlg.FileName, System.Drawing.Imaging.ImageFormat.Png);
                AppendLog($"Exported Texture2D PNG: {selectedTex.Name} ({sheet.Width}x{sheet.Height}) -> {dlg.FileName}");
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

            PopulateTextures();
            RefreshSpriteGrid();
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
            _editTextureBtn.Enabled = false;
            _editDataBtn.Enabled = false;
            _exportPngBtn.Enabled = false;
            _saveBtn.Enabled = false;
            _importPackBtn.Enabled = false;
            _exportPackBtn.Enabled = false;
            _exportChairBtn.Enabled = false;
            return;
        }

        _pendingLabel.Text = _session.HasPendingChanges
            ? $"Pending: {_session.PendingTextureCount} texture(s), {_session.PendingSpriteFixCount} sprite mask(s)"
            : $"Showing {_visibleSprites.Count} sprite(s) — no pending changes";

        bool hasTex = (_textureList.SelectedItem as TextureListItem)?.Texture != null || _spriteGrid.SelectedRows.Count > 0;
        bool hasSpr = _spriteGrid.SelectedRows.Count > 0;

        _exportPngBtn.Enabled = hasTex || hasSpr;
        _editTextureBtn.Enabled = hasTex;
        _editDataBtn.Enabled = hasTex || hasSpr;
        _saveBtn.Enabled = _session.HasPendingChanges;
        _importPackBtn.Enabled = true;
        _exportPackBtn.Enabled = _session.RecordedEditCount > 0;
        _exportChairBtn.Enabled = _session.PendingTextureCount > 0;
    }

    private void SetBusy(bool busy, string? status = null)
    {
        _loadBtn.Enabled = !busy;
        _browseBtn.Enabled = !busy;
        _importPackBtn.Enabled = !busy && _session != null;
        _exportPackBtn.Enabled = !busy && _session?.RecordedEditCount > 0;
        _exportChairBtn.Enabled = !busy && _session?.PendingTextureCount > 0;
        _exportPngBtn.Enabled = !busy && _session != null;
        _editTextureBtn.Enabled = !busy && _session != null;
        _editDataBtn.Enabled = !busy && _session != null;
        _saveBtn.Enabled = !busy && _session?.HasPendingChanges == true;
        UseWaitCursor = busy;
        if (status != null) _statusLabel.Text = status;
    }

    private void AppendLog(string line) =>
        _logBox.AppendText($"[{DateTime.Now:HH:mm:ss}] {line}{Environment.NewLine}");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _searchDebounce.Dispose();
            _session?.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed record TextureListItem(TextureEntry? Texture, string Display)
    {
        public override string ToString() => Display;
    }
}
