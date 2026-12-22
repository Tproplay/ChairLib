using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches on <see cref="TravelMgr"/> injecting custom advanced buffs and debuffs
/// registered via <see cref="Core.Buffs"/>.
/// </summary>
[HarmonyPatch(typeof(TravelMgr))]
internal static class TravelBuffPatches
{
    [HarmonyPatch("GetAdvancedBuffPool")]
    [HarmonyPostfix]
    private static void GetAdvancedBuffPool_Postfix(ref Il2CppSystem.Collections.Generic.List<AdvBuff> __result)
    {
        if (__result == null || TravelMgr.Instance == null) return;

        foreach (var kvp in Core.Buffs.AdvancedBuffs)
        {
            var def = kvp.Value;
            var buff = (AdvBuff)def.Id;
            if (def.CanUnlock() && !TravelMgr.Instance.data.advBuffs.Contains(buff))
                __result.Add(buff);
        }
    }

    [HarmonyPatch("GetDebuffPool")]
    [HarmonyPostfix]
    private static void GetDebuffPool_Postfix(ref Il2CppSystem.Collections.Generic.List<TravelDebuff> __result)
    {
        if (__result == null || TravelMgr.Instance == null) return;

        foreach (var kvp in Core.Buffs.Debuffs)
        {
            var def = kvp.Value;
            var debuff = (TravelDebuff)def.Id;
            if (def.CanUnlock() && !TravelMgr.Instance.data.travelDebuffs.Contains(debuff))
                __result.Add(debuff);
        }
    }
}
