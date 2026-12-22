using System;
using UnityEngine;

namespace ChairLib.Models;

/// <summary>
/// Immutable definition of a custom zombie registered with ChairLib.
/// </summary>
public sealed class ZombieDefinition
{
    /// <summary>Canonical namespaced key (e.g. "author.mod.armored_imp").</summary>
    public string Key { get; }

    /// <summary>Optional explicitly requested numeric ZombieType ID; null allocates deterministically.</summary>
    public int? RequestedId { get; }

    /// <summary>Resolved runtime ZombieType integer ID (assigned on registration).</summary>
    public int AssignedId { get; internal set; }

    public string DisplayName { get; }
    public string Description { get; }

    public Func<GameObject>? PrefabFactory { get; }
    public Func<Sprite>? SpriteFactory { get; }
    public Action<int, GameObject>? OnRegistered { get; }

    public ZombieDefinition(
        string key,
        string displayName,
        string description,
        int? requestedId = null,
        Func<GameObject>? prefabFactory = null,
        Func<Sprite>? spriteFactory = null,
        Action<int, GameObject>? onRegistered = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Zombie key must be non-empty.", nameof(key));

        Key = key.Trim();
        DisplayName = displayName ?? key;
        Description = description ?? string.Empty;
        RequestedId = requestedId;
        PrefabFactory = prefabFactory;
        SpriteFactory = spriteFactory;
        OnRegistered = onRegistered;
    }
}
