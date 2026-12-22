using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChairLib.Models;

/// <summary>Custom ultimate/reinforce skill invoked via Money.ReinforcePlant.</summary>
public sealed class SuperSkillDefinition
{
    public PlantType PlantType { get; init; }
    public Func<Plant, int> CostSelector { get; init; } = static _ => 0;
    public Action<Plant> Action { get; init; } = static _ => { };
}

/// <summary>3-plant horizontal fusion triggered by <see cref="MixBomb"/>.</summary>
public sealed class MixBombRecipe
{
    public PlantType Left { get; init; }
    public PlantType Center { get; init; }
    public PlantType Right { get; init; }
    public List<Action<Plant?, Plant, Plant?>> OnSuccess { get; } = new();
    public List<Action<Plant?, Plant, Plant?>> OnFail { get; } = new();
}

/// <summary>Conditional rule that blocks or allows mixing a specific plant type.</summary>
public sealed class BanMixRule
{
    public PlantType PlantType { get; init; }
    public Func<bool> CanMix { get; init; } = static () => true;
    public Action? OnAllowed { get; init; }
    public Action? OnBlocked { get; init; }
}

/// <summary>Custom card slot registration metadata.</summary>
public sealed class CardRegistration
{
    public PlantType PlantType { get; init; }
    public int RepeatTime { get; init; } = 1;
    public bool IsColorful { get; init; }
    public bool IsNormal { get; init; }
    public List<Func<Transform?>> ParentSelectors { get; init; } = new();
}
