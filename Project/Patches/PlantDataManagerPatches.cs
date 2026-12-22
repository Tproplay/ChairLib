using System;
using ChairLib.Platform;
using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patch on PlantDataManager.Init to inject custom plant runtime data
/// into PlantData_Default, PlantData_Modified, and unlocked dictionaries.
/// </summary>
[HarmonyPatch(typeof(PlantDataManager))]
internal static class PlantDataManagerPatches
{
    [HarmonyPatch(nameof(PlantDataManager.Init))]
    [HarmonyPostfix]
    private static void Init_Postfix()
    {
        foreach (var plant in Core.Plants.All)
        {
            try
            {
                var plantType = (PlantType)plant.AssignedId;
                var data = new PlantDataManager.PlantData
                {
                    thePlantType = plantType,
                    attackInterval = plant.AttackInterval,
                    produceInterval = plant.ProduceInterval,
                    attackDamage = plant.AttackDamage,
                    maxHealth = plant.MaxHealth,
                    cd = plant.Cooldown,
                    cost = plant.Cost,
                };

                PlantDataManager.PlantData_Default[plantType] = data;
                PlantDataManager.PlantData_Modified[plantType] = new PlantDataManager.PlantData(data);
                PlantDataManager.unlocked[plantType] = true;
            }
            catch (Exception ex)
            {
                ChairLog.Error($"Failed to inject PlantData for '{plant.Key}': {ex.Message}");
            }
        }
    }
}
