using System;
using System.Collections.Generic;
using ChairLib.Models;

namespace ChairLib.Registry;

/// <summary>
/// Centralized registry for custom levels (board type <see cref="CustomBoardType"/>).
/// Uses <see cref="IdAllocator"/> for collision-safe level ID assignment.
/// </summary>
public sealed class LevelRegistry
{
    public const int CustomBoardType = 66;

    private readonly IdAllocator _allocator = new("Level", 0);
    private readonly Dictionary<int, CustomLevelDefinition> _levels = new();

    public IReadOnlyCollection<CustomLevelDefinition> All => _levels.Values;

    public int Register(CustomLevelDefinition definition, string? key = null)
    {
        if (definition is null)
            throw new ArgumentNullException(nameof(definition));

        string resolvedKey = !string.IsNullOrWhiteSpace(key)
            ? key!
            : !string.IsNullOrWhiteSpace(definition.Name)
                ? definition.Name
                : $"level:{_levels.Count}";

        int id = _allocator.Allocate(resolvedKey);
        definition.Id = id;
        _levels[id] = definition;
        return id;
    }

    public bool TryGetById(int levelId, out CustomLevelDefinition definition)
        => _levels.TryGetValue(levelId, out definition!);

    public bool TryGetCurrent(out CustomLevelDefinition definition)
    {
        if ((int)GameAPP.theBoardType == CustomBoardType && TryGetById(GameAPP.theBoardLevel, out definition))
            return true;
        definition = null!;
        return false;
    }
}
