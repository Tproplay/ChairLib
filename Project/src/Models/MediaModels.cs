using System;
using UnityEngine;

namespace ChairLib.Models;

/// <summary>Custom bullet prefab registration.</summary>
public sealed class BulletDefinition
{
    public BulletType BulletType { get; init; }
    public GameObject Prefab { get; init; } = null!;
}

/// <summary>Custom skin projectile cloned from an existing source bullet type.</summary>
public sealed class SkinBulletDefinition
{
    public BulletType SourceBulletType { get; init; }
    public BulletType SkinBulletType { get; init; }
    public GameObject Prefab { get; init; } = null!;
}

/// <summary>Custom cherry-bomb explosion effect registration.</summary>
public sealed class CherryBombDefinition
{
    public CherryBombType BombType { get; init; }
    public GameObject Prefab { get; init; } = null!;
    public int ParticleId { get; init; }
}
