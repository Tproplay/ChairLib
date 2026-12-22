using System;
using UnityEngine;

namespace ChairLib.Models;

/// <summary>
/// Immutable definition of a custom plant registered with ChairLib.
/// </summary>
public sealed class PlantDefinition
{
    /// <summary>Canonical namespaced key (e.g. "author.mod.super_pea").</summary>
    public string Key { get; }

    /// <summary>Optional explicitly requested numeric PlantType ID; null allocates deterministically.</summary>
    public int? RequestedId { get; }

    /// <summary>Resolved runtime PlantType integer ID (assigned on registration).</summary>
    public int AssignedId { get; internal set; }

    public string DisplayName { get; }
    public string Description { get; }

    /// <summary>Stats injected into PlantDataManager.PlantData_Default / PlantData_Modified.</summary>
    public float AttackInterval { get; }
    public float ProduceInterval { get; }
    public int AttackDamage { get; }
    public int MaxHealth { get; }
    public float Cooldown { get; }
    public int Cost { get; }

    /// <summary>Plant prefab and preview GameObject (either direct reference or lazy factory).</summary>
    public Func<GameObject>? PrefabFactory { get; }
    public Func<GameObject>? PreviewFactory { get; }

    /// <summary>Optional callback invoked once the plant prefab is registered into ResourcesManager.</summary>
    public Action<int, GameObject>? OnRegistered { get; }

    public PlantDefinition(
        string key,
        string displayName,
        string description,
        int cost = 100,
        float cooldown = 7.5f,
        int maxHealth = 300,
        int attackDamage = 20,
        float attackInterval = 1.5f,
        float produceInterval = 0f,
        int? requestedId = null,
        Func<GameObject>? prefabFactory = null,
        Func<GameObject>? previewFactory = null,
        Action<int, GameObject>? onRegistered = null)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Plant key must be non-empty.", nameof(key));

        Key = key.Trim();
        DisplayName = displayName ?? key;
        Description = description ?? string.Empty;
        Cost = cost;
        Cooldown = cooldown;
        MaxHealth = maxHealth;
        AttackDamage = attackDamage;
        AttackInterval = attackInterval;
        ProduceInterval = produceInterval;
        RequestedId = requestedId;
        PrefabFactory = prefabFactory;
        PreviewFactory = previewFactory;
        OnRegistered = onRegistered;
    }
}
