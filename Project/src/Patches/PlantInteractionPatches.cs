using HarmonyLib;
using UnityEngine;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches for custom plant interactions:
/// <see cref="Plant.UseItem"/> (bucket/item usage) and <see cref="Fertilize.Upgrade"/>.
/// </summary>
[HarmonyPatch(typeof(Plant))]
internal static class PlantUseItemPatches
{
    [HarmonyPostfix]
    [HarmonyPatch("UseItem")]
    private static void UseItem_Postfix(Plant __instance, ref BucketType type, ref Bucket bucket)
    {
        if (__instance == null) return;
        if (!Core.Interactions.TryGetUseItem(__instance.thePlantType, type, out var action))
            return;

        action(__instance);
        if (bucket != null && bucket.gameObject != null)
            UnityEngine.Object.Destroy(bucket.gameObject);
    }
}

[HarmonyPatch(typeof(Fertilize))]
internal static class FertilizeInteractionPatches
{
    [HarmonyPostfix]
    [HarmonyPatch("Upgrade")]
    private static void Upgrade_Postfix(Fertilize __instance)
    {
        if (__instance == null || __instance.theTargetPlant == null || Board.Instance == null)
            return;

        int col = __instance.theTargetPlant.thePlantColumn;
        int row = __instance.theTargetPlant.thePlantRow;
        var plants = Lawnf.Get1x1Plants(col, row);
        if (plants == null) return;

        bool triggered = false;
        for (int i = 0; i < plants.Count; i++)
        {
            var plant = plants[i];
            if (plant == null || plant.thePlantColumn != col || plant.thePlantRow != row)
                continue;

            if (Core.Interactions.TryGetUseFertilize(plant.thePlantType, out var action))
            {
                action(plant);
                triggered = true;
            }
        }

        // Only destroy the fertilizer object when a custom handler actually ran
        // (avoids CustomizeLib's bug of unconditionally destroying vanilla fertilize).
        if (triggered && __instance.gameObject != null)
            UnityEngine.Object.Destroy(__instance.gameObject);
    }
}
