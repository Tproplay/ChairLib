using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patch on <see cref="Money.ReinforcePlant"/> for custom plant super skills.
/// </summary>
[HarmonyPatch(typeof(Money))]
internal static class MoneyPatches
{
    [HarmonyPrefix]
    [HarmonyPatch("ReinforcePlant")]
    private static bool ReinforcePlant_Prefix(Money __instance, ref Plant plant)
    {
        if (plant == null || !Core.Gameplay.TryGetSuperSkill(plant.thePlantType, out var skill))
            return true;

        int cost = skill.CostSelector(plant);
        if (Board.Instance == null || Board.Instance.theMoney < cost)
        {
            InGameTextPatches.Show($"Super skill requires {cost} coins.", 5f);
            return false;
        }

        if (plant.SuperSkill())
        {
            skill.Action(plant);
            plant.AnimSuperShoot();
            __instance.UsedEvent(plant.thePlantColumn, plant.thePlantRow, cost);
            __instance.OtherSuperSkill(plant);
        }
        return false;
    }
}
