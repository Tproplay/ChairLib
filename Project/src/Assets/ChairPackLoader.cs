using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using ChairLib.Models;
using ChairLib.Platform;
using UnityEngine;

namespace ChairLib.Assets;

/// <summary>
/// Discovers and loads DLL-free skin packs packaged as <c>.chair</c> archives
/// (standard ZIP files containing a <c>manifest.json</c> and PNG/AssetBundle assets).
/// Supports recursive scanning under <c>ChairLib/Skins/</c> and both single-skin
/// and multi-skin manifests.
/// </summary>
public static class ChairPackLoader
{
    public const string FileExtension = ".chair";
    public const string ManifestFileName = "manifest.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Loaded AssetBundles cached by normalized file path to avoid Unity double-load errors.</summary>
    private static readonly Dictionary<string, AssetBundle> LoadedBundles = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Recursively scans <paramref name="skinsDirectory"/> for <c>*.chair</c> archives,
    /// extracts them to <paramref name="cacheDirectory"/> (reusing unchanged archives),
    /// and registers all valid skin definitions with <see cref="Core.Skins"/>.
    /// </summary>
    /// <returns>Number of skins successfully registered.</returns>
    public static int LoadAll(string skinsDirectory, string cacheDirectory)
    {
        Directory.CreateDirectory(skinsDirectory);
        Directory.CreateDirectory(cacheDirectory);

        string[] archives;
        try
        {
            archives = Directory.GetFiles(skinsDirectory, "*" + FileExtension, SearchOption.AllDirectories);
        }
        catch (Exception ex)
        {
            ChairLog.Error($"Failed to scan skins directory '{skinsDirectory}': {ex.Message}");
            return 0;
        }

        if (archives.Length == 0)
            return 0;

        Array.Sort(archives, StringComparer.OrdinalIgnoreCase);

        var activeCacheFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int totalRegistered = 0;

        foreach (string archivePath in archives)
        {
            try
            {
                string cacheFolder = ComputeCacheFolder(archivePath, cacheDirectory);
                activeCacheFolders.Add(Path.GetFullPath(cacheFolder));

                totalRegistered += LoadArchive(archivePath, cacheFolder);
            }
            catch (Exception ex)
            {
                ChairLog.Error($"Failed to load skin pack '{Path.GetFileName(archivePath)}': {ex.Message}");
            }
        }

        CleanupStaleCache(cacheDirectory, activeCacheFolders);

        if (totalRegistered > 0)
            ChairLog.Info($"Loaded {totalRegistered} skin(s) from {archives.Length} {FileExtension} pack(s).");

        return totalRegistered;
    }

    private static int LoadArchive(string archivePath, string cacheFolder)
    {
        string packLabel = Path.GetFileName(archivePath);
        EnsureExtracted(archivePath, cacheFolder);

        string manifestPath = Path.Combine(cacheFolder, ManifestFileName);
        if (!File.Exists(manifestPath))
        {
            ChairLog.Warn($"Skipping '{packLabel}': missing root '{ManifestFileName}'.");
            return 0;
        }

        ChairManifest? manifest;
        try
        {
            string json = File.ReadAllText(manifestPath);
            manifest = JsonSerializer.Deserialize<ChairManifest>(json, JsonOptions);
        }
        catch (Exception ex)
        {
            ChairLog.Error($"Skipping '{packLabel}': invalid '{ManifestFileName}' ({ex.Message}).");
            return 0;
        }

        if (manifest is null)
        {
            ChairLog.Warn($"Skipping '{packLabel}': '{ManifestFileName}' parsed to null.");
            return 0;
        }

        List<ChairSkinEntry> entries = ResolveEntries(manifest);
        if (entries.Count == 0)
        {
            ChairLog.Warn($"Skipping '{packLabel}': no skins declared in '{ManifestFileName}'.");
            return 0;
        }

        string defaultAuthor = string.IsNullOrWhiteSpace(manifest.Author) ? "Unknown" : manifest.Author;
        string defaultVersion = string.IsNullOrWhiteSpace(manifest.Version) ? "1.0.0" : manifest.Version;
        var packTextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        int registered = 0;

        for (int i = 0; i < entries.Count; i++)
        {
            ChairSkinEntry entry = entries[i];
            try
            {
                if (RegisterEntry(entry, cacheFolder, packLabel, defaultAuthor, defaultVersion, packTextureCache))
                    registered++;
            }
            catch (Exception ex)
            {
                ChairLog.Error($"Failed to register skin '{entry.Key ?? $"#{i}"}' from '{packLabel}': {ex.Message}");
            }
        }

        return registered;
    }

    private static List<ChairSkinEntry> ResolveEntries(ChairManifest manifest)
    {
        if (manifest.Skins is { Count: > 0 })
            return manifest.Skins;

        // Allow convenient single-skin manifest directly at root.
        if (!string.IsNullOrWhiteSpace(manifest.Key))
        {
            return new List<ChairSkinEntry>
            {
                new()
                {
                    Key = manifest.Key,
                    Plant = manifest.Plant,
                    PlantId = manifest.PlantId,
                    DisplayName = manifest.DisplayName,
                    Author = manifest.Author,
                    Version = manifest.Version,
                    Mode = manifest.Mode,
                    Sprites = manifest.Sprites,
                    Atlases = manifest.Atlases,
                    Bundle = manifest.Bundle,
                    Prefab = manifest.Prefab,
                    Preview = manifest.Preview,
                    Bullets = manifest.Bullets,
                },
            };
        }

        return new List<ChairSkinEntry>();
    }

    private static bool RegisterEntry(
        ChairSkinEntry entry,
        string packRoot,
        string packLabel,
        string defaultAuthor,
        string defaultVersion,
        Dictionary<string, Texture2D> packTextureCache)
    {
        if (string.IsNullOrWhiteSpace(entry.Key))
        {
            ChairLog.Warn($"Skipping skin entry in '{packLabel}': missing 'key'.");
            return false;
        }

        string key = entry.Key.Trim();
        if (Core.Skins.TryGet(key, out _))
        {
            ChairLog.Warn($"Skipping duplicate skin key '{key}' in '{packLabel}'.");
            return false;
        }

        // Resolve target plant: numeric plantId, PlantType enum name, or ChairLib plant key.
        int? targetPlantId = entry.PlantId;
        string? targetPlantKey = null;

        if (!targetPlantId.HasValue && !string.IsNullOrWhiteSpace(entry.Plant))
        {
            string plantRef = entry.Plant.Trim();
            if (int.TryParse(plantRef, out int numericId))
                targetPlantId = numericId;
            else if (Enum.TryParse<PlantType>(plantRef, ignoreCase: true, out var plantEnum))
                targetPlantId = (int)plantEnum;
            else
                targetPlantKey = plantRef;
        }

        if (!targetPlantId.HasValue && string.IsNullOrWhiteSpace(targetPlantKey))
        {
            ChairLog.Warn($"Skipping skin '{key}' in '{packLabel}': missing valid 'plant' or 'plantId'.");
            return false;
        }

        string displayName = string.IsNullOrWhiteSpace(entry.DisplayName) ? key : entry.DisplayName.Trim();
        string author = string.IsNullOrWhiteSpace(entry.Author) ? defaultAuthor : entry.Author.Trim();
        string version = string.IsNullOrWhiteSpace(entry.Version) ? defaultVersion : entry.Version.Trim();

        bool isAtlasMode =
            string.Equals(entry.Mode, "atlas_swap", StringComparison.OrdinalIgnoreCase) ||
            (entry.Atlases is { Count: > 0 } && string.IsNullOrWhiteSpace(entry.Bundle));

        bool isBundleMode =
            string.Equals(entry.Mode, "asset_bundle", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(entry.Mode, "prefab", StringComparison.OrdinalIgnoreCase) ||
            (!isAtlasMode && !string.IsNullOrWhiteSpace(entry.Bundle) && (entry.Sprites is null || entry.Sprites.Count == 0));

        PlantSkinDefinition definition;
        if (isAtlasMode)
        {
            if (entry.Atlases is null || entry.Atlases.Count == 0)
            {
                ChairLog.Warn($"Skipping skin '{key}' in '{packLabel}': atlas_swap mode requires non-empty 'atlases'.");
                return false;
            }

            var resolvedAtlases = new List<AtlasReplacementEntry>(entry.Atlases.Count);
            foreach (ChairAtlasEntry atlas in entry.Atlases)
            {
                if (string.IsNullOrWhiteSpace(atlas.TextureName) || string.IsNullOrWhiteSpace(atlas.Png))
                    continue;

                string? pngPath = ResolveSafePath(packRoot, atlas.Png);
                if (pngPath is null || !File.Exists(pngPath))
                {
                    ChairLog.Warn($"Skin '{key}' in '{packLabel}': atlas PNG '{atlas.Png}' not found.");
                    continue;
                }

                resolvedAtlases.Add(new AtlasReplacementEntry(atlas.TextureName, atlas.Width, atlas.Height, pngPath));
            }

            if (resolvedAtlases.Count == 0)
            {
                ChairLog.Warn($"Skipping skin '{key}' in '{packLabel}': none of the atlas PNG files existed.");
                return false;
            }

            var atlasCloner = new AtlasSkinCloner(key, resolvedAtlases, packTextureCache);
            AtlasSkinCloner.RegisterCloner(key, atlasCloner);
            definition = targetPlantId.HasValue
                ? new PlantSkinDefinition(key, targetPlantId.Value, displayName, author, version,
                    prefabBuilder: basePrefab => atlasCloner.BuildClonedVariant(basePrefab, $"{key}_Prefab")!,
                    previewBuilder: basePreview => atlasCloner.BuildClonedVariant(basePreview, $"{key}_Preview")!)
                : new PlantSkinDefinition(key, targetPlantKey!, displayName, author, version,
                    prefabBuilder: basePrefab => atlasCloner.BuildClonedVariant(basePrefab, $"{key}_Prefab")!,
                    previewBuilder: basePreview => atlasCloner.BuildClonedVariant(basePreview, $"{key}_Preview")!);
        }
        else if (isBundleMode)
        {
            if (string.IsNullOrWhiteSpace(entry.Bundle) || string.IsNullOrWhiteSpace(entry.Prefab))
            {
                ChairLog.Warn($"Skipping skin '{key}' in '{packLabel}': asset_bundle mode requires 'bundle' and 'prefab'.");
                return false;
            }

            string? bundlePath = ResolveSafePath(packRoot, entry.Bundle);
            if (bundlePath is null || !File.Exists(bundlePath))
            {
                ChairLog.Warn($"Skipping skin '{key}' in '{packLabel}': bundle '{entry.Bundle}' not found.");
                return false;
            }

            string prefabAsset = entry.Prefab;
            string? previewAsset = entry.Preview;

            Func<GameObject> prefabFactory = () =>
            {
                AssetBundle? bundle = GetOrLoadBundle(bundlePath);
                return bundle is not null ? BundleLoader.LoadPrefab(bundle, prefabAsset)! : null!;
            };

            Func<GameObject>? previewFactory = !string.IsNullOrWhiteSpace(previewAsset)
                ? () =>
                {
                    AssetBundle? bundle = GetOrLoadBundle(bundlePath);
                    return bundle is not null ? BundleLoader.LoadPrefab(bundle, previewAsset)! : null!;
                }
                : null;

            Dictionary<int, Func<GameObject>>? bulletOverrides = BuildBulletOverrides(entry.Bullets, bundlePath);

            definition = targetPlantId.HasValue
                ? new PlantSkinDefinition(key, targetPlantId.Value, displayName, author, version,
                    prefabFactory: prefabFactory, previewFactory: previewFactory, bulletOverrides: bulletOverrides)
                : new PlantSkinDefinition(key, targetPlantKey!, displayName, author, version,
                    prefabFactory: prefabFactory, previewFactory: previewFactory, bulletOverrides: bulletOverrides);
        }
        else
        {
            if (entry.Sprites is null || entry.Sprites.Count == 0)
            {
                ChairLog.Warn($"Skipping skin '{key}' in '{packLabel}': sprite_swap mode requires non-empty 'sprites'.");
                return false;
            }

            var resolvedSprites = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var kv in entry.Sprites)
            {
                if (string.IsNullOrWhiteSpace(kv.Key) || string.IsNullOrWhiteSpace(kv.Value))
                    continue;

                string? imgPath = ResolveSafePath(packRoot, kv.Value);
                if (imgPath is null || !File.Exists(imgPath))
                {
                    ChairLog.Warn($"Skin '{key}' in '{packLabel}': sprite file '{kv.Value}' not found.");
                    continue;
                }

                resolvedSprites[kv.Key] = imgPath;
            }

            if (resolvedSprites.Count == 0)
            {
                ChairLog.Warn($"Skipping skin '{key}' in '{packLabel}': none of the sprite files existed.");
                return false;
            }

            definition = targetPlantId.HasValue
                ? new PlantSkinDefinition(key, targetPlantId.Value, displayName, author, version, spriteOverrides: resolvedSprites)
                : new PlantSkinDefinition(key, targetPlantKey!, displayName, author, version, spriteOverrides: resolvedSprites);
        }

        Core.Skins.Register(definition);
        return true;
    }

    private static Dictionary<int, Func<GameObject>>? BuildBulletOverrides(
        Dictionary<string, string>? rawBullets,
        string bundlePath)
    {
        if (rawBullets is null || rawBullets.Count == 0)
            return null;

        var result = new Dictionary<int, Func<GameObject>>();
        foreach (var kv in rawBullets)
        {
            if (string.IsNullOrWhiteSpace(kv.Key) || string.IsNullOrWhiteSpace(kv.Value))
                continue;

            int bulletId;
            if (int.TryParse(kv.Key, out int parsed))
                bulletId = parsed;
            else if (Enum.TryParse<BulletType>(kv.Key, ignoreCase: true, out var bulletEnum))
                bulletId = (int)bulletEnum;
            else
                continue;

            string assetName = kv.Value;
            result[bulletId] = () =>
            {
                AssetBundle? bundle = GetOrLoadBundle(bundlePath);
                return bundle is not null ? BundleLoader.LoadPrefab(bundle, assetName)! : null!;
            };
        }

        return result.Count > 0 ? result : null;
    }

    private static AssetBundle? GetOrLoadBundle(string bundlePath)
    {
        string fullPath = Path.GetFullPath(bundlePath);
        if (LoadedBundles.TryGetValue(fullPath, out AssetBundle? cached) && cached != null)
            return cached;

        AssetBundle? loaded = BundleLoader.LoadBundle(fullPath);
        if (loaded != null)
            LoadedBundles[fullPath] = loaded;

        return loaded;
    }

    private static string ComputeCacheFolder(string archivePath, string cacheRoot)
    {
        var info = new FileInfo(archivePath);
        string signature = $"{Path.GetFullPath(archivePath).ToLowerInvariant()}|{info.Length}|{info.LastWriteTimeUtc.Ticks}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(signature));
        string shortHash = Convert.ToHexString(hash).Substring(0, 12).ToLowerInvariant();
        string safeBase = Path.GetFileNameWithoutExtension(archivePath);
        foreach (char c in Path.GetInvalidFileNameChars())
            safeBase = safeBase.Replace(c, '_');

        return Path.Combine(cacheRoot, $"{safeBase}_{shortHash}");
    }

    private static void EnsureExtracted(string archivePath, string cacheFolder)
    {
        string markerPath = Path.Combine(cacheFolder, ".extracted");
        if (File.Exists(markerPath))
            return;

        if (Directory.Exists(cacheFolder))
            Directory.Delete(cacheFolder, recursive: true);

        Directory.CreateDirectory(cacheFolder);
        string fullRoot = Path.GetFullPath(cacheFolder);
        if (!fullRoot.EndsWith(Path.DirectorySeparatorChar))
            fullRoot += Path.DirectorySeparatorChar;

        using ZipArchive archive = ZipFile.OpenRead(archivePath);
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
                continue; // Directory entry

            string normalized = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            string destPath = Path.GetFullPath(Path.Combine(cacheFolder, normalized));

            // Guard against Zip Slip (path traversal outside cacheFolder).
            if (!destPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            {
                ChairLog.Warn($"Blocked unsafe zip entry '{entry.FullName}' in '{Path.GetFileName(archivePath)}'.");
                continue;
            }

            string? destDir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(destDir))
                Directory.CreateDirectory(destDir);

            entry.ExtractToFile(destPath, overwrite: true);
        }

        File.WriteAllText(markerPath, "ok");
    }

    private static string? ResolveSafePath(string rootDir, string relativePath)
    {
        string normalized = relativePath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(normalized))
            return null;

        string fullRoot = Path.GetFullPath(rootDir);
        if (!fullRoot.EndsWith(Path.DirectorySeparatorChar))
            fullRoot += Path.DirectorySeparatorChar;

        string fullTarget = Path.GetFullPath(Path.Combine(rootDir, normalized));
        return fullTarget.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) ? fullTarget : null;
    }

    private static void CleanupStaleCache(string cacheRoot, HashSet<string> activeFolders)
    {
        try
        {
            foreach (string dir in Directory.GetDirectories(cacheRoot))
            {
                string fullDir = Path.GetFullPath(dir);
                if (!activeFolders.Contains(fullDir))
                {
                    try
                    {
                        Directory.Delete(fullDir, recursive: true);
                    }
                    catch
                    {
                        // Non-fatal: e.g. file locked by another process.
                    }
                }
            }
        }
        catch
        {
            // Non-fatal cleanup.
        }
    }

    private sealed class ChairManifest
    {
        [JsonPropertyName("author")] public string? Author { get; set; }
        [JsonPropertyName("version")] public string? Version { get; set; }
        [JsonPropertyName("skins")] public List<ChairSkinEntry>? Skins { get; set; }

        // Optional root-level single-skin fields
        [JsonPropertyName("key")] public string? Key { get; set; }
        [JsonPropertyName("plant")] public string? Plant { get; set; }
        [JsonPropertyName("plantId")] public int? PlantId { get; set; }
        [JsonPropertyName("displayName")] public string? DisplayName { get; set; }
        [JsonPropertyName("mode")] public string? Mode { get; set; }
        [JsonPropertyName("sprites")] public Dictionary<string, string>? Sprites { get; set; }
        [JsonPropertyName("atlases")] public List<ChairAtlasEntry>? Atlases { get; set; }
        [JsonPropertyName("bundle")] public string? Bundle { get; set; }
        [JsonPropertyName("prefab")] public string? Prefab { get; set; }
        [JsonPropertyName("preview")] public string? Preview { get; set; }
        [JsonPropertyName("bullets")] public Dictionary<string, string>? Bullets { get; set; }
    }

    private sealed class ChairSkinEntry
    {
        [JsonPropertyName("key")] public string? Key { get; set; }
        [JsonPropertyName("plant")] public string? Plant { get; set; }
        [JsonPropertyName("plantId")] public int? PlantId { get; set; }
        [JsonPropertyName("displayName")] public string? DisplayName { get; set; }
        [JsonPropertyName("author")] public string? Author { get; set; }
        [JsonPropertyName("version")] public string? Version { get; set; }
        [JsonPropertyName("mode")] public string? Mode { get; set; }
        [JsonPropertyName("sprites")] public Dictionary<string, string>? Sprites { get; set; }
        [JsonPropertyName("atlases")] public List<ChairAtlasEntry>? Atlases { get; set; }
        [JsonPropertyName("bundle")] public string? Bundle { get; set; }
        [JsonPropertyName("prefab")] public string? Prefab { get; set; }
        [JsonPropertyName("preview")] public string? Preview { get; set; }
        [JsonPropertyName("bullets")] public Dictionary<string, string>? Bullets { get; set; }
    }

    private sealed class ChairAtlasEntry
    {
        [JsonPropertyName("textureName")] public string? TextureName { get; set; }
        [JsonPropertyName("width")] public int Width { get; set; }
        [JsonPropertyName("height")] public int Height { get; set; }
        [JsonPropertyName("png")] public string? Png { get; set; }
    }
}
