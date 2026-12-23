using System;
using System.Collections.Generic;
using System.Reflection;
using ChairLib.Models;
using ChairLib.Platform;
using HarmonyLib;
using UnityEngine;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches supporting custom levels across <see cref="WaveManager"/>,
/// <see cref="ConveyManager"/>, <see cref="InitBoard"/>, <see cref="Board"/>,
/// <see cref="InitZombieList"/>, <c>InGameUI</c>, and <see cref="SynergyDisplay"/>.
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

[HarmonyPatch(typeof(InitZombieList))]
internal static class InitZombieListPatches
{
    private static PropertyInfo? _zombieToSpawnsProp;
    private static FieldInfo? _zombieToSpawnsField;
    private static MethodInfo? _addMethod;
    private static bool _resolved;

    [HarmonyPatch("PickZombie")]
    [HarmonyPrefix]
    private static void PickZombie_Prefix()
    {
        if (!Core.Levels.TryGetCurrent(out var level)) return;

        var allowed = level.AllowedZombies();
        if (allowed == null || allowed.Count == 0) return;

        try
        {
            if (!_resolved)
            {
                _resolved = true;
                var type = typeof(InitZombieList);
                _zombieToSpawnsProp = type.GetProperty("zombieToSpawns", BindingFlags.Public | BindingFlags.Static);
                _zombieToSpawnsField = type.GetField("zombieToSpawns", BindingFlags.Public | BindingFlags.Static);
            }

            object? set = _zombieToSpawnsProp?.GetValue(null) ?? _zombieToSpawnsField?.GetValue(null);
            if (set == null) return;

            _addMethod ??= set.GetType().GetMethod("Add", new[] { typeof(ZombieType) });
            if (_addMethod == null) return;

            for (int i = 0; i < allowed.Count; i++)
                _addMethod.Invoke(set, new object[] { allowed[i] });
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to inject AllowedZombies for custom level '{level.Name}': {ex.Message}");
        }
    }
}

[HarmonyPatch(typeof(Board))]
internal static class BoardLevelPatches
{
    [HarmonyPatch("Start")]
    [HarmonyPostfix]
    private static void Start_Postfix(Board __instance)
    {
        if (__instance == null || !Core.Levels.TryGetCurrent(out var level))
            return;

        try
        {
            __instance.theSun = level.StartingSun;

            var initialPlants = level.InitialPlants();
            if (initialPlants != null && CreatePlant.Instance != null)
            {
                for (int i = 0; i < initialPlants.Count; i++)
                {
                    var (col, row, plantType) = initialPlants[i];
                    CreatePlant.Instance.SetPlant(col, row, plantType);
                }
            }

            level.OnBoardStart?.Invoke(__instance);
        }
        catch (Exception ex)
        {
            ChairLog.Error($"Failed to initialize custom level '{level.Name}': {ex.Message}");
        }
    }
}

/// <summary>
/// Late-bound patch for <c>InitBoard.Start</c>; skipped cleanly on game builds where it is absent.
/// </summary>
[HarmonyPatch]
internal static class InitBoardStartPatches
{
    private static MethodInfo? _targetMethod;
    private static bool _resolved;

    private static bool Prepare() => Resolve() != null;

    private static MethodBase? TargetMethod() => Resolve();

    private static MethodInfo? Resolve()
    {
        if (_resolved) return _targetMethod;
        _resolved = true;
        _targetMethod = typeof(InitBoard).GetMethod(
            "Start",
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return _targetMethod;
    }

    [HarmonyPostfix]
    private static void Postfix(InitBoard __instance)
    {
        if (__instance == null || !Core.Levels.TryGetCurrent(out var level))
            return;

        level.OnInitBoard?.Invoke(__instance);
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

/// <summary>
/// Late-bound patch for <c>InGameUI.SetUniqueText</c> to avoid a hard compile-time reference
/// on <c>Unity.TextMeshPro</c> when setting custom level titles.
/// </summary>
[HarmonyPatch]
internal static class InGameUILevelPatches
{
    private static MethodInfo? _targetMethod;
    private static MethodInfo? _changeStringMethod;
    private static bool _resolved;

    private static bool Prepare() => Resolve() != null;

    private static MethodBase? TargetMethod() => Resolve();

    private static MethodInfo? Resolve()
    {
        if (_resolved) return _targetMethod;
        _resolved = true;

        var uiType = typeof(InGameUI);
        _targetMethod = AccessTools.Method(uiType, "SetUniqueText");
        _changeStringMethod = AccessTools.Method(uiType, "ChangeString");
        return _targetMethod;
    }

    [HarmonyPostfix]
    private static void Postfix(object __instance, object T)
    {
        if (__instance == null || _changeStringMethod == null) return;
        if (!Core.Levels.TryGetCurrent(out var level) || string.IsNullOrEmpty(level.Name))
            return;

        try
        {
            _changeStringMethod.Invoke(__instance, new[] { T, level.Name });
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to set custom level title: {ex.Message}");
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
