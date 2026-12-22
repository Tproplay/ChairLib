using System;
using System.Collections.Generic;

namespace ChairLib.Models;

/// <summary>
/// Declarative custom level configuration registered via <see cref="Core.Levels"/>.
/// </summary>
public sealed class CustomLevelDefinition
{
    public int Id { get; internal set; }
    public string Name { get; init; } = string.Empty;
    public int StartingSun { get; init; } = 500;
    public int WaveCount { get; init; } = 10;
    public bool IsConveyor { get; init; }

    public Func<List<PlantType>> PreSelectCards { get; init; } = static () => new List<PlantType>();
    public Func<List<PlantType>> ConveyBeltPlants { get; init; } = static () => new List<PlantType>();
    public Func<List<int>> AdvBuffs { get; init; } = static () => new List<int>();
    public Func<List<(int Id, int Level)>> UltiBuffs { get; init; } = static () => new List<(int, int)>();
    public Func<List<int>> Debuffs { get; init; } = static () => new List<int>();
    public Func<List<ZombieType>> AllowedZombies { get; init; } = static () => new List<ZombieType>();
    public Func<List<(int Column, int Row, PlantType Plant)>> InitialPlants { get; init; } = static () => new List<(int, int, PlantType)>();

    public Action<Board>? OnBoardStart { get; init; }
    public Action<InitBoard>? OnInitBoard { get; init; }
}
