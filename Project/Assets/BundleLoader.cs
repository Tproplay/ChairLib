using System;
using System.IO;
using ChairLib.Platform;
using Il2CppInterop.Runtime;
using UnityEngine;

namespace ChairLib.Assets;

/// <summary>
/// Il2Cpp-safe helper for loading AssetBundles and preserving loaded prefabs/sprites.
/// </summary>
public static class BundleLoader
{
    public static AssetBundle? LoadBundle(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            ChairLog.Warn($"AssetBundle not found: '{filePath}'");
            return null;
        }

        try
        {
            AssetBundle? bundle = AssetBundle.LoadFromFile(filePath);
            if (bundle is null)
                ChairLog.Warn($"AssetBundle.LoadFromFile returned null for '{filePath}'.");
            return bundle;
        }
        catch (Exception ex)
        {
            ChairLog.Error($"Failed to load AssetBundle '{filePath}': {ex.Message}");
            return null;
        }
    }

    public static GameObject? LoadPrefab(AssetBundle bundle, string assetName)
    {
        if (bundle is null) return null;

        UnityEngine.Object? raw = bundle.LoadAsset(assetName, Il2CppType.Of<GameObject>());
        GameObject? prefab = raw?.TryCast<GameObject>();
        if (prefab is not null)
            prefab.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;

        return prefab;
    }

    public static Sprite? LoadSprite(AssetBundle bundle, string assetName)
    {
        if (bundle is null) return null;

        UnityEngine.Object? raw = bundle.LoadAsset(assetName, Il2CppType.Of<Sprite>());
        Sprite? sprite = raw?.TryCast<Sprite>();
        if (sprite is not null)
            sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;

        return sprite;
    }
}
