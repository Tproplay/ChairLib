using System;
using System.Collections.Generic;
using ChairLib.Models;

namespace ChairLib.Registry;

/// <summary>
/// Centralized registry for custom Travel buffs, debuffs, text overrides, and buff almanac metadata.
/// </summary>
public sealed class BuffRegistry
{
    private int _nextAdvId = 10000;
    private int _nextUltiId = 10000;
    private int _nextDebuffId = 10000;

    private readonly Dictionary<int, CustomBuffDefinition> _advancedBuffs = new();
    private readonly Dictionary<int, CustomBuffDefinition> _ultimateBuffs = new();
    private readonly Dictionary<int, CustomDebuffDefinition> _debuffs = new();
    private readonly Dictionary<(BuffType Type, int Id), string> _texts = new();
    private readonly Dictionary<(BuffType Type, int Id), BuffAlmanacEntry> _almanacEntries = new();

    public IReadOnlyDictionary<int, CustomBuffDefinition> AdvancedBuffs => _advancedBuffs;
    public IReadOnlyDictionary<int, CustomBuffDefinition> UltimateBuffs => _ultimateBuffs;
    public IReadOnlyDictionary<int, CustomDebuffDefinition> Debuffs => _debuffs;
    public IReadOnlyDictionary<(BuffType Type, int Id), BuffAlmanacEntry> AlmanacEntries => _almanacEntries;

    public int RegisterAdvancedBuff(string text, Func<bool>? canUnlock = null, int cost = 0, PlantType plantType = default)
    {
        int id = _nextAdvId++;
        var def = new CustomBuffDefinition
        {
            Id = id,
            BuffType = BuffType.AdvancedBuff,
            Text = text ?? string.Empty,
            Cost = cost,
            PlantType = plantType,
            CanUnlock = canUnlock ?? (static () => true),
        };
        _advancedBuffs[id] = def;
        _texts[(BuffType.AdvancedBuff, id)] = def.Text;
        return id;
    }

    public int RegisterUltimateBuff(string text, Func<bool>? canUnlock = null, int cost = 0, PlantType plantType = default)
    {
        int id = _nextUltiId++;
        var def = new CustomBuffDefinition
        {
            Id = id,
            BuffType = BuffType.UltimateBuff,
            Text = text ?? string.Empty,
            Cost = cost,
            PlantType = plantType,
            CanUnlock = canUnlock ?? (static () => true),
        };
        _ultimateBuffs[id] = def;
        _texts[(BuffType.UltimateBuff, id)] = def.Text;
        return id;
    }

    public int RegisterDebuff(string text, Func<bool>? canUnlock = null, ZombieType zombieType = default)
    {
        int id = _nextDebuffId++;
        var def = new CustomDebuffDefinition
        {
            Id = id,
            Text = text ?? string.Empty,
            ZombieType = zombieType,
            CanUnlock = canUnlock ?? (static () => true),
        };
        _debuffs[id] = def;
        _texts[(BuffType.Debuff, id)] = def.Text;
        return id;
    }

    public void SetAlmanacCategory(BuffType buffType, int id, AlmanacBuffCategory category, PlantType plantIcon = default, ZombieType zombieIcon = default)
    {
        _almanacEntries[(buffType, id)] = new BuffAlmanacEntry
        {
            BuffType = buffType,
            Id = id,
            Category = category,
            PlantIcon = plantIcon,
            ZombieIcon = zombieIcon,
        };
    }

    public bool TryGetText(BuffType buffType, int id, out string text)
        => _texts.TryGetValue((buffType, id), out text!);
}
