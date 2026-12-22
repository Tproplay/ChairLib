using System;
using System.Collections.Generic;

namespace ChairLib.Registry;

/// <summary>
/// Centralized registry for custom plant interaction events (bucket/item usage and fertilize upgrades).
/// </summary>
public sealed class InteractionRegistry
{
    private readonly Dictionary<(PlantType Plant, BucketType Bucket), Action<Plant>> _useItemEvents = new();
    private readonly Dictionary<PlantType, Action<Plant>> _useFertilizeEvents = new();

    public void RegisterUseItem(PlantType plantType, BucketType bucketType, Action<Plant> action)
    {
        if (action == null) return;
        _useItemEvents[(plantType, bucketType)] = action;
    }

    public bool TryGetUseItem(PlantType plantType, BucketType bucketType, out Action<Plant> action)
        => _useItemEvents.TryGetValue((plantType, bucketType), out action!);

    public void RegisterUseFertilize(PlantType plantType, Action<Plant> action)
    {
        if (action == null) return;
        _useFertilizeEvents[plantType] = action;
    }

    public void RegisterUseFertilize(PlantType plantType, PlantType resultPlantType)
    {
        RegisterUseFertilize(plantType, plant =>
        {
            if (plant == null || CreatePlant.Instance == null) return;
            CreatePlant.Instance.SetPlant(plant.thePlantColumn, plant.thePlantRow, resultPlantType);
        });
    }

    public bool TryGetUseFertilize(PlantType plantType, out Action<Plant> action)
        => _useFertilizeEvents.TryGetValue(plantType, out action!);
}
