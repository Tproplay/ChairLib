using System;
using System.Collections.Generic;
using ChairLib.Models;
using ChairLib.Platform;
using UnityEngine;

namespace ChairLib.Registry;

/// <summary>
/// Centralized registry for custom bullets, skin projectiles, and custom bullet moving behaviors.
/// </summary>
public sealed class BulletRegistry
{
    private readonly Dictionary<BulletType, BulletDefinition> _bullets = new();
    private readonly Dictionary<BulletType, List<SkinBulletDefinition>> _skinBullets = new();
    private readonly Dictionary<int, Action<Bullet>> _movingWays = new();

    public IReadOnlyDictionary<BulletType, BulletDefinition> Bullets => _bullets;
    public IReadOnlyDictionary<BulletType, List<SkinBulletDefinition>> SkinBullets => _skinBullets;

    public void Register(BulletType bulletType, GameObject prefab)
    {
        if (prefab == null)
        {
            ChairLog.Warn($"Ignoring null prefab for BulletType({(int)bulletType}).");
            return;
        }

        _bullets[bulletType] = new BulletDefinition
        {
            BulletType = bulletType,
            Prefab = prefab,
        };
    }

    public void RegisterSkinBullet(BulletType sourceBulletType, BulletType skinBulletType, GameObject prefab)
    {
        if (prefab == null)
        {
            ChairLog.Warn($"Ignoring null prefab for skin BulletType({(int)skinBulletType}).");
            return;
        }

        if (!_skinBullets.TryGetValue(sourceBulletType, out var list))
        {
            list = new List<SkinBulletDefinition>();
            _skinBullets[sourceBulletType] = list;
        }

        list.Add(new SkinBulletDefinition
        {
            SourceBulletType = sourceBulletType,
            SkinBulletType = skinBulletType,
            Prefab = prefab,
        });
    }

    public void RegisterMovingWay(int moveWayId, Action<Bullet> tickAction)
    {
        if (tickAction == null) return;
        _movingWays[moveWayId] = tickAction;
    }

    public bool TryGetMovingWay(int moveWayId, out Action<Bullet> tickAction)
        => _movingWays.TryGetValue(moveWayId, out tickAction!);
}
