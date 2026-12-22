namespace UnitySpriteReplacer;

public sealed class ChairExportDialog : Form
{
    private readonly TextBox _authorBox = new() { Text = Environment.UserName, Width = 180 };
    private readonly TextBox _versionBox = new() { Text = "1.0.0", Width = 100 };
    private readonly TextBox _packIdBox = new() { Text = "mypack", Width = 160 };
    private readonly Button _regenKeysBtn = new() { Text = "Regenerate Keys" };
    private readonly DataGridView _grid = new() { Dock = DockStyle.Fill };
    private readonly Button _cancelBtn = new() { Text = "Cancel", DialogResult = DialogResult.Cancel };
    private readonly Button _exportBtn = new() { Text = "Export .chair..." };

    private readonly List<ChairSkinDraft> _drafts;

    public string Author => _authorBox.Text.Trim();
    public string Version => _versionBox.Text.Trim();
    public IReadOnlyList<ChairSkinDraft> Skins => _drafts;

    public ChairExportDialog(IReadOnlyList<TextureEntry> pendingTextures)
    {
        Text = "Export ChairLib Skin Pack (.chair)";
        Width = 860;
        Height = 520;
        MinimumSize = new Size(720, 380);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Canvas;
        ForeColor = Theme.TextPrimary;
        Font = Theme.UiFont;
        MaximizeBox = false;
        MinimizeBox = false;

        Theme.EnableDarkTitleBar(this);
        Theme.StyleTextBox(_authorBox);
        Theme.StyleTextBox(_versionBox);
        Theme.StyleTextBox(_packIdBox);
        Theme.StyleSecondaryButton(_regenKeysBtn);
        Theme.StyleSecondaryButton(_cancelBtn);
        Theme.StylePrimaryButton(_exportBtn);
        Theme.StyleGrid(_grid);

        _drafts = ChairExportService.BuildDrafts(pendingTextures, _authorBox.Text, _packIdBox.Text);

        BuildLayout();
        PopulateGrid();
        WireEvents();
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(14),
            BackColor = Theme.Canvas,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Top metadata bar
        var metaBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            BackColor = Theme.Surface,
            Padding = new Padding(10),
            Margin = new Padding(0, 0, 0, 10),
        };
        metaBar.Controls.Add(MakeFieldLabel("Author:"));
        _authorBox.Margin = new Padding(0, 4, 14, 0);
        metaBar.Controls.Add(_authorBox);
        metaBar.Controls.Add(MakeFieldLabel("Version:"));
        _versionBox.Margin = new Padding(0, 4, 14, 0);
        metaBar.Controls.Add(_versionBox);
        metaBar.Controls.Add(MakeFieldLabel("Pack ID:"));
        _packIdBox.Margin = new Padding(0, 4, 12, 0);
        metaBar.Controls.Add(_packIdBox);
        _regenKeysBtn.Margin = new Padding(0, 0, 0, 0);
        metaBar.Controls.Add(_regenKeysBtn);
        root.Controls.Add(Theme.WrapInCard(metaBar), 0, 0);

        // Helper hint
        var hint = new Label
        {
            Text = "Exports modified full atlas sheets (atlas_swap mode). Verify each row's Plant name (or Plant ID) matches a ChairLib PlantType.",
            ForeColor = Theme.TextMuted,
            AutoSize = true,
            Margin = new Padding(2, 8, 0, 8),
        };
        root.Controls.Add(hint, 0, 1);

        // Editable grid
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Key", HeaderText = "Key (unique)", FillWeight = 32 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Plant", HeaderText = "Plant Name", FillWeight = 20 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "PlantId", HeaderText = "Plant ID (opt)", FillWeight = 12 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "DisplayName", HeaderText = "Display Name", FillWeight = 22 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "Atlases", HeaderText = "Atlases", FillWeight = 14, ReadOnly = true });
        root.Controls.Add(Theme.WrapInCard(_grid, "SKINS IN PACK (GROUPED BY TEXTURE NAME)"), 0, 2);

        // Bottom buttons
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            Margin = new Padding(0, 10, 0, 0),
        };
        _exportBtn.Margin = new Padding(6, 0, 0, 0);
        buttons.Controls.Add(_exportBtn);
        buttons.Controls.Add(_cancelBtn);
        root.Controls.Add(buttons, 0, 3);

        AcceptButton = _exportBtn;
        CancelButton = _cancelBtn;
        Controls.Add(root);
    }

    private static Label MakeFieldLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = Theme.TextMuted,
        Font = Theme.UiBold,
        Margin = new Padding(0, 7, 6, 0),
    };

    private void PopulateGrid()
    {
        _grid.Rows.Clear();
        foreach (var d in _drafts)
        {
            _grid.Rows.Add(
                d.Key,
                d.Plant,
                d.PlantId?.ToString() ?? "",
                d.DisplayName,
                d.AtlasesSummary);
        }
    }

    private void WireEvents()
    {
        _regenKeysBtn.Click += (_, _) =>
        {
            CommitGridToDrafts();
            for (int i = 0; i < _drafts.Count; i++)
            {
                var d = _drafts[i];
                var basis = !string.IsNullOrWhiteSpace(d.Plant) ? d.Plant : d.Textures[0].Name;
                d.Key = ChairExportService.BuildKey(_authorBox.Text, _packIdBox.Text, basis);
                _grid.Rows[i].Cells[0].Value = d.Key;
            }
        };

        _exportBtn.Click += (_, _) =>
        {
            _grid.EndEdit();
            if (!CommitGridToDrafts(out var error))
            {
                MessageBox.Show(this, error, "Invalid skin metadata", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        };
    }

    private void CommitGridToDrafts() => CommitGridToDrafts(out _);

    private bool CommitGridToDrafts(out string error)
    {
        error = "";
        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < _drafts.Count; i++)
        {
            var row = _grid.Rows[i];
            string key = row.Cells[0].Value?.ToString()?.Trim() ?? "";
            string plant = row.Cells[1].Value?.ToString()?.Trim() ?? "";
            string plantIdRaw = row.Cells[2].Value?.ToString()?.Trim() ?? "";
            string displayName = row.Cells[3].Value?.ToString()?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(key))
            {
                error = $"Row {i + 1}: Key cannot be empty.";
                return false;
            }

            if (!seenKeys.Add(key))
            {
                error = $"Row {i + 1}: Duplicate key '{key}'.";
                return false;
            }

            int? plantId = null;
            if (!string.IsNullOrWhiteSpace(plantIdRaw))
            {
                if (!int.TryParse(plantIdRaw, out int parsed))
                {
                    error = $"Row {i + 1}: Plant ID '{plantIdRaw}' must be an integer.";
                    return false;
                }
                plantId = parsed;
            }

            if (string.IsNullOrWhiteSpace(plant) && !plantId.HasValue)
            {
                error = $"Row {i + 1}: Enter either a Plant Name or a Plant ID.";
                return false;
            }

            _drafts[i].Key = key;
            _drafts[i].Plant = plant;
            _drafts[i].PlantId = plantId;
            _drafts[i].DisplayName = string.IsNullOrWhiteSpace(displayName) ? key : displayName;
        }

        return true;
    }
}
