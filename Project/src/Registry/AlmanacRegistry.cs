using System.Collections.Generic;
using ChairLib.Models;

namespace ChairLib.Registry;

/// <summary>
/// Centralized registry for custom plant/zombie almanac entries and display names.
/// </summary>
public sealed class AlmanacRegistry
{
    private readonly Dictionary<PlantType, PlantAlmanacEntry> _plants = new();
    private readonly Dictionary<ZombieType, ZombieAlmanacEntry> _zombies = new();
    private readonly Dictionary<PlantType, string> _plantNames = new();
    private readonly Dictionary<ZombieType, string> _zombieNames = new();

    public IReadOnlyDictionary<PlantType, PlantAlmanacEntry> Plants => _plants;
    public IReadOnlyDictionary<ZombieType, ZombieAlmanacEntry> Zombies => _zombies;
    public IReadOnlyDictionary<PlantType, string> PlantNames => _plantNames;
    public IReadOnlyDictionary<ZombieType, string> ZombieNames => _zombieNames;

    public void RegisterPlant(PlantType plantType, string name, string info, string introduce = "", string cost = "")
    {
        _plants[plantType] = new PlantAlmanacEntry
        {
            PlantType = plantType,
            Name = name ?? string.Empty,
            Info = info ?? string.Empty,
            Introduce = introduce ?? string.Empty,
            Cost = cost ?? string.Empty,
        };
        if (!string.IsNullOrEmpty(name))
            _plantNames[plantType] = name;
    }

    public void RegisterZombie(ZombieType zombieType, string name, string info, string introduce = "")
    {
        _zombies[zombieType] = new ZombieAlmanacEntry
        {
            ZombieType = zombieType,
            Name = name ?? string.Empty,
            Info = info ?? string.Empty,
            Introduce = introduce ?? string.Empty,
        };
        if (!string.IsNullOrEmpty(name))
            _zombieNames[zombieType] = name;
    }

    public void RegisterZombie(ZombieType zombieType, ZombieInfo rawInfo)
    {
        _zombies[zombieType] = new ZombieAlmanacEntry
        {
            ZombieType = zombieType,
            Name = rawInfo?.name ?? string.Empty,
            Info = rawInfo?.info ?? string.Empty,
            Introduce = rawInfo?.introduce ?? string.Empty,
            RawInfo = rawInfo,
        };
    }

    public void SetPlantName(PlantType plantType, string name)
    {
        _plantNames[plantType] = name ?? string.Empty;
    }

    public void SetZombieName(ZombieType zombieType, string name)
    {
        _zombieNames[zombieType] = name ?? string.Empty;
    }

    public bool TryGetPlantName(PlantType plantType, out string name)
        => _plantNames.TryGetValue(plantType, out name!);

    public bool TryGetZombieName(ZombieType zombieType, out string name)
        => _zombieNames.TryGetValue(zombieType, out name!);
}
