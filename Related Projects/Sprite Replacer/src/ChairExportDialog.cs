using System.Text.RegularExpressions;

namespace UnitySpriteReplacer;

public sealed class ChairExportDialog : Form
{
    private static readonly Regex VersionRegex = new(@"^\d+\.\d+(\.\d+)?(-[0-9A-Za-z.\-]+)?$", RegexOptions.Compiled);

    private readonly ThumbnailCache? _thumbCache;
    private readonly TextBox _authorBox = new();
    private readonly TextBox _versionBox = new() { Text = "1.0.0" };
    private readonly TextBox _packIdBox = new() { Text = "mypack" };
    private Panel _authorFrame = null!;
    private Panel _versionFrame = null!;
    private Panel _packIdFrame = null!;

    private readonly Button _groupByPlantBtn = new() { Text = "Group by Plant" };
    private readonly Button _mergeSelectedBtn = new() { Text = "Merge Selected", Enabled = false };
    private readonly Button _regenKeysBtn = new() { Text = "Regenerate Keys" };
    private readonly Button _undoBtn = new() { Text = "Undo", Enabled = false };
    private readonly Label _countLabel = new() { AutoSize = true, Anchor = AnchorStyles.Right };

    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill };
    private readonly Label _validationLabel = new() { AutoSize = false, AutoEllipsis = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
    private readonly Button _cancelBtn = new() { Text = "Cancel", DialogResult = DialogResult.Cancel };
    private readonly Button _exportBtn = new() { Text = "Export .chair", Enabled = false };

    private PodPanel _packPod = null!;
    private TableLayoutPanel _packTable = null!;
    private PodPanel _skinsPod = null!;
    private Panel _toolbarHost = null!;
    private Panel _footerBar = null!;
    private Label _introLabel = null!;
    private readonly List<Label> _fieldLabels = new();
    private Bitmap? _thumbPlaceholder;
    private TextureBrush? _checkerBrush;
    private ThumbHoverPopup? _hoverPopup;

    private List<ChairSkinDraft> _drafts;
    private readonly HashSet<int> _expandedRows = new();
    private readonly Stack<List<ChairSkinDraft>> _undoStack = new();
    private readonly Dictionary<(int Row, int Col), string> _cellErrors = new();
    private bool _populating;
    private bool _isValid;

    public string Author => _authorBox.Text.Trim();
    public string Version => _versionBox.Text.Trim();
    public IReadOnlyList<ChairSkinDraft> Skins => _drafts;

    internal ChairExportDialog(IReadOnlyList<TextureEntry> pendingTextures, ThumbnailCache? thumbCache = null)
    {
        _thumbCache = thumbCache;
        _authorBox.Text = Theme.LastAuthor;

        Text = "Export ChairLib Skin Pack (.chair)";
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        Size = Theme.ChairDialogSize;
        MinimumSize = new Size(880, 480);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.PageBg;
        ForeColor = Theme.TextPrimary;
        Font = Theme.UiFont;
        MaximizeBox = true;
        MinimizeBox = false;
        KeyPreview = true;

        Theme.ApplyTitleBar(this);
        StyleControls();

        _drafts = ChairExportService.BuildDrafts(pendingTextures, _authorBox.Text, _packIdBox.Text);

        BuildLayout();
        PopulateGrid();
        WireEvents();
        ApplyDialogTheme();
        UpdatePackPodHeight();
        UpdateAtlasesColumnWidth();
        ValidateLive();

        Theme.ThemeChanged += OnThemeChanged;
        if (_thumbCache != null)
            _thumbCache.ThumbnailReady += OnThumbnailReady;
    }

    private void StyleControls()
    {
        Theme.StyleTextBox(_authorBox);
        Theme.StyleTextBox(_versionBox);
        Theme.StyleTextBox(_packIdBox);
        Theme.StyleSecondaryButton(_groupByPlantBtn);
        Theme.StyleSecondaryButton(_mergeSelectedBtn);
        Theme.StyleSecondaryButton(_regenKeysBtn);
        Theme.StyleSecondaryButton(_undoBtn);
        Theme.StyleSecondaryButton(_cancelBtn);
        Theme.StylePrimaryButton(_exportBtn);
        Theme.StyleGrid(_grid);
        SyncGridColumnStyles();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(14, 12, 14, 0),
            BackColor = Theme.PageBg,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));    // intro line
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));    // Pack details pod
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); // Skins in pack pod
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));    // Footer

        // 0. Intro line
        _introLabel = new Label
        {
            Text = "Exports modified atlas sheets. Merge rows or group by plant to combine textures into one skin.",
            Font = Theme.UiFont,
            ForeColor = Theme.TextSecondary,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Margin = new Padding(2, 0, 2, 10),
        };
        root.Controls.Add(_introLabel, 0, 0);

        // 1. Pack details pod (height computed dynamically so inputs never clip at 100-200% DPI)
        _packTable = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3,
            RowCount = 2,
            Padding = new Padding(14, 10, 14, 14),
            BackColor = Theme.PodBg,
            Margin = Padding.Empty,
        };
        _packTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 36));
        _packTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 24));
        _packTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        _packTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        _packTable.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        int inputH = Math.Max(34, _authorBox.PreferredHeight + 14);
        _authorFrame = Theme.CreateInputBoxFrame(_authorBox, height: inputH);
        _versionFrame = Theme.CreateInputBoxFrame(_versionBox, height: inputH);
        _packIdFrame = Theme.CreateInputBoxFrame(_packIdBox, height: inputH);
        _authorFrame.Dock = DockStyle.Fill;
        _versionFrame.Dock = DockStyle.Fill;
        _packIdFrame.Dock = DockStyle.Fill;
        _authorFrame.Margin = new Padding(0, 4, 12, 0);
        _versionFrame.Margin = new Padding(0, 4, 12, 0);
        _packIdFrame.Margin = new Padding(0, 4, 0, 0);

        var lblAuthor = MakeFieldLabel("Author");
        var lblVersion = MakeFieldLabel("Version");
        var lblPackId = MakeFieldLabel("Pack ID");
        lblAuthor.Margin = new Padding(0, 0, 12, 0);
        lblVersion.Margin = new Padding(0, 0, 12, 0);
        lblPackId.Margin = Padding.Empty;

        _packTable.Controls.Add(lblAuthor, 0, 0);
        _packTable.Controls.Add(lblVersion, 1, 0);
        _packTable.Controls.Add(lblPackId, 2, 0);
        _packTable.Controls.Add(_authorFrame, 0, 1);
        _packTable.Controls.Add(_versionFrame, 1, 1);
        _packTable.Controls.Add(_packIdFrame, 2, 1);

        _packPod = new PodPanel("Pack details", _packTable);
        _packPod.Dock = DockStyle.Top;
        _packPod.Margin = new Padding(0, 0, 0, 12);
        root.Controls.Add(_packPod, 0, 1);

        // 2. Skins in pack pod (compact single-row toolbar + table filling remaining space)
        var skinsBody = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            BackColor = Theme.PodBg,
        };
        skinsBody.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        skinsBody.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        skinsBody.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _toolbarHost = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12, 7, 12, 7),
            BackColor = Theme.PodHeaderBg,
            Margin = Padding.Empty,
        };
        _toolbarHost.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.GridLine);
            e.Graphics.DrawLine(pen, 0, _toolbarHost.Height - 1, _toolbarHost.Width, _toolbarHost.Height - 1);
        };

        var toolbarLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 6,
            RowCount = 1,
            BackColor = Theme.PodHeaderBg,
            Margin = Padding.Empty,
        };
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbarLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbarLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _groupByPlantBtn.Margin = new Padding(0, 0, 8, 0);
        _mergeSelectedBtn.Margin = new Padding(0, 0, 8, 0);
        _regenKeysBtn.Margin = new Padding(0, 0, 8, 0);
        _undoBtn.Margin = Padding.Empty;
        _countLabel.Font = Theme.UiSmall;
        _countLabel.ForeColor = Theme.TextSecondary;
        _countLabel.Anchor = AnchorStyles.Right;
        _countLabel.Margin = new Padding(12, 0, 0, 0);

        toolbarLayout.Controls.Add(_groupByPlantBtn, 0, 0);
        toolbarLayout.Controls.Add(_mergeSelectedBtn, 1, 0);
        toolbarLayout.Controls.Add(_regenKeysBtn, 2, 0);
        toolbarLayout.Controls.Add(_undoBtn, 3, 0);
        toolbarLayout.Controls.Add(_countLabel, 5, 0);
        _toolbarHost.Controls.Add(toolbarLayout);

        ConfigureGrid();
        skinsBody.Controls.Add(_toolbarHost, 0, 0);
        skinsBody.Controls.Add(_grid, 0, 1);

        _skinsPod = new PodPanel("Skins in pack", skinsBody, fillBody: true);
        _skinsPod.Dock = DockStyle.Fill;
        _skinsPod.Margin = new Padding(0, 0, 0, 12);
        root.Controls.Add(_skinsPod, 0, 2);

        // 3. Footer bar
        _footerBar = new Panel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            MinimumSize = new Size(0, 52),
            BackColor = Theme.PodBg,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(-14, 0, -14, 0),
        };
        _footerBar.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.PodBorder);
            e.Graphics.DrawLine(pen, 0, 0, _footerBar.Width, 0);
        };

        var footerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Theme.PodBg,
            Margin = Padding.Empty,
        };
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _validationLabel.Font = Theme.UiFont;
        _validationLabel.Margin = new Padding(0, 0, 14, 0);
        _cancelBtn.Margin = new Padding(0, 0, 8, 0);
        _exportBtn.Margin = Padding.Empty;

        footerLayout.Controls.Add(_validationLabel, 0, 0);
        footerLayout.Controls.Add(_cancelBtn, 1, 0);
        footerLayout.Controls.Add(_exportBtn, 2, 0);
        _footerBar.Controls.Add(footerLayout);
        root.Controls.Add(_footerBar, 0, 3);

        AcceptButton = _exportBtn;
        CancelButton = _cancelBtn;
        Controls.Add(root);
    }

    private void UpdatePackPodHeight()
    {
        if (_packPod == null || _packTable == null) return;
        int w = Math.Max(400, ClientSize.Width - 28);
        _packPod.Width = w;
        _packPod.Height = _packPod.MeasureDesiredHeight() + 2;
    }

    private void UpdateAtlasesColumnWidth()
    {
        if (_grid.Columns.Count < 6) return;
        int otherWidth = 0;
        for (int i = 0; i < 5; i++)
            otherWidth += _grid.Columns[i].Width;

        int scrollW = _grid.Controls.OfType<VScrollBar>().FirstOrDefault(s => s.Visible)?.Width ?? SystemInformation.VerticalScrollBarWidth;
        int remaining = _grid.ClientSize.Width - otherWidth - scrollW - 2;
        _grid.Columns[5].Width = Math.Max(220, remaining);
    }

    private void ConfigureGrid()
    {
        _grid.VirtualMode = false;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.AllowUserToResizeColumns = true;
        _grid.RowHeadersVisible = false;
        _grid.MultiSelect = true;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        _grid.ScrollBars = ScrollBars.Both;
        _grid.RowTemplate.Height = 52;
        _grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
        typeof(DataGridView)
            .GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
            ?.SetValue(_grid, true);

        _grid.Columns.Add(new DataGridViewImageColumn
        {
            Name = "Thumb",
            HeaderText = "",
            Width = 58,
            MinimumWidth = 58,
            ImageLayout = DataGridViewImageCellLayout.Zoom,
            ReadOnly = true,
            Resizable = DataGridViewTriState.False,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Key",
            HeaderText = "Key (unique) *",
            Width = 240,
            MinimumWidth = 175,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Plant",
            HeaderText = "Plant Name *",
            Width = 140,
            MinimumWidth = 115,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "PlantId",
            HeaderText = "Plant ID",
            Width = 92,
            MinimumWidth = 92,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "DisplayName",
            HeaderText = "Display Name",
            Width = 145,
            MinimumWidth = 120,
        });
        _grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = "Atlases",
            HeaderText = "Atlases (read-only)",
            Width = 260,
            MinimumWidth = 220,
            ReadOnly = true,
        });

        _grid.Columns[0].DefaultCellStyle.Padding = new Padding(0);
        _grid.Columns[5].DefaultCellStyle.WrapMode = DataGridViewTriState.True;

        _grid.CellPainting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _drafts.Count) return;

            if (e.ColumnIndex == 0)
            {
                bool selected = (e.State & DataGridViewElementStates.Selected) != 0;
                using (var rowBg = new SolidBrush(selected ? Theme.AccentSoft : Theme.PodBg))
                    e.Graphics!.FillRectangle(rowBg, e.CellBounds);
                e.Paint(e.CellBounds, DataGridViewPaintParts.Border);

                EnsureCheckerBrush();
                const int boxSize = 40;
                int bx = e.CellBounds.Left + (e.CellBounds.Width - boxSize) / 2;
                int by = e.CellBounds.Top + (e.CellBounds.Height - boxSize) / 2;
                var boxRect = new Rectangle(bx, by, boxSize, boxSize);

                if (_checkerBrush != null)
                    e.Graphics!.FillRectangle(_checkerBrush, boxRect);
                using (var pen = new Pen(Theme.GridLine))
                    e.Graphics!.DrawRectangle(pen, boxRect.X, boxRect.Y, boxRect.Width - 1, boxRect.Height - 1);

                var draft = _drafts[e.RowIndex];
                Bitmap? thumb = draft.Textures.Count > 0 && _thumbCache != null
                    ? _thumbCache.GetOrRequest(draft.Textures[0].PathId)
                    : null;

                if (thumb != null)
                {
                    float scale = Math.Min((float)(boxSize - 2) / Math.Max(1, thumb.Width), (float)(boxSize - 2) / Math.Max(1, thumb.Height));
                    int dw = Math.Max(1, (int)Math.Round(thumb.Width * scale));
                    int dh = Math.Max(1, (int)Math.Round(thumb.Height * scale));
                    e.Graphics!.DrawImage(thumb, bx + (boxSize - dw) / 2, by + (boxSize - dh) / 2, dw, dh);
                }

                if (draft.Textures.Count > 1)
                {
                    string badge = $"+{draft.Textures.Count - 1}";
                    var sz = TextRenderer.MeasureText(badge, Theme.UiSmall);
                    int bw = sz.Width + 4;
                    int bh = sz.Height;
                    var badgeRect = new Rectangle(boxRect.Right - bw, boxRect.Bottom - bh, bw, bh);
                    using (var bg = new SolidBrush(Theme.Accent))
                        e.Graphics!.FillRectangle(bg, badgeRect);
                    TextRenderer.DrawText(
                        e.Graphics!,
                        badge,
                        Theme.UiSmall,
                        badgeRect,
                        Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                }

                e.Handled = true;
            }
        };

        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            bool isSelected = _grid.Rows[e.RowIndex].Selected;
            if (_cellErrors.ContainsKey((e.RowIndex, e.ColumnIndex)))
            {
                e.CellStyle!.BackColor = Theme.AccentSoft;
                e.CellStyle.ForeColor = Theme.Accent;
                e.CellStyle.Font = Theme.UiBold;
                return;
            }

            if (e.ColumnIndex == 5)
            {
                e.CellStyle!.BackColor = isSelected ? Theme.AccentSoft : Theme.PodHeaderBg;
                e.CellStyle.ForeColor = Theme.TextSecondary;
            }
            else if (e.ColumnIndex is >= 1 and <= 4)
            {
                e.CellStyle!.BackColor = isSelected ? Theme.AccentSoft : Theme.InputBg;
                e.CellStyle.ForeColor = Theme.TextPrimary;
            }
        };

        _grid.CellToolTipTextNeeded += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _drafts.Count) return;
            if (_cellErrors.TryGetValue((e.RowIndex, e.ColumnIndex), out var msg))
            {
                e.ToolTipText = msg;
            }
            else if (e.ColumnIndex == 5)
            {
                var draft = _drafts[e.RowIndex];
                var lines = draft.Textures.Select(t => $"• {t.Name} ({t.Width}×{t.Height})");
                string hint = draft.Textures.Count > 1 ? "\n\nClick to expand/collapse list" : "";
                e.ToolTipText = string.Join("\n", lines) + hint;
            }
            else if (e.ColumnIndex is >= 1 and <= 4)
            {
                e.ToolTipText = "Editable — double-click or press F2";
            }
        };

        _grid.CellClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _drafts.Count || e.ColumnIndex != 5) return;
            var draft = _drafts[e.RowIndex];
            if (draft.Textures.Count <= 1) return;

            if (!_expandedRows.Add(e.RowIndex))
                _expandedRows.Remove(e.RowIndex);
            UpdateRowDisplay(e.RowIndex);
        };

        _grid.CellMouseEnter += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _drafts.Count || e.ColumnIndex != 0)
            {
                HideHoverPopup();
                return;
            }
            ShowHoverPopup(e.RowIndex);
        };

        _grid.CellMouseLeave += (_, e) =>
        {
            if (e.ColumnIndex == 0)
                HideHoverPopup();
        };

        _grid.MouseLeave += (_, _) => HideHoverPopup();
        _grid.Scroll += (_, _) => HideHoverPopup();
    }

    private void ShowHoverPopup(int rowIndex)
    {
        if (_thumbCache == null || rowIndex < 0 || rowIndex >= _drafts.Count) return;
        var draft = _drafts[rowIndex];
        if (draft.Textures.Count == 0) return;

        var tex = draft.Textures[0];
        var bmp = _thumbCache.GetOrRequest(tex.PathId);
        var cellRect = _grid.GetCellDisplayRectangle(0, rowIndex, cutOverflow: false);
        var screenPt = _grid.PointToScreen(new Point(cellRect.Right + 8, cellRect.Top));

        _hoverPopup ??= new ThumbHoverPopup();
        _hoverPopup.ShowPreview(bmp, tex.Name, $"{tex.Width}×{tex.Height}", draft.Textures.Count, screenPt);
    }

    private void HideHoverPopup()
    {
        _hoverPopup?.Hide();
    }

    private void UpdateRowDisplay(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _drafts.Count || rowIndex >= _grid.Rows.Count) return;
        var d = _drafts[rowIndex];
        bool expanded = _expandedRows.Contains(rowIndex) && d.Textures.Count > 1;

        if (expanded)
        {
            _grid.Rows[rowIndex].Cells[5].Value =
                $"▾ {d.Textures.Count} atlases:\n" + string.Join("\n", d.Textures.Select(t => $"  • {t.Name} ({t.Width}×{t.Height})"));
            int lineH = Math.Max(16, TextRenderer.MeasureText("Ag", Theme.UiFont).Height + 2);
            _grid.Rows[rowIndex].Height = Math.Max(52, (d.Textures.Count + 1) * lineH + 12);
        }
        else
        {
            string prefix = d.Textures.Count > 1 ? "▸ " : "";
            _grid.Rows[rowIndex].Cells[5].Value = prefix + d.AtlasesSummary;
            _grid.Rows[rowIndex].Height = 52;
        }
    }

    private Label MakeFieldLabel(string text)
    {
        var lbl = new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = Theme.PodTitle,
            Font = Theme.UiBold,
            Margin = Padding.Empty,
        };
        _fieldLabels.Add(lbl);
        return lbl;
    }

    private void EnsureCheckerBrush()
    {
        if (_checkerBrush != null) return;
        const int sq = 6;
        using var bmp = new Bitmap(sq * 2, sq * 2);
        bmp.SetResolution(96f, 96f);
        using (var bg = Graphics.FromImage(bmp))
        {
            using var b1 = new SolidBrush(Theme.CheckerLight);
            using var b2 = new SolidBrush(Theme.CheckerDark);
            bg.FillRectangle(b1, 0, 0, sq * 2, sq * 2);
            bg.FillRectangle(b2, sq, 0, sq, sq);
            bg.FillRectangle(b2, 0, sq, sq, sq);
        }
        _checkerBrush = new TextureBrush(bmp);
    }

    private Bitmap GetThumbPlaceholder()
    {
        if (_thumbPlaceholder != null) return _thumbPlaceholder;
        _thumbPlaceholder = new Bitmap(40, 40);
        _thumbPlaceholder.SetResolution(96f, 96f);
        return _thumbPlaceholder;
    }

    private void PopulateGrid(int selectRowIndex = -1)
    {
        _populating = true;
        try
        {
            _expandedRows.Clear();
            _grid.Rows.Clear();
            foreach (var d in _drafts)
            {
                string prefix = d.Textures.Count > 1 ? "▸ " : "";
                int idx = _grid.Rows.Add(
                    GetThumbPlaceholder(),
                    d.Key,
                    d.Plant,
                    d.PlantId?.ToString() ?? "",
                    d.DisplayName,
                    prefix + d.AtlasesSummary);
                _grid.Rows[idx].Height = 52;
            }

            if (selectRowIndex >= 0 && selectRowIndex < _grid.Rows.Count)
            {
                _grid.ClearSelection();
                _grid.Rows[selectRowIndex].Selected = true;
                _grid.CurrentCell = _grid.Rows[selectRowIndex].Cells[1];
                _grid.FirstDisplayedScrollingRowIndex = Math.Max(0, selectRowIndex);
            }
            else
            {
                _grid.ClearSelection();
                _grid.CurrentCell = null;
            }
        }
        finally
        {
            _populating = false;
        }

        UpdateCountsAndButtons();
        UpdateAtlasesColumnWidth();
    }

    private void UpdateCountsAndButtons()
    {
        int skinCount = _drafts.Count;
        int atlasCount = _drafts.Sum(d => d.Textures.Count);
        _countLabel.Text = $"{skinCount:N0} {(skinCount == 1 ? "skin" : "skins")} · {atlasCount:N0} {(atlasCount == 1 ? "atlas" : "atlases")}";

        int selectedCount = _grid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).Distinct().Count();
        _mergeSelectedBtn.Enabled = selectedCount >= 2;
        _undoBtn.Enabled = _undoStack.Count > 0;
    }

    private void PushUndoSnapshot()
    {
        var snapshot = _drafts.Select(d => new ChairSkinDraft
        {
            Key = d.Key,
            Plant = d.Plant,
            PlantId = d.PlantId,
            DisplayName = d.DisplayName,
            Textures = new List<TextureEntry>(d.Textures),
        }).ToList();
        _undoStack.Push(snapshot);
    }

    private void WireEvents()
    {
        Load += (_, _) =>
        {
            UpdatePackPodHeight();
            UpdateAtlasesColumnWidth();
            SyncGridColumnStyles();
        };
        Shown += (_, _) =>
        {
            UpdatePackPodHeight();
            UpdateAtlasesColumnWidth();
            SyncGridColumnStyles();
            _grid.Refresh();
        };
        Resize += (_, _) =>
        {
            UpdatePackPodHeight();
            UpdateAtlasesColumnWidth();
        };
        _grid.ColumnWidthChanged += (_, _) =>
        {
            if (!_populating && _grid.Columns.Count >= 6)
                _grid.Invalidate();
        };
        _grid.SelectionChanged += (_, _) => UpdateCountsAndButtons();
        _grid.CellEndEdit += (_, _) =>
        {
            if (!_populating) ValidateLive();
        };
        _grid.CellValueChanged += (_, _) =>
        {
            if (!_populating) ValidateLive();
        };
        _versionBox.TextChanged += (_, _) => ValidateLive();
        _authorBox.TextChanged += (_, _) => ValidateLive();

        _groupByPlantBtn.Click += (_, _) =>
        {
            _grid.EndEdit();
            CopyGridFieldsToDrafts();
            PushUndoSnapshot();
            _drafts = ChairExportService.GroupDraftsByPlant(_drafts, _authorBox.Text, _packIdBox.Text);
            PopulateGrid();
            ValidateLive();
        };

        _mergeSelectedBtn.Click += (_, _) =>
        {
            _grid.EndEdit();
            CopyGridFieldsToDrafts();
            var indices = _grid.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Index).ToList();
            if (indices.Count < 2) return;
            PushUndoSnapshot();
            var (merged, mergedIdx) = ChairExportService.MergeDrafts(_drafts, indices);
            _drafts = merged;
            PopulateGrid(mergedIdx);
            ValidateLive();
        };

        _regenKeysBtn.Click += (_, _) =>
        {
            _grid.EndEdit();
            CopyGridFieldsToDrafts();
            PushUndoSnapshot();
            ChairExportService.AssignUniqueKeys(_drafts, _authorBox.Text, _packIdBox.Text);
            PopulateGrid();
            ValidateLive();
        };

        _undoBtn.Click += (_, _) =>
        {
            if (_undoStack.Count == 0) return;
            _drafts = _undoStack.Pop();
            PopulateGrid();
            ValidateLive();
        };

        _exportBtn.Click += (_, _) =>
        {
            _grid.EndEdit();
            ValidateLive();
            if (!_isValid)
                return;

            CopyGridFieldsToDrafts();
            foreach (var d in _drafts)
            {
                if (string.IsNullOrWhiteSpace(d.DisplayName))
                    d.DisplayName = d.Key;
            }

            Theme.SaveLastAuthor(_authorBox.Text);
            DialogResult = DialogResult.OK;
            Close();
        };

        FormClosing += (_, _) =>
        {
            HideHoverPopup();
            if (WindowState == FormWindowState.Normal)
                Theme.SaveChairDialogSize(Width, Height);
        };
    }

    private void ValidateLive()
    {
        _cellErrors.Clear();
        string? summaryError = null;

        string version = _versionBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(version) || !VersionRegex.IsMatch(version))
            summaryError = "Version must look like 1.0 or 1.0.0 (optional suffix like -beta).";

        var seenKeys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _drafts.Count && i < _grid.Rows.Count; i++)
        {
            var row = _grid.Rows[i];
            string key = row.Cells[1].Value?.ToString()?.Trim() ?? "";
            string plant = row.Cells[2].Value?.ToString()?.Trim() ?? "";
            string plantIdRaw = row.Cells[3].Value?.ToString()?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(key))
            {
                const string msg = "Key is required and cannot be empty.";
                _cellErrors[(i, 1)] = msg;
                summaryError ??= $"Row {i + 1}: {msg}";
            }
            else if (seenKeys.TryGetValue(key, out int firstRow))
            {
                string msg = $"Duplicate key '{key}' (also in row {firstRow + 1}). Merge, Group by Plant, or Regenerate Keys.";
                _cellErrors[(firstRow, 1)] = msg;
                _cellErrors[(i, 1)] = msg;
                summaryError ??= msg;
            }
            else
            {
                seenKeys[key] = i;
            }

            int? plantId = null;
            if (!string.IsNullOrWhiteSpace(plantIdRaw))
            {
                if (!int.TryParse(plantIdRaw, out int parsed))
                {
                    string msg = $"Plant ID '{plantIdRaw}' must be an integer.";
                    _cellErrors[(i, 3)] = msg;
                    summaryError ??= $"Row {i + 1}: {msg}";
                }
                else
                {
                    plantId = parsed;
                }
            }

            if (string.IsNullOrWhiteSpace(plant) && !plantId.HasValue)
            {
                const string msg = "Enter either a Plant Name or a Plant ID.";
                _cellErrors[(i, 2)] = msg;
                _cellErrors[(i, 3)] = msg;
                summaryError ??= $"Row {i + 1}: {msg}";
            }
        }

        _isValid = summaryError == null && _drafts.Count > 0;
        _exportBtn.Enabled = _isValid;

        if (_isValid)
        {
            _validationLabel.Text = "Ready to export.";
            _validationLabel.ForeColor = Theme.TextSecondary;
            _validationLabel.Font = Theme.UiFont;
        }
        else
        {
            _validationLabel.Text = $"⚠ {summaryError ?? "Add at least one skin to export."}";
            _validationLabel.ForeColor = Theme.Accent;
            _validationLabel.Font = Theme.UiBold;
        }

        _grid.Invalidate();
    }

    private void CopyGridFieldsToDrafts()
    {
        for (int i = 0; i < _drafts.Count && i < _grid.Rows.Count; i++)
        {
            var row = _grid.Rows[i];
            _drafts[i].Key = row.Cells[1].Value?.ToString()?.Trim() ?? "";
            _drafts[i].Plant = row.Cells[2].Value?.ToString()?.Trim() ?? "";
            string plantIdRaw = row.Cells[3].Value?.ToString()?.Trim() ?? "";
            _drafts[i].PlantId = int.TryParse(plantIdRaw, out int parsed) ? parsed : null;
            _drafts[i].DisplayName = row.Cells[4].Value?.ToString()?.Trim() ?? "";
        }
    }

    private void OnThumbnailReady(bool isSprite, long pathId)
    {
        if (isSprite || IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            if (IsDisposed) return;
            for (int i = 0; i < _drafts.Count; i++)
            {
                if (_drafts[i].Textures.Count > 0 && _drafts[i].Textures[0].PathId == pathId)
                    _grid.InvalidateCell(0, i);
            }
        });
    }

    private void OnThemeChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
            BeginInvoke(ApplyDialogTheme);
        else
            ApplyDialogTheme();
    }

    private void ApplyDialogTheme()
    {
        Theme.ApplyTitleBar(this);
        BackColor = Theme.PageBg;
        ForeColor = Theme.TextPrimary;

        _introLabel.ForeColor = Theme.TextSecondary;
        foreach (var lbl in _fieldLabels)
            lbl.ForeColor = Theme.PodTitle;

        Theme.RefreshInputFrameTheme(_authorFrame, _authorBox);
        Theme.RefreshInputFrameTheme(_versionFrame, _versionBox);
        Theme.RefreshInputFrameTheme(_packIdFrame, _packIdBox);

        Theme.StyleSecondaryButton(_groupByPlantBtn);
        Theme.StyleSecondaryButton(_mergeSelectedBtn);
        Theme.StyleSecondaryButton(_regenKeysBtn);
        Theme.StyleSecondaryButton(_undoBtn);
        Theme.StyleSecondaryButton(_cancelBtn);
        Theme.StylePrimaryButton(_exportBtn);
        Theme.StyleGrid(_grid);
        SyncGridColumnStyles();

        _packPod.ApplyTheme();
        _skinsPod.ApplyTheme();
        _toolbarHost.BackColor = Theme.PodHeaderBg;
        foreach (Control c in _toolbarHost.Controls)
            c.BackColor = Theme.PodHeaderBg;
        _countLabel.ForeColor = Theme.TextSecondary;

        _footerBar.BackColor = Theme.PodBg;
        foreach (Control c in _footerBar.Controls)
            c.BackColor = Theme.PodBg;

        _checkerBrush?.Dispose();
        _checkerBrush = null;
        _thumbPlaceholder?.Dispose();
        _thumbPlaceholder = null;
        _hoverPopup?.Invalidate();
        UpdatePackPodHeight();
        ValidateLive();
        Invalidate(true);
    }

    private void SyncGridColumnStyles()
    {
        if (_grid.Columns.Count < 6) return;
        _grid.Columns[0].DefaultCellStyle.BackColor = Theme.PodBg;
        _grid.Columns[0].DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
        for (int c = 1; c <= 4; c++)
        {
            _grid.Columns[c].DefaultCellStyle.BackColor = Theme.InputBg;
            _grid.Columns[c].DefaultCellStyle.ForeColor = Theme.TextPrimary;
            _grid.Columns[c].DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
            _grid.Columns[c].DefaultCellStyle.SelectionForeColor = Theme.TextPrimary;
        }
        _grid.Columns[5].DefaultCellStyle.BackColor = Theme.PodHeaderBg;
        _grid.Columns[5].DefaultCellStyle.ForeColor = Theme.TextSecondary;
        _grid.Columns[5].DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
        _grid.Columns[5].DefaultCellStyle.SelectionForeColor = Theme.TextPrimary;
        _grid.Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.ThemeChanged -= OnThemeChanged;
            if (_thumbCache != null)
                _thumbCache.ThumbnailReady -= OnThumbnailReady;
            _checkerBrush?.Dispose();
            _thumbPlaceholder?.Dispose();
            _hoverPopup?.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class ThumbHoverPopup : Form
    {
        private Bitmap? _image;
        private string _name = "";
        private string _meta = "";
        private int _atlasCount = 1;

        protected override bool ShowWithoutActivation => true;

        public ThumbHoverPopup()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(216, 250);
            DoubleBuffered = true;
        }

        public void ShowPreview(Bitmap? image, string name, string dimensions, int atlasCount, Point screenLocation)
        {
            _image = image;
            _name = name;
            _meta = atlasCount > 1 ? $"{dimensions}  ·  +{atlasCount - 1} more atlas" : dimensions;
            _atlasCount = atlasCount;

            var work = Screen.FromPoint(screenLocation).WorkingArea;
            int x = Math.Clamp(screenLocation.X, work.Left + 8, work.Right - Width - 8);
            int y = Math.Clamp(screenLocation.Y, work.Top + 8, work.Bottom - Height - 8);
            Location = new Point(x, y);
            if (!Visible) Show();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.PodBg);

            const int pad = 10;
            const int imgBox = 196;
            var rect = new Rectangle(pad, pad, imgBox, imgBox);

            // Checkerboard well
            const int sq = 8;
            using (var b1 = new SolidBrush(Theme.CheckerLight))
            using (var b2 = new SolidBrush(Theme.CheckerDark))
            {
                g.FillRectangle(b1, rect);
                for (int y = 0; y < imgBox; y += sq)
                {
                    for (int x = 0; x < imgBox; x += sq)
                    {
                        if (((x / sq) + (y / sq)) % 2 == 1)
                            g.FillRectangle(b2, rect.X + x, rect.Y + y, Math.Min(sq, imgBox - x), Math.Min(sq, imgBox - y));
                    }
                }
            }

            if (_image != null)
            {
                float scale = Math.Min((float)(imgBox - 8) / Math.Max(1, _image.Width), (float)(imgBox - 8) / Math.Max(1, _image.Height));
                int dw = Math.Max(1, (int)Math.Round(_image.Width * scale));
                int dh = Math.Max(1, (int)Math.Round(_image.Height * scale));
                g.DrawImage(_image, rect.X + (imgBox - dw) / 2, rect.Y + (imgBox - dh) / 2, dw, dh);
            }

            using (var pen = new Pen(Theme.PodBorder))
            {
                g.DrawRectangle(pen, rect.X, rect.Y, rect.Width - 1, rect.Height - 1);
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }

            TextRenderer.DrawText(
                g,
                _name,
                Theme.UiBold,
                new Rectangle(pad, rect.Bottom + 5, imgBox, 18),
                Theme.TextPrimary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);

            TextRenderer.DrawText(
                g,
                _meta,
                Theme.UiSmall,
                new Rectangle(pad, rect.Bottom + 23, imgBox, 16),
                _atlasCount > 1 ? Theme.Accent : Theme.TextSecondary,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        }
    }
}
