using HarmonyLib;
using UnityEngine;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patch on <see cref="MixBomb.AttributeEvent"/> to evaluate custom 3-plant horizontal fusions.
/// Uses <see cref="Registry.GameplayRegistry.TryGetMixBombRecipes"/> indexed by center plant type.
/// </summary>
[HarmonyPatch(typeof(MixBomb), "AttributeEvent")]
internal static class MixBombPatches
{
    [HarmonyPrefix]
    private static bool AttributeEvent_Prefix(MixBomb __instance)
    {
        if (__instance == null || Core.Gameplay.MixBombFusions.Count == 0)
            return true;

        var centerPlants = Lawnf.Get1x1Plants(__instance.thePlantColumn, __instance.thePlantRow);
        if (centerPlants == null) return true;

        var leftPlants = Lawnf.Get1x1Plants(__instance.thePlantColumn - 1, __instance.thePlantRow);
        var rightPlants = Lawnf.Get1x1Plants(__instance.thePlantColumn + 1, __instance.thePlantRow);

        bool matched = false;
        for (int c = 0; c < centerPlants.Count; c++)
        {
            var centerPlant = centerPlants[c];
            if (centerPlant == null) continue;
            if (!Core.Gameplay.TryGetMixBombRecipes(centerPlant.thePlantType, out var recipes))
                continue;

            for (int r = 0; r < recipes.Count; r++)
            {
                var recipe = recipes[r];
                Plant? leftMatch = FindFirst(leftPlants, recipe.Left);
                Plant? rightMatch = FindFirst(rightPlants, recipe.Right);

                if (leftMatch != null && rightMatch != null)
                {
                    if (recipe.OnSuccess.Count > 0)
                    {
                        var callback = recipe.OnSuccess[UnityEngine.Random.Range(0, recipe.OnSuccess.Count)];
                        callback(leftMatch, centerPlant, rightMatch);
                    }
                    matched = true;
                }
                else if (recipe.OnFail.Count > 0)
                {
                    var callback = recipe.OnFail[UnityEngine.Random.Range(0, recipe.OnFail.Count)];
                    callback(leftMatch, centerPlant, rightMatch);
                }
            }
        }

        if (matched)
        {
            __instance.Die((Plant.DieReason)0);
            return false;
        }
        return true;
    }

    private static Plant? FindFirst(Il2CppSystem.Collections.Generic.List<Plant>? plants, PlantType targetType)
    {
        if (plants == null) return null;
        for (int i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (plant != null && plant.thePlantType == targetType)
                return plant;
        }
        return null;
    }
}
