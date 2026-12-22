using System;
using System.Collections.Generic;
using ChairLib.Models;
using ChairLib.Platform;

namespace ChairLib.Registry;

/// <summary>
/// Registry for custom fusion recipes injected into MixData after InitMixData().
/// </summary>
public sealed class FusionRegistry
{
    private readonly Dictionary<string, FusionRecipe> _recipes = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<FusionRecipe> All => _recipes.Values;

    public void Register(FusionRecipe recipe)
    {
        if (recipe is null) throw new ArgumentNullException(nameof(recipe));
        if (_recipes.ContainsKey(recipe.Key))
            throw new InvalidOperationException($"Duplicate fusion recipe key '{recipe.Key}'.");

        _recipes[recipe.Key] = recipe;
        ChairLog.Info($"Registered fusion recipe '{recipe.Key}'.");
    }
}
