using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChairLib.Models;

/// <summary>
/// Source mode for a custom plant skin.
/// </summary>
public enum SkinSourceMode
{
    /// <summary>Full AssetBundle prefabs (Prefab + Preview).</summary>
    Prefab = 0,

    /// <summary>PNG texture/sprite replacements applied to a cloned vanilla prefab.</summary>
    SpriteSwap = 1,
}

/// <summary>
/// Immutable definition of a custom plant skin registered with ChairLib.
/// Uses a stable string Key so removing/reordering skin mods never corrupts saved selections.
/// </summary>
public sealed class PlantSkinDefinition
{
    /// <summary>Stable namespaced key (e.g. "author.pack.golden_pea").</summary>
    public string Key { get; }

    /// <summary>Target plant by numeric PlantType ID (vanilla or custom).</summary>
    public int? TargetPlantId { get; }

    /// <summary>Optional target plant by ChairLib namespaced string key.</summary>
    public string? TargetPlantKey { get; }

    public string DisplayName { get; }
    public string Author { get; }
    public string Version { get; }
    public SkinSourceMode SourceMode { get; }

    /// <summary>Factories for Prefab mode (no base prefab passed).</summary>
    public Func<GameObject>? PrefabFactory { get; }
    public Func<GameObject>? PreviewFactory { get; }

    /// <summary>
    /// Builders for Prefab mode that receive the vanilla base prefab/preview directly
    /// from ResourcesManager._plantPrefabs[id][0] / _plantPreviews[id][0], avoiding
    /// null ResourcesManager.Instance reads during LoadSkin().
    /// </summary>
    public Func<GameObject, GameObject>? PrefabBuilder { get; }
    public Func<GameObject, GameObject>? PreviewBuilder { get; }

    /// <summary>
    /// Map of SpriteRenderer/Texture2D name -> PNG file path for SpriteSwap mode.
    /// </summary>
    public IReadOnlyDictionary<string, string>? SpriteOverrides { get; }

    /// <summary>Optional bullet prefab overrides (BulletType int ID -> GameObject factory).</summary>
    public IReadOnlyDictionary<int, Func<GameObject>>? BulletOverrides { get; }

    /// <summary>Assigned runtime index inside ResourcesManager._plantPrefabs[plantType] once applied.</summary>
    public int AssignedSkinIndex { get; internal set; } = -1;

    public PlantSkinDefinition(
        string key,
        int targetPlantId,
        string displayName,
        string author = "Unknown",
        string version = "1.0.0",
        Func<GameObject>? prefabFactory = null,
        Func<GameObject>? previewFactory = null,
        IReadOnlyDictionary<string, string>? spriteOverrides = null,
        IReadOnlyDictionary<int, Func<GameObject>>? bulletOverrides = null,
        Func<GameObject, GameObject>? prefabBuilder = null,
        Func<GameObject, GameObject>? previewBuilder = null)
        : this(key, targetPlantId, null, displayName, author, version, prefabFactory, previewFactory, spriteOverrides, bulletOverrides, prefabBuilder, previewBuilder)
    {
    }

    public PlantSkinDefinition(
        string key,
        string targetPlantKey,
        string displayName,
        string author = "Unknown",
        string version = "1.0.0",
        Func<GameObject>? prefabFactory = null,
        Func<GameObject>? previewFactory = null,
        IReadOnlyDictionary<string, string>? spriteOverrides = null,
        IReadOnlyDictionary<int, Func<GameObject>>? bulletOverrides = null,
        Func<GameObject, GameObject>? prefabBuilder = null,
        Func<GameObject, GameObject>? previewBuilder = null)
        : this(key, null, targetPlantKey, displayName, author, version, prefabFactory, previewFactory, spriteOverrides, bulletOverrides, prefabBuilder, previewBuilder)
    {
    }

    private PlantSkinDefinition(
        string key,
        int? targetPlantId,
        string? targetPlantKey,
        string displayName,
        string author,
        string version,
        Func<GameObject>? prefabFactory,
        Func<GameObject>? previewFactory,
        IReadOnlyDictionary<string, string>? spriteOverrides,
        IReadOnlyDictionary<int, Func<GameObject>>? bulletOverrides,
        Func<GameObject, GameObject>? prefabBuilder,
        Func<GameObject, GameObject>? previewBuilder)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Skin key must be non-empty.", nameof(key));
        if (targetPlantId is null && string.IsNullOrWhiteSpace(targetPlantKey))
            throw new ArgumentException("Either targetPlantId or targetPlantKey must be specified.");

        Key = key.Trim();
        TargetPlantId = targetPlantId;
        TargetPlantKey = targetPlantKey?.Trim();
        DisplayName = displayName ?? key;
        Author = author ?? "Unknown";
        Version = version ?? "1.0.0";
        PrefabFactory = prefabFactory;
        PreviewFactory = previewFactory;
        PrefabBuilder = prefabBuilder;
        PreviewBuilder = previewBuilder;
        SpriteOverrides = spriteOverrides;
        BulletOverrides = bulletOverrides;
        SourceMode = spriteOverrides is { Count: > 0 } && prefabFactory is null && prefabBuilder is null
            ? SkinSourceMode.SpriteSwap
            : SkinSourceMode.Prefab;
    }
}
