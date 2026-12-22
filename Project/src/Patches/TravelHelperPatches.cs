using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patch on <see cref="TravelHelper.GetAllUltimatePlantTypes"/> so custom
/// ultimate and strong-ultimate plants appear in Travel UI lists.
/// </summary>
[HarmonyPatch(typeof(TravelHelper))]
internal static class TravelHelperPatches
{
    [HarmonyPatch("GetAllUltimatePlantTypes")]
    [HarmonyPostfix]
    private static void GetAllUltimatePlantTypes_Postfix(
        ref Il2CppSystem.Collections.Generic.List<PlantType> __result,
        ref bool isStrongUltimate)
    {
        if (__result == null) return;

        if (isStrongUltimate)
        {
            foreach (var kvp in Core.Gameplay.StrongUltimatePlants)
            {
                if (!__result.Contains(kvp.Key))
                    __result.Add(kvp.Key);
            }
            return;
        }

        foreach (var plantType in Core.Gameplay.UltimatePlants)
        {
            if (!Core.Gameplay.StrongUltimatePlants.ContainsKey(plantType) && !__result.Contains(plantType))
                __result.Add(plantType);
        }
    }
}
