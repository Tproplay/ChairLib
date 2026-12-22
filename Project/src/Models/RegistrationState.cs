namespace ChairLib.Models;

/// <summary>
/// Tracks the registration lifecycle so late or conflicting registrations fail loudly.
/// </summary>
public enum RegistrationState
{
    /// <summary>Mods may register plants, zombies, fusions, and skins freely.</summary>
    Open = 0,

    /// <summary>Core game registries (ResourcesManager / PlantDataManager / MixData) have been populated.</summary>
    Applied = 1,
}
