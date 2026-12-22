using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches supporting custom levels across <see cref="WaveManager"/>,
/// <see cref="ConveyManager"/>, <see cref="InitBoard"/>, and <see cref="SynergyDisplay"/>.
/// </summary>
[HarmonyPatch(typeof(WaveManager))]
internal static class WaveManagerPatches
{
    [HarmonyPatch("GetMaxWave")]
    [HarmonyPostfix]
    private static void GetMaxWave_Postfix(ref int __result)
    {
        if (Core.Levels.TryGetCurrent(out var level))
            __result = level.WaveCount;
    }
}

[HarmonyPatch(typeof(ConveyManager))]
internal static class ConveyManagerPatches
{
    [HarmonyPatch("Awake")]
    [HarmonyPostfix]
    private static void Awake_Postfix(ConveyManager __instance)
    {
        if (__instance == null || !Core.Levels.TryGetCurrent(out var level) || !level.IsConveyor)
            return;

        var cards = level.ConveyBeltPlants();
        if (cards == null || cards.Count == 0) return;

        __instance.plants = ToIl2CppList(cards);
    }

    [HarmonyPatch("GetCardPool")]
    [HarmonyPostfix]
    private static void GetCardPool_Postfix(ref Il2CppSystem.Collections.Generic.List<PlantType> __result)
    {
        if (!Core.Levels.TryGetCurrent(out var level) || !level.IsConveyor)
            return;

        var cards = level.ConveyBeltPlants();
        if (cards == null || cards.Count == 0) return;

        __result = ToIl2CppList(cards);
    }

    private static Il2CppSystem.Collections.Generic.List<PlantType> ToIl2CppList(List<PlantType> source)
    {
        var list = new Il2CppSystem.Collections.Generic.List<PlantType>();
        for (int i = 0; i < source.Count; i++)
            list.Add(source[i]);
        return list;
    }
}

[HarmonyPatch(typeof(InitBoard))]
internal static class InitBoardPatches
{
    [HarmonyPatch("PreSelectCard")]
    [HarmonyPostfix]
    private static void PreSelectCard_Postfix(InitBoard __instance)
    {
        if (__instance == null || !Core.Levels.TryGetCurrent(out var level))
            return;

        var cards = level.PreSelectCards();
        if (cards == null) return;
        for (int i = 0; i < cards.Count; i++)
            __instance.PreSelect(cards[i]);
    }

    [HarmonyPatch("RightMoveCamera")]
    [HarmonyPostfix]
    private static void RightMoveCamera_Postfix()
    {
        if (!Core.Levels.TryGetCurrent(out var level) || GameAPP.Instance == null)
            return;

        var travelMgr = GameAPP.Instance.GetComponent<TravelMgr>() ?? GameAPP.Instance.gameObject.AddComponent<TravelMgr>();
        var data = travelMgr?.data;
        if (data == null) return;

        var advBuffs = level.AdvBuffs();
        if (advBuffs != null)
        {
            for (int i = 0; i < advBuffs.Count; i++)
            {
                if (advBuffs[i] >= 0)
                    data.advBuffs.Add((AdvBuff)advBuffs[i]);
            }
        }

        var ultiBuffs = level.UltiBuffs();
        if (ultiBuffs != null)
        {
            for (int i = 0; i < ultiBuffs.Count; i++)
            {
                var (id, lvl) = ultiBuffs[i];
                if (id < 0 || lvl < 0) continue;
                data.ultiBuffs.Add((UltiBuff)id);
                if (lvl > 1)
                    data.ultiBuffs_lv2.Add((UltiBuff)id);
            }
        }

        var debuffs = level.Debuffs();
        if (debuffs != null)
        {
            for (int i = 0; i < debuffs.Count; i++)
            {
                if (debuffs[i] >= 0)
                    data.travelDebuffs.Add((TravelDebuff)debuffs[i]);
            }
        }
    }
}

[HarmonyPatch(typeof(SynergyDisplay))]
internal static class SynergyDisplayPatches
{
    [HarmonyPatch("Start")]
    [HarmonyPrefix]
    private static void Start_Prefix()
    {
        if (!Core.Levels.TryGetCurrent(out _))
            return;

        if (SynergyManager.Instance != null)
        {
            var go = SynergyManager.Instance.gameObject;
            UnityEngine.Object.Destroy(SynergyManager.Instance);
            SynergyManager._instance = go.AddComponent<SynergyManager>();
        }

        if (TravelMgr.Instance != null)
        {
            var go = TravelMgr.Instance.gameObject;
            UnityEngine.Object.Destroy(TravelMgr.Instance);
            TravelMgr._instance = go.AddComponent<TravelMgr>();
        }
    }
}
