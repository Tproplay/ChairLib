using System.Collections.Generic;
using ChairLib.Models;

namespace ChairLib.Registry;

/// <summary>
/// Centralized registry for custom levels (board type <see cref="CustomBoardType"/>).
/// </summary>
public sealed class LevelRegistry
{
    public const int CustomBoardType = 66;

    private readonly List<CustomLevelDefinition> _levels = new();

    public IReadOnlyList<CustomLevelDefinition> All => _levels;

    public int Register(CustomLevelDefinition definition)
    {
        if (definition is null)
            throw new System.ArgumentNullException(nameof(definition));

        int id = _levels.Count;
        definition.Id = id;
        _levels.Add(definition);
        return id;
    }

    public bool TryGetById(int levelId, out CustomLevelDefinition definition)
    {
        if (levelId >= 0 && levelId < _levels.Count)
        {
            definition = _levels[levelId];
            return true;
        }
        definition = null!;
        return false;
    }

    public bool TryGetCurrent(out CustomLevelDefinition definition)
    {
        if ((int)GameAPP.theBoardType == CustomBoardType && TryGetById(GameAPP.theBoardLevel, out definition))
            return true;
        definition = null!;
        return false;
    }
}
