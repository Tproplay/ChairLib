using System.Text.RegularExpressions;
using HarmonyLib;

namespace ChairLib.Patches;

/// <summary>
/// Harmony patches on <see cref="AlmanacDataLoader"/> injecting custom plant and zombie
/// almanac text entries from <see cref="Core.Almanac"/>.
/// </summary>
[HarmonyPatch(typeof(AlmanacDataLoader))]
internal static class AlmanacDataLoaderPatches
{
    private static readonly Regex ParenSuffixRegex = new(@"[\(（][^()（）]*[\)）]", RegexOptions.Compiled);

    [HarmonyPatch("LoadPlantData")]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    private static void LoadPlantData_Postfix()
    {
        if (AlmanacDataLoader.plantDatas == null) return;

        foreach (var kvp in Core.Almanac.Plants)
        {
            var plantType = kvp.Key;
            var source = kvp.Value;
            bool exists = AlmanacDataLoader.plantDatas.ContainsKey(plantType);
            PlantInfo target = exists ? AlmanacDataLoader.plantDatas[plantType] : new PlantInfo();
            target ??= new PlantInfo();

            string cleanName = ParenSuffixRegex.Replace(source.Name, string.Empty).TrimEnd();
            // Native almanac title appends "(ID)" directly, so keep one trailing space.
            target.name = cleanName.Length > 0 ? cleanName + " " : string.Empty;
            target.info = source.Info;
            target.introduce = source.Introduce;
            target.seedType = (int)source.PlantType;
            target.cost = source.Cost;

            if (exists)
                AlmanacDataLoader.plantDatas[plantType] = target;
            else
                AlmanacDataLoader.plantDatas.Add(plantType, target);
        }
    }

    [HarmonyPatch("LoadZombieData")]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    private static void LoadZombieData_Postfix()
    {
        if (AlmanacDataLoader.zombieDatas == null) return;

        foreach (var kvp in Core.Almanac.Zombies)
        {
            var zombieType = kvp.Key;
            var source = kvp.Value;

            if (source.RawInfo != null)
            {
                AlmanacDataLoader.zombieDatas[zombieType] = source.RawInfo;
                continue;
            }

            bool exists = AlmanacDataLoader.zombieDatas.ContainsKey(zombieType);
            ZombieInfo target = exists ? AlmanacDataLoader.zombieDatas[zombieType] : new ZombieInfo();
            target ??= new ZombieInfo();

            target.name = ParenSuffixRegex.Replace(source.Name, string.Empty).TrimEnd();
            target.info = source.Info;
            target.introduce = source.Introduce;
            target.theZombieType = source.ZombieType;

            if (exists)
                AlmanacDataLoader.zombieDatas[zombieType] = target;
            else
                AlmanacDataLoader.zombieDatas.Add(zombieType, target);
        }
    }
}
