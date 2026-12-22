using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches on <see cref="TravelMgr"/> injecting custom advanced buffs, debuffs,
/// and custom buff text overrides registered via <see cref="Core.Buffs"/>.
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

    [HarmonyPatch("GetText")]
    [HarmonyPostfix]
    private static void GetText_Postfix(Il2CppSystem.Object buff, ref string __result)
    {
        if (buff == null) return;
        if (!TryGetBuffTypeAndId(buff, out var buffType, out var id)) return;

        if (Core.Buffs.TryGetText(buffType, id, out var text))
            __result = text;
    }

    internal static bool TryGetBuffTypeAndId(Il2CppSystem.Object buff, out BuffType buffType, out int id)
    {
        var type = buff.GetIl2CppType();
        if (type == Il2CppType.Of<AdvBuff>())
        {
            buffType = BuffType.AdvancedBuff;
            id = (int)((Il2CppObjectBase)buff).Unbox<AdvBuff>();
            return true;
        }
        if (type == Il2CppType.Of<UltiBuff>())
        {
            buffType = BuffType.UltimateBuff;
            id = (int)((Il2CppObjectBase)buff).Unbox<UltiBuff>();
            return true;
        }
        if (type == Il2CppType.Of<TravelDebuff>())
        {
            buffType = BuffType.Debuff;
            id = (int)((Il2CppObjectBase)buff).Unbox<TravelDebuff>();
            return true;
        }

        buffType = default;
        id = -1;
        return false;
    }
}
