using System;
using System.Collections.Generic;
using System.IO;
using ChairLib.Platform;
using UnityEngine;

namespace ChairLib.Assets;

/// <summary>
/// Builds runtime skin prefabs directly from PNG files by cloning a vanilla prefab
/// and replacing matching SpriteRenderer sprites by sprite/object name.
/// Requires no Unity Editor for sprite-pack authors.
/// </summary>
public static class TextureSkinBuilder
{
    /// <summary>
    /// Loads a PNG file into a persistent Texture2D using Unity's ImageConversion API.
    /// </summary>
    public static Texture2D? LoadTexture(string pngPath)
    {
        if (string.IsNullOrWhiteSpace(pngPath) || !File.Exists(pngPath))
            return null;

        try
        {
            byte[] bytes = File.ReadAllBytes(pngPath);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(tex, bytes, false))
            {
                UnityEngine.Object.Destroy(tex);
                ChairLog.Warn($"ImageConversion.LoadImage failed for '{pngPath}'.");
                return null;
            }

            tex.name = Path.GetFileNameWithoutExtension(pngPath);
            tex.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
            return tex;
        }
        catch (Exception ex)
        {
            ChairLog.Error($"Failed to load PNG texture '{pngPath}': {ex.Message}");
            return null;
        }
    }

    private static Transform? _prefabHolder;

    /// <summary>
    /// Shared inactive DontDestroyOnLoad container for cloned prefab templates.
    /// Templates stay activeSelf=true (so Instantiate() spawns them visible in the
    /// Almanac and on the lawn) while activeInHierarchy=false (so they never render
    /// or run Update() while stored).
    /// </summary>
    public static Transform GetPrefabHolder()
    {
        if (_prefabHolder != null)
            return _prefabHolder;

        var holder = new GameObject("ChairLib_PrefabHolder");
        holder.SetActive(false);
        holder.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        UnityEngine.Object.DontDestroyOnLoad(holder);
        _prefabHolder = holder.transform;
        return _prefabHolder;
    }

    /// <summary>
    /// Parks a cloned template under the inactive holder while keeping activeSelf=true.
    /// </summary>
    public static void ParkTemplate(GameObject template)
    {
        if (template == null) return;
        template.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
        // Only reparent scene-instantiated clones; raw AssetBundle prefab assets have no valid scene.
        if (template.scene.IsValid())
        {
            template.transform.SetParent(GetPrefabHolder(), false);
            template.SetActive(true);
        }
    }

    /// <summary>
    /// Clones <paramref name="sourcePrefab"/> into a persistent template copy and applies
    /// matching PNG overrides to all SpriteRenderers in its hierarchy.
    /// </summary>
    public static GameObject? BuildSwappedPrefab(
        GameObject sourcePrefab,
        IReadOnlyDictionary<string, string> spriteOverrides,
        string cloneName)
    {
        if (sourcePrefab is null) return null;

        GameObject clone = UnityEngine.Object.Instantiate(sourcePrefab, GetPrefabHolder());
        clone.name = cloneName;
        clone.SetActive(true);
        clone.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;

        var renderers = clone.GetComponentsInChildren<SpriteRenderer>(true);
        if (renderers is null) return clone;

        int replaced = 0;
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer? sr = renderers[i];
            if (sr is null || sr.sprite is null) continue;

            string? path = null;
            if (!spriteOverrides.TryGetValue(sr.sprite.name, out path) &&
                !spriteOverrides.TryGetValue(sr.gameObject.name, out path))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(path)) continue;

            Texture2D? tex = LoadTexture(path);
            if (tex is null) continue;

            Sprite orig = sr.sprite;
            Vector2 pivot = orig.rect.width > 0 && orig.rect.height > 0
                ? new Vector2(orig.pivot.x / orig.rect.width, orig.pivot.y / orig.rect.height)
                : new Vector2(0.5f, 0.5f);

            var newSprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                pivot,
                orig.pixelsPerUnit);
            newSprite.name = orig.name + "_ChairSkin";
            newSprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;

            sr.sprite = newSprite;
            replaced++;
        }

        if (replaced == 0)
            ChairLog.Warn($"SpriteSwap skin '{cloneName}' matched 0 SpriteRenderers.");

        return clone;
    }
}
