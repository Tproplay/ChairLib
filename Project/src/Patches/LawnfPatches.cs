using System;
using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches on <see cref="Lawnf"/> for custom plant/zombie names and ultimate-plant metadata.
/// </summary>
[HarmonyPatch(typeof(Lawnf))]
internal static class LawnfPatches
{
    [HarmonyPrefix]
    [HarmonyPatch("GetUpgradedPlantCost")]
    private static bool GetUpgradedPlantCost_Prefix(ref PlantType thePlantType, ref int targetLevel, ref int __result)
    {
        if (!Core.Gameplay.IsUltimatePlant(thePlantType)) return true;
        __result = 1500 * targetLevel * (targetLevel + 1) / 2;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch("IsUltiPlant")]
    private static bool IsUltiPlant_Prefix(ref PlantType thePlantType, ref bool __result)
    {
        if (!Core.Plants.TryGet((int)thePlantType, out _)) return true;
        __result = Core.Gameplay.IsUltimatePlant(thePlantType);
        return false;
    }

    [HarmonyPostfix]
    [HarmonyPatch("GetUltimatePlants")]
    private static void GetUltimatePlants_Postfix(ref Il2CppSystem.Collections.Generic.List<PlantType> __result)
    {
        if (__result == null) return;
        foreach (var plantType in Core.Gameplay.UltimatePlants)
        {
            if (!__result.Contains(plantType))
                __result.Add(plantType);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch("GetName", new Type[] { typeof(PlantType) })]
    private static bool GetPlantName_Prefix(PlantType thePlantType, ref string __result)
    {
        if (!Core.Almanac.TryGetPlantName(thePlantType, out var name)) return true;
        __result = name;
        return false;
    }

    [HarmonyPrefix]
    [HarmonyPatch("GetName", new Type[] { typeof(ZombieType) })]
    private static bool GetZombieName_Prefix(ZombieType theZombieType, ref string __result)
    {
        if (!Core.Almanac.TryGetZombieName(theZombieType, out var name)) return true;
        __result = name;
        return false;
    }
}
