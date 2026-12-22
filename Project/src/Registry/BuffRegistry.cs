using System;
using System.Collections.Generic;
using ChairLib.Models;

namespace ChairLib.Registry;

/// <summary>
/// Centralized registry for custom Travel buffs, debuffs, text overrides, and buff almanac metadata.
/// Uses <see cref="IdAllocator"/> for collision-safe ID assignment.
/// </summary>
public sealed class BuffRegistry
{
    public const int DefaultStartId = 10000;

    private readonly IdAllocator _advAllocator = new("AdvBuff", DefaultStartId);
    private readonly IdAllocator _ultiAllocator = new("UltiBuff", DefaultStartId);
    private readonly IdAllocator _debuffAllocator = new("Debuff", DefaultStartId);

    private readonly Dictionary<int, CustomBuffDefinition> _advancedBuffs = new();
    private readonly Dictionary<int, CustomBuffDefinition> _ultimateBuffs = new();
    private readonly Dictionary<int, CustomDebuffDefinition> _debuffs = new();
    private readonly Dictionary<(BuffType Type, int Id), string> _texts = new();
    private readonly Dictionary<(BuffType Type, int Id), BuffAlmanacEntry> _almanacEntries = new();

    public IReadOnlyDictionary<int, CustomBuffDefinition> AdvancedBuffs => _advancedBuffs;
    public IReadOnlyDictionary<int, CustomBuffDefinition> UltimateBuffs => _ultimateBuffs;
    public IReadOnlyDictionary<int, CustomDebuffDefinition> Debuffs => _debuffs;
    public IReadOnlyDictionary<(BuffType Type, int Id), BuffAlmanacEntry> AlmanacEntries => _almanacEntries;

    public int RegisterAdvancedBuff(string text, Func<bool>? canUnlock = null, int cost = 0, PlantType plantType = default, string? key = null)
    {
        EnsureOpen();
        int id = _advAllocator.Allocate(key ?? $"adv:{_advancedBuffs.Count}:{text}");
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

    public int RegisterUltimateBuff(string text, Func<bool>? canUnlock = null, int cost = 0, PlantType plantType = default, string? key = null)
    {
        EnsureOpen();
        int id = _ultiAllocator.Allocate(key ?? $"ulti:{_ultimateBuffs.Count}:{text}");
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

    public int RegisterDebuff(string text, Func<bool>? canUnlock = null, ZombieType zombieType = default, string? key = null)
    {
        EnsureOpen();
        int id = _debuffAllocator.Allocate(key ?? $"debuff:{_debuffs.Count}:{text}");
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

    private static void EnsureOpen()
    {
        if (Core.State == RegistrationState.Applied)
            throw new InvalidOperationException("Cannot register custom buffs/debuffs after registries have been applied.");
    }
}
