using System.ComponentModel;

namespace UnitySpriteReplacer;

internal readonly record struct TileItemData(string Name, Bitmap? Thumbnail, bool IsModified);

/// <summary>
/// Virtualized thumbnail grid view for large texture and sprite collections.
/// Only paints visible tiles, supports 64-192px tile sizes, checkerboard backdrops,
/// orange "Modified" badges, mouse wheel scrolling, and full keyboard navigation.
/// </summary>
internal sealed class VirtualTileView : Control
{
    private const int OuterPad = 10;
    private const int Gap = 10;
    private const int TileInnerPad = 6;
    private const int LabelHeight = 32;

    private readonly VScrollBar _vScroll = new() { Dock = DockStyle.Right, SmallChange = 32, LargeChange = 180 };
    private TextureBrush? _checkerBrush;

    private int _itemCount;
    private int _tileSize = 112;
    private int _selectedIndex = -1;
    private int _hoveredIndex = -1;
    private int _columns = 1;
    private int _cellWidth = 124;
    private int _cellHeight = 156;
    private int _totalContentHeight;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Func<int, TileItemData>? ItemProvider { get; set; }
    public event EventHandler? SelectedIndexChanged;
    public event EventHandler<int>? ItemActivated;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int ItemCount
    {
        get => _itemCount;
        set
        {
            _itemCount = Math.Max(0, value);
            if (_selectedIndex >= _itemCount)
                _selectedIndex = -1;
            _hoveredIndex = -1;
            RecalcLayout();
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int TileSize
    {
        get => _tileSize;
        set
        {
            int clamped = Math.Clamp(value, 64, 192);
            if (_tileSize == clamped) return;
            _tileSize = clamped;
            RecalcLayout();
            if (_selectedIndex >= 0)
                EnsureVisible(_selectedIndex);
            Invalidate();
        }
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int next = (value >= 0 && value < _itemCount) ? value : -1;
            if (_selectedIndex == next) return;
            _selectedIndex = next;
            Invalidate();
            SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public VirtualTileView()
    {
        BackColor = Theme.PodBg;
        DoubleBuffered = true;
        TabStop = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);

        _vScroll.Scroll += (_, _) => Invalidate();
        _vScroll.ValueChanged += (_, _) => Invalidate();
        Controls.Add(_vScroll);
        Theme.ApplyScrollbarTheme(_vScroll);
        RecalcLayout();
    }

    public void ApplyTheme()
    {
        _checkerBrush?.Dispose();
        _checkerBrush = null;
        BackColor = Theme.PodBg;
        Theme.ApplyScrollbarTheme(_vScroll);
        Invalidate();
    }

    public void InvalidateItem(int index)
    {
        if (index < 0 || index >= _itemCount) return;
        var rect = GetCellRect(index);
        if (rect.IntersectsWith(GetViewportRect()))
            Invalidate(rect);
    }

    public void EnsureVisible(int index)
    {
        if (index < 0 || index >= _itemCount) return;
        RecalcLayout();
        int row = index / _columns;
        int rowTop = OuterPad + row * (_cellHeight + Gap);
        int rowBottom = rowTop + _cellHeight;
        int viewH = Math.Max(1, ClientSize.Height);
        int scroll = _vScroll.Value;

        if (rowTop - OuterPad < scroll)
            SetScrollValue(rowTop - OuterPad);
        else if (rowBottom + OuterPad > scroll + viewH)
            SetScrollValue(rowBottom + OuterPad - viewH);
    }

    private Rectangle GetViewportRect() =>
        new(0, 0, Math.Max(1, ClientSize.Width - (_vScroll.Visible ? _vScroll.Width : 0)), Math.Max(1, ClientSize.Height));

    private void RecalcLayout()
    {
        int availW = Math.Max(80, ClientSize.Width - _vScroll.Width - OuterPad * 2);
        _cellWidth = _tileSize + TileInnerPad * 2;
        _cellHeight = _tileSize + TileInnerPad * 2 + LabelHeight;
        _columns = Math.Max(1, (availW + Gap) / (_cellWidth + Gap));

        int rows = _itemCount == 0 ? 0 : (_itemCount + _columns - 1) / _columns;
        _totalContentHeight = rows == 0 ? 0 : OuterPad * 2 + rows * _cellHeight + (rows - 1) * Gap;

        int viewH = Math.Max(1, ClientSize.Height);
        int maxScroll = Math.Max(0, _totalContentHeight - viewH);
        _vScroll.Visible = maxScroll > 0;
        if (maxScroll > 0)
        {
            _vScroll.Minimum = 0;
            _vScroll.LargeChange = Math.Max(1, viewH);
            _vScroll.SmallChange = Math.Max(24, _cellHeight / 3);
            _vScroll.Maximum = maxScroll + _vScroll.LargeChange - 1;
            if (_vScroll.Value > maxScroll)
                _vScroll.Value = maxScroll;
        }
        else
        {
            _vScroll.Value = 0;
        }
    }

    private void SetScrollValue(int value)
    {
        if (!_vScroll.Visible) return;
        int max = Math.Max(0, _totalContentHeight - Math.Max(1, ClientSize.Height));
        _vScroll.Value = Math.Clamp(value, 0, max);
    }

    private Rectangle GetCellRect(int index)
    {
        int row = index / _columns;
        int col = index % _columns;
        int x = OuterPad + col * (_cellWidth + Gap);
        int y = OuterPad + row * (_cellHeight + Gap) - _vScroll.Value;
        return new Rectangle(x, y, _cellWidth, _cellHeight);
    }

    private int HitTest(Point pt)
    {
        if (_itemCount == 0 || pt.X >= GetViewportRect().Right) return -1;
        int y = pt.Y + _vScroll.Value - OuterPad;
        int x = pt.X - OuterPad;
        if (x < 0 || y < 0) return -1;

        int strideX = _cellWidth + Gap;
        int strideY = _cellHeight + Gap;
        int col = x / strideX;
        int row = y / strideY;
        if (col >= _columns) return -1;
        if (x % strideX > _cellWidth || y % strideY > _cellHeight) return -1;

        int idx = row * _columns + col;
        return idx >= 0 && idx < _itemCount ? idx : -1;
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        RecalcLayout();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (_vScroll.Visible)
        {
            int delta = -Math.Sign(e.Delta) * Math.Max(48, _cellHeight / 2);
            SetScrollValue(_vScroll.Value + delta);
        }
        base.OnMouseWheel(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int hit = HitTest(e.Location);
        if (hit != _hoveredIndex)
        {
            int old = _hoveredIndex;
            _hoveredIndex = hit;
            if (old >= 0) InvalidateItem(old);
            if (hit >= 0) InvalidateItem(hit);
            Cursor = hit >= 0 ? Cursors.Hand : Cursors.Default;
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        if (_hoveredIndex >= 0)
        {
            int old = _hoveredIndex;
            _hoveredIndex = -1;
            InvalidateItem(old);
        }
        Cursor = Cursors.Default;
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        if (e.Button == MouseButtons.Left)
        {
            int hit = HitTest(e.Location);
            if (hit >= 0)
                SelectedIndex = hit;
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            int hit = HitTest(e.Location);
            if (hit >= 0)
            {
                SelectedIndex = hit;
                ItemActivated?.Invoke(this, hit);
            }
        }
        base.OnMouseDoubleClick(e);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        return keyData is Keys.Left or Keys.Right or Keys.Up or Keys.Down
            or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown or Keys.Enter
            || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_itemCount == 0)
        {
            base.OnKeyDown(e);
            return;
        }

        int current = _selectedIndex >= 0 ? _selectedIndex : 0;
        int next = current;
        int pageRows = Math.Max(1, ClientSize.Height / Math.Max(1, _cellHeight + Gap));

        switch (e.KeyCode)
        {
            case Keys.Left:
                next = Math.Max(0, current - 1);
                break;
            case Keys.Right:
                next = Math.Min(_itemCount - 1, current + 1);
                break;
            case Keys.Up:
                next = Math.Max(0, current - _columns);
                break;
            case Keys.Down:
                next = Math.Min(_itemCount - 1, current + _columns);
                break;
            case Keys.Home:
                next = 0;
                break;
            case Keys.End:
                next = _itemCount - 1;
                break;
            case Keys.PageUp:
                next = Math.Max(0, current - pageRows * _columns);
                break;
            case Keys.PageDown:
                next = Math.Min(_itemCount - 1, current + pageRows * _columns);
                break;
            case Keys.Enter:
                if (_selectedIndex >= 0)
                    ItemActivated?.Invoke(this, _selectedIndex);
                e.Handled = true;
                return;
            default:
                base.OnKeyDown(e);
                return;
        }

        SelectedIndex = next;
        EnsureVisible(next);
        e.Handled = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Theme.PodBg);

        if (_itemCount == 0 || ItemProvider == null)
        {
            TextRenderer.DrawText(
                g,
                "No matching items.",
                Theme.UiFont,
                GetViewportRect(),
                Theme.TextSecondary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            return;
        }

        var viewport = GetViewportRect();
        EnsureCheckerBrush();

        int strideY = _cellHeight + Gap;
        int firstRow = Math.Max(0, (_vScroll.Value - OuterPad) / strideY);
        int lastRow = Math.Min((_itemCount - 1) / _columns, (_vScroll.Value + viewport.Height - OuterPad) / strideY + 1);

        using var borderPen = new Pen(Theme.PodBorder);
        using var selPen = new Pen(Theme.Accent, 2f);
        using var selBrush = new SolidBrush(Theme.AccentSoft);
        using var hoverBrush = new SolidBrush(Theme.SecondaryHover);
        using var badgeBrush = new SolidBrush(Theme.Accent);
        using var thumbBorderPen = new Pen(Theme.GridLine);

        for (int row = firstRow; row <= lastRow; row++)
        {
            int rowStart = row * _columns;
            int rowEnd = Math.Min(_itemCount, rowStart + _columns);
            for (int i = rowStart; i < rowEnd; i++)
            {
                var cell = GetCellRect(i);
                if (!cell.IntersectsWith(viewport)) continue;

                var item = ItemProvider(i);
                bool isSelected = i == _selectedIndex;
                bool isHovered = i == _hoveredIndex;

                // Tile background & border
                if (isSelected)
                    g.FillRectangle(selBrush, cell);
                else if (isHovered)
                    g.FillRectangle(hoverBrush, cell);

                g.DrawRectangle(isSelected ? selPen : borderPen, cell.X, cell.Y, cell.Width - 1, cell.Height - 1);

                // Checkerboard thumbnail well
                var thumbBox = new Rectangle(cell.X + TileInnerPad, cell.Y + TileInnerPad, _tileSize, _tileSize);
                if (_checkerBrush != null)
                    g.FillRectangle(_checkerBrush, thumbBox);
                g.DrawRectangle(thumbBorderPen, thumbBox.X, thumbBox.Y, thumbBox.Width - 1, thumbBox.Height - 1);

                if (item.Thumbnail != null)
                {
                    float scale = Math.Min((float)(thumbBox.Width - 4) / Math.Max(1, item.Thumbnail.Width), (float)(thumbBox.Height - 4) / Math.Max(1, item.Thumbnail.Height));
                    int dw = Math.Max(1, (int)Math.Round(item.Thumbnail.Width * scale));
                    int dh = Math.Max(1, (int)Math.Round(item.Thumbnail.Height * scale));
                    int dx = thumbBox.X + (thumbBox.Width - dw) / 2;
                    int dy = thumbBox.Y + (thumbBox.Height - dh) / 2;
                    g.DrawImage(item.Thumbnail, dx, dy, dw, dh);
                }

                // Orange "Modified" badge on top-right corner of tile
                if (item.IsModified)
                {
                    const string badge = "Modified";
                    var sz = TextRenderer.MeasureText(badge, Theme.UiSmall);
                    int bw = Math.Min(thumbBox.Width - 4, sz.Width + 6);
                    int bh = sz.Height + 1;
                    var badgeRect = new Rectangle(thumbBox.Right - bw - 2, thumbBox.Top + 2, bw, bh);
                    g.FillRectangle(badgeBrush, badgeRect);
                    TextRenderer.DrawText(
                        g,
                        badge,
                        Theme.UiSmall,
                        badgeRect,
                        Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                }

                // Name below thumbnail
                var labelRect = new Rectangle(cell.X + 4, thumbBox.Bottom + 3, cell.Width - 8, LabelHeight - 4);
                TextRenderer.DrawText(
                    g,
                    item.Name,
                    isSelected ? Theme.UiBold : Theme.UiFont,
                    labelRect,
                    Theme.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.WordBreak);
            }
        }
    }

    private void EnsureCheckerBrush()
    {
        if (_checkerBrush != null) return;
        const int sq = 8;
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

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _checkerBrush?.Dispose();
            _vScroll.Dispose();
        }
        base.Dispose(disposing);
    }
}
