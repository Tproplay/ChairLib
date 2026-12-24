using ChairLib.Assets;
using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches on <see cref="CreatePlant"/> for custom plant tag initialization,
/// conditional BanMix rules, and ultimate / strong-ultimate travel restrictions.
/// </summary>
[HarmonyPatch(typeof(CreatePlant))]
internal static class CreatePlantPatches
{
    [HarmonyPostfix]
    [HarmonyPatch("SetPlant")]
    private static void SetPlant_Postfix(ref Plant __result)
    {
        if (__result == null) return;
        AtlasSkinCloner.TrackPlant(__result);
        var type = __result.thePlantType;
        if (Core.Plants.TryGet((int)type, out _) || Core.TypeTags.HasAnyPlantOverride(type))
        {
            TypeMgr.GetPlantTag(__result);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch("Lim")]
    private static void Lim_Prefix(ref PlantType theSeedType, ref bool __state)
    {
        __state = false;
        if (!Core.Gameplay.TryGetBanMixRule(theSeedType, out var rule)) return;
        if (!rule.CanMix())
        {
            InGameTextPatches.BeginSuppressUnlockHint();
            __state = true;
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch("Lim")]
    private static void Lim_Postfix(ref PlantType theSeedType, ref bool __result, bool __state)
    {
        if (!Core.Gameplay.TryGetBanMixRule(theSeedType, out var rule)) return;

        if (!__state)
        {
            rule.OnAllowed?.Invoke();
            return;
        }

        __result = true;
        rule.OnBlocked?.Invoke();
    }

    [HarmonyFinalizer]
    [HarmonyPatch("Lim")]
    private static void Lim_Finalizer(bool __state)
    {
        if (__state)
            InGameTextPatches.EndSuppressUnlockHint();
    }

    [HarmonyPostfix]
    [HarmonyPatch("LimTravel")]
    private static void LimTravel_Postfix(CreatePlant __instance, ref PlantType theSeedType, ref bool __result)
    {
        if (__instance == null || __instance.board == null) return;

        var boardTag = __instance.board.boardTag;
        bool isTravelAllowed = boardTag.enableAllTravelPlant || boardTag.enableTravelPlant || boardTag.isTravel;
        if (TravelMgr.Instance != null && Board.Instance != null && Board.Instance.boardTag.isTravel)
            isTravelAllowed = true;

        if (Core.Gameplay.IsUltimatePlant(theSeedType) && !isTravelAllowed)
        {
            __result = true;
            InGameTextPatches.Show("This fusion is only available in Travel or Abyss mode.", 3f);
        }

        if (!Core.Gameplay.StrongUltimatePlants.TryGetValue(theSeedType, out var unlockId))
            return;

        if (!boardTag.enableAllTravelPlant && !boardTag.enableTravelPlant && !boardTag.isSuperRandom && !boardTag.isUltimateSuperRandom)
        {
            __result = true;
            InGameTextPatches.Show("This fusion is only available in Travel or Abyss mode.", 4f);
            return;
        }

        bool isUnlocked = TravelMgr.Instance == null ||
                          boardTag.enableAllTravelPlant ||
                          boardTag.isSuperRandom ||
                          boardTag.isUltimateSuperRandom ||
                          TravelMgr.Instance.data.unlockedPlants.Contains((TravelUnlocks)unlockId);

        // Only block when locked; never overwrite a vanilla __result = true rejection back to false.
        if (!isUnlocked)
        {
            __result = true;
            InGameTextPatches.Show("This fusion must be unlocked first.", 4f);
        }
    }
}
