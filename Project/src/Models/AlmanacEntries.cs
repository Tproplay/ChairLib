namespace ChairLib.Models;

/// <summary>Almanac text entry for a custom or overridden plant.</summary>
public sealed class PlantAlmanacEntry
{
    public PlantType PlantType { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Info { get; init; } = string.Empty;
    public string Introduce { get; init; } = string.Empty;
    public string Cost { get; init; } = string.Empty;
}

/// <summary>Almanac text entry for a custom or overridden zombie.</summary>
public sealed class ZombieAlmanacEntry
{
    public ZombieType ZombieType { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Info { get; init; } = string.Empty;
    public string Introduce { get; init; } = string.Empty;
    public ZombieInfo? RawInfo { get; init; }
}
