using System;
using ChairLib.Assets;
using ChairLib.Models;
using ChairLib.Platform;
using HarmonyLib;
using UnityEngine;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches on ResourcesManager for registering custom plants, zombies,
/// and skins (both AssetBundle prefab and PNG sprite-swap modes), plus safe index clamping.
/// </summary>
[HarmonyPatch(typeof(ResourcesManager))]
internal static class ResourcesManagerPatches
{
    [HarmonyPatch(nameof(ResourcesManager.LoadSkin))]
    [HarmonyPostfix]
    private static void LoadSkin_Postfix(ResourcesManager __instance)
    {
        if (__instance is null) return;

        ApplyCustomPlants(__instance);
        ApplyCustomZombies(__instance);
        ApplyCustomSkins(__instance);
        MediaInjectionPatches.ApplyAll(__instance);
        ApplyTypeMgrCollections();

        Core.State = RegistrationState.Applied;
    }

    private static void ApplyTypeMgrCollections()
    {
        try
        {
            var prop = typeof(TypeMgr).GetProperty("UncrashablePlants", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            object? set = prop?.GetValue(null);
            var addMethod = set?.GetType().GetMethod("Add", new[] { typeof(PlantType) });
            if (set == null || addMethod == null) return;

            foreach (var plantType in Core.TypeTags.GetPlantsWithTag(PlantTypeTag.Uncrashable))
                addMethod.Invoke(set, new object[] { plantType });
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to inject TypeMgr.UncrashablePlants: {ex.Message}");
        }
    }

    [HarmonyPatch(nameof(ResourcesManager.SetSkin))]
    [HarmonyPrefix]
    private static void SetSkin_Prefix(ResourcesManager __instance, PlantType thePlantType, ref int index)
    {
        if (__instance is null || __instance._plantPrefabs is null) return;

        if (!__instance._plantPrefabs.TryGetValue(thePlantType, out var prefabs) || prefabs is null || prefabs.Count == 0)
        {
            index = 0;
            return;
        }

        // Safely clamp out-of-range skin indices (e.g. after removing a custom skin mod).
        if (index < 0 || index >= prefabs.Count)
        {
            ChairLog.Warn($"Clamping out-of-range skin index {index} for PlantType({(int)thePlantType}) to 0 (count={prefabs.Count}).");
            index = 0;
        }
    }

    [HarmonyPatch(nameof(ResourcesManager.SetSkin))]
    [HarmonyPostfix]
    private static void SetSkin_Postfix(PlantType thePlantType, int index)
    {
        int plantId = (int)thePlantType;
        Core.Skins.SetSelectedSkin(plantId, index);

        string? activeKey = null;
        var customSkins = Core.Skins.GetForPlant(plantId);
        for (int i = 0; i < customSkins.Count; i++)
        {
            if (customSkins[i].AssignedSkinIndex == index)
            {
                activeKey = customSkins[i].Key;
                break;
            }
        }
        AtlasSkinCloner.SetActivePlantSkin(plantId, activeKey);
    }

    [HarmonyPatch(nameof(ResourcesManager.SkinListToDic))]
    [HarmonyPostfix]
    private static void SkinListToDic_Postfix(ResourcesManager __instance)
    {
        if (__instance is null) return;

        // First clamp any vanilla saved indices that are now out of range.
        if (__instance.plantSkinDic is not null && __instance._plantPrefabs is not null)
        {
            var keys = new System.Collections.Generic.List<PlantType>();
            foreach (var kv in __instance.plantSkinDic)
                keys.Add(kv.Key);

            foreach (var plantType in keys)
            {
                int saved = __instance.plantSkinDic[plantType];
                if (!__instance._plantPrefabs.TryGetValue(plantType, out var list) || list is null || saved < 0 || saved >= list.Count)
                {
                    __instance.plantSkinDic[plantType] = 0;
                    continue;
                }

                // Re-apply ChairLib's stable string-key skin selection if present.
                int? chairIndex = Core.Skins.GetSavedSkinIndex((int)plantType);
                if (chairIndex.HasValue && chairIndex.Value >= 0 && chairIndex.Value < list.Count)
                {
                    __instance.SetSkin(plantType, chairIndex.Value);
                }
            }
        }
    }

    private static void ApplyCustomPlants(ResourcesManager rm)
    {
        foreach (var plant in Core.Plants.All)
        {
            try
            {
                var plantType = (PlantType)plant.AssignedId;
                GameObject? prefab = plant.PrefabFactory?.Invoke();
                GameObject? preview = plant.PreviewFactory?.Invoke() ?? prefab;

                if (prefab is not null)
                {
                    prefab.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                    rm.plantPrefabs[plantType] = prefab;

                    if (!rm._plantPrefabs.TryGetValue(plantType, out var prefabList) || prefabList is null)
                    {
                        prefabList = new Il2CppSystem.Collections.Generic.List<GameObject>();
                        rm._plantPrefabs[plantType] = prefabList;
                    }
                    if (prefabList.Count == 0)
                        prefabList.Add(prefab);
                    else
                        prefabList[0] = prefab;
                }

                if (preview is not null)
                {
                    preview.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                    EnsurePreviewRenderable(rm, preview);
                    rm.plantPreviews[plantType] = preview;

                    if (!rm._plantPreviews.TryGetValue(plantType, out var previewList) || previewList is null)
                    {
                        previewList = new Il2CppSystem.Collections.Generic.List<GameObject>();
                        rm._plantPreviews[plantType] = previewList;
                    }
                    if (previewList.Count == 0)
                        previewList.Add(preview);
                    else
                        previewList[0] = preview;
                }

                if (!rm.allPlants.Contains(plantType))
                    rm.allPlants.Add(plantType);

                if (prefab is not null)
                    plant.OnRegistered?.Invoke(plant.AssignedId, prefab);
            }
            catch (Exception ex)
            {
                ChairLog.Error($"Failed to apply custom plant '{plant.Key}': {ex.Message}");
            }
        }
    }

    internal static void EnsurePreviewRenderable(ResourcesManager? rm, GameObject preview)
    {
        // Mouse.LeftClickWithSomeThing() and grid-snap preview require tag == "Preview".
        if (!preview.CompareTag("Preview"))
            preview.tag = "Preview";
        if (!preview.activeSelf)
            preview.SetActive(true);

        // Match vanilla preview layer and SpriteRenderer sorting so AssetBundle previews
        // never render behind the lawn or UI.
        GameObject? refPreview = null;
        if (rm?.plantPreviews != null && rm.plantPreviews.TryGetValue(PlantType.Peashooter, out var p1) && p1 != null)
        {
            refPreview = p1;
        }
        else if (rm?._plantPreviews != null && rm._plantPreviews.TryGetValue(PlantType.Peashooter, out var list) && list != null && list.Count > 0)
        {
            refPreview = list[0];
        }

        if (refPreview == null)
            return;

        preview.layer = refPreview.layer;
        var refSr = refPreview.GetComponent<SpriteRenderer>();
        var renderers = preview.GetComponentsInChildren<SpriteRenderer>(true);
        if (refSr != null && renderers != null)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                var sr = renderers[i];
                if (sr == null) continue;
                sr.enabled = true;
                sr.sortingLayerID = refSr.sortingLayerID;
                if (sr.sortingOrder < refSr.sortingOrder)
                    sr.sortingOrder = refSr.sortingOrder;
                if (refSr.sharedMaterial != null && (sr.sharedMaterial == null || sr.sharedMaterial.shader != refSr.sharedMaterial.shader))
                    sr.sharedMaterial = refSr.sharedMaterial;
                if (sr.color.a <= 0.01f)
                    sr.color = new Color(sr.color.r, sr.color.g, sr.color.b, 1f);
            }
        }
    }

    private static void ApplyCustomZombies(ResourcesManager rm)
    {
        foreach (var zombie in Core.Zombies.All)
        {
            try
            {
                var zombieType = (ZombieType)zombie.AssignedId;
                GameObject? prefab = zombie.PrefabFactory?.Invoke();
                Sprite? sprite = zombie.SpriteFactory?.Invoke();

                if (prefab is not null)
                {
                    prefab.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                    rm.zombiePrefabs[zombieType] = prefab;
                }

                if (sprite is not null)
                {
                    sprite.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                    rm.zombieSprites[zombieType] = sprite;
                }

                if (!rm.allZombieTypes.Contains(zombieType))
                    rm.allZombieTypes.Add(zombieType);

                if (prefab is not null)
                    zombie.OnRegistered?.Invoke(zombie.AssignedId, prefab);
            }
            catch (Exception ex)
            {
                ChairLog.Error($"Failed to apply custom zombie '{zombie.Key}': {ex.Message}");
            }
        }
    }

    private static void ApplyCustomSkins(ResourcesManager rm)
    {
        foreach (var skin in Core.Skins.All)
        {
            try
            {
                int plantId = Core.Plants.ResolveId(skin.TargetPlantKey, skin.TargetPlantId);
                var plantType = (PlantType)plantId;

                if (!rm._plantPrefabs.TryGetValue(plantType, out var prefabList) || prefabList is null || prefabList.Count == 0)
                {
                    ChairLog.Warn($"Skipping skin '{skin.Key}': target PlantType({plantId}) has no base prefab.");
                    continue;
                }

                if (!rm._plantPreviews.TryGetValue(plantType, out var previewList) || previewList is null || previewList.Count == 0)
                {
                    previewList = new Il2CppSystem.Collections.Generic.List<GameObject>();
                    previewList.Add(prefabList[0]);
                    rm._plantPreviews[plantType] = previewList;
                }

                GameObject? skinPrefab = null;
                GameObject? skinPreview = null;

                if (skin.SourceMode == SkinSourceMode.SpriteSwap && skin.SpriteOverrides is not null)
                {
                    skinPrefab = TextureSkinBuilder.BuildSwappedPrefab(prefabList[0], skin.SpriteOverrides, $"{skin.Key}_Prefab");
                    skinPreview = TextureSkinBuilder.BuildSwappedPrefab(previewList[0], skin.SpriteOverrides, $"{skin.Key}_Preview");
                }
                else if (skin.PrefabBuilder is not null)
                {
                    skinPrefab = skin.PrefabBuilder.Invoke(prefabList[0]);
                    skinPreview = skin.PreviewBuilder?.Invoke(previewList[0])
                        ?? skin.PreviewFactory?.Invoke()
                        ?? skinPrefab;
                }
                else if (skin.PrefabFactory is not null)
                {
                    skinPrefab = skin.PrefabFactory.Invoke();
                    skinPreview = skin.PreviewBuilder?.Invoke(previewList[0])
                        ?? skin.PreviewFactory?.Invoke()
                        ?? skinPrefab;
                }
                else
                {
                    ChairLog.Warn($"Skipping skin '{skin.Key}': no prefabBuilder, prefabFactory, or spriteOverrides provided.");
                    continue;
                }

                if (skinPrefab is null)
                {
                    string source = skin.PrefabBuilder is not null ? "prefabBuilder" : "prefabFactory";
                    ChairLog.Warn($"Skipping skin '{skin.Key}': {source} returned null.");
                    continue;
                }

                // Park scene-instantiated templates under an inactive holder while keeping
                // activeSelf=true so Almanac/lawn Instantiate() spawns them visible.
                TextureSkinBuilder.ParkTemplate(skinPrefab);
                if (skinPreview != null && skinPreview != skinPrefab)
                    TextureSkinBuilder.ParkTemplate(skinPreview);
                else
                    skinPreview = skinPrefab;

                int assignedIndex = prefabList.Count;
                prefabList.Add(skinPrefab);
                previewList.Add(skinPreview);

                // Keep list indices aligned if previewList was shorter than prefabList.
                while (previewList.Count < prefabList.Count)
                    previewList.Add(skinPreview);

                skin.AssignedSkinIndex = assignedIndex;
                Core.Skins.IndexForPlant(plantId, skin);

                if (skin.BulletOverrides is not null)
                {
                    foreach (var kv in skin.BulletOverrides)
                    {
                        var bulletPrefab = kv.Value?.Invoke();
                        if (bulletPrefab is not null)
                        {
                            bulletPrefab.hideFlags |= HideFlags.HideAndDontSave | HideFlags.DontUnloadUnusedAsset;
                            rm.bulletPrefabs[(BulletType)kv.Key] = bulletPrefab;
                        }
                    }
                }

                // Restore saved selection for this plant immediately if it matches this skin.
                int? savedIndex = Core.Skins.GetSavedSkinIndex(plantId);
                if (savedIndex == assignedIndex)
                {
                    rm.SetSkin(plantType, assignedIndex);
                }

                ChairLog.Info($"Applied skin '{skin.Key}' -> PlantType({plantId}) index {assignedIndex}.");
            }
            catch (Exception ex)
            {
                ChairLog.Error($"Failed to apply skin '{skin.Key}': {ex.Message}");
            }
        }
    }
}
