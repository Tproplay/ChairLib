using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patch on <see cref="Bullet.Tick"/> for custom bullet movement behaviors.
/// </summary>
[HarmonyPatch(typeof(Bullet))]
internal static class BulletPatches
{
    [HarmonyPatch(nameof(Bullet.Tick))]
    [HarmonyPostfix]
    private static void Tick_Postfix(Bullet __instance)
    {
        if (__instance == null) return;
        if (Core.Bullets.TryGetMovingWay((int)__instance.MoveWay, out var tickAction))
        {
            tickAction(__instance);
        }
    }
}
