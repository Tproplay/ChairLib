using System;
using System.Collections.Generic;
using ChairLib.Platform;
using ChairLib.UI;
using HarmonyLib;
using UnityEngine;

namespace ChairLib.Patches;

/// <summary>
/// Adds a "ChairLib" category <see cref="UIButton"/> to the <see cref="AlmanacPlantMenu"/>
/// sidebar so players can browse all plants registered through <see cref="Core.Plants"/>.
/// Clicks are routed through <see cref="UIButtonTabPatches"/>.
/// </summary>
[HarmonyPatch(typeof(AlmanacPlantMenu))]
internal static class AlmanacCategoryPatches
{
    private const string CategoryButtonName = "ChairLib_AlmanacCategory";
    private const string CategoryLabel = "ChairLib";

    private static GameObject? _categoryButton;
    private static AlmanacPlantMenu? _activeMenu;

    internal static bool IsCategoryButton(GameObject? target)
        => target != null && _categoryButton != null && target == _categoryButton;

    internal static void OpenChairLibCategory()
    {
        if (_activeMenu == null) return;
        ShowChairLibPlants(_activeMenu);
    }

    [HarmonyPatch("Awake")]
    [HarmonyPostfix]
    private static void Awake_Postfix(AlmanacPlantMenu __instance)
    {
        if (__instance == null || Core.Plants.All.Count == 0)
            return;

        try
        {
            _activeMenu = __instance;
            var template = FindCategoryButtonTemplate(__instance);
            if (template == null)
            {
                ChairLog.Warn("Could not locate AlmanacPlantMenu category UIButton container.");
                return;
            }

            var parent = template.transform.parent;
            if (parent == null) return;

            var existing = parent.FindChild(CategoryButtonName);
            if (existing != null)
            {
                _categoryButton = existing.gameObject;
                return;
            }

            var buttonObj = UnityEngine.Object.Instantiate(template.gameObject, parent);
            buttonObj.name = CategoryButtonName;
            buttonObj.SetActive(true);
            UiReflection.TrySetTmpText(buttonObj, CategoryLabel);
            _categoryButton = buttonObj;
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to add ChairLib category to AlmanacPlantMenu: {ex.Message}");
        }
    }

    private static UIButton? FindCategoryButtonTemplate(AlmanacPlantMenu menu)
    {
        var uiButtons = menu.GetComponentsInChildren<UIButton>(true);
        if (uiButtons == null || uiButtons.Length == 0)
            return null;

        // Group UIButtons by parent transform; the Almanac category sidebar is the largest group.
        var parentCounts = new Dictionary<IntPtr, (UIButton Last, int Count, string Name)>();
        for (int i = 0; i < uiButtons.Length; i++)
        {
            var btn = uiButtons[i];
            if (btn == null || btn.transform.parent == null) continue;

            var parent = btn.transform.parent;
            IntPtr key = parent.Pointer;
            if (parentCounts.TryGetValue(key, out var entry))
                parentCounts[key] = (btn, entry.Count + 1, entry.Name);
            else
                parentCounts[key] = (btn, 1, parent.name);
        }

        UIButton? best = null;
        int bestCount = 3;
        foreach (var entry in parentCounts.Values)
        {
            if (entry.Count > bestCount)
            {
                bestCount = entry.Count;
                best = entry.Last;
            }
        }

        if (best == null)
        {
            var summary = string.Join(", ", System.Linq.Enumerable.Select(parentCounts.Values, v => $"{v.Name}:{v.Count}"));
            ChairLog.Warn($"AlmanacPlantMenu diagnostics: UIButton={uiButtons.Length}, groups=[{summary}].");
        }
        return best;
    }

    private static void ShowChairLibPlants(AlmanacPlantMenu menu)
    {
        var rm = GameAPP.resourcesManager;
        var list = new List<PlantType>();

        foreach (var def in Core.Plants.All)
        {
            var pt = (PlantType)def.AssignedId;
            if (rm?.plantPreviews != null && !rm.plantPreviews.ContainsKey(pt))
                continue;
            list.Add(pt);
        }

        list.Sort((a, b) => ((int)a).CompareTo((int)b));

        var il2CppList = new Il2CppSystem.Collections.Generic.List<PlantType>();
        for (int i = 0; i < list.Count; i++)
            il2CppList.Add(list[i]);

        menu.ShowPlants(il2CppList);
    }
}
