using ChairLib.Models;
using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches on <see cref="TypeMgr"/> delegating plant and zombie trait queries
/// to <see cref="Core.TypeTags"/>.
/// </summary>
[HarmonyPatch(typeof(TypeMgr))]
internal static class TypeMgrPatches
{
    private static bool CheckPlant(PlantType plantType, PlantTypeTag tag, ref bool result)
    {
        if (!Core.TypeTags.TryResolvePlantTag(plantType, tag, out var resolved))
            return true;
        result = resolved;
        return false;
    }

    private static bool CheckZombie(ZombieType zombieType, ZombieTypeTag tag, ref bool result)
    {
        if (!Core.TypeTags.HasZombieTag(zombieType, tag))
            return true;
        result = true;
        return false;
    }

    [HarmonyPrefix, HarmonyPatch("BigNut")]
    private static bool BigNut_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.BigNut, ref __result);

    [HarmonyPrefix, HarmonyPatch("DoubleBoxPlants")]
    private static bool DoubleBoxPlants_Prefix(ref PlantType thePlantType, ref bool __result)
        => CheckPlant(thePlantType, PlantTypeTag.DoubleBox, ref __result);

    [HarmonyPrefix, HarmonyPatch("FlyingPlants")]
    private static bool FlyingPlants_Prefix(ref PlantType thePlantType, ref bool __result)
        => CheckPlant(thePlantType, PlantTypeTag.Flying, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsCaltrop")]
    private static bool IsCaltrop_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.Caltrop, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsFirePlant")]
    private static bool IsFirePlant_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.Fire, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsIcePlant")]
    private static bool IsIcePlant_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.Ice, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsMagnetPlants")]
    private static bool IsMagnetPlants_Prefix(ref PlantType thePlantType, ref bool __result)
        => CheckPlant(thePlantType, PlantTypeTag.Magnet, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsNut")]
    private static bool IsNut_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.Nut, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsPlantern")]
    private static bool IsPlantern_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.Plantern, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsPot")]
    private static bool IsPot_Prefix(ref PlantType thePlantType, ref bool __result)
        => CheckPlant(thePlantType, PlantTypeTag.Pot, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsPotatoMine")]
    private static bool IsPotatoMine_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.PotatoMine, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsPuff")]
    private static bool IsPuff_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.Puff, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsPumpkin")]
    private static bool IsPumpkin_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.Pumpkin, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsSmallRangeLantern")]
    private static bool IsSmallRangeLantern_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.SmallRangeLantern, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsPurplePlant")]
    private static bool IsPurplePlant_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.PurplePlant, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsSpickRock")]
    private static bool IsSpickRock_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.SpickRock, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsTallNut")]
    private static bool IsTallNut_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.TallNut, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsTangkelp")]
    private static bool IsTangkelp_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.Tangkelp, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsWaterPlant")]
    private static bool IsWaterPlant_Prefix(ref PlantType theSeedType, ref bool __result)
        => CheckPlant(theSeedType, PlantTypeTag.Water, ref __result);

    [HarmonyPrefix, HarmonyPatch("UmbrellaPlants")]
    private static bool UmbrellaPlants_Prefix(ref PlantType thePlantType, ref bool __result)
        => CheckPlant(thePlantType, PlantTypeTag.Umbrella, ref __result);

    [HarmonyPrefix, HarmonyPatch("BigZombie")]
    private static bool BigZombie_Prefix(ref ZombieType theZombieType, ref bool __result)
        => CheckZombie(theZombieType, ZombieTypeTag.Big, ref __result);

    [HarmonyPrefix, HarmonyPatch("IsDriverZombie")]
    private static bool IsDriverZombie_Prefix(ref ZombieType theZombieType, ref bool __result)
        => CheckZombie(theZombieType, ZombieTypeTag.Driver, ref __result);

    [HarmonyPrefix, HarmonyPatch("GetPlantTag")]
    private static bool GetPlantTag_Prefix(ref Plant plant)
    {
        if (plant == null) return true;
        var type = plant.thePlantType;
        bool isCustom = Core.Plants.TryGet((int)type, out _);
        if (!isCustom && !Core.TypeTags.HasAnyPlantOverride(type))
            return true;

        plant.plantTag = new Plant.PlantTag
        {
            icePlant          = TypeMgr.IsIcePlant(type),
            caltropPlant      = TypeMgr.IsCaltrop(type),
            doubleBoxPlant    = TypeMgr.DoubleBoxPlants(type),
            firePlant         = TypeMgr.IsFirePlant(type),
            flyingPlant       = TypeMgr.FlyingPlants(type),
            lanternPlant      = TypeMgr.IsPlantern(type),
            smallLanternPlant = TypeMgr.IsSmallRangeLantern(type),
            magnetPlant       = TypeMgr.IsMagnetPlants(type),
            nutPlant          = TypeMgr.IsNut(type),
            tallNutPlant      = TypeMgr.IsTallNut(type),
            potatoPlant       = TypeMgr.IsPotatoMine(type),
            potPlant          = TypeMgr.IsPot(type),
            puffPlant         = TypeMgr.IsPuff(type),
            pumpkinPlant      = TypeMgr.IsPumpkin(type),
            spickRockPlant    = TypeMgr.IsSpickRock(type),
            tanglekelpPlant   = TypeMgr.IsTangkelp(type),
            waterPlant        = TypeMgr.IsWaterPlant(type),
        };
        return false;
    }
}
