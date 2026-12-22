using System;
using System.Collections.Generic;
using ChairLib.Models;
using ChairLib.Platform;

namespace ChairLib.Registry;

/// <summary>
/// Registry for custom plants.
/// </summary>
public sealed class PlantRegistry
{
    // Safe custom range above vanilla PvZ Fusion 4.2 PlantType enum values.
    public const int DefaultStartId = 10000;

    private readonly IdAllocator _allocator = new("Plant", DefaultStartId);
    private readonly Dictionary<string, PlantDefinition> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, PlantDefinition> _byId = new();

    public IReadOnlyCollection<PlantDefinition> All => _byKey.Values;

    public int Register(PlantDefinition definition)
    {
        if (definition is null) throw new ArgumentNullException(nameof(definition));
        if (Core.State == RegistrationState.Applied)
        {
            throw new InvalidOperationException(
                $"Cannot register plant '{definition.Key}' after game registries have been applied.");
        }

        int id = _allocator.Allocate(definition.Key, definition.RequestedId);
        definition.AssignedId = id;
        _byKey[definition.Key] = definition;
        _byId[id] = definition;

        ChairLog.Info($"Registered plant '{definition.Key}' -> PlantType({id})");
        return id;
    }

    public bool TryGet(string key, out PlantDefinition? definition) => _byKey.TryGetValue(key, out definition);
    public bool TryGet(int id, out PlantDefinition? definition) => _byId.TryGetValue(id, out definition);

    public int ResolveId(string? key, int? fallbackId)
    {
        if (!string.IsNullOrWhiteSpace(key))
        {
            if (_allocator.TryGetId(key!, out int id))
                return id;
            throw new KeyNotFoundException($"Unknown ChairLib plant key '{key}'.");
        }

        if (fallbackId.HasValue)
            return fallbackId.Value;

        throw new ArgumentException("Either plant key or numeric PlantType ID must be provided.");
    }
}
