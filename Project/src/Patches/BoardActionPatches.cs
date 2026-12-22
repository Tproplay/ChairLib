using System;
using ChairLib.Platform;
using HarmonyLib;
using UnityEngine;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patch on <see cref="BoardAction.CreateCherryExplode"/> for custom cherry-bomb explosion prefabs.
/// </summary>
[HarmonyPatch(typeof(BoardAction))]
internal static class BoardActionPatches
{
    [HarmonyPatch("CreateCherryExplode")]
    [HarmonyPrefix]
    private static bool CreateCherryExplode_Prefix(
        Board __instance,
        ref Vector2 v,
        ref int theRow,
        ref CherryBombType bombType,
        ref int damage,
        ref PlantType fromType,
        ref Action<Zombie> action,
        ref bool immediately,
        ref BombCherry __result)
    {
        if (__instance == null || !Core.Media.TryGetCherryBomb(bombType, out var cherry))
            return true;

        try
        {
            var manager = ParticleManager.Instance ?? ParticleManager.GetOrCreate(__instance.transform);
            if (manager != null && cherry.Prefab != null)
            {
                manager.Spawn(cherry.Prefab, new Vector3(v.x, v.y, 0f), 11, true, default, null);
            }

            ScreenShake.TriggerShake(0.15f);
            GameAPP.PlaySound(40, 0.5f, 1f);

            var bomb = new BombCherry
            {
                board = __instance,
                damageToZombie = damage,
                bombRow = theRow,
                bombType = bombType,
                zombieAction = action,
                bombPosition = v,
                fromType = fromType,
                targetPlant = null,
            };

            if (immediately)
                ChairLog.Warn($"Instant explode requested for custom CherryBomb({(int)bombType}), skipping Explode(null) to prevent NRE.");

            __result = bomb;
            return false;
        }
        catch (Exception ex)
        {
            ChairLog.Error($"Failed to trigger custom CherryBomb({(int)bombType}): {ex.Message}");
            return true;
        }
    }
}
