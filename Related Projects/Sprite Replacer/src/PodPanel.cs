using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace UnitySpriteReplacer;

/// <summary>
/// Reusable WolframAlpha-style stacked "pod": white surface, thin #DDDDDD border,
/// #5F7F95 header bar, optional collapse toggle, and optional footer bar.
/// </summary>
internal sealed class PodPanel : Panel
{
    private readonly Panel _headerPanel;
    private readonly TableLayoutPanel _root;
    private readonly TableLayoutPanel _headerLayout;
    private readonly Label _titleLabel;
    private readonly Label _metaLabel;
    private readonly Button? _toggleBtn;
    private readonly Panel _bodyHost;
    private readonly Panel? _footerHost;
    private bool _collapsed;
    private int _expandedBodyHeight;

    public bool IsCollapsed => _collapsed;
    public event EventHandler? CollapsedChanged;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string Title
    {
        get => _titleLabel.Text;
        set => _titleLabel.Text = value;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string MetaText
    {
        get => _metaLabel.Text;
        set => _metaLabel.Text = value;
    }

    public PodPanel(
        string title,
        Control? body,
        bool collapsible = false,
        bool startCollapsed = false,
        Control? footer = null,
        int bodyHeight = 0,
        bool fillBody = false,
        Control? headerExtra = null)
    {
        BackColor = Theme.PodBg;
        Padding = new Padding(1);
        Margin = new Padding(0, 0, 0, 12);
        DoubleBuffered = true;
        _expandedBodyHeight = bodyHeight;

        Paint += (_, e) =>
        {
            using var pen = new Pen(Theme.PodBorder);
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        };

        _root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = footer != null ? 3 : 2,
            BackColor = Theme.PodBg,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
        };
        var root = _root;
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(fillBody
            ? new RowStyle(SizeType.Percent, 100f)
            : bodyHeight > 0
                ? new RowStyle(SizeType.Absolute, bodyHeight)
                : new RowStyle(SizeType.AutoSize));
        if (footer != null)
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // Header bar
        _headerPanel = new Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            MinimumSize = new Size(0, 34),
            BackColor = Theme.PodHeaderBg,
            Padding = new Padding(12, 6, 10, 6),
        };
        _headerPanel.Paint += (_, e) =>
        {
            if (_collapsed && footer == null) return;
            using var pen = new Pen(Theme.GridLine);
            e.Graphics.DrawLine(pen, 0, _headerPanel.Height - 1, _headerPanel.Width, _headerPanel.Height - 1);
        };

        int headerCols = 2 + (headerExtra != null ? 1 : 0) + (collapsible ? 1 : 0);
        _headerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            ColumnCount = headerCols,
            RowCount = 1,
            BackColor = Theme.PodHeaderBg,
            Margin = Padding.Empty,
        };
        var headerLayout = _headerLayout;
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        if (headerExtra != null)
            headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        if (collapsible)
            headerLayout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        _titleLabel = new Label
        {
            Text = title,
            UseMnemonic = false,
            Font = Theme.PodTitleFont,
            ForeColor = Theme.PodTitle,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 2, 12, 2),
        };
        _metaLabel = new Label
        {
            Text = "",
            UseMnemonic = false,
            Font = Theme.UiSmall,
            ForeColor = Theme.TextSecondary,
            AutoSize = false,
            AutoEllipsis = true,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(0, 2, 8, 2),
        };

        headerLayout.Controls.Add(_titleLabel, 0, 0);
        headerLayout.Controls.Add(_metaLabel, 1, 0);

        int nextCol = 2;
        if (headerExtra != null)
        {
            headerExtra.Anchor = AnchorStyles.Right;
            headerExtra.Margin = new Padding(4, 0, collapsible ? 8 : 0, 0);
            headerLayout.Controls.Add(headerExtra, nextCol++, 0);
        }

        if (collapsible)
        {
            _toggleBtn = new Button
            {
                Text = startCollapsed ? "Expand" : "Collapse",
                FlatStyle = FlatStyle.Flat,
                BackColor = Theme.PodBg,
                ForeColor = Theme.PodTitle,
                Font = Theme.UiSmall,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(8, 2, 8, 2),
                Margin = new Padding(4, 0, 0, 0),
                Cursor = Cursors.Hand,
                TabStop = true,
                UseVisualStyleBackColor = false,
            };
            _toggleBtn.FlatAppearance.BorderSize = 1;
            _toggleBtn.FlatAppearance.BorderColor = Theme.PodBorder;
            _toggleBtn.FlatAppearance.MouseOverBackColor = Theme.SecondaryHover;
            _toggleBtn.Click += (_, _) => SetCollapsed(!_collapsed);
            headerLayout.Controls.Add(_toggleBtn, nextCol, 0);

            _titleLabel.Cursor = Cursors.Hand;
            _metaLabel.Cursor = Cursors.Hand;
            _titleLabel.Click += (_, _) => SetCollapsed(!_collapsed);
            _metaLabel.Click += (_, _) => SetCollapsed(!_collapsed);
        }

        _headerPanel.Controls.Add(headerLayout);
        root.Controls.Add(_headerPanel, 0, 0);

        // Body host
        _bodyHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.PodBg,
            Margin = Padding.Empty,
            Padding = Padding.Empty,
            AutoSize = !fillBody && bodyHeight <= 0,
        };
        if (body != null)
        {
            body.Dock = (fillBody || bodyHeight > 0) ? DockStyle.Fill : body.Dock;
            _bodyHost.Controls.Add(body);
        }
        root.Controls.Add(_bodyHost, 0, 1);

        // Optional footer bar
        if (footer != null)
        {
            _footerHost = new Panel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                BackColor = Theme.PodHeaderBg,
                Padding = new Padding(12, 8, 12, 8),
                Margin = Padding.Empty,
            };
            _footerHost.Paint += (_, e) =>
            {
                using var pen = new Pen(Theme.GridLine);
                e.Graphics.DrawLine(pen, 0, 0, _footerHost.Width, 0);
            };
            _footerHost.Controls.Add(footer);
            root.Controls.Add(_footerHost, 0, 2);
        }

        Controls.Add(root);

        if (startCollapsed && collapsible)
            SetCollapsed(true);
    }

    public void SetBodyHeight(int height)
    {
        _expandedBodyHeight = height;
        if (_collapsed) return;

        if (_bodyHost.Parent is TableLayoutPanel root)
        {
            root.RowStyles[1] = height > 0
                ? new RowStyle(SizeType.Absolute, height)
                : new RowStyle(SizeType.AutoSize);
        }
        _bodyHost.AutoSize = height <= 0;
        UpdateTotalHeight();
    }

    public void SetCollapsed(bool collapsed)
    {
        _collapsed = collapsed;
        _bodyHost.Visible = !collapsed;

        if (_bodyHost.Parent is TableLayoutPanel root)
        {
            root.RowStyles[1] = collapsed
                ? new RowStyle(SizeType.Absolute, 0)
                : (_expandedBodyHeight > 0
                    ? new RowStyle(SizeType.Absolute, _expandedBodyHeight)
                    : new RowStyle(SizeType.AutoSize));
        }

        if (_toggleBtn != null)
            _toggleBtn.Text = collapsed ? "Expand" : "Collapse";

        _headerPanel.Invalidate();
        UpdateTotalHeight();
        CollapsedChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateTotalHeight()
    {
        if (AutoSize) return;
        int h = _headerPanel.Height + Padding.Vertical;
        if (!_collapsed)
            h += _expandedBodyHeight > 0 ? _expandedBodyHeight : _bodyHost.Height;
        if (_footerHost != null)
            h += _footerHost.Height;
        Height = h;
    }

    public void ApplyTheme()
    {
        BackColor = Theme.PodBg;
        _root.BackColor = Theme.PodBg;
        _headerPanel.BackColor = Theme.PodHeaderBg;
        _headerLayout.BackColor = Theme.PodHeaderBg;
        _titleLabel.ForeColor = Theme.PodTitle;
        _metaLabel.ForeColor = Theme.TextSecondary;
        _bodyHost.BackColor = Theme.PodBg;

        if (_toggleBtn != null)
        {
            _toggleBtn.BackColor = Theme.PodBg;
            _toggleBtn.ForeColor = Theme.PodTitle;
            _toggleBtn.FlatAppearance.BorderColor = Theme.PodBorder;
            _toggleBtn.FlatAppearance.MouseOverBackColor = Theme.SecondaryHover;
        }

        if (_footerHost != null)
        {
            _footerHost.BackColor = Theme.PodHeaderBg;
            foreach (Control child in _footerHost.Controls)
                child.BackColor = Theme.PodHeaderBg;
            _footerHost.Invalidate();
        }

        _headerPanel.Invalidate();
        Invalidate();
    }

    public int MeasureDesiredHeight()
    {
        int h = Math.Max(34, _headerPanel.GetPreferredSize(new Size(Width, 0)).Height) + Padding.Vertical;
        if (!_collapsed)
        {
            h += _expandedBodyHeight > 0
                ? _expandedBodyHeight
                : _bodyHost.GetPreferredSize(new Size(Math.Max(100, Width - Padding.Horizontal), 0)).Height;
        }
        if (_footerHost != null)
            h += _footerHost.GetPreferredSize(new Size(Width, 0)).Height;
        return h;
    }
}

/// <summary>
/// Pill-shaped toggle chip for filter options ("Tight mesh only", "Modified only").
/// </summary>
internal sealed class ChipToggle : Control
{
    private bool _checked;
    private bool _hovered;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? CheckedChanged;

    public ChipToggle(string text)
    {
        Text = text;
        Font = Theme.UiFont;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Size = GetPreferredSize(Size.Empty);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var textSize = TextRenderer.MeasureText(Text, Theme.UiBold);
        return new Size(textSize.Width + 32, Math.Max(28, textSize.Height + 10));
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Size = GetPreferredSize(Size.Empty);
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        Size = GetPreferredSize(Size.Empty);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnClick(EventArgs e)
    {
        if (Enabled) Checked = !Checked;
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            Checked = !Checked;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? Theme.PageBg);

        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        int radius = rect.Height;

        Color bg = !Enabled
            ? Theme.DisabledBg
            : _checked
                ? Theme.AccentSoft
                : (_hovered ? Theme.SecondaryHover : Theme.PodBg);
        Color border = !Enabled
            ? Theme.DisabledBorder
            : _checked
                ? Theme.Accent
                : Theme.PodBorder;
        Color fg = !Enabled
            ? Theme.DisabledText
            : _checked
                ? Theme.Accent
                : Theme.TextPrimary;

        using var path = CreatePillPath(rect, radius);
        using var bgBrush = new SolidBrush(bg);
        using var pen = new Pen(border, _checked ? 1.5f : 1f);
        e.Graphics.FillPath(bgBrush, path);
        e.Graphics.DrawPath(pen, path);

        // Leading dot indicator when checked
        var textRect = rect;
        if (_checked && Enabled)
        {
            int dot = 6;
            int dotX = rect.Left + 10;
            int dotY = rect.Top + (rect.Height - dot) / 2;
            using var dotBrush = new SolidBrush(Theme.Accent);
            e.Graphics.FillEllipse(dotBrush, dotX, dotY, dot, dot);
            textRect = new Rectangle(rect.Left + 12, rect.Top, rect.Width - 14, rect.Height);
        }

        TextRenderer.DrawText(
            e.Graphics,
            Text,
            _checked ? Theme.UiBold : Theme.UiFont,
            textRect,
            fg,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }

    private static GraphicsPath CreatePillPath(Rectangle rect, int diameter)
    {
        var path = new GraphicsPath();
        int d = Math.Min(diameter, Math.Min(rect.Width, rect.Height));
        path.AddArc(rect.Left, rect.Top, d, d, 90, 180);
        path.AddArc(rect.Right - d, rect.Top, d, d, 270, 180);
        path.CloseFigure();
        return path;
    }
}

/// <summary>
/// Checkerboard texture sheet preview with fit-to-pane default, mouse wheel zoom,
/// drag pan, double-click reset, and clickable sprite rectangle overlays.
/// </summary>
internal sealed class TexturePreviewControl : Control
{
    private const int Pad = 10;
    private Bitmap? _texture;
    private IReadOnlyList<SpriteEntry> _sprites = Array.Empty<SpriteEntry>();
    private long? _selectedSpriteId;
    private long? _hoveredSpriteId;
    private string? _statusMessage = "Select a texture or sprite to preview its atlas and bounds.";
    private TextureBrush? _checkerBrush;

    private bool _fitMode = true;
    private float _scale = 1f;
    private float _panX;
    private float _panY;
    private RectangleF _drawnRect;

    private bool _isPointerDown;
    private bool _isDragging;
    private Point _downPoint;
    private Point _lastDragPoint;

    public event EventHandler<long>? SpriteClicked;

    public TexturePreviewControl()
    {
        BackColor = Theme.PodBg;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Default;
    }

    public void ApplyTheme()
    {
        _checkerBrush?.Dispose();
        _checkerBrush = null;
        BackColor = Theme.PodBg;
        Invalidate();
    }

    public void ResetView()
    {
        _fitMode = true;
        FitToViewport();
        Invalidate();
    }

    public void SetLoading(string message)
    {
        _statusMessage = message;
        _texture?.Dispose();
        _texture = null;
        _sprites = Array.Empty<SpriteEntry>();
        _selectedSpriteId = null;
        _hoveredSpriteId = null;
        _fitMode = true;
        Invalidate();
    }

    public void SetContent(Bitmap? bitmap, IReadOnlyList<SpriteEntry> sprites, long? selectedSpriteId, string? error = null)
    {
        _texture?.Dispose();
        _texture = bitmap;
        _sprites = sprites;
        _selectedSpriteId = selectedSpriteId;
        _hoveredSpriteId = null;
        _statusMessage = error ?? (bitmap == null ? "Select a texture or sprite to preview its atlas and bounds." : null);
        _fitMode = true;
        FitToViewport();
        Invalidate();
    }

    public void SetSelectedSprite(long? spriteId, bool scrollIntoView = false)
    {
        bool changed = _selectedSpriteId != spriteId;
        _selectedSpriteId = spriteId;

        if (scrollIntoView && spriteId.HasValue && _texture != null && !_fitMode)
        {
            var sprite = _sprites.FirstOrDefault(s => s.PathId == spriteId.Value);
            if (sprite != null)
            {
                EnsureSpriteVisible(sprite);
                changed = true;
            }
        }

        if (changed) Invalidate();
    }

    private Rectangle GetViewport() =>
        new(Pad, Pad, Math.Max(1, Width - Pad * 2), Math.Max(1, Height - Pad * 2));

    private void FitToViewport()
    {
        if (_texture == null || _texture.Width <= 0 || _texture.Height <= 0)
            return;

        var viewport = GetViewport();
        float innerPad = 10f;
        float availW = Math.Max(1f, viewport.Width - innerPad * 2f);
        float availH = Math.Max(1f, viewport.Height - innerPad * 2f);
        _scale = Math.Clamp(Math.Min(availW / _texture.Width, availH / _texture.Height), 0.05f, 16f);
        _panX = viewport.Left + (viewport.Width - _texture.Width * _scale) / 2f;
        _panY = viewport.Top + (viewport.Height - _texture.Height * _scale) / 2f;
        _drawnRect = new RectangleF(_panX, _panY, _texture.Width * _scale, _texture.Height * _scale);
    }

    private void EnsureSpriteVisible(SpriteEntry sprite)
    {
        var viewport = GetViewport();
        var rect = ToScreenRect(sprite);
        const float margin = 20f;

        if (rect.Left < viewport.Left + margin)
            _panX += (viewport.Left + margin) - rect.Left;
        else if (rect.Right > viewport.Right - margin)
            _panX -= rect.Right - (viewport.Right - margin);

        if (rect.Top < viewport.Top + margin)
            _panY += (viewport.Top + margin) - rect.Top;
        else if (rect.Bottom > viewport.Bottom - margin)
            _panY -= rect.Bottom - (viewport.Bottom - margin);

        if (_texture != null)
            _drawnRect = new RectangleF(_panX, _panY, _texture.Width * _scale, _texture.Height * _scale);
    }

    private RectangleF ToScreenRect(SpriteEntry sprite)
    {
        if (_texture == null || _texture.Width <= 0 || _texture.Height <= 0)
            return RectangleF.Empty;

        float x = _panX + sprite.RectX * _scale;
        float w = sprite.RectW * _scale;
        float h = sprite.RectH * _scale;
        float y = _panY + (_texture.Height - sprite.RectY - sprite.RectH) * _scale;
        return new RectangleF(x, y, w, h);
    }

    private SpriteEntry? HitTestSprite(Point location)
    {
        if (_texture == null || _sprites.Count == 0)
            return null;

        SpriteEntry? best = null;
        float bestArea = float.MaxValue;
        foreach (var s in _sprites)
        {
            var r = ToScreenRect(s);
            if (!r.Contains(location)) continue;
            float area = r.Width * r.Height;
            if (area < bestArea)
            {
                best = s;
                bestArea = area;
            }
        }
        return best;
    }

    protected override void OnResize(EventArgs e)
    {
        if (_fitMode)
            FitToViewport();
        base.OnResize(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && _texture != null)
        {
            Focus();
            _isPointerDown = true;
            _isDragging = false;
            _downPoint = e.Location;
            _lastDragPoint = e.Location;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_isPointerDown && _texture != null)
        {
            int dx = e.X - _lastDragPoint.X;
            int dy = e.Y - _lastDragPoint.Y;
            if (!_isDragging && (Math.Abs(e.X - _downPoint.X) > 4 || Math.Abs(e.Y - _downPoint.Y) > 4))
                _isDragging = true;

            if (_isDragging)
            {
                _fitMode = false;
                _panX += dx;
                _panY += dy;
                _drawnRect = new RectangleF(_panX, _panY, _texture.Width * _scale, _texture.Height * _scale);
                _lastDragPoint = e.Location;
                Cursor = Cursors.SizeAll;
                Invalidate();
                return;
            }
        }

        var hit = HitTestSprite(e.Location);
        long? nextId = hit?.PathId;
        if (nextId != _hoveredSpriteId)
        {
            _hoveredSpriteId = nextId;
            Cursor = hit != null ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && _isPointerDown)
        {
            bool wasDrag = _isDragging;
            _isPointerDown = false;
            _isDragging = false;
            Cursor = HitTestSprite(e.Location) != null ? Cursors.Hand : Cursors.Default;

            if (!wasDrag)
            {
                var hit = HitTestSprite(e.Location);
                if (hit != null)
                {
                    _selectedSpriteId = hit.PathId;
                    Invalidate();
                    SpriteClicked?.Invoke(this, hit.PathId);
                }
            }
        }
        base.OnMouseUp(e);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (_texture == null || _scale <= 0f) return;

        float factor = e.Delta > 0 ? 1.15f : 1f / 1.15f;
        float nextScale = Math.Clamp(_scale * factor, 0.05f, 16f);
        if (Math.Abs(nextScale - _scale) < 0.0001f) return;

        float worldX = (e.X - _panX) / _scale;
        float worldY = (e.Y - _panY) / _scale;
        _scale = nextScale;
        _panX = e.X - worldX * _scale;
        _panY = e.Y - worldY * _scale;
        _drawnRect = new RectangleF(_panX, _panY, _texture.Width * _scale, _texture.Height * _scale);
        _fitMode = false;
        Invalidate();
        base.OnMouseWheel(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hoveredSpriteId.HasValue && !_isDragging)
        {
            _hoveredSpriteId = null;
            Cursor = Cursors.Default;
            Invalidate();
        }
        base.OnMouseLeave(e);
    }

    protected override void OnDoubleClick(EventArgs e)
    {
        if (_texture != null)
            ResetView();
        base.OnDoubleClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.PodBg);

        var viewport = GetViewport();

        _checkerBrush ??= CreateCheckerBrush();
        g.FillRectangle(_checkerBrush, viewport);
        using (var borderPen = new Pen(Theme.PodBorder))
            g.DrawRectangle(borderPen, viewport.X, viewport.Y, viewport.Width - 1, viewport.Height - 1);

        if (_texture == null)
        {
            TextRenderer.DrawText(
                g,
                _statusMessage ?? "No preview available",
                Theme.UiFont,
                viewport,
                Theme.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
            return;
        }

        if (_fitMode)
            FitToViewport();

        var oldClip = g.Clip;
        g.SetClip(viewport);

        g.InterpolationMode = _scale >= 2f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(_texture, _drawnRect);

        // Subtle frame around actual texture bounds
        using (var sheetPen = new Pen(Theme.PodBorder, 1f))
            g.DrawRectangle(sheetPen, _drawnRect.X, _drawnRect.Y, _drawnRect.Width, _drawnRect.Height);

        using var rectPen = new Pen(Color.FromArgb(190, Theme.RectOutline), 1f);
        using var hoverPen = new Pen(Theme.Accent, 2f);
        using var selectedPen = new Pen(Theme.Accent, 2.5f);
        using var selectedFill = new SolidBrush(Theme.RectSelectedFill);

        SpriteEntry? selected = null;
        SpriteEntry? hovered = null;

        foreach (var s in _sprites)
        {
            if (s.PathId == _selectedSpriteId) { selected = s; continue; }
            if (s.PathId == _hoveredSpriteId) { hovered = s; continue; }
            var r = ToScreenRect(s);
            if (r.Width >= 1 && r.Height >= 1)
                g.DrawRectangle(rectPen, r.X, r.Y, r.Width, r.Height);
        }

        if (hovered != null)
        {
            var r = ToScreenRect(hovered);
            g.DrawRectangle(hoverPen, r.X, r.Y, r.Width, r.Height);
            DrawLabelTag(g, hovered.Name, r, viewport, isSelected: false);
        }

        if (selected != null)
        {
            var r = ToScreenRect(selected);
            g.FillRectangle(selectedFill, r);
            g.DrawRectangle(selectedPen, r.X, r.Y, r.Width, r.Height);
            DrawLabelTag(g, selected.Name, r, viewport, isSelected: true);
        }

        g.Clip = oldClip;

        // Subtle zoom pill in bottom-right corner
        var zoomText = _fitMode ? $"Fit ({_scale * 100:0}%)" : $"{_scale * 100:0}%";
        var zSize = TextRenderer.MeasureText(zoomText, Theme.UiSmall);
        var zRect = new Rectangle(viewport.Right - zSize.Width - 14, viewport.Bottom - zSize.Height - 10, zSize.Width + 10, zSize.Height + 4);
        using (var bg = new SolidBrush(Color.FromArgb(200, Theme.PodBg)))
            g.FillRectangle(bg, zRect);
        using (var pen = new Pen(Theme.PodBorder))
            g.DrawRectangle(pen, zRect);
        TextRenderer.DrawText(g, zoomText, Theme.UiSmall, zRect, Theme.TextSecondary, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }

    private static void DrawLabelTag(Graphics g, string text, RectangleF rect, Rectangle bounds, bool isSelected)
    {
        var size = TextRenderer.MeasureText(text, Theme.UiSmall);
        float tagW = size.Width + 10;
        float tagH = size.Height + 4;
        float tagX = Math.Clamp(rect.Left, bounds.Left + 4, Math.Max(bounds.Left + 4, bounds.Right - tagW - 4));
        float tagY = rect.Top - tagH - 2;
        if (tagY < bounds.Top + 4)
            tagY = Math.Min(bounds.Bottom - tagH - 4, rect.Top + 4);

        var tagRect = Rectangle.Round(new RectangleF(tagX, tagY, tagW, tagH));
        using var bg = new SolidBrush(isSelected ? Theme.Accent : Theme.PodTitle);
        g.FillRectangle(bg, tagRect);
        TextRenderer.DrawText(
            g,
            text,
            Theme.UiSmall,
            tagRect,
            Color.White,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }

    private static TextureBrush CreateCheckerBrush()
    {
        var tile = new Bitmap(16, 16);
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
            _texture?.Dispose();
            _checkerBrush?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>
/// Compact segmented theme selector (System / Light / Dark) with full Light & Dark theming.
/// </summary>
internal sealed class ThemeSelector : Control
{
    private readonly (ThemeMode Mode, string Label)[] _items =
    {
        (ThemeMode.System, "System"),
        (ThemeMode.Light, "Light"),
        (ThemeMode.Dark, "Dark"),
    };

    private int _hoveredIndex = -1;

    public ThemeSelector()
    {
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
        Font = Theme.UiSmall;
        Size = new Size(186, 28);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    private int HitTestIndex(int x)
    {
        if (x < 0 || x >= Width) return -1;
        int segW = Math.Max(1, Width / _items.Length);
        return Math.Clamp(x / segW, 0, _items.Length - 1);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int idx = HitTestIndex(e.X);
        if (idx != _hoveredIndex)
        {
            _hoveredIndex = idx;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hoveredIndex != -1)
        {
            _hoveredIndex = -1;
            Invalidate();
        }
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            int idx = HitTestIndex(e.X);
            if (idx >= 0)
            {
                var mode = _items[idx].Mode;
                if (Theme.Mode != mode)
                    Theme.SetMode(mode);
                Invalidate();
            }
        }
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.PodBg);
        int segW = Width / _items.Length;

        for (int i = 0; i < _items.Length; i++)
        {
            int x = i * segW;
            int w = (i == _items.Length - 1) ? Width - x : segW;
            var rect = new Rectangle(x, 0, w, Height);

            bool active = Theme.Mode == _items[i].Mode;
            bool hovered = _hoveredIndex == i;

            var bg = active
                ? Theme.AccentSoft
                : (hovered ? Theme.SecondaryHover : Theme.PodBg);
            var fg = active ? Theme.Accent : Theme.TextSecondary;

            using (var brush = new SolidBrush(bg))
                e.Graphics.FillRectangle(brush, rect);

            TextRenderer.DrawText(
                e.Graphics,
                _items[i].Label,
                active ? Theme.UiBold : Theme.UiSmall,
                rect,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            if (i > 0)
            {
                using var divPen = new Pen(Theme.PodBorder);
                e.Graphics.DrawLine(divPen, x, 0, x, Height - 1);
            }
        }

        using var borderPen = new Pen(Theme.PodBorder);
        e.Graphics.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
    }
}

/// <summary>
/// Compact Details / Grid segmented toggle with an optional 64-192px tile size slider
/// shown when Grid mode is active. Fully custom-painted for Light and Dark themes.
/// </summary>
internal sealed class ViewModeStrip : FlowLayoutPanel
{
    private readonly SegmentedViewToggle _toggle;
    private readonly ThemedSlider _slider;
    private readonly Label _sizeLabel;

    public bool IsGrid => _toggle.IsGrid;
    public int TileSize => _slider.Value;

    public event EventHandler? ViewModeChanged;
    public event EventHandler? TileSizeChanged;

    public ViewModeStrip(bool initialGrid, int initialTileSize)
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FlowDirection = FlowDirection.LeftToRight;
        WrapContents = false;
        BackColor = Theme.PodHeaderBg;
        Margin = Padding.Empty;
        Padding = Padding.Empty;

        _slider = new ThemedSlider(64, 192, initialTileSize)
        {
            Width = 76,
            Height = 24,
            Margin = new Padding(0, 0, 4, 0),
            Visible = initialGrid,
        };
        _sizeLabel = new Label
        {
            Text = $"{_slider.Value}px",
            Font = Theme.UiSmall,
            ForeColor = Theme.TextSecondary,
            AutoSize = false,
            Width = 36,
            Height = 24,
            TextAlign = ContentAlignment.MiddleRight,
            Margin = new Padding(0, 0, 6, 0),
            Visible = initialGrid,
        };
        _toggle = new SegmentedViewToggle(initialGrid)
        {
            Margin = Padding.Empty,
        };

        _slider.ValueChanged += (_, _) =>
        {
            _sizeLabel.Text = $"{_slider.Value}px";
            TileSizeChanged?.Invoke(this, EventArgs.Empty);
        };
        _toggle.IsGridChanged += (_, _) =>
        {
            _slider.Visible = _toggle.IsGrid;
            _sizeLabel.Visible = _toggle.IsGrid;
            ViewModeChanged?.Invoke(this, EventArgs.Empty);
        };

        Controls.Add(_slider);
        Controls.Add(_sizeLabel);
        Controls.Add(_toggle);
    }

    public void ApplyTheme()
    {
        BackColor = Theme.PodHeaderBg;
        _sizeLabel.ForeColor = Theme.TextSecondary;
        _slider.Invalidate();
        _toggle.Invalidate();
    }
}

internal sealed class SegmentedViewToggle : Control
{
    private bool _isGrid;
    private int _hovered = -1;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool IsGrid
    {
        get => _isGrid;
        set
        {
            if (_isGrid == value) return;
            _isGrid = value;
            Invalidate();
            IsGridChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? IsGridChanged;

    public SegmentedViewToggle(bool initialGrid)
    {
        _isGrid = initialGrid;
        Size = new Size(106, 24);
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int next = e.X < Width / 2 ? 0 : 1;
        if (next != _hovered)
        {
            _hovered = next;
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hovered != -1)
        {
            _hovered = -1;
            Invalidate();
        }
        base.OnMouseLeave(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
            IsGrid = e.X >= Width / 2;
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Theme.PodBg);
        int half = Width / 2;
        var items = new[] { ("Details", false, new Rectangle(0, 0, half, Height)), ("Grid", true, new Rectangle(half, 0, Width - half, Height)) };

        for (int i = 0; i < items.Length; i++)
        {
            var (label, isGridItem, rect) = items[i];
            bool active = _isGrid == isGridItem;
            bool hovered = _hovered == i;
            var bg = active ? Theme.AccentSoft : (hovered ? Theme.SecondaryHover : Theme.PodBg);
            var fg = active ? Theme.Accent : Theme.TextSecondary;
            using (var b = new SolidBrush(bg))
                e.Graphics.FillRectangle(b, rect);
            TextRenderer.DrawText(
                e.Graphics,
                label,
                active ? Theme.UiBold : Theme.UiSmall,
                rect,
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }

        using var pen = new Pen(Theme.PodBorder);
        e.Graphics.DrawLine(pen, half, 0, half, Height - 1);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}

internal sealed class ThemedSlider : Control
{
    private readonly int _min;
    private readonly int _max;
    private int _value;
    private bool _dragging;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Value
    {
        get => _value;
        set
        {
            int clamped = Math.Clamp(value, _min, _max);
            if (_value == clamped) return;
            _value = clamped;
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? ValueChanged;

    public ThemedSlider(int min, int max, int initial)
    {
        _min = min;
        _max = max;
        _value = Math.Clamp(initial, min, max);
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
    }

    private void UpdateFromX(int x)
    {
        const int pad = 7;
        float t = Math.Clamp((float)(x - pad) / Math.Max(1, Width - pad * 2), 0f, 1f);
        Value = (int)Math.Round(_min + t * (_max - _min));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _dragging = true;
            Capture = true;
            UpdateFromX(e.X);
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_dragging)
            UpdateFromX(e.X);
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (_dragging)
        {
            _dragging = false;
            Capture = false;
        }
        base.OnMouseUp(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Theme.PodHeaderBg);

        const int pad = 7;
        int cy = Height / 2;
        int trackW = Math.Max(1, Width - pad * 2);
        float t = (float)(_value - _min) / Math.Max(1, _max - _min);
        int thumbX = pad + (int)Math.Round(t * trackW);

        using (var trackPen = new Pen(Theme.PodBorder, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            e.Graphics.DrawLine(trackPen, pad, cy, Width - pad, cy);
        using (var activePen = new Pen(Theme.Accent, 3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            e.Graphics.DrawLine(activePen, pad, cy, thumbX, cy);
        using (var thumbBrush = new SolidBrush(Theme.Accent))
            e.Graphics.FillEllipse(thumbBrush, thumbX - 5, cy - 5, 10, 10);
    }
}

/// <summary>
/// Owner-drawn checkbox matching the app's Light/Dark themes with an orange checked box.
/// </summary>
internal sealed class OrangeCheckBox : Control
{
    private bool _checked;
    private bool _hovered;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public event EventHandler? CheckedChanged;

    public OrangeCheckBox()
    {
        Font = Theme.UiFont;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
        AutoSize = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable | ControlStyles.SupportsTransparentBackColor, true);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        var sz = TextRenderer.MeasureText(Text, Font);
        return new Size(16 + 8 + sz.Width + 4, Math.Max(22, sz.Height + 6));
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        if (AutoSize) Size = GetPreferredSize(Size.Empty);
        Invalidate();
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        if (AutoSize) Size = GetPreferredSize(Size.Empty);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        _hovered = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hovered = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnClick(EventArgs e)
    {
        if (Enabled) Checked = !Checked;
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (Enabled && e.KeyCode is Keys.Space or Keys.Enter)
        {
            Checked = !Checked;
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.Clear(Parent?.BackColor ?? Theme.PodBg);

        const int boxSize = 15;
        int by = (Height - boxSize) / 2;
        var boxRect = new Rectangle(1, by, boxSize, boxSize);

        Color boxFill = !Enabled
            ? Theme.DisabledBg
            : _checked
                ? Theme.Accent
                : (_hovered ? Theme.SecondaryHover : Theme.InputBg);
        Color boxBorder = !Enabled
            ? Theme.DisabledBorder
            : _checked
                ? Theme.Accent
                : (_hovered ? Theme.Accent : Theme.PodBorder);
        Color textFg = Enabled ? Theme.TextPrimary : Theme.DisabledText;

        using (var fill = new SolidBrush(boxFill))
        using (var pen = new Pen(boxBorder, 1.25f))
        {
            e.Graphics.FillRectangle(fill, boxRect);
            e.Graphics.DrawRectangle(pen, boxRect);
        }

        if (_checked)
        {
            using var checkPen = new Pen(Enabled ? Color.White : Theme.DisabledText, 2f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round,
            };
            e.Graphics.DrawLines(checkPen, new[]
            {
                new PointF(boxRect.Left + 3.5f, boxRect.Top + 7.5f),
                new PointF(boxRect.Left + 6.5f, boxRect.Top + 10.5f),
                new PointF(boxRect.Left + 11.5f, boxRect.Top + 4.5f),
            });
        }

        var textRect = new Rectangle(boxRect.Right + 8, 0, Math.Max(1, Width - boxRect.Right - 8), Height);
        TextRenderer.DrawText(
            e.Graphics,
            Text,
            Font,
            textRect,
            textFg,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}
