using System;
using ChairLib.Platform;
using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patch on MixData.InitMixData to inject custom fusion recipes.
/// </summary>
[HarmonyPatch(typeof(MixData))]
internal static class MixDataPatches
{
    [HarmonyPatch(nameof(MixData.InitMixData))]
    [HarmonyPostfix]
    private static void InitMixData_Postfix()
    {
        foreach (var recipe in Core.Fusions.All)
        {
            try
            {
                var a = (PlantType)Core.Plants.ResolveId(recipe.ParentAKey, recipe.ParentAId);
                var b = (PlantType)Core.Plants.ResolveId(recipe.ParentBKey, recipe.ParentBId);
                var result = (PlantType)Core.Plants.ResolveId(recipe.ResultKey, recipe.ResultId);

                MixData._recipes[new Il2CppSystem.ValueTuple<PlantType, PlantType>(a, b)] = result;
                if (recipe.Unordered)
                {
                    MixData._recipes[new Il2CppSystem.ValueTuple<PlantType, PlantType>(b, a)] = result;
                }

                MixData._parentNodes[result] = new Il2CppSystem.ValueTuple<PlantType, PlantType>(a, b);
            }
            catch (Exception ex)
            {
                ChairLog.Error($"Failed to inject fusion recipe '{recipe.Key}': {ex.Message}");
            }
        }
    }
}
