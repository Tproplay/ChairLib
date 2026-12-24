using System.Collections.Concurrent;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace UnitySpriteReplacer;

/// <summary>
/// Thread-safe, byte-budgeted LRU lazy thumbnail and preview loader for <see cref="BundleSession"/>.
/// Serializes all <c>BundleSession</c> bitmap decoding through a single lock so <c>AssetsManager</c>
/// is never accessed concurrently from multiple threads.
/// </summary>
internal sealed class ThumbnailCache : IDisposable
{
    private const long MaxCacheBytes = 32L * 1024 * 1024; // 32 MB cap
    private const int ThumbMaxSize = 192;

    private readonly record struct ThumbKey(bool IsSprite, long PathId);
    private readonly record struct ThumbRequest(ThumbKey Key, long TextureId, RectangleF CropRect);
    private sealed record CacheEntry(ThumbKey Key, Bitmap? Image, long Bytes, long TextureId);

    private readonly object _decodeLock = new();
    private readonly object _cacheLock = new();
    private readonly Dictionary<ThumbKey, LinkedListNode<CacheEntry>> _lruMap = new();
    private readonly LinkedList<CacheEntry> _lruOrder = new();
    private long _currentBytes;

    private readonly ConcurrentDictionary<ThumbKey, byte> _inFlight = new();
    private readonly ConcurrentQueue<ThumbRequest> _queue = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly CancellationTokenSource _cts = new();

    private BundleSession? _session;
    private int _generation;
    private long _lastFullTexId;
    private Bitmap? _lastFullBitmap;
    private readonly Task _worker;

    /// <summary>Fired on the worker thread when a texture or sprite thumbnail finishes decoding.</summary>
    public event Action<bool, long>? ThumbnailReady;

    public ThumbnailCache()
    {
        _worker = Task.Run(WorkerLoop);
    }

    public void AttachSession(BundleSession? session)
    {
        Interlocked.Increment(ref _generation);
        while (_queue.TryDequeue(out _)) { }
        _inFlight.Clear();
        ClearCache();

        lock (_decodeLock)
        {
            _session = session;
            ClearLastFullBitmapLocked();
        }
    }

    public void InvalidateTexture(long textureId)
    {
        lock (_cacheLock)
        {
            var node = _lruOrder.First;
            while (node != null)
            {
                var next = node.Next;
                if (node.Value.TextureId == textureId)
                {
                    node.Value.Image?.Dispose();
                    _currentBytes -= node.Value.Bytes;
                    _lruOrder.Remove(node);
                    _lruMap.Remove(node.Value.Key);
                }
                node = next;
            }
        }

        lock (_decodeLock)
        {
            if (_lastFullTexId == textureId)
                ClearLastFullBitmapLocked();
        }

        _inFlight.TryRemove(new ThumbKey(false, textureId), out _);
    }

    /// <summary>
    /// Returns a cached texture thumbnail immediately, or schedules async decoding and returns null.
    /// </summary>
    public Bitmap? GetOrRequest(long textureId)
    {
        var key = new ThumbKey(false, textureId);
        if (TryGetCached(key, out var bmp))
            return bmp;

        if (_session != null && _inFlight.TryAdd(key, 0))
        {
            _queue.Enqueue(new ThumbRequest(key, textureId, RectangleF.Empty));
            _signal.Release();
        }
        return null;
    }

    /// <summary>
    /// Returns a cached sprite thumbnail immediately, or schedules async decoding and returns null.
    /// </summary>
    public Bitmap? GetOrRequestSprite(long spriteId, long textureId, RectangleF cropRect)
    {
        var key = new ThumbKey(true, spriteId);
        if (TryGetCached(key, out var bmp))
            return bmp;

        if (_session != null && _inFlight.TryAdd(key, 0))
        {
            _queue.Enqueue(new ThumbRequest(key, textureId, cropRect));
            _signal.Release();
        }
        return null;
    }

    private bool TryGetCached(ThumbKey key, out Bitmap? image)
    {
        lock (_cacheLock)
        {
            if (_lruMap.TryGetValue(key, out var node))
            {
                _lruOrder.Remove(node);
                _lruOrder.AddFirst(node);
                image = node.Value.Image;
                return true;
            }
        }
        image = null;
        return false;
    }

    /// <summary>
    /// Loads a full-resolution copy of the effective texture bitmap on the serialized decode lock.
    /// </summary>
    public Task<(Bitmap? Bitmap, string? Error)> LoadPreviewAsync(BundleSession session, long textureId, CancellationToken ct)
    {
        return Task.Run(() =>
        {
            if (ct.IsCancellationRequested)
                return ((Bitmap?)null, (string?)null);

            lock (_decodeLock)
            {
                if (ct.IsCancellationRequested || !ReferenceEquals(_session, session))
                    return ((Bitmap?)null, (string?)null);

                if (session.TryGetEffectiveTextureBitmap(textureId, out var bmp, out var err))
                    return (bmp, (string?)null);
                return ((Bitmap?)null, err);
            }
        }, ct);
    }

    private async Task WorkerLoop()
    {
        var token = _cts.Token;
        try
        {
            while (!token.IsCancellationRequested)
            {
                await _signal.WaitAsync(token);
                if (!_queue.TryDequeue(out var req))
                    continue;

                int gen = Volatile.Read(ref _generation);
                Bitmap? thumb = null;

                lock (_decodeLock)
                {
                    if (_session == null || gen != Volatile.Read(ref _generation))
                    {
                        _inFlight.TryRemove(req.Key, out _);
                        continue;
                    }

                    var full = GetOrDecodeFullLocked(req.TextureId);
                    if (full != null)
                    {
                        if (req.Key.IsSprite)
                            thumb = CreateSpriteThumbnail(full, req.CropRect, ThumbMaxSize);
                        else
                            thumb = CreateThumbnail(full, ThumbMaxSize);
                    }
                }

                if (gen != Volatile.Read(ref _generation))
                {
                    thumb?.Dispose();
                    _inFlight.TryRemove(req.Key, out _);
                    continue;
                }

                Store(req.Key, req.TextureId, thumb);
                _inFlight.TryRemove(req.Key, out _);
                ThumbnailReady?.Invoke(req.Key.IsSprite, req.Key.PathId);
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private Bitmap? GetOrDecodeFullLocked(long textureId)
    {
        if (_lastFullBitmap != null && _lastFullTexId == textureId)
            return _lastFullBitmap;

        ClearLastFullBitmapLocked();
        if (_session != null && _session.TryGetEffectiveTextureBitmap(textureId, out var full, out _) && full != null)
        {
            full.SetResolution(96f, 96f);
            _lastFullTexId = textureId;
            _lastFullBitmap = full;
            return full;
        }
        return null;
    }

    private void ClearLastFullBitmapLocked()
    {
        _lastFullBitmap?.Dispose();
        _lastFullBitmap = null;
        _lastFullTexId = 0;
    }

    private void Store(ThumbKey key, long textureId, Bitmap? image)
    {
        long bytes = image != null ? (long)image.Width * image.Height * 4L : 0L;
        lock (_cacheLock)
        {
            if (_lruMap.TryGetValue(key, out var existing))
            {
                existing.Value.Image?.Dispose();
                _currentBytes -= existing.Value.Bytes;
                _lruOrder.Remove(existing);
                _lruMap.Remove(key);
            }

            var entry = new CacheEntry(key, image, bytes, textureId);
            var node = _lruOrder.AddFirst(entry);
            _lruMap[key] = node;
            _currentBytes += bytes;

            while (_currentBytes > MaxCacheBytes && _lruOrder.Count > 1)
            {
                var last = _lruOrder.Last;
                if (last == null) break;
                last.Value.Image?.Dispose();
                _currentBytes -= last.Value.Bytes;
                _lruMap.Remove(last.Value.Key);
                _lruOrder.RemoveLast();
            }
        }
    }

    private static Bitmap CreateThumbnail(Bitmap source, int maxSize)
    {
        float scale = Math.Min((float)maxSize / Math.Max(1, source.Width), (float)maxSize / Math.Max(1, source.Height));
        int w = Math.Max(1, (int)Math.Round(source.Width * scale));
        int h = Math.Max(1, (int)Math.Round(source.Height * scale));

        var thumb = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        thumb.SetResolution(96f, 96f);
        using var g = Graphics.FromImage(thumb);
        g.Clear(Color.Transparent);
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(source, 0, 0, w, h);
        return thumb;
    }

    private static Bitmap? CreateSpriteThumbnail(Bitmap atlas, RectangleF unityRect, int maxSize)
    {
        // Unity sprite texture rects use bottom-left origin; GDI+ uses top-left origin.
        int srcX = Math.Clamp((int)Math.Floor(unityRect.X), 0, Math.Max(0, atlas.Width - 1));
        int srcW = Math.Clamp((int)Math.Ceiling(unityRect.Width), 1, Math.Max(1, atlas.Width - srcX));
        int flippedY = (int)Math.Floor(atlas.Height - unityRect.Y - unityRect.Height);
        int srcY = Math.Clamp(flippedY, 0, Math.Max(0, atlas.Height - 1));
        int srcH = Math.Clamp((int)Math.Ceiling(unityRect.Height), 1, Math.Max(1, atlas.Height - srcY));

        if (srcW <= 0 || srcH <= 0)
            return null;

        float scale = Math.Min((float)maxSize / srcW, (float)maxSize / srcH);
        scale = Math.Min(scale, 4f); // Don't excessively blow up tiny icons
        int dstW = Math.Max(1, (int)Math.Round(srcW * scale));
        int dstH = Math.Max(1, (int)Math.Round(srcH * scale));

        var thumb = new Bitmap(dstW, dstH, PixelFormat.Format32bppArgb);
        thumb.SetResolution(96f, 96f);
        using var g = Graphics.FromImage(thumb);
        g.Clear(Color.Transparent);
        g.InterpolationMode = InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.DrawImage(atlas, new Rectangle(0, 0, dstW, dstH), new Rectangle(srcX, srcY, srcW, srcH), GraphicsUnit.Pixel);
        return thumb;
    }

    private void ClearCache()
    {
        lock (_cacheLock)
        {
            foreach (var item in _lruOrder)
                item.Image?.Dispose();
            _lruOrder.Clear();
            _lruMap.Clear();
            _currentBytes = 0;
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _worker.Wait(250); } catch { }
        ClearCache();
        lock (_decodeLock)
            ClearLastFullBitmapLocked();
        _signal.Dispose();
        _cts.Dispose();
    }
}
