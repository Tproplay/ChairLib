using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace UnitySpriteReplacer;

public sealed class EditorForm : Form
{
    private readonly BundleSession _session;
    private readonly TextureEntry? _textureTarget;
    private readonly SpriteEntry? _spriteTarget;
    private readonly IReadOnlyList<SpriteEntry> _sheetSprites;
    private readonly bool _hasSprites;

    private readonly Bitmap _oldBitmap;
    private Bitmap? _uploadedRaw;
    private Bitmap? _afterBitmap;

    private readonly SharedViewState _viewState = new();
    private readonly SyncZoomPanCanvas _oldCanvas;
    private readonly SyncZoomPanCanvas _afterCanvas;
    private readonly Panel _afterHost = new() { Dock = DockStyle.Fill, AllowDrop = true };
    private readonly Panel _afterEmptyOverlay = new() { Dock = DockStyle.Fill, AllowDrop = true };
    private readonly Button _emptyUploadBtn = new() { Text = "Upload Custom PNG..." };
    private readonly Label _emptyDropLabel = new() { AutoSize = true, TextAlign = ContentAlignment.MiddleCenter };

    private PodPanel _currentPod = null!;
    private PodPanel _replacementPod = null!;
    private Panel _footerBar = null!;
    private Label _hintLabel = null!;

    private readonly Label _infoLabel = new() { AutoSize = true, ForeColor = Theme.TextSecondary, Margin = new Padding(0, 4, 0, 0) };
    private readonly Button _replaceBtn = new() { Text = "Replace PNG...", Visible = false };
    private readonly Button _resetViewBtn = new() { Text = "Reset View" };
    private readonly OrangeCheckBox _autoFitCheck = new() { Text = "Auto-fit to original size", Checked = true };
    private readonly OrangeCheckBox _showRectsCheck = new() { Text = "Show sprite rects", Checked = true };
    private readonly OrangeCheckBox _autoFixMaskCheck = new() { Checked = true };
    private readonly Button _applyBtn = new() { Text = "Apply", Enabled = false };
    private readonly Button _cancelBtn = new() { Text = "Cancel" };

    private EditorForm(
        BundleSession session,
        TextureEntry? textureTarget,
        SpriteEntry? spriteTarget,
        Bitmap oldBitmap)
    {
        _session = session;
        _textureTarget = textureTarget;
        _spriteTarget = spriteTarget;
        _oldBitmap = oldBitmap;
        _sheetSprites = textureTarget != null
            ? session.Sprites.Where(s => s.TextureId == textureTarget.PathId).ToList()
            : Array.Empty<SpriteEntry>();
        _hasSprites = textureTarget == null || _sheetSprites.Count > 0;

        _oldCanvas = new SyncZoomPanCanvas(_viewState);
        _afterCanvas = new SyncZoomPanCanvas(_viewState) { AllowDrop = true };

        Text = textureTarget != null
            ? $"Edit Texture Sheet — {textureTarget.Name} ({textureTarget.Width}×{textureTarget.Height})"
            : $"Edit Sprite — {spriteTarget!.Name} [{spriteTarget.TextureName}] ({spriteTarget.RectW:0.#}×{spriteTarget.RectH:0.#})";

        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        try { Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Width = 1140;
        Height = 720;
        MinimumSize = new Size(780, 520);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.PageBg;
        ForeColor = Theme.TextPrimary;
        Font = Theme.UiFont;

        if (textureTarget != null)
        {
            _autoFixMaskCheck.Text = $"Auto-fix sprite masks ({_sheetSprites.Count} sprite(s) on sheet)";
            _autoFixMaskCheck.Enabled = _hasSprites;
            _autoFixMaskCheck.Checked = _hasSprites;
            _showRectsCheck.Visible = true;
            _showRectsCheck.Enabled = _hasSprites;
            _showRectsCheck.Checked = _hasSprites;
        }
        else
        {
            _autoFixMaskCheck.Text = "Auto-fix sprite mask (4v/6i rectangle)";
            _autoFixMaskCheck.Enabled = true;
            _autoFixMaskCheck.Checked = true;
            _showRectsCheck.Visible = false;
        }

        Theme.ApplyTitleBar(this);
        Theme.StylePrimaryButton(_emptyUploadBtn);
        Theme.StyleSecondaryButton(_replaceBtn);
        Theme.StyleSecondaryButton(_resetViewBtn);
        Theme.StylePrimaryButton(_applyBtn);
        Theme.StyleSecondaryButton(_cancelBtn);

        BuildLayout();
        WireEvents();
        ApplyEditorTheme();
        RefreshPreviews();

        Theme.ThemeChanged += OnThemeChanged;
    }

    public static EditorForm ForTexture(BundleSession session, TextureEntry texture)
    {
        if (!session.TryGetEffectiveTextureBitmap(texture.PathId, out var bmp, out var err) || bmp == null)
            bmp = CreateUnavailablePlaceholder(texture.Width, texture.Height, err ?? "Preview unavailable");
        return new EditorForm(session, texture, null, bmp);
    }

    public static EditorForm ForSprite(BundleSession session, SpriteEntry sprite)
    {
        if (!session.TryGetEffectiveTextureBitmap(sprite.TextureId, out var sheet, out var err) || sheet == null)
            throw new InvalidOperationException(
                $"Cannot preview/composite individual sprite '{sprite.Name}' because parent Texture2D '{sprite.TextureName}' could not be decoded ({err}).\n\nUse 'Edit Texture Sheet...' to replace the full Texture2D sheet instead.");

        using (sheet)
        {
            var cropped = BundleSession.CropSpriteFromSheet(sheet, sprite);
            return new EditorForm(session, null, sprite, cropped);
        }
    }

    private static Bitmap CreateUnavailablePlaceholder(int width, int height, string reason)
    {
        var bmp = new Bitmap(Math.Max(1, width), Math.Max(1, height), PixelFormat.Format32bppArgb);
        bmp.SetResolution(96f, 96f);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Theme.PodBg);
        using var font = new Font("Segoe UI", Math.Max(12f, width / 45f));
        using var brush = new SolidBrush(Theme.TextSecondary);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(
            $"Current preview unavailable ({width}×{height})\nUpload or drop a custom PNG to replace this Texture2D.\n\n{reason}",
            font,
            brush,
            new RectangleF(24, 24, bmp.Width - 48, bmp.Height - 48),
            sf);
        return bmp;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(14, 12, 14, 0),
            BackColor = Theme.PageBg,
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Top toolbar
        var topBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            Margin = new Padding(0, 0, 0, 10),
            BackColor = Theme.PageBg,
        };
        _replaceBtn.Margin = new Padding(0, 0, 8, 0);
        _resetViewBtn.Margin = new Padding(0, 0, 14, 0);
        _autoFitCheck.Margin = new Padding(0, 5, 14, 0);
        _showRectsCheck.Margin = new Padding(0, 5, 0, 0);
        topBar.Controls.Add(_replaceBtn);
        topBar.Controls.Add(_resetViewBtn);
        topBar.Controls.Add(_autoFitCheck);
        topBar.Controls.Add(_showRectsCheck);
        root.Controls.Add(topBar, 0, 0);

        // Replacement empty state (upload button + drop hint centered inside pane)
        var emptyStack = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            BackColor = Theme.PodBg,
            AllowDrop = true,
        };
        emptyStack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        emptyStack.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        emptyStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        emptyStack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        emptyStack.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        _emptyUploadBtn.Anchor = AnchorStyles.None;
        _emptyUploadBtn.Margin = new Padding(0, 0, 0, 10);
        _emptyDropLabel.Text = "or drag and drop a PNG file here";
        _emptyDropLabel.Font = Theme.UiFont;
        _emptyDropLabel.ForeColor = Theme.TextSecondary;
        _emptyDropLabel.Anchor = AnchorStyles.None;
        emptyStack.Controls.Add(_emptyUploadBtn, 0, 1);
        emptyStack.Controls.Add(_emptyDropLabel, 0, 2);

        _afterEmptyOverlay.Controls.Add(emptyStack);
        _afterHost.Controls.Add(_afterCanvas);
        _afterHost.Controls.Add(_afterEmptyOverlay);
        _afterEmptyOverlay.BringToFront();

        // Side-by-side Current | Replacement pods (no orange top strip)
        var compareGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.PageBg,
            Margin = new Padding(0, 0, 0, 10),
        };
        compareGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        compareGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        compareGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _hintLabel = new Label
        {
            Text = "Drag to pan · Mouse wheel to zoom · Synced between Current and Replacement",
            Font = Theme.UiSmall,
            ForeColor = Theme.TextSecondary,
            AutoSize = true,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
        };

        _currentPod = new PodPanel("Current", _oldCanvas, footer: _hintLabel, fillBody: true);
        _currentPod.Dock = DockStyle.Fill;
        _currentPod.Margin = new Padding(0, 0, 6, 0);

        _replacementPod = new PodPanel("Replacement", _afterHost, fillBody: true);
        _replacementPod.Dock = DockStyle.Fill;
        _replacementPod.Margin = new Padding(6, 0, 0, 0);

        compareGrid.Controls.Add(_currentPod, 0, 0);
        compareGrid.Controls.Add(_replacementPod, 1, 0);
        root.Controls.Add(compareGrid, 0, 1);

        // Footer bar
        _footerBar = new Panel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            MinimumSize = new Size(0, 56),
            BackColor = Theme.PodBg,
            Padding = new Padding(14, 10, 14, 10),
            Margin = new Padding(-14, 0, -14, 0),
        };
        _footerBar.Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.PodBorder);
            e.Graphics.DrawLine(pen, 0, 0, _footerBar.Width, 0);
        };

        var bottomBar = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Theme.PodBg,
            Margin = Padding.Empty,
        };
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftStack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Theme.PodBg,
            Margin = Padding.Empty,
        };
        leftStack.Controls.Add(_autoFixMaskCheck);
        leftStack.Controls.Add(_infoLabel);

        _applyBtn.Margin = new Padding(8, 6, 8, 0);
        _cancelBtn.Margin = new Padding(0, 6, 0, 0);
        bottomBar.Controls.Add(leftStack, 0, 0);
        bottomBar.Controls.Add(_applyBtn, 1, 0);
        bottomBar.Controls.Add(_cancelBtn, 2, 0);
        _footerBar.Controls.Add(bottomBar);
        root.Controls.Add(_footerBar, 0, 2);

        Controls.Add(root);
        AcceptButton = _applyBtn;
        CancelButton = _cancelBtn;
    }

    private void WireEvents()
    {
        _viewState.Changed += () =>
        {
            _oldCanvas.Invalidate();
            _afterCanvas.Invalidate();
        };

        Shown += (_, _) => _viewState.FitToSize(_oldBitmap.Width, _oldBitmap.Height, _oldCanvas.ClientSize);

        _emptyUploadBtn.Click += (_, _) => UploadImage();
        _replaceBtn.Click += (_, _) => UploadImage();
        _resetViewBtn.Click += (_, _) => _viewState.FitToSize(_oldBitmap.Width, _oldBitmap.Height, _oldCanvas.ClientSize);
        _autoFitCheck.CheckedChanged += (_, _) => RebuildAfterBitmap();
        _showRectsCheck.CheckedChanged += (_, _) => RefreshPreviews();
        _applyBtn.Click += (_, _) => ApplyAndClose();
        _cancelBtn.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };

        // Drag-and-drop PNG onto Replacement pane
        void HandleDragEnter(object? _, DragEventArgs e)
        {
            if (TryGetDroppedImagePath(e, out string _))
                e.Effect = DragDropEffects.Copy;
            else
                e.Effect = DragDropEffects.None;
        }
        void HandleDragDrop(object? _, DragEventArgs e)
        {
            if (TryGetDroppedImagePath(e, out var filePath))
                LoadImageFromPath(filePath);
        }

        _afterHost.DragEnter += HandleDragEnter;
        _afterHost.DragDrop += HandleDragDrop;
        _afterCanvas.DragEnter += HandleDragEnter;
        _afterCanvas.DragDrop += HandleDragDrop;
        _afterEmptyOverlay.DragEnter += HandleDragEnter;
        _afterEmptyOverlay.DragDrop += HandleDragDrop;
        foreach (Control child in _afterEmptyOverlay.Controls)
        {
            child.AllowDrop = true;
            child.DragEnter += HandleDragEnter;
            child.DragDrop += HandleDragDrop;
        }
    }

    private static bool TryGetDroppedImagePath(DragEventArgs e, out string path)
    {
        path = "";
        if (e.Data?.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0)
            return false;
        string candidate = files[0];
        string ext = Path.GetExtension(candidate).ToLowerInvariant();
        if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp")
        {
            path = candidate;
            return true;
        }
        return false;
    }

    private void UploadImage()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Select Replacement PNG",
            Filter = "PNG / Image Files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All Files (*.*)|*.*",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        LoadImageFromPath(dlg.FileName);
    }

    private void LoadImageFromPath(string filePath)
    {
        try
        {
            using var loaded = new Bitmap(filePath);
            _uploadedRaw?.Dispose();
            _uploadedRaw = new Bitmap(loaded.Width, loaded.Height, PixelFormat.Format32bppArgb);
            _uploadedRaw.SetResolution(96f, 96f);
            using (var g = Graphics.FromImage(_uploadedRaw))
                g.DrawImage(loaded, 0, 0, loaded.Width, loaded.Height);

            _afterEmptyOverlay.Visible = false;
            _replaceBtn.Visible = true;
            RebuildAfterBitmap();
            _applyBtn.Enabled = true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Failed to load image", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void RebuildAfterBitmap()
    {
        _afterBitmap?.Dispose();
        _afterBitmap = null;

        if (_uploadedRaw != null)
        {
            _afterBitmap = BundleSession.ResizeOrPlaceBitmap(
                _uploadedRaw,
                _oldBitmap.Width,
                _oldBitmap.Height,
                _autoFitCheck.Checked);
        }

        RefreshPreviews();
    }

    private void RefreshPreviews()
    {
        _oldCanvas.SetImage(DecoratePreview(_oldBitmap));
        _afterCanvas.SetImage(_afterBitmap != null ? DecoratePreview(_afterBitmap) : null);

        _infoLabel.Text = _uploadedRaw != null
            ? $"Replacement: {_uploadedRaw.Width}×{_uploadedRaw.Height} → Target: {_oldBitmap.Width}×{_oldBitmap.Height}  (Zoom: {_viewState.Zoom * 100:0}%)"
            : $"Original size: {_oldBitmap.Width}×{_oldBitmap.Height} — upload or drop a PNG onto Replacement to preview.";
    }

    private Bitmap DecoratePreview(Bitmap source)
    {
        var copy = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
        copy.SetResolution(96f, 96f);
        using var g = Graphics.FromImage(copy);
        g.DrawImage(source, 0, 0, source.Width, source.Height);

        if (_textureTarget != null && _showRectsCheck.Checked && _sheetSprites.Count > 0)
        {
            using var pen = new Pen(Theme.Accent, 2f);
            using var font = new Font("Segoe UI Semibold", Math.Max(10f, source.Width / 70f));
            using var textBrush = new SolidBrush(Theme.Accent);

            foreach (var s in _sheetSprites)
            {
                int x = (int)Math.Round(s.RectX);
                int w = (int)Math.Round(s.RectW);
                int h = (int)Math.Round(s.RectH);
                int y = source.Height - (int)Math.Round(s.RectY) - h;
                g.DrawRectangle(pen, x, y, w, h);
                g.DrawString(s.Name, font, textBrush, x + 4, y + 4);
            }
        }

        return copy;
    }

    private void ApplyAndClose()
    {
        if (_afterBitmap == null || _uploadedRaw == null) return;

        bool sizeMismatch = _uploadedRaw.Width != _oldBitmap.Width || _uploadedRaw.Height != _oldBitmap.Height;
        if (sizeMismatch && !_autoFitCheck.Checked)
        {
            var res = MessageBox.Show(
                this,
                $"The replacement image ({_uploadedRaw.Width}×{_uploadedRaw.Height}) differs from the target size ({_oldBitmap.Width}×{_oldBitmap.Height}), and \"Auto-fit to original size\" is off.\n\nApply anyway (image will be placed unscaled)?",
                "Image Size Mismatch",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (res != DialogResult.Yes)
                return;
        }

        if (_textureTarget != null)
            _session.QueueTextureEdit(_textureTarget.PathId, _afterBitmap, _autoFixMaskCheck.Checked, _autoFitCheck.Checked);
        else if (_spriteTarget != null)
            _session.QueueSpriteEdit(_spriteTarget.PathId, _uploadedRaw, _autoFitCheck.Checked, _autoFixMaskCheck.Checked);

        DialogResult = DialogResult.OK;
        Close();
    }

    private void OnThemeChanged()
    {
        if (IsDisposed) return;
        if (InvokeRequired)
            BeginInvoke(ApplyEditorTheme);
        else
            ApplyEditorTheme();
    }

    private void ApplyEditorTheme()
    {
        Theme.ApplyTitleBar(this);
        BackColor = Theme.PageBg;
        ForeColor = Theme.TextPrimary;

        _infoLabel.ForeColor = Theme.TextSecondary;
        _hintLabel.ForeColor = Theme.TextSecondary;
        _emptyDropLabel.ForeColor = Theme.TextSecondary;
        _afterEmptyOverlay.BackColor = Theme.PodBg;
        foreach (Control c in _afterEmptyOverlay.Controls)
            c.BackColor = Theme.PodBg;

        _autoFitCheck.Invalidate();
        _showRectsCheck.Invalidate();
        _autoFixMaskCheck.Invalidate();

        Theme.StylePrimaryButton(_emptyUploadBtn);
        Theme.StyleSecondaryButton(_replaceBtn);
        Theme.StyleSecondaryButton(_resetViewBtn);
        Theme.StylePrimaryButton(_applyBtn);
        Theme.StyleSecondaryButton(_cancelBtn);

        _currentPod.ApplyTheme();
        _replacementPod.ApplyTheme();
        _oldCanvas.ResetTheme();
        _afterCanvas.ResetTheme();

        _footerBar.BackColor = Theme.PodBg;
        foreach (Control c in _footerBar.Controls)
        {
            c.BackColor = Theme.PodBg;
            foreach (Control inner in c.Controls)
                inner.BackColor = Theme.PodBg;
        }

        Invalidate(true);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Theme.ThemeChanged -= OnThemeChanged;
            _oldCanvas.Dispose();
            _afterCanvas.Dispose();
            _oldBitmap.Dispose();
            _uploadedRaw?.Dispose();
            _afterBitmap?.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class SharedViewState
    {
        public float Zoom { get; private set; } = 1f;
        public float PanX { get; private set; }
        public float PanY { get; private set; }

        public event Action? Changed;

        public void FitToSize(int imgW, int imgH, Size viewport)
        {
            if (imgW <= 0 || imgH <= 0 || viewport.Width <= 0 || viewport.Height <= 0) return;
            float scale = Math.Min((viewport.Width - 24f) / imgW, (viewport.Height - 24f) / imgH);
            Zoom = Math.Clamp(scale, 0.05f, 16f);
            PanX = (viewport.Width - imgW * Zoom) / 2f;
            PanY = (viewport.Height - imgH * Zoom) / 2f;
            Changed?.Invoke();
        }

        public void ZoomAt(Point cursor, int delta)
        {
            float factor = delta > 0 ? 1.15f : 1f / 1.15f;
            float newZoom = Math.Clamp(Zoom * factor, 0.05f, 16f);
            if (Math.Abs(newZoom - Zoom) < 0.0001f) return;

            float worldX = (cursor.X - PanX) / Zoom;
            float worldY = (cursor.Y - PanY) / Zoom;
            Zoom = newZoom;
            PanX = cursor.X - worldX * Zoom;
            PanY = cursor.Y - worldY * Zoom;
            Changed?.Invoke();
        }

        public void PanBy(int dx, int dy)
        {
            PanX += dx;
            PanY += dy;
            Changed?.Invoke();
        }
    }

    private sealed class SyncZoomPanCanvas : Control
    {
        private readonly SharedViewState _state;
        private Bitmap? _image;
        private TextureBrush? _checkerBrush;
        private Point _lastDrag;
        private bool _dragging;

        public SyncZoomPanCanvas(SharedViewState state)
        {
            _state = state;
            Dock = DockStyle.Fill;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Cursor = Cursors.Hand;
        }

        public void ResetTheme()
        {
            _checkerBrush?.Dispose();
            _checkerBrush = null;
            Invalidate();
        }

        public void SetImage(Bitmap? newImage)
        {
            _image?.Dispose();
            _image = newImage;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _lastDrag = e.Location;
                Focus();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging)
            {
                _state.PanBy(e.X - _lastDrag.X, e.Y - _lastDrag.Y);
                _lastDrag = e.Location;
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
                _dragging = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            _state.ZoomAt(e.Location, e.Delta);
            base.OnMouseWheel(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.PodBg);

            _checkerBrush ??= CreateCheckerBrush();
            e.Graphics.FillRectangle(_checkerBrush, ClientRectangle);

            if (_image == null) return;

            e.Graphics.InterpolationMode = _state.Zoom >= 2f ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
            e.Graphics.CompositingQuality = CompositingQuality.HighSpeed;
            e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;

            var dest = new RectangleF(
                _state.PanX,
                _state.PanY,
                _image.Width * _state.Zoom,
                _image.Height * _state.Zoom);
            e.Graphics.DrawImage(_image, dest);
        }

        private static TextureBrush CreateCheckerBrush()
        {
            var tile = new Bitmap(16, 16);
            tile.SetResolution(96f, 96f);
            using var g = Graphics.FromImage(tile);
            g.Clear(Theme.CheckerLight);
            using var dark = new SolidBrush(Theme.CheckerDark);
            g.FillRectangle(dark, 0, 0, 8, 8);
            g.FillRectangle(dark, 8, 8, 8, 8);
            return new TextureBrush(tile, WrapMode.Tile);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _image?.Dispose();
                _checkerBrush?.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
