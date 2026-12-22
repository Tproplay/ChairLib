using ChairLib.Runtime;
using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches exposing custom advanced buffs, ultimate buffs, and debuffs
/// in <see cref="TravelLookMenu"/> and <see cref="TravelBuffOptionButton"/>.
/// </summary>
[HarmonyPatch(typeof(TravelLookMenu))]
internal static class TravelLookMenuPatches
{
    [HarmonyPatch("GetAdvBuffs")]
    [HarmonyPostfix]
    private static void GetAdvBuffs_Postfix(TravelLookMenu __instance, ref Il2CppSystem.Collections.Generic.List<AdvBuff> __result)
    {
        if (__instance == null || !__instance.showAll || __result == null) return;
        foreach (var kvp in Core.Buffs.AdvancedBuffs)
            __result.Add((AdvBuff)kvp.Key);
    }

    [HarmonyPatch("GetDebuffs")]
    [HarmonyPostfix]
    private static void GetDebuffs_Postfix(TravelLookMenu __instance, ref Il2CppSystem.Collections.Generic.List<TravelDebuff> __result)
    {
        if (__instance == null || !__instance.showAll || __result == null) return;
        foreach (var kvp in Core.Buffs.Debuffs)
            __result.Add((TravelDebuff)kvp.Key);
    }

    [HarmonyPatch("GetUltiBuffs")]
    [HarmonyPostfix]
    private static void GetUltiBuffs_Postfix(
        TravelLookMenu __instance,
        ref Il2CppSystem.ValueTuple<Il2CppSystem.Collections.Generic.List<UltiBuff>, Il2CppSystem.Collections.Generic.List<UltiBuff>> __result)
    {
        if (__instance == null || !__instance.showAll || __result == null) return;
        foreach (var kvp in Core.Buffs.UltimateBuffs)
        {
            var buff = (UltiBuff)kvp.Key;
            __result.Item1?.Add(buff);
            __result.Item2?.Add(buff);
        }
    }
}

[HarmonyPatch(typeof(TravelBuffOptionButton))]
internal static class TravelBuffOptionButtonPatches
{
    private const string BuffTypeKey = "ChairLib_BuffOptionType";
    private const string BuffIdKey = "ChairLib_BuffOptionId";

    [HarmonyPatch("SetBuff")]
    [HarmonyPrefix]
    private static void SetBuff_Prefix(TravelBuffOptionButton __instance, Il2CppSystem.Object buff)
    {
        if (__instance == null || buff == null) return;
        if (!TravelBuffPatches.TryGetBuffTypeAndId(buff, out var buffType, out var id)) return;

        __instance.SetData(BuffTypeKey, buffType);
        __instance.SetData(BuffIdKey, id);
    }

    [HarmonyPatch("SetPlant", new System.Type[] { })]
    [HarmonyPostfix]
    private static void SetPlant_Postfix(TravelBuffOptionButton __instance)
    {
        if (__instance == null) return;
        var rawType = __instance.GetData(BuffTypeKey);
        var rawId = __instance.GetData(BuffIdKey);
        if (rawType is not BuffType buffType || rawId is not int id) return;
        if (buffType != BuffType.UltimateBuff) return;

        if (!Core.Buffs.UltimateBuffs.TryGetValue(id, out var def)) return;
        var iconPlant = (int)def.PlantType == -1 ? (PlantType)254 : def.PlantType;
        __instance.SetPlant(iconPlant);
    }
}
