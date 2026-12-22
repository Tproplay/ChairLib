using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace UnitySpriteReplacer;

public sealed class ChairPackManifest
{
    [JsonPropertyName("author")]
    public string Author { get; set; } = "Unknown";

    [JsonPropertyName("version")]
    public string Version { get; set; } = "1.0.0";

    [JsonPropertyName("skins")]
    public List<ChairSkinManifestEntry> Skins { get; set; } = new();
}

public sealed class ChairSkinManifestEntry
{
    [JsonPropertyName("key")]
    public string Key { get; set; } = "";

    [JsonPropertyName("plant")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Plant { get; set; }

    [JsonPropertyName("plantId")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PlantId { get; set; }

    [JsonPropertyName("displayName")]
    public string DisplayName { get; set; } = "";

    [JsonPropertyName("mode")]
    public string Mode { get; set; } = "atlas_swap";

    [JsonPropertyName("atlases")]
    public List<ChairAtlasManifestEntry> Atlases { get; set; } = new();
}

public sealed class ChairAtlasManifestEntry
{
    [JsonPropertyName("textureName")]
    public string TextureName { get; set; } = "";

    [JsonPropertyName("width")]
    public int Width { get; set; }

    [JsonPropertyName("height")]
    public int Height { get; set; }

    [JsonPropertyName("png")]
    public string Png { get; set; } = "";
}

public sealed class ChairSkinDraft
{
    public string Key { get; set; } = "";
    public string Plant { get; set; } = "";
    public int? PlantId { get; set; }
    public string DisplayName { get; set; } = "";
    public List<TextureEntry> Textures { get; init; } = new();

    public string AtlasesSummary =>
        Textures.Count == 1
            ? $"{Textures[0].Width}x{Textures[0].Height}"
            : $"{Textures.Count} ({string.Join(", ", Textures.Select(t => $"{t.Width}x{t.Height}"))})";
}

public static class ChairExportService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static List<ChairSkinDraft> BuildDrafts(
        IReadOnlyList<TextureEntry> pendingTextures,
        string author,
        string packId)
    {
        string authorSlug = Slugify(string.IsNullOrWhiteSpace(author) ? "author" : author);
        string packSlug = Slugify(string.IsNullOrWhiteSpace(packId) ? "pack" : packId);

        return pendingTextures
            .GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                string texName = g.First().Name;
                string slug = Slugify(texName);
                return new ChairSkinDraft
                {
                    Key = $"{authorSlug}.{packSlug}.{slug}",
                    Plant = texName,
                    PlantId = null,
                    DisplayName = $"{Humanize(texName)}",
                    Textures = g.OrderByDescending(t => t.Width * t.Height).ToList(),
                };
            })
            .ToList();
    }

    public static string BuildKey(string author, string packId, string plantOrName) =>
        $"{Slugify(string.IsNullOrWhiteSpace(author) ? "author" : author)}.{Slugify(string.IsNullOrWhiteSpace(packId) ? "pack" : packId)}.{Slugify(plantOrName)}";

    public static int ExportChairPack(
        string chairPath,
        BundleSession session,
        string author,
        string version,
        IReadOnlyList<ChairSkinDraft> skins)
    {
        if (skins.Count == 0)
            throw new InvalidOperationException("No skins selected to export.");

        var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var skin in skins)
        {
            string key = skin.Key.Trim();
            if (string.IsNullOrWhiteSpace(key))
                throw new InvalidOperationException("Every skin must have a non-empty 'key'.");
            if (!seenKeys.Add(key))
                throw new InvalidOperationException($"Duplicate skin key '{key}'. Each skin needs a unique key.");
            if (string.IsNullOrWhiteSpace(skin.Plant) && !skin.PlantId.HasValue)
                throw new InvalidOperationException($"Skin '{key}' must specify a Plant name or Plant ID.");
        }

        string tempPath = chairPath + ".tmp";
        if (File.Exists(tempPath))
            File.Delete(tempPath);

        try
        {
            var manifest = new ChairPackManifest
            {
                Author = string.IsNullOrWhiteSpace(author) ? "Unknown" : author.Trim(),
                Version = string.IsNullOrWhiteSpace(version) ? "1.0.0" : version.Trim(),
            };

            var writtenByTexId = new Dictionary<long, string>();
            int imageIndex = 1;
            int atlasCount = 0;

            using (var archive = ZipFile.Open(tempPath, ZipArchiveMode.Create))
            {
                foreach (var skin in skins)
                {
                    var entry = new ChairSkinManifestEntry
                    {
                        Key = skin.Key.Trim(),
                        Plant = string.IsNullOrWhiteSpace(skin.Plant) ? null : skin.Plant.Trim(),
                        PlantId = skin.PlantId,
                        DisplayName = string.IsNullOrWhiteSpace(skin.DisplayName) ? skin.Key.Trim() : skin.DisplayName.Trim(),
                        Mode = "atlas_swap",
                    };

                    foreach (var tex in skin.Textures)
                    {
                        if (!writtenByTexId.TryGetValue(tex.PathId, out var zipPngPath))
                        {
                            using var bmp = session.GetPendingTextureBitmapCopy(tex.PathId)
                                ?? throw new InvalidOperationException($"Pending texture '{tex.Name}' (PathID {tex.PathId}) is missing.");

                            string safeFile = SanitizeFileName($"{imageIndex:000}_{tex.Name}.png");
                            zipPngPath = $"images/{safeFile}";
                            imageIndex++;

                            var pngEntry = archive.CreateEntry(zipPngPath, CompressionLevel.Optimal);
                            using var stream = pngEntry.Open();
                            bmp.Save(stream, ImageFormat.Png);

                            writtenByTexId[tex.PathId] = zipPngPath;
                        }

                        entry.Atlases.Add(new ChairAtlasManifestEntry
                        {
                            TextureName = tex.Name,
                            Width = tex.Width,
                            Height = tex.Height,
                            Png = zipPngPath,
                        });
                        atlasCount++;
                    }

                    manifest.Skins.Add(entry);
                }

                var manifestEntry = archive.CreateEntry("manifest.json", CompressionLevel.Optimal);
                using var ms = manifestEntry.Open();
                JsonSerializer.Serialize(ms, manifest, JsonOptions);
            }

            File.Move(tempPath, chairPath, overwrite: true);
            return atlasCount;
        }
        catch
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
            throw;
        }
    }

    private static string Slugify(string value)
    {
        var lower = value.Trim().ToLowerInvariant();
        var slug = Regex.Replace(lower, @"[^a-z0-9]+", "_").Trim('_');
        return string.IsNullOrEmpty(slug) ? "skin" : slug;
    }

    private static string Humanize(string value)
    {
        var spaced = Regex.Replace(value, @"([a-z])([A-Z])", "$1 $2");
        return spaced.Replace('_', ' ').Trim();
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
    }
}
