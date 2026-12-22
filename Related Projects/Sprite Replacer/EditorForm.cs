using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace UnitySpriteReplacer;

public sealed class EditorForm : Form
{
    private readonly BundleSession _session;
    private readonly TextureEntry? _textureTarget;
    private readonly SpriteEntry? _spriteTarget;
    private readonly IReadOnlyList<SpriteEntry> _sheetSprites;

    private readonly Bitmap _oldBitmap;
    private Bitmap? _uploadedRaw;
    private Bitmap? _afterBitmap;

    private readonly SharedViewState _viewState = new();
    private readonly SyncZoomPanCanvas _oldCanvas;
    private readonly SyncZoomPanCanvas _afterCanvas;

    private readonly Label _infoLabel = new() { AutoSize = true, ForeColor = Theme.TextMuted, Margin = new Padding(0, 4, 0, 0) };
    private readonly Button _uploadBtn = new() { Text = "Upload Custom PNG..." };
    private readonly Button _resetViewBtn = new() { Text = "Reset View" };
    private readonly CheckBox _autoFitCheck = new() { Text = "Auto-fit to original size", Checked = true, AutoSize = true, ForeColor = Theme.TextPrimary };
    private readonly CheckBox _showRectsCheck = new() { Text = "Show sprite rects", Checked = true, AutoSize = true, ForeColor = Theme.TextPrimary };
    private readonly CheckBox _autoFixMaskCheck = new() { Checked = true, AutoSize = true, ForeColor = Theme.TextPrimary };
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

        _oldCanvas = new SyncZoomPanCanvas(_viewState);
        _afterCanvas = new SyncZoomPanCanvas(_viewState);

        var titleTarget = textureTarget != null
            ? $"Texture2D: {textureTarget.Name} ({textureTarget.Width}x{textureTarget.Height})"
            : $"Sprite: {spriteTarget!.Name} [{spriteTarget.TextureName}] ({spriteTarget.RectW:0.#}x{spriteTarget.RectH:0.#})";

        Text = $"Edit Data — {titleTarget}";
        Width = 1140;
        Height = 720;
        MinimumSize = new Size(760, 520);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = Theme.Canvas;
        ForeColor = Theme.TextPrimary;
        Font = Theme.UiFont;

        _autoFixMaskCheck.Text = textureTarget != null
            ? $"Auto-fix sprite masks ({_sheetSprites.Count} sprite(s) on sheet)"
            : "Auto-fix sprite mask (4v/6i rectangle)";
        _showRectsCheck.Visible = textureTarget != null;

        Theme.EnableDarkTitleBar(this);
        Theme.StylePrimaryButton(_uploadBtn);
        Theme.StyleSecondaryButton(_resetViewBtn);
        Theme.StylePrimaryButton(_applyBtn);
        Theme.StyleSecondaryButton(_cancelBtn);

        BuildLayout();
        WireEvents();
        RefreshPreviews();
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
        using var g = Graphics.FromImage(bmp);
        g.Clear(Theme.Surface);
        using var font = new Font("Segoe UI", Math.Max(12f, width / 45f));
        using var brush = new SolidBrush(Theme.TextMuted);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(
            $"Old preview unavailable ({width}x{height})\nUpload your custom PNG to replace this Texture2D.\n\n{reason}",
            font,
            brush,
            new RectangleF(24, 24, bmp.Width - 48, bmp.Height - 48),
            sf);
        return bmp;
    }

    private void BuildLayout()
    {
        var accentStrip = new Panel { Dock = DockStyle.Top, Height = 4, BackColor = Theme.Accent };

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(14),
            BackColor = Theme.Canvas,
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Top toolbar
        var topBar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Margin = new Padding(0, 0, 0, 10) };
        _uploadBtn.Margin = new Padding(0, 0, 8, 0);
        _resetViewBtn.Margin = new Padding(0, 0, 12, 0);
        topBar.Controls.Add(_uploadBtn);
        topBar.Controls.Add(_resetViewBtn);
        _autoFitCheck.Margin = new Padding(4, 7, 10, 0);
        _showRectsCheck.Margin = new Padding(4, 7, 8, 0);
        topBar.Controls.Add(_autoFitCheck);
        topBar.Controls.Add(_showRectsCheck);
        root.Controls.Add(topBar, 0, 0);

        // Side-by-side Old | After cards
        var compareGrid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            BackColor = Theme.Canvas,
        };
        compareGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        compareGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        compareGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var oldCard = Theme.WrapInCard(_oldCanvas, "OLD (CURRENT) — DRAG TO PAN, WHEEL TO ZOOM");
        oldCard.Margin = new Padding(0, 0, 6, 0);
        var afterCard = Theme.WrapInCard(_afterCanvas, "AFTER (CUSTOM) — SYNCED PAN & ZOOM");
        afterCard.Margin = new Padding(6, 0, 0, 0);

        compareGrid.Controls.Add(oldCard, 0, 0);
        compareGrid.Controls.Add(afterCard, 1, 0);
        root.Controls.Add(compareGrid, 0, 1);

        // Bottom bar
        var bottomBar = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 3, Margin = new Padding(0, 10, 0, 0) };
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        var leftStack = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.TopDown };
        leftStack.Controls.Add(_autoFixMaskCheck);
        leftStack.Controls.Add(_infoLabel);

        _applyBtn.Margin = new Padding(8, 4, 6, 0);
        _cancelBtn.Margin = new Padding(0, 4, 0, 0);
        bottomBar.Controls.Add(leftStack, 0, 0);
        bottomBar.Controls.Add(_applyBtn, 1, 0);
        bottomBar.Controls.Add(_cancelBtn, 2, 0);
        root.Controls.Add(bottomBar, 0, 2);

        Controls.Add(root);
        Controls.Add(accentStrip);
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

        _uploadBtn.Click += (_, _) => UploadImage();
        _resetViewBtn.Click += (_, _) => _viewState.FitToSize(_oldBitmap.Width, _oldBitmap.Height, _oldCanvas.ClientSize);
        _autoFitCheck.CheckedChanged += (_, _) => RebuildAfterBitmap();
        _showRectsCheck.CheckedChanged += (_, _) => RefreshPreviews();
        _applyBtn.Click += (_, _) => ApplyAndClose();
        _cancelBtn.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
    }

    private void UploadImage()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Select Custom Sprite / Texture PNG",
            Filter = "PNG / Image Files (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|All Files (*.*)|*.*",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        using var loaded = new Bitmap(dlg.FileName);
        _uploadedRaw?.Dispose();
        _uploadedRaw = new Bitmap(loaded.Width, loaded.Height, PixelFormat.Format32bppArgb);
        _uploadedRaw.SetResolution(96f, 96f);
        using (var g = Graphics.FromImage(_uploadedRaw))
            g.DrawImage(loaded, 0, 0, loaded.Width, loaded.Height);

        RebuildAfterBitmap();
        _applyBtn.Enabled = true;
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
            ? $"Uploaded: {_uploadedRaw.Width}x{_uploadedRaw.Height} -> Target: {_oldBitmap.Width}x{_oldBitmap.Height}  (Zoom: {_viewState.Zoom * 100:0}%)"
            : $"Original size: {_oldBitmap.Width}x{_oldBitmap.Height} — upload a custom image to preview.";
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
        if (_afterBitmap == null) return;

        if (_textureTarget != null)
            _session.QueueTextureEdit(_textureTarget.PathId, _afterBitmap, _autoFixMaskCheck.Checked, _autoFitCheck.Checked);
        else if (_spriteTarget != null)
            _session.QueueSpriteEdit(_spriteTarget.PathId, _uploadedRaw!, _autoFitCheck.Checked, _autoFixMaskCheck.Checked);

        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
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
            e.Graphics.Clear(Theme.Surface);

            _checkerBrush ??= CreateCheckerBrush();
            e.Graphics.FillRectangle(_checkerBrush, ClientRectangle);

            if (_image == null)
            {
                using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                using var brush = new SolidBrush(Theme.TextMuted);
                e.Graphics.DrawString("Upload a custom PNG to compare", Theme.UiFont, brush, ClientRectangle, sf);
                return;
            }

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
            using var g = Graphics.FromImage(tile);
            g.Clear(Color.FromArgb(36, 37, 42));
            using var dark = new SolidBrush(Color.FromArgb(46, 48, 54));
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
