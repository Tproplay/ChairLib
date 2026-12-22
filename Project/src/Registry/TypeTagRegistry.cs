using System.Collections.Generic;
using ChairLib.Models;

namespace ChairLib.Registry;

/// <summary>
/// Centralized registry for plant and zombie <see cref="TypeMgr"/> trait flags,
/// including skin-scoped tri-state overrides (<c>null</c> = inherit native, <c>true</c>/<c>false</c> = force).
/// </summary>
public sealed class TypeTagRegistry
{
    private readonly Dictionary<PlantType, PlantTypeTag> _plantTags = new();
    private readonly Dictionary<(PlantType Plant, int SkinIndex, PlantTypeTag Tag), bool> _plantSkinOverrides = new();
    private readonly Dictionary<ZombieType, ZombieTypeTag> _zombieTags = new();

    /// <summary>Adds one or more trait flags to a plant type.</summary>
    public void AddPlantTags(PlantType plantType, PlantTypeTag tags)
    {
        if (tags == PlantTypeTag.None) return;
        _plantTags.TryGetValue(plantType, out var existing);
        _plantTags[plantType] = existing | tags;
    }

    /// <summary>Removes one or more trait flags from a plant type.</summary>
    public void RemovePlantTags(PlantType plantType, PlantTypeTag tags)
    {
        if (!_plantTags.TryGetValue(plantType, out var existing)) return;
        var updated = existing & ~tags;
        if (updated == PlantTypeTag.None)
            _plantTags.Remove(plantType);
        else
            _plantTags[plantType] = updated;
    }

    /// <summary>
    /// Sets a tri-state override for a specific plant trait when <paramref name="skinIndex"/> is active
    /// (<c>null</c> removes the override).
    /// </summary>
    public void SetPlantSkinOverride(PlantType plantType, int skinIndex, PlantTypeTag singleTag, bool? value)
    {
        var key = (plantType, skinIndex, singleTag);
        if (value.HasValue)
            _plantSkinOverrides[key] = value.Value;
        else
            _plantSkinOverrides.Remove(key);
    }

    /// <summary>Adds one or more trait flags to a zombie type.</summary>
    public void AddZombieTags(ZombieType zombieType, ZombieTypeTag tags)
    {
        if (tags == ZombieTypeTag.None) return;
        _zombieTags.TryGetValue(zombieType, out var existing);
        _zombieTags[zombieType] = existing | tags;
    }

    /// <summary>Removes one or more trait flags from a zombie type.</summary>
    public void RemoveZombieTags(ZombieType zombieType, ZombieTypeTag tags)
    {
        if (!_zombieTags.TryGetValue(zombieType, out var existing)) return;
        var updated = existing & ~tags;
        if (updated == ZombieTypeTag.None)
            _zombieTags.Remove(zombieType);
        else
            _zombieTags[zombieType] = updated;
    }

    /// <summary>
    /// Resolves whether a plant has a specific tag override for its currently active skin.
    /// Returns <c>true</c> if ChairLib overrides the native result (stored in <paramref name="result"/>),
    /// or <c>false</c> to fall through to native <see cref="TypeMgr"/>.
    /// </summary>
    public bool TryResolvePlantTag(PlantType plantType, PlantTypeTag tag, out bool result)
    {
        if (_plantTags.TryGetValue(plantType, out var flags) && (flags & tag) != 0)
        {
            result = true;
            return true;
        }

        int activeSkinIndex = Core.Skins.GetSavedSkinIndex((int)plantType) ?? 0;
        if (_plantSkinOverrides.TryGetValue((plantType, activeSkinIndex, tag), out var overrideValue))
        {
            result = overrideValue;
            return true;
        }

        result = false;
        return false;
    }

    /// <summary>Returns <c>true</c> if ChairLib forces the given zombie trait flag.</summary>
    public bool HasZombieTag(ZombieType zombieType, ZombieTypeTag tag)
    {
        return _zombieTags.TryGetValue(zombieType, out var flags) && (flags & tag) != 0;
    }

    /// <summary>Returns <c>true</c> if the plant has any registered ChairLib tags or skin overrides.</summary>
    public bool HasAnyPlantOverride(PlantType plantType)
    {
        if (_plantTags.ContainsKey(plantType)) return true;
        foreach (var kvp in _plantSkinOverrides)
        {
            if (kvp.Key.Plant == plantType) return true;
        }
        return false;
    }

    /// <summary>Returns all plant types registered with the given trait flag.</summary>
    public IEnumerable<PlantType> GetPlantsWithTag(PlantTypeTag tag)
    {
        foreach (var kvp in _plantTags)
        {
            if ((kvp.Value & tag) != 0)
                yield return kvp.Key;
        }
    }
}
