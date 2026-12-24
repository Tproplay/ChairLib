using System;
using System.Collections.Generic;
using System.IO;
using ChairLib.Platform;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChairLib.Assets;

/// <summary>
/// Resolved entry for an <c>atlas_swap</c> Texture2D replacement rule.
/// </summary>
public readonly struct AtlasReplacementEntry
{
    public string TextureName { get; }
    public int Width { get; }
    public int Height { get; }
    public string PngPath { get; }

    public AtlasReplacementEntry(string textureName, int width, int height, string pngPath)
    {
        TextureName = textureName;
        Width = width;
        Height = height;
        PngPath = pngPath;
    }
}

/// <summary>
/// Clones vanilla plant prefabs/previews and swaps matching <see cref="Texture2D"/> sprite atlases
/// by re-slicing <see cref="Sprite"/> objects against newly loaded PNG textures.
/// Vanilla <see cref="Texture2D"/> and <see cref="Sprite"/> assets are never modified.
/// </summary>
public sealed class AtlasSkinCloner
{
    private readonly Dictionary<(string Name, int Width, int Height), string> _exact = new();
    private readonly Dictionary<(string Name, int Width, int Height), string> _exactIgnoreCase = new();
    private readonly Dictionary<string, string?> _singleNameFallback = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Texture2D> _textureCache;
    private readonly Dictionary<int, Sprite> _spriteCache = new();
    private readonly HashSet<int> _createdSpriteIds = new();
    private readonly HashSet<int> _noMatchSpriteIds = new();
    private readonly string _skinKey;
    private bool? _hasAnyTextureInMemory;

    private static readonly Dictionary<string, AtlasSkinCloner> ClonersBySkinKey = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<int, AtlasSkinCloner> ActiveClonersByPlantId = new();
    private static readonly List<TrackedPlantInstance> ActiveInstances = new();
    private static readonly HashSet<int> TrackedInstanceIds = new();

    private readonly struct TrackedPlantInstance
    {
        public readonly Plant Plant;
        public readonly int InstanceId;
        public readonly SpriteRenderer[] Renderers;
        public readonly int[] LastSeenSpriteIds;
        public readonly AtlasSkinCloner Cloner;

        public TrackedPlantInstance(Plant plant, int instanceId, SpriteRenderer[] renderers, AtlasSkinCloner cloner)
        {
            Plant = plant;
            InstanceId = instanceId;
            Renderers = renderers;
            LastSeenSpriteIds = new int[renderers.Length];
            Cloner = cloner;
        }
    }

    public static void RegisterCloner(string skinKey, AtlasSkinCloner cloner)
    {
        if (string.IsNullOrWhiteSpace(skinKey) || cloner is null)
            return;

        ClonersBySkinKey[skinKey.Trim()] = cloner;
    }

    public static void SetActivePlantSkin(int plantId, string? skinKey)
    {
        if (!string.IsNullOrWhiteSpace(skinKey) && ClonersBySkinKey.TryGetValue(skinKey.Trim(), out AtlasSkinCloner? cloner))
            ActiveClonersByPlantId[plantId] = cloner;
        else
            ActiveClonersByPlantId.Remove(plantId);
    }

    public static void TrackPlant(Plant? plant)
    {
        if (plant == null)
            return;

        int plantId = (int)plant.thePlantType;
        if (!ActiveClonersByPlantId.TryGetValue(plantId, out AtlasSkinCloner? cloner))
            return;

        int instanceId = plant.GetInstanceID();
        if (!TrackedInstanceIds.Add(instanceId))
            return;

        var renderers = plant.GetComponentsInChildren<SpriteRenderer>(true);
        if (renderers == null || renderers.Length == 0)
        {
            TrackedInstanceIds.Remove(instanceId);
            return;
        }

        var tracked = new TrackedPlantInstance(plant, instanceId, renderers, cloner);
        cloner.ApplyToRenderers(tracked.Renderers, tracked.LastSeenSpriteIds);
        ActiveInstances.Add(tracked);
    }

    /// <summary>
    /// Re-applies atlas sprite replacements on tracked plants after Unity's Animator
    /// evaluates so clips that key <c>m_Sprite</c> directly (e.g. Present -> PresentOpen)
    /// do not revert back to vanilla sprites on the lawn.
    /// </summary>
    public static void TickActiveInstances()
    {
        for (int i = ActiveInstances.Count - 1; i >= 0; i--)
        {
            TrackedPlantInstance tracked = ActiveInstances[i];
            if (tracked.Plant == null)
            {
                TrackedInstanceIds.Remove(tracked.InstanceId);
                int last = ActiveInstances.Count - 1;
                ActiveInstances[i] = ActiveInstances[last];
                ActiveInstances.RemoveAt(last);
                continue;
            }

            tracked.Cloner.ApplyToRenderers(tracked.Renderers, tracked.LastSeenSpriteIds);
        }
    }

    private void ApplyToRenderers(SpriteRenderer[] renderers, int[] lastSeenSpriteIds)
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer? sr = renderers[i];
            if (sr == null)
                continue;

            Sprite? current = sr.sprite;
            if (current == null)
            {
                lastSeenSpriteIds[i] = 0;
                continue;
            }

            int spriteId = current.GetInstanceID();
            if (spriteId == lastSeenSpriteIds[i])
                continue;

            if (_createdSpriteIds.Contains(spriteId) || _noMatchSpriteIds.Contains(spriteId))
            {
                lastSeenSpriteIds[i] = spriteId;
                continue;
            }

            if (TryGetReplacementSprite(current, out Sprite? replacement) && replacement != null)
            {
                sr.sprite = replacement;
                lastSeenSpriteIds[i] = replacement.GetInstanceID();
            }
            else
            {
                lastSeenSpriteIds[i] = spriteId;
            }
        }
    }

    public AtlasSkinCloner(
        string skinKey,
        IReadOnlyList<AtlasReplacementEntry> entries,
        Dictionary<string, Texture2D>? sharedTextureCache = null)
    {
        _skinKey = skinKey;
        _textureCache = sharedTextureCache ?? new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        foreach (AtlasReplacementEntry entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.TextureName) || string.IsNullOrWhiteSpace(entry.PngPath))
                continue;

            string name = entry.TextureName.Trim();
            _exact[(name, entry.Width, entry.Height)] = entry.PngPath;
            _exactIgnoreCase[(name.ToLowerInvariant(), entry.Width, entry.Height)] = entry.PngPath;

            // Only allow name-only fallback when exactly one entry exists for that textureName.
            if (!_singleNameFallback.ContainsKey(name))
                _singleNameFallback[name] = entry.PngPath;
            else
                _singleNameFallback[name] = null;
        }
    }

    /// <summary>
    /// Clones <paramref name="source"/> under the inactive <see cref="TextureSkinBuilder.GetPrefabHolder"/>
    /// (keeping <c>activeSelf = true</c> so Almanac/lawn instantiation spawns it visible) and swaps
    /// every <see cref="SpriteRenderer"/> and <see cref="Image"/> sprite whose source texture matches.
    /// </summary>
    public GameObject? BuildClonedVariant(GameObject source, string cloneName)
    {
        if (source == null)
            return null;

        GameObject clone = Object.Instantiate(source, TextureSkinBuilder.GetPrefabHolder());
        clone.name = cloneName;
        clone.SetActive(true);
        clone.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;

        int replacedCount = 0;

        var renderers = clone.GetComponentsInChildren<SpriteRenderer>(true);
        if (renderers != null)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer? sr = renderers[i];
                if (sr == null || sr.sprite == null)
                    continue;

                if (TryGetReplacementSprite(sr.sprite, out Sprite? replacement) && replacement != null)
                {
                    sr.sprite = replacement;
                    replacedCount++;
                }
            }
        }

        var images = clone.GetComponentsInChildren<Image>(true);
        if (images != null)
        {
            for (int i = 0; i < images.Length; i++)
            {
                Image? img = images[i];
                if (img == null || img.sprite == null)
                    continue;

                if (TryGetReplacementSprite(img.sprite, out Sprite? replacement) && replacement != null)
                {
                    img.sprite = replacement;
                    replacedCount++;
                }
            }
        }

        if (replacedCount == 0 && !HasMatchingTextureInMemory())
        {
            Object.Destroy(clone);
            return null;
        }

        return clone;
    }

    private bool HasMatchingTextureInMemory()
    {
        if (_hasAnyTextureInMemory.HasValue)
            return _hasAnyTextureInMemory.Value;

        var allTextures = Resources.FindObjectsOfTypeAll<Texture2D>();
        bool found = false;
        if (allTextures != null)
        {
            for (int i = 0; i < allTextures.Length; i++)
            {
                Texture2D? tex = allTextures[i];
                if (tex == null)
                    continue;

                if (TryResolvePng(tex.name, tex.width, tex.height, out _))
                {
                    found = true;
                    break;
                }
            }
        }

        _hasAnyTextureInMemory = found;
        return found;
    }

    private bool TryResolvePng(string textureName, int width, int height, out string pngPath)
    {
        if (_exact.TryGetValue((textureName, width, height), out string? exact) && exact != null)
        {
            pngPath = exact;
            return true;
        }

        if (_exactIgnoreCase.TryGetValue((textureName.ToLowerInvariant(), width, height), out string? ci) && ci != null)
        {
            pngPath = ci;
            return true;
        }

        if (_singleNameFallback.TryGetValue(textureName, out string? fallback) && fallback != null)
        {
            pngPath = fallback;
            return true;
        }

        pngPath = string.Empty;
        return false;
    }

    private bool TryGetReplacementSprite(Sprite origSprite, out Sprite? replacement)
    {
        replacement = null;

        Texture2D? origTex = origSprite.texture;
        if (origTex == null)
            return false;

        int spriteId = origSprite.GetInstanceID();
        if (_spriteCache.TryGetValue(spriteId, out Sprite? cached))
        {
            replacement = cached;
            return true;
        }

        if (_noMatchSpriteIds.Contains(spriteId))
            return false;

        if (!TryResolvePng(origTex.name, origTex.width, origTex.height, out string pngPath))
        {
            _noMatchSpriteIds.Add(spriteId);
            return false;
        }

        Texture2D? newTex = LoadOrGetTexture(pngPath, origTex.name);
        if (newTex == null)
            return false;

        Rect rect = origSprite.rect;
        float scaleX = origTex.width > 0 ? (float)newTex.width / origTex.width : 1f;
        float scaleY = origTex.height > 0 ? (float)newTex.height / origTex.height : 1f;

        var scaledRect = new Rect(
            rect.x * scaleX,
            rect.y * scaleY,
            rect.width * scaleX,
            rect.height * scaleY);

        var pivot = new Vector2(
            rect.width > 0f ? origSprite.pivot.x / rect.width : 0.5f,
            rect.height > 0f ? origSprite.pivot.y / rect.height : 0.5f);

        float avgScale = (scaleX + scaleY) * 0.5f;
        float ppu = origSprite.pixelsPerUnit * (avgScale > 0f ? avgScale : 1f);

        Vector4 origBorder = origSprite.border;
        var scaledBorder = new Vector4(
            origBorder.x * scaleX,
            origBorder.y * scaleY,
            origBorder.z * scaleX,
            origBorder.w * scaleY);

        Sprite created = Sprite.Create(
            newTex,
            scaledRect,
            pivot,
            ppu,
            0,
            SpriteMeshType.FullRect,
            scaledBorder);

        created.name = $"{origSprite.name}_ChairAtlas";
        created.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;

        _spriteCache[spriteId] = created;
        _createdSpriteIds.Add(created.GetInstanceID());
        replacement = created;
        return true;
    }

    private Texture2D? LoadOrGetTexture(string pngPath, string logicalName)
    {
        if (_textureCache.TryGetValue(pngPath, out Texture2D? existing) && existing != null)
            return existing;

        try
        {
            byte[] bytes = File.ReadAllBytes(pngPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(tex, bytes, false))
            {
                ChairLog.Warn($"Atlas skin '{_skinKey}': ImageConversion.LoadImage failed for '{pngPath}'.");
                Object.Destroy(tex);
                return null;
            }

            tex.name = $"{logicalName}_ChairAtlas";
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;

            _textureCache[pngPath] = tex;
            return tex;
        }
        catch (Exception ex)
        {
            ChairLog.Error($"Atlas skin '{_skinKey}': failed to load texture '{pngPath}': {ex.Message}");
            return null;
        }
    }
}
