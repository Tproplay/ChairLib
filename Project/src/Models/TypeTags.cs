using System;

namespace ChairLib.Models;

/// <summary>
/// Bit-flag traits mapped to PvZ Fusion's <see cref="TypeMgr"/> plant predicates.
/// Replaces CustomizeLib's scattered <c>TypeMgrExtra</c> mutable lists.
/// </summary>
[Flags]
public enum PlantTypeTag
{
    None              = 0,
    BigNut            = 1 << 0,
    DoubleBox         = 1 << 1,
    Flying            = 1 << 2,
    Caltrop           = 1 << 3,
    Fire              = 1 << 4,
    Ice               = 1 << 5,
    Magnet            = 1 << 6,
    Nut               = 1 << 7,
    Plantern          = 1 << 8,
    Pot               = 1 << 9,
    PotatoMine        = 1 << 10,
    Puff              = 1 << 11,
    Pumpkin           = 1 << 12,
    SmallRangeLantern = 1 << 13,
    PurplePlant       = 1 << 14,
    SpickRock         = 1 << 15,
    TallNut           = 1 << 16,
    Tangkelp          = 1 << 17,
    Water             = 1 << 18,
    Umbrella          = 1 << 19,
    Uncrashable       = 1 << 20,
}

/// <summary>
/// Bit-flag traits mapped to PvZ Fusion's <see cref="TypeMgr"/> zombie predicates.
/// </summary>
[Flags]
public enum ZombieTypeTag
{
    None           = 0,
    Big            = 1 << 0,
    Driver         = 1 << 1,
    Elite          = 1 << 2,
    Air            = 1 << 3,
    NotRandomBungi = 1 << 4,
    NotRandom      = 1 << 5,
    Ultimate       = 1 << 6,
    UselessHypno   = 1 << 7,
    Water          = 1 << 8,
}
