using ChairLib.Assets;
using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches on <see cref="Plant"/> lifecycle events (OnMix callbacks and atlas skin tracking).
/// </summary>
[HarmonyPatch(typeof(Plant))]
internal static class PlantLifecyclePatches
{
    [HarmonyPostfix]
    [HarmonyPatch("Start")]
    private static void Start_Postfix(Plant __instance)
    {
        if (__instance == null) return;
        AtlasSkinCloner.TrackPlant(__instance);
        if (!Core.Gameplay.TryGetOnMixEvents(__instance.firstParent, __instance.secondParent, out var actions))
            return;

        for (int i = 0; i < actions.Count; i++)
            actions[i](__instance);
    }
}
