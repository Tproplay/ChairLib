using System;
using System.Collections.Generic;
using ChairLib.Models;
using ChairLib.Platform;

namespace ChairLib.Registry;

/// <summary>
/// Registry for custom zombies.
/// </summary>
public sealed class ZombieRegistry
{
    // Safe custom range above vanilla PvZ Fusion 4.2 ZombieType enum values.
    public const int DefaultStartId = 10000;

    private readonly IdAllocator _allocator = new("Zombie", DefaultStartId);
    private readonly Dictionary<string, ZombieDefinition> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, ZombieDefinition> _byId = new();

    public IReadOnlyCollection<ZombieDefinition> All => _byKey.Values;

    public int Register(ZombieDefinition definition)
    {
        if (definition is null) throw new ArgumentNullException(nameof(definition));
        if (Core.State == RegistrationState.Applied)
        {
            throw new InvalidOperationException(
                $"Cannot register zombie '{definition.Key}' after game registries have been applied.");
        }

        int id = _allocator.Allocate(definition.Key, definition.RequestedId);
        definition.AssignedId = id;
        _byKey[definition.Key] = definition;
        _byId[id] = definition;

        ChairLog.Info($"Registered zombie '{definition.Key}' -> ZombieType({id})");
        return id;
    }

    public bool TryGet(string key, out ZombieDefinition? definition) => _byKey.TryGetValue(key, out definition);
    public bool TryGet(int id, out ZombieDefinition? definition) => _byId.TryGetValue(id, out definition);
}
