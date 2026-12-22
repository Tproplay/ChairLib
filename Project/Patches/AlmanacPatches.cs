using ChairLib.Platform;
using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches on AlmanacPlantWindow to ensure the skin toggle button appears
/// whenever a plant has multiple registered skins (including ChairLib custom skins).
/// </summary>
[HarmonyPatch(typeof(AlmanacPlantWindow))]
internal static class AlmanacPlantWindowPatches
{
    [HarmonyPatch("SkinSetting")]
    [HarmonyPostfix]
    private static void SkinSetting_Postfix(AlmanacPlantWindow __instance, PlantType thePlantType)
    {
        if (__instance is null || __instance.skinButton is null) return;

        var customSkins = Core.Skins.GetForPlant((int)thePlantType);
        if (customSkins.Count > 0)
        {
            __instance.skinButton.SetActive(true);
        }
    }

    [HarmonyPatch("SetPlant")]
    [HarmonyPostfix]
    private static void SetPlant_Postfix(AlmanacPlantWindow __instance, PlantType thePlantType)
    {
        if (__instance is null) return;

        if (__instance.showedPlant == null)
        {
            if (Core.Skins.GetForPlant((int)thePlantType).Count > 0)
                ChairLog.Warn($"Almanac SetPlant left showedPlant null for PlantType({(int)thePlantType}).");
            return;
        }

        // Ensure spawned custom skin preview is active even if a mod builder left its template inactive.
        if (!__instance.showedPlant.activeSelf)
            __instance.showedPlant.SetActive(true);
    }

    [HarmonyPatch(nameof(AlmanacPlantWindow.LeftSkin))]
    [HarmonyPostfix]
    private static void LeftSkin_Postfix(AlmanacPlantWindow __instance)
    {
        if (__instance is null) return;
        PersistSelection(__instance.currentPlantType);
    }

    [HarmonyPatch(nameof(AlmanacPlantWindow.RightSkin))]
    [HarmonyPostfix]
    private static void RightSkin_Postfix(AlmanacPlantWindow __instance)
    {
        if (__instance is null) return;
        PersistSelection(__instance.currentPlantType);
    }

    private static void PersistSelection(PlantType plantType)
    {
        try
        {
            Core.Skins.SavePersistence(System.IO.Path.Combine(Core.DataDirectory, "skins.json"));
        }
        catch (System.Exception ex)
        {
            ChairLog.Warn($"Failed to persist skin change for PlantType({(int)plantType}): {ex.Message}");
        }
    }
}
