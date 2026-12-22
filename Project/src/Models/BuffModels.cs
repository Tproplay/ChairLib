using System;

namespace ChairLib.Models;

/// <summary>Category tab for displaying custom buffs in the Almanac buff menu.</summary>
public enum AlmanacBuffCategory
{
    WeakUltimate,
    StrongUltimate,
    General,
    Random,
    Curse,
    Rogue,
    Combo,
    Tiny,
    Zombie,
    Shooting,
}

/// <summary>Custom advanced or ultimate buff definition.</summary>
public sealed class CustomBuffDefinition
{
    public int Id { get; init; }
    public BuffType BuffType { get; init; }
    public string Text { get; init; } = string.Empty;
    public int Cost { get; init; }
    public PlantType PlantType { get; init; }
    public Func<bool> CanUnlock { get; init; } = static () => true;
}

/// <summary>Custom Travel debuff definition.</summary>
public sealed class CustomDebuffDefinition
{
    public int Id { get; init; }
    public string Text { get; init; } = string.Empty;
    public ZombieType ZombieType { get; init; }
    public Func<bool> CanUnlock { get; init; } = static () => true;
}

/// <summary>Almanac categorization entry for a custom buff or debuff.</summary>
public sealed class BuffAlmanacEntry
{
    public BuffType BuffType { get; init; }
    public int Id { get; init; }
    public AlmanacBuffCategory Category { get; init; }
    public PlantType PlantIcon { get; init; }
    public ZombieType ZombieIcon { get; init; }
}
