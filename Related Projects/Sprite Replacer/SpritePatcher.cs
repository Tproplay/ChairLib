using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using AssetsTools.NET;
using AssetsTools.NET.Extra;
using AssetsTools.NET.Texture;

namespace UnitySpriteReplacer;

public sealed record TextureEntry(long PathId, string Name, int Width, int Height);

public sealed record SpriteEntry(
    long PathId,
    string Name,
    long TextureId,
    string TextureName,
    float RectX,
    float RectY,
    float RectW,
    float RectH,
    uint VertexCount,
    int IndexCount,
    int PhysicsShapeCount)
{
    public bool IsRectangleMesh => VertexCount == 4 && IndexCount == 6;
    public string RectDisplay => $"({RectX:0.#}, {RectY:0.#}, {RectW:0.#}x{RectH:0.#})";
    public string MeshDisplay => $"{VertexCount}v / {IndexCount}i";
}

public sealed record SpritePatchItem(long PathId, string Name, string TextureName, bool Success, string Message);

public sealed record PatchReport(
    int TexturesSaved,
    int SpritesSucceeded,
    int SpritesFailed,
    string? BackupPath,
    IReadOnlyList<SpritePatchItem> Items);

public sealed class PatchManifest
{
    public int FormatVersion { get; set; } = 1;
    public string CreatedUtc { get; set; } = DateTime.UtcNow.ToString("o");
    public List<PatchManifestEntry> Entries { get; set; } = new();
}

public sealed class PatchManifestEntry
{
    public string Kind { get; set; } = "Texture2D"; // "Texture2D" or "Sprite"
    public string TextureName { get; set; } = "";
    public int TextureWidth { get; set; }
    public int TextureHeight { get; set; }
    public string? SpriteName { get; set; }
    public bool AutoFit { get; set; } = true;
    public bool AutoFixMask { get; set; } = true;
    public string PngFile { get; set; } = "";
}

public sealed record PatchImportResult(int Applied, int Skipped, IReadOnlyList<string> Messages);

public sealed class BundleSession : IDisposable
{
    private readonly AssetsManager _manager;
    private readonly BundleFileInstance _bundle;
    private readonly AssetsFileInstance _assets;
    private readonly Dictionary<long, AssetFileInfo> _textureInfos;
    private readonly Dictionary<long, AssetFileInfo> _spriteInfos;

    private readonly Dictionary<long, Bitmap> _pendingTextures = new();
    private readonly HashSet<long> _pendingSpriteFixes = new();
    private readonly List<RecordedEdit> _recordedEdits = new();

    public string BundlePath { get; }
    public string AssetsName { get; }
    public string UnityVersion => _assets.file.Metadata.UnityVersion;
    public IReadOnlyList<TextureEntry> Textures { get; }
    public IReadOnlyList<SpriteEntry> Sprites { get; }

    public int PendingTextureCount => _pendingTextures.Count;
    public int PendingSpriteFixCount => _pendingSpriteFixes.Count;
    public int RecordedEditCount => _recordedEdits.Count;
    public bool HasPendingChanges => _pendingTextures.Count > 0 || _pendingSpriteFixes.Count > 0;

    private sealed record RecordedEdit(
        string Kind,
        long TextureId,
        string TextureName,
        int TextureWidth,
        int TextureHeight,
        string? SpriteName,
        bool AutoFit,
        bool AutoFixMask,
        Bitmap SourceImage);

    private BundleSession(
        string bundlePath,
        string assetsName,
        AssetsManager manager,
        BundleFileInstance bundle,
        AssetsFileInstance assets,
        IReadOnlyList<TextureEntry> textures,
        IReadOnlyList<SpriteEntry> sprites,
        Dictionary<long, AssetFileInfo> textureInfos,
        Dictionary<long, AssetFileInfo> spriteInfos)
    {
        BundlePath = bundlePath;
        AssetsName = assetsName;
        _manager = manager;
        _bundle = bundle;
        _assets = assets;
        Textures = textures;
        Sprites = sprites;
        _textureInfos = textureInfos;
        _spriteInfos = spriteInfos;
    }

    public static BundleSession Open(string bundlePath, string assetsName = "resources.assets", IProgress<string>? progress = null)
    {
        if (!File.Exists(bundlePath))
            throw new FileNotFoundException($"Bundle file not found: {bundlePath}", bundlePath);

        progress?.Report("Loading bundle...");
        var manager = new AssetsManager();
        var bundle = manager.LoadBundleFile(bundlePath, true);
        var assets = manager.LoadAssetsFileFromBundle(bundle, assetsName, false);
        if (assets == null)
        {
            var available = string.Join(", ", bundle.file.BlockAndDirInfo.DirectoryInfos.Select(d => d.Name));
            manager.UnloadAll();
            throw new InvalidOperationException($"Assets file '{assetsName}' not found in bundle. Available: {available}");
        }

        if (!assets.file.Metadata.TypeTreeEnabled)
            LoadClassPackage(manager, assets.file.Metadata.UnityVersion);

        progress?.Report("Indexing Texture2D assets...");
        var texInfos = assets.file.GetAssetsOfType(AssetClassID.Texture2D);
        var textures = new List<TextureEntry>(texInfos.Count);
        var texLookup = new Dictionary<long, string>(texInfos.Count);
        var texMap = new Dictionary<long, AssetFileInfo>(texInfos.Count);
        foreach (var info in texInfos)
        {
            var tex = manager.GetBaseField(assets, info);
            var name = tex["m_Name"].AsString;
            textures.Add(new TextureEntry(info.PathId, name, tex["m_Width"].AsInt, tex["m_Height"].AsInt));
            texLookup[info.PathId] = name;
            texMap[info.PathId] = info;
        }

        progress?.Report("Indexing Sprite assets...");
        var spriteInfos = assets.file.GetAssetsOfType(AssetClassID.Sprite);
        var sprites = new List<SpriteEntry>(spriteInfos.Count);
        var spriteMap = new Dictionary<long, AssetFileInfo>(spriteInfos.Count);
        foreach (var info in spriteInfos)
        {
            var sp = manager.GetBaseField(assets, info);
            var name = sp["m_Name"].AsString;
            var rd = sp["m_RD"];
            var texId = rd["texture"]["m_PathID"].AsLong;
            var texName = texLookup.TryGetValue(texId, out var tn) ? tn : $"<external/unknown:{texId}>";
            var r = rd["textureRect"];
            var verts = rd["m_VertexData"]["m_VertexCount"].AsUInt;
            var indices = rd["m_IndexBuffer"]["Array"].AsByteArray.Length / 2;
            var physicsCount = sp["m_PhysicsShape"]["Array"].Children.Count;

            sprites.Add(new SpriteEntry(
                info.PathId,
                name,
                texId,
                texName,
                r["x"].AsFloat,
                r["y"].AsFloat,
                r["width"].AsFloat,
                r["height"].AsFloat,
                verts,
                indices,
                physicsCount));
            spriteMap[info.PathId] = info;
        }

        return new BundleSession(
            Path.GetFullPath(bundlePath),
            assetsName,
            manager,
            bundle,
            assets,
            textures.OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            sprites.OrderBy(s => s.TextureName, StringComparer.OrdinalIgnoreCase).ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList(),
            texMap,
            spriteMap);
    }

    private static void LoadClassPackage(AssetsManager manager, string unityVersion)
    {
        var asm = Assembly.GetExecutingAssembly();
        using var embedded = asm.GetManifestResourceStream("classdata.tpk");
        if (embedded != null)
        {
            manager.LoadClassPackage(embedded);
            manager.LoadClassDatabaseFromPackage(unityVersion);
            return;
        }

        var diskPath = Path.Combine(AppContext.BaseDirectory, "classdata.tpk");
        if (!File.Exists(diskPath))
        {
            manager.UnloadAll();
            throw new FileNotFoundException(
                $"TypeTree is disabled (Unity {unityVersion}), and classdata.tpk was not found embedded or at: {diskPath}",
                diskPath);
        }

        manager.LoadClassPackage(diskPath);
        manager.LoadClassDatabaseFromPackage(unityVersion);
    }

    public bool IsTexturePending(long textureId) => _pendingTextures.ContainsKey(textureId);
    public bool IsSpriteFixPending(long spriteId) => _pendingSpriteFixes.Contains(spriteId);

    public IReadOnlyList<TextureEntry> GetPendingTextures() =>
        Textures
            .Where(t => _pendingTextures.ContainsKey(t.PathId))
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ThenByDescending(t => t.Width * t.Height)
            .ToList();

    public Bitmap? GetPendingTextureBitmapCopy(long textureId) =>
        _pendingTextures.TryGetValue(textureId, out var pending)
            ? new Bitmap(pending)
            : null;

    public Bitmap DecodeOriginalTextureBitmap(long textureId)
    {
        if (!_textureInfos.TryGetValue(textureId, out var info))
            throw new InvalidOperationException($"Texture2D {textureId} not found in '{AssetsName}'.");

        var baseField = _manager.GetBaseField(_assets, info);
        var texFile = TextureFile.ReadTextureFile(baseField);
        if (!texFile.SetPictureDataFromBundle(_bundle))
            texFile.FillPictureData(_assets);

        if ((texFile.pictureData == null || texFile.pictureData.Length == 0) && texFile.m_StreamData.size > 0)
        {
            var resName = Path.GetFileName(texFile.m_StreamData.path);
            var idx = _bundle.file.GetFileIndex(resName);
            if (idx >= 0)
            {
                var dir = _bundle.file.BlockAndDirInfo.DirectoryInfos[idx];
                var reader = _bundle.file.DataReader;
                lock (reader)
                {
                    reader.Position = dir.Offset + (long)texFile.m_StreamData.offset;
                    texFile.pictureData = reader.ReadBytes((int)texFile.m_StreamData.size);
                }
            }
        }

        using var ms = new MemoryStream();
        try
        {
            if (texFile.DecodeTextureImage(texFile.pictureData, ms, ImageExportType.Png, 100))
            {
                ms.Position = 0;
                using var temp = new Bitmap(ms);
                return new Bitmap(temp);
            }
        }
        catch (Exception ex)
        {
            if (TryDecodeNative(texFile, out var nativeBmp))
                return nativeBmp!;

            throw new InvalidOperationException(
                $"Decode failed for Texture2D {textureId} (format={(TextureFormat)texFile.m_TextureFormat}, dataLen={texFile.pictureData?.Length ?? 0}, stream='{texFile.m_StreamData.path}'): {ex.Message}",
                ex);
        }

        throw new InvalidOperationException($"Failed to decode Texture2D {textureId} (format {(TextureFormat)texFile.m_TextureFormat}).");
    }

    private static bool TryDecodeNative(TextureFile texFile, out Bitmap? bitmap)
    {
        bitmap = null;
        var fmt = (TextureFormat)texFile.m_TextureFormat;
        byte[]? raw = texFile.pictureData;
        if (raw == null || raw.Length == 0)
            return false;

        if (fmt == TextureFormat.DXT5Crunched || fmt == TextureFormat.DXT1Crunched)
        {
            raw = Texture2DDecoder.TextureDecoder.UnpackUnityCrunch(raw)
                  ?? Texture2DDecoder.TextureDecoder.UnpackCrunch(raw);
            if (raw == null || raw.Length == 0)
                return false;
        }

        int w = texFile.m_Width;
        int h = texFile.m_Height;
        var bgra = new byte[w * h * 4];
        bool ok = fmt switch
        {
            TextureFormat.DXT5 or TextureFormat.DXT5Crunched => Texture2DDecoder.TextureDecoder.DecodeDXT5(raw, w, h, bgra),
            TextureFormat.DXT1 or TextureFormat.DXT1Crunched => Texture2DDecoder.TextureDecoder.DecodeDXT1(raw, w, h, bgra),
            TextureFormat.BC7 => Texture2DDecoder.TextureDecoder.DecodeBC7(raw, w, h, bgra),
            TextureFormat.ETC2_RGBA8 => Texture2DDecoder.TextureDecoder.DecodeETC2A8(raw, w, h, bgra),
            _ => false,
        };

        if (!ok) return false;

        // Flip Y from Unity bottom-up to Bitmap top-down
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var bmpData = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        int stride = w * 4;
        for (int y = 0; y < h; y++)
        {
            int srcOffset = (h - 1 - y) * stride;
            System.Runtime.InteropServices.Marshal.Copy(bgra, srcOffset, bmpData.Scan0 + y * bmpData.Stride, stride);
        }
        bmp.UnlockBits(bmpData);
        bitmap = bmp;
        return true;
    }

    public Bitmap GetEffectiveTextureBitmap(long textureId) =>
        _pendingTextures.TryGetValue(textureId, out var pending)
            ? new Bitmap(pending)
            : DecodeOriginalTextureBitmap(textureId);

    public bool TryGetEffectiveTextureBitmap(long textureId, out Bitmap? bitmap, out string? error)
    {
        try
        {
            bitmap = GetEffectiveTextureBitmap(textureId);
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            bitmap = null;
            error = ex.Message;
            return false;
        }
    }

    public static Bitmap CropSpriteFromSheet(Bitmap sheet, SpriteEntry sprite)
    {
        int x = Math.Max(0, (int)Math.Round(sprite.RectX));
        int w = Math.Max(1, (int)Math.Round(sprite.RectW));
        int h = Math.Max(1, (int)Math.Round(sprite.RectH));
        // Unity textureRect.y is bottom-up; Bitmap Y is top-down.
        int y = Math.Max(0, sheet.Height - (int)Math.Round(sprite.RectY) - h);

        w = Math.Min(w, Math.Max(1, sheet.Width - x));
        h = Math.Min(h, Math.Max(1, sheet.Height - y));

        return sheet.Clone(new Rectangle(x, y, w, h), PixelFormat.Format32bppArgb);
    }

    public static Bitmap ResizeOrPlaceBitmap(Bitmap source, int targetWidth, int targetHeight, bool autoFit)
    {
        var dest = new Bitmap(targetWidth, targetHeight, PixelFormat.Format32bppArgb);
        dest.SetResolution(96f, 96f);
        using var g = Graphics.FromImage(dest);
        g.Clear(Color.Transparent);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.HighQuality;

        if (autoFit)
        {
            float scale = Math.Min((float)targetWidth / source.Width, (float)targetHeight / source.Height);
            int drawW = Math.Max(1, (int)Math.Round(source.Width * scale));
            int drawH = Math.Max(1, (int)Math.Round(source.Height * scale));
            int drawX = (targetWidth - drawW) / 2;
            int drawY = (targetHeight - drawH) / 2;
            g.DrawImage(source, new Rectangle(drawX, drawY, drawW, drawH));
        }
        else
        {
            int drawX = (targetWidth - source.Width) / 2;
            int drawY = (targetHeight - source.Height) / 2;
            g.DrawImage(source, drawX, drawY, source.Width, source.Height);
        }

        return dest;
    }

    public static Bitmap CompositeSpriteOntoSheet(Bitmap sheet, SpriteEntry sprite, Bitmap replacement, bool autoFit)
    {
        int x = Math.Max(0, (int)Math.Round(sprite.RectX));
        int w = Math.Max(1, (int)Math.Round(sprite.RectW));
        int h = Math.Max(1, (int)Math.Round(sprite.RectH));
        int y = Math.Max(0, sheet.Height - (int)Math.Round(sprite.RectY) - h);

        using var fitted = ResizeOrPlaceBitmap(replacement, w, h, autoFit);
        var result = new Bitmap(sheet.Width, sheet.Height, PixelFormat.Format32bppArgb);
        result.SetResolution(96f, 96f);
        using var g = Graphics.FromImage(result);
        g.DrawImage(sheet, 0, 0, sheet.Width, sheet.Height);
        g.SetClip(new Rectangle(x, y, w, h));
        g.CompositingMode = CompositingMode.SourceCopy;
        g.Clear(Color.Transparent);
        g.DrawImage(fitted, x, y, fitted.Width, fitted.Height);
        return result;
    }

    public void QueueTextureEdit(long textureId, Bitmap newSheet, bool autoFixMasks, bool autoFit = true)
    {
        var tex = Textures.FirstOrDefault(t => t.PathId == textureId)
            ?? throw new InvalidOperationException($"Texture2D {textureId} not found.");

        if (_pendingTextures.TryGetValue(textureId, out var old))
            old.Dispose();

        _pendingTextures[textureId] = new Bitmap(newSheet);
        if (autoFixMasks)
        {
            foreach (var s in Sprites.Where(s => s.TextureId == textureId))
                _pendingSpriteFixes.Add(s.PathId);
        }

        // Replace any prior recorded edits for this whole texture
        RemoveRecordedEdits(e => e.TextureId == textureId);
        _recordedEdits.Add(new RecordedEdit("Texture2D", textureId, tex.Name, tex.Width, tex.Height, null, autoFit, autoFixMasks, new Bitmap(newSheet)));
    }

    public void QueueSpriteEdit(long spriteId, Bitmap newSpriteImage, bool autoFit, bool autoFixMask)
    {
        var sprite = Sprites.FirstOrDefault(s => s.PathId == spriteId)
            ?? throw new InvalidOperationException($"Sprite {spriteId} not found.");
        var tex = Textures.FirstOrDefault(t => t.PathId == sprite.TextureId)
            ?? throw new InvalidOperationException($"Parent Texture2D {sprite.TextureId} not found.");

        using var currentSheet = GetEffectiveTextureBitmap(sprite.TextureId);
        using var updatedSheet = CompositeSpriteOntoSheet(currentSheet, sprite, newSpriteImage, autoFit);

        if (_pendingTextures.TryGetValue(sprite.TextureId, out var old))
            old.Dispose();
        _pendingTextures[sprite.TextureId] = new Bitmap(updatedSheet);

        if (autoFixMask)
            _pendingSpriteFixes.Add(spriteId);

        RemoveRecordedEdits(e => e.Kind == "Sprite" && e.TextureId == tex.PathId && string.Equals(e.SpriteName, sprite.Name, StringComparison.OrdinalIgnoreCase));
        _recordedEdits.Add(new RecordedEdit("Sprite", tex.PathId, tex.Name, tex.Width, tex.Height, sprite.Name, autoFit, autoFixMask, new Bitmap(newSpriteImage)));
    }

    public void QueueSpriteFixes(IEnumerable<long> spriteIds)
    {
        foreach (var id in spriteIds)
        {
            if (_spriteInfos.ContainsKey(id))
                _pendingSpriteFixes.Add(id);
        }
    }

    public void ExportPatchPack(string zipPath)
    {
        if (_recordedEdits.Count == 0)
            throw new InvalidOperationException("No texture or sprite edits to export.");

        if (File.Exists(zipPath))
            File.Delete(zipPath);

        var manifest = new PatchManifest();
        using var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create);

        for (int i = 0; i < _recordedEdits.Count; i++)
        {
            var edit = _recordedEdits[i];
            var safeName = SanitizeFileName($"{i + 1:000}_{edit.TextureName}{(edit.SpriteName != null ? "_" + edit.SpriteName : "")}.png");
            var entryPath = $"images/{safeName}";

            var pngEntry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
            using (var s = pngEntry.Open())
                edit.SourceImage.Save(s, ImageFormat.Png);

            manifest.Entries.Add(new PatchManifestEntry
            {
                Kind = edit.Kind,
                TextureName = edit.TextureName,
                TextureWidth = edit.TextureWidth,
                TextureHeight = edit.TextureHeight,
                SpriteName = edit.SpriteName,
                AutoFit = edit.AutoFit,
                AutoFixMask = edit.AutoFixMask,
                PngFile = entryPath,
            });
        }

        var manifestEntry = archive.CreateEntry("manifest.json", CompressionLevel.Optimal);
        using (var ms = manifestEntry.Open())
            JsonSerializer.Serialize(ms, manifest, new JsonSerializerOptions { WriteIndented = true });
    }

    public PatchImportResult ImportPatchPack(string zipPath)
    {
        if (!File.Exists(zipPath))
            throw new FileNotFoundException($"Patch pack not found: {zipPath}", zipPath);

        using var archive = ZipFile.OpenRead(zipPath);
        var manifestEntry = archive.GetEntry("manifest.json")
            ?? throw new InvalidDataException("Invalid patch pack: missing manifest.json");

        PatchManifest manifest;
        using (var ms = manifestEntry.Open())
            manifest = JsonSerializer.Deserialize<PatchManifest>(ms) ?? throw new InvalidDataException("Invalid manifest.json");

        int applied = 0;
        int skipped = 0;
        var messages = new List<string>();

        foreach (var entry in manifest.Entries)
        {
            var pngEntry = archive.GetEntry(entry.PngFile);
            if (pngEntry == null)
            {
                messages.Add($"SKIP {entry.TextureName}: missing {entry.PngFile}");
                skipped++;
                continue;
            }

            var tex = FindTextureBySignature(entry.TextureName, entry.TextureWidth, entry.TextureHeight);
            if (tex == null)
            {
                messages.Add($"SKIP {entry.TextureName} ({entry.TextureWidth}x{entry.TextureHeight}): Texture2D not found in bundle");
                skipped++;
                continue;
            }

            using var pngStream = pngEntry.Open();
            using var loaded = new Bitmap(pngStream);

            if (string.Equals(entry.Kind, "Texture2D", StringComparison.OrdinalIgnoreCase))
            {
                using var fitted = ResizeOrPlaceBitmap(loaded, tex.Width, tex.Height, entry.AutoFit);
                QueueTextureEdit(tex.PathId, fitted, entry.AutoFixMask, entry.AutoFit);
                messages.Add($"APPLIED Texture2D '{tex.Name}' ({tex.Width}x{tex.Height}, PathID {tex.PathId})");
                applied++;
            }
            else if (string.Equals(entry.Kind, "Sprite", StringComparison.OrdinalIgnoreCase))
            {
                var sprite = Sprites.FirstOrDefault(s =>
                    s.TextureId == tex.PathId &&
                    string.Equals(s.Name, entry.SpriteName, StringComparison.OrdinalIgnoreCase));
                if (sprite == null)
                {
                    messages.Add($"SKIP Sprite '{entry.SpriteName}' on '{tex.Name}': not found in bundle");
                    skipped++;
                    continue;
                }

                QueueSpriteEdit(sprite.PathId, loaded, entry.AutoFit, entry.AutoFixMask);
                messages.Add($"APPLIED Sprite '{sprite.Name}' on '{tex.Name}' (PathID {sprite.PathId})");
                applied++;
            }
        }

        return new PatchImportResult(applied, skipped, messages);
    }

    private TextureEntry? FindTextureBySignature(string name, int width, int height)
    {
        var exact = Textures.FirstOrDefault(t =>
            string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase) &&
            t.Width == width &&
            t.Height == height);
        if (exact != null) return exact;

        return Textures.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
    }

    private void RemoveRecordedEdits(Predicate<RecordedEdit> predicate)
    {
        for (int i = _recordedEdits.Count - 1; i >= 0; i--)
        {
            if (predicate(_recordedEdits[i]))
            {
                _recordedEdits[i].SourceImage.Dispose();
                _recordedEdits.RemoveAt(i);
            }
        }
    }

    public PatchReport SaveAllPending(IProgress<string>? progress = null)
    {
        var items = new List<SpritePatchItem>();
        int texturesSaved = 0;

        foreach (var (texId, bmp) in _pendingTextures)
        {
            if (!_textureInfos.TryGetValue(texId, out var info))
                continue;

            progress?.Report($"Encoding Texture2D {texId}...");
            var baseField = _manager.GetBaseField(_assets, info);
            var texFile = TextureFile.ReadTextureFile(baseField);

            using var pngStream = new MemoryStream();
            bmp.Save(pngStream, ImageFormat.Png);
            pngStream.Position = 0;

            try
            {
                texFile.EncodeTextureImage(pngStream, 100);
            }
            catch
            {
                pngStream.Position = 0;
                texFile.m_TextureFormat = (int)TextureFormat.DXT5;
                try
                {
                    texFile.EncodeTextureImage(pngStream, 100);
                }
                catch
                {
                    pngStream.Position = 0;
                    texFile.m_TextureFormat = (int)TextureFormat.RGBA32;
                    texFile.EncodeTextureImage(pngStream, 100);
                }
            }

            texFile.m_MipCount = 1;
            texFile.WriteTo(baseField);
            if (!baseField["m_MipsStripped"].IsDummy)
                baseField["m_MipsStripped"].AsInt = 0;
            info.SetNewData(baseField);
            texturesSaved++;
        }

        int ok = 0;
        int fail = 0;
        foreach (var id in _pendingSpriteFixes)
        {
            if (!_spriteInfos.TryGetValue(id, out var info))
                continue;

            try
            {
                var sprite = _manager.GetBaseField(_assets, info);
                var name = sprite["m_Name"].AsString;
                var rd = sprite["m_RD"];
                var texId = rd["texture"]["m_PathID"].AsLong;
                var texName = Textures.FirstOrDefault(t => t.PathId == texId)?.Name ?? texId.ToString();
                var oldVerts = rd["m_VertexData"]["m_VertexCount"].AsUInt;
                var oldIndices = rd["m_IndexBuffer"]["Array"].AsByteArray.Length / 2;

                SpriteMeshFixer.Fix(sprite);
                info.SetNewData(sprite);
                items.Add(new SpritePatchItem(id, name, texName, true, $"{oldVerts}v/{oldIndices}i -> 4v/6i"));
                ok++;
            }
            catch (Exception e)
            {
                items.Add(new SpritePatchItem(id, $"PathID {id}", "", false, e.Message));
                fail++;
            }
        }

        string? backupPath = null;
        if (texturesSaved > 0 || ok > 0)
            backupPath = WriteAndPackBundle(progress);

        return new PatchReport(texturesSaved, ok, fail, backupPath, items);
    }

    private string WriteAndPackBundle(IProgress<string>? progress)
    {
        progress?.Report("Writing and LZ4-compressing bundle...");
        var index = _bundle.file.GetFileIndex(AssetsName);
        if (index < 0)
            throw new InvalidOperationException($"Assets file '{AssetsName}' index not found in bundle.");

        _bundle.file.BlockAndDirInfo.DirectoryInfos[index].SetNewData(_assets.file);
        var unpackedPath = BundlePath + ".unpacked";
        var tempPath = BundlePath + ".new";
        var backupPath = BundlePath + $".{DateTime.Now:yyyyMMdd-HHmmss}.bak";

        try
        {
            using (var writer = new AssetsFileWriter(unpackedPath))
                _bundle.file.Write(writer);

            _manager.UnloadAll();

            var packed = new AssetBundleFile();
            using (var reader = new AssetsFileReader(unpackedPath))
            {
                packed.Read(reader);
                using var packedWriter = new AssetsFileWriter(tempPath);
                packed.Pack(packedWriter, AssetBundleCompressionType.LZ4, false, null);
            }
            packed.Close();

            File.Replace(tempPath, BundlePath, backupPath);
            ClearPending();
            return backupPath;
        }
        finally
        {
            if (File.Exists(unpackedPath))
                File.Delete(unpackedPath);
        }
    }

    public PatchReport PatchSprites(IEnumerable<long> pathIds, bool dryRun, IProgress<string>? progress = null)
    {
        var items = new List<SpritePatchItem>();
        int ok = 0;
        int fail = 0;

        foreach (var id in pathIds.Distinct())
        {
            if (!_spriteInfos.TryGetValue(id, out var info))
            {
                items.Add(new SpritePatchItem(id, "<not found>", "", false, "Not a sprite in this bundle"));
                fail++;
                continue;
            }

            try
            {
                var sprite = _manager.GetBaseField(_assets, info);
                var name = sprite["m_Name"].AsString;
                var rd = sprite["m_RD"];
                var texId = rd["texture"]["m_PathID"].AsLong;
                var texName = Textures.FirstOrDefault(t => t.PathId == texId)?.Name ?? texId.ToString();
                var oldVerts = rd["m_VertexData"]["m_VertexCount"].AsUInt;
                var oldIndices = rd["m_IndexBuffer"]["Array"].AsByteArray.Length / 2;
                var physicsCount = sprite["m_PhysicsShape"]["Array"].Children.Count;

                SpriteMeshFixer.Fix(sprite);
                if (!dryRun)
                    info.SetNewData(sprite);

                var note = physicsCount > 0 ? $" [note: m_PhysicsShape has {physicsCount} entries]" : "";
                items.Add(new SpritePatchItem(id, name, texName, true, $"{oldVerts}v/{oldIndices}i -> 4v/6i{note}"));
                ok++;
            }
            catch (Exception e)
            {
                items.Add(new SpritePatchItem(id, $"PathID {id}", "", false, e.Message));
                fail++;
            }
        }

        string? backupPath = null;
        if (!dryRun && ok > 0)
            backupPath = WriteAndPackBundle(progress);

        return new PatchReport(0, ok, fail, backupPath, items);
    }

    private void ClearPending()
    {
        foreach (var bmp in _pendingTextures.Values)
            bmp.Dispose();
        _pendingTextures.Clear();
        _pendingSpriteFixes.Clear();
        foreach (var edit in _recordedEdits)
            edit.SourceImage.Dispose();
        _recordedEdits.Clear();
    }

    public void Dispose()
    {
        ClearPending();
        _manager.UnloadAll();
    }

    public static string Diagnose(string bundlePath, long texId, long spriteId)
    {
        var sb = new System.Text.StringBuilder();
        var manager = new AssetsManager();
        var bundle = manager.LoadBundleFile(bundlePath, true);
        var assets = manager.LoadAssetsFileFromBundle(bundle, "resources.assets", false);
        if (!assets.file.Metadata.TypeTreeEnabled)
            LoadClassPackage(manager, assets.file.Metadata.UnityVersion);

        var tInfo = assets.file.GetAssetInfo(texId);
        if (tInfo != null)
        {
            var tf = manager.GetBaseField(assets, tInfo);
            var sd = tf["m_StreamData"];
            sb.AppendLine($"Texture2D {texId}: name={tf["m_Name"].AsString}, {tf["m_Width"].AsInt}x{tf["m_Height"].AsInt}");
            sb.AppendLine($"  m_TextureFormat={tf["m_TextureFormat"].AsInt} ({(TextureFormat)tf["m_TextureFormat"].AsInt})");
            sb.AppendLine($"  m_MipCount={tf["m_MipCount"].AsInt}, m_CompleteImageSize={tf["m_CompleteImageSize"].AsUInt}");
            var imgBytes = tf["image data"].AsByteArray;
            var nonZero = imgBytes.Count(b => b != 0);
            sb.AppendLine($"  image data len={imgBytes.Length}, nonZero={nonZero}");
            sb.AppendLine($"  m_StreamData: offset={sd["offset"].AsULong}, size={sd["size"].AsUInt}, path='{sd["path"].AsString}'");
        }

        var sInfo = assets.file.GetAssetInfo(spriteId);
        if (sInfo != null)
        {
            var sf = manager.GetBaseField(assets, sInfo);
            var rd = sf["m_RD"];
            var vd = rd["m_VertexData"];
            var sub = rd["m_SubMeshes"]["Array"][0];
            var vBytes = vd["m_DataSize"].AsByteArray;
            var floats = new float[12];
            Buffer.BlockCopy(vBytes, 0, floats, 0, 48);
            sb.AppendLine($"Sprite {spriteId}: name={sf["m_Name"].AsString}");
            sb.AppendLine($"  texture=({rd["texture"]["m_FileID"].AsInt}, {rd["texture"]["m_PathID"].AsLong})");
            sb.AppendLine($"  m_VertexCount={vd["m_VertexCount"].AsUInt}, m_DataSize len={vBytes.Length}");
            sb.AppendLine($"  verts: ({floats[0]:0.###},{floats[1]:0.###}), ({floats[3]:0.###},{floats[4]:0.###}), ({floats[6]:0.###},{floats[7]:0.###}), ({floats[9]:0.###},{floats[10]:0.###})");
            sb.AppendLine($"  m_IndexBuffer len={rd["m_IndexBuffer"]["Array"].AsByteArray.Length}");
            sb.AppendLine($"  submesh: firstByte={sub["firstByte"].AsUInt}, indexCount={sub["indexCount"].AsUInt}, vertexCount={sub["vertexCount"].AsUInt}, topology={sub["topology"].AsInt}");
            sb.AppendLine($"  settingsRaw={rd["settingsRaw"].AsUInt}");
        }

        manager.UnloadAll();
        return sb.ToString();
    }
}

public static class SpriteMeshFixer
{
    public static void Fix(AssetTypeValueField sprite)
    {
        var rd = sprite["m_RD"];
        var channels = rd["m_VertexData"]["m_Channels"]["Array"].Children;
        if (channels.Count(c => c["dimension"].AsInt > 0) != 2)
            throw new Exception("unexpected vertex layout (expected 2 active channels)");
        if (channels.Count <= 4 || channels[0]["dimension"].AsInt != 3 || channels[0]["format"].AsInt != 0
            || channels[4]["dimension"].AsInt != 2 || channels[4]["format"].AsInt != 0)
            throw new Exception("unexpected channel format (expected float3 pos at ch0 and float2 UV at ch4)");

        var subMeshes = rd["m_SubMeshes"]["Array"].Children;
        if (subMeshes.Count == 0)
            throw new Exception("no submeshes found");

        var r = rd["textureRect"];
        var t = rd["uvTransform"];
        float sx = t["x"].AsFloat, ox = t["y"].AsFloat, sy = t["z"].AsFloat, oy = t["w"].AsFloat;
        if (sx == 0f || sy == 0f)
            throw new Exception("invalid uvTransform scale (zero)");

        float x0 = (r["x"].AsFloat - ox) / sx, x1 = (r["x"].AsFloat + r["width"].AsFloat - ox) / sx;
        float y0 = (r["y"].AsFloat - oy) / sy, y1 = (r["y"].AsFloat + r["height"].AsFloat - oy) / sy;
        (float x, float y)[] corners = { (x0, y1), (x1, y1), (x0, y0), (x1, y0) };

        using var vertices = new MemoryStream(80);
        using (var v = new BinaryWriter(vertices))
        {
            foreach (var (x, y) in corners)
            {
                v.Write(x);
                v.Write(y);
                v.Write(0f);
            }
            v.Write(new byte[32]); // UVs are all zero in the original dump
        }

        var indices = new ushort[] { 0, 1, 2, 2, 1, 3 }.SelectMany(BitConverter.GetBytes).ToArray();

        rd["m_VertexData"]["m_VertexCount"].AsUInt = 4;
        rd["m_VertexData"]["m_DataSize"].AsByteArray = vertices.ToArray();
        SetBytes(rd["m_IndexBuffer"]["Array"], indices);

        var sub = subMeshes[0];
        sub["firstByte"].AsUInt = 0;
        sub["indexCount"].AsUInt = 6;
        sub["topology"].AsInt = 0;
        sub["baseVertex"].AsUInt = 0;
        sub["firstVertex"].AsUInt = 0;
        sub["vertexCount"].AsUInt = 4;
    }

    private static void SetBytes(AssetTypeValueField array, byte[] bytes)
    {
        if (array.TemplateField.ValueType == AssetValueType.ByteArray)
        {
            array.AsByteArray = bytes;
            return;
        }
        array.Children = bytes.Select(b =>
        {
            var item = ValueBuilder.DefaultValueFieldFromArrayTemplate(array);
            item.AsByte = b;
            return item;
        }).ToList();
    }
}

public sealed class TargetRule
{
    public long? PathId { get; init; }
    private Regex? TextureRegex { get; init; }
    private Regex? SpriteRegex { get; init; }

    public static TargetRule Parse(string raw)
    {
        if (long.TryParse(raw, out var id))
            return new TargetRule { PathId = id };

        var colon = raw.IndexOf(':');
        if (colon >= 0)
        {
            var texPart = raw[..colon].Trim();
            var sprPart = raw[(colon + 1)..].Trim();
            return new TargetRule
            {
                TextureRegex = WildcardToRegex(string.IsNullOrEmpty(texPart) ? "*" : texPart),
                SpriteRegex = WildcardToRegex(string.IsNullOrEmpty(sprPart) ? "*" : sprPart),
            };
        }

        return new TargetRule
        {
            TextureRegex = WildcardToRegex(raw.Trim()),
            SpriteRegex = null,
        };
    }

    public static List<TargetRule> ParseFile(string path)
    {
        var rules = new List<TargetRule>();
        foreach (var rawLine in File.ReadLines(path))
        {
            var line = rawLine;
            var hashIdx = line.IndexOf('#');
            if (hashIdx >= 0) line = line[..hashIdx];
            var slashIdx = line.IndexOf("//", StringComparison.Ordinal);
            if (slashIdx >= 0) line = line[..slashIdx];

            line = line.Trim();
            if (line.Length == 0) continue;

            if (line.All(c => char.IsDigit(c) || char.IsWhiteSpace(c) || c == ',' || c == ';'))
            {
                foreach (var token in line.Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                    rules.Add(Parse(token));
            }
            else
            {
                rules.Add(Parse(line));
            }
        }
        return rules;
    }

    public bool Matches(SpriteEntry sprite)
    {
        if (PathId.HasValue)
            return sprite.PathId == PathId.Value;
        if (TextureRegex == null || !TextureRegex.IsMatch(sprite.TextureName))
            return false;
        return SpriteRegex == null || SpriteRegex.IsMatch(sprite.Name);
    }

    private static Regex WildcardToRegex(string pattern)
    {
        var escaped = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
        return new Regex(escaped, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
