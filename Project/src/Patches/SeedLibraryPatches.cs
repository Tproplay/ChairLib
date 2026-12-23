using ChairLib.UI;
using HarmonyLib;
using UnityEngine;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches that mount and toggle the custom "ChairLib" plant tab inside
/// <see cref="SeedLibrary"/> and <see cref="IZBottomMenu"/>.
/// </summary>
[HarmonyPatch(typeof(SeedLibrary))]
internal static class SeedLibraryPatches
{
    [HarmonyPatch("Awake")]
    [HarmonyPostfix]
    private static void Awake_Postfix()
    {
        CustomPlantTab.EnsureButton();
    }
}

[HarmonyPatch(typeof(PlantCardPackageBuilder))]
internal static class PlantCardPackageBuilderPatches
{
    [HarmonyPatch("Start")]
    [HarmonyPostfix]
    private static void Start_Postfix()
    {
        CustomPlantTab.EnsureButton();
    }
}

[HarmonyPatch(typeof(UIButton))]
internal static class UIButtonTabPatches
{
    [HarmonyPatch("OnMouseUpAsButton")]
    [HarmonyPrefix]
    private static bool OnMouseUpAsButton_Prefix(UIButton __instance)
    {
        if (__instance == null)
            return true;

        var go = __instance.gameObject;
        if (AlmanacCategoryPatches.IsCategoryButton(go))
        {
            AlmanacCategoryPatches.OpenChairLibCategory();
            return false;
        }

        if (CustomPlantTab.IsCustomButton(go))
        {
            CustomPlantTab.OpenPage();
            return false;
        }

        if (CustomPlantTab.IsPageOpen && CustomPlantTab.IsSiblingTabButton(go))
            CustomPlantTab.ClosePage();

        return true;
    }
}

[HarmonyPatch(typeof(Mouse), "ClickOnCard")]
internal static class CustomCardPreviewPatch
{
    [HarmonyPostfix]
    private static void Postfix(Mouse __instance, CardUI card)
    {
        if (__instance == null || card == null || (int)card.thePlantType < 10000)
            return;

        var rm = GameAPP.resourcesManager;
        if (rm?.plantPreviews != null && rm.plantPreviews.TryGetValue(card.thePlantType, out var template) && template != null)
            ResourcesManagerPatches.EnsurePreviewRenderable(rm, template);
        if (__instance.theItemOnMouse != null)
            ResourcesManagerPatches.EnsurePreviewRenderable(rm, __instance.theItemOnMouse);
        if (__instance.preview != null)
            ResourcesManagerPatches.EnsurePreviewRenderable(rm, __instance.preview);

        if (__instance.theItemOnMouse != null && __instance.theItemOnMouse.transform.position.z != 0f)
        {
            var p = __instance.theItemOnMouse.transform.position;
            __instance.theItemOnMouse.transform.position = new Vector3(p.x, p.y, 0f);
        }
    }
}
