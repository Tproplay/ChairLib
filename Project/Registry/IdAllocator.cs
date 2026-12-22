using System;
using System.Collections.Generic;

namespace ChairLib.Registry;

/// <summary>
/// Collision-safe allocator mapping canonical namespaced string keys to numeric enum IDs.
/// </summary>
public sealed class IdAllocator
{
    private readonly string _domain;
    private readonly Dictionary<string, int> _keyToId = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, string> _idToKey = new();
    private int _nextId;

    public IdAllocator(string domain, int startId)
    {
        _domain = domain;
        _nextId = startId;
    }

    public int Allocate(string key, int? requestedId = null)
    {
        if (_keyToId.ContainsKey(key))
            throw new InvalidOperationException($"[{_domain}] Duplicate key '{key}' is already registered.");

        int id;
        if (requestedId.HasValue)
        {
            id = requestedId.Value;
            if (_idToKey.TryGetValue(id, out string? existing))
            {
                throw new InvalidOperationException(
                    $"[{_domain}] ID collision on {id}: requested by '{key}', already owned by '{existing}'.");
            }
        }
        else
        {
            while (_idToKey.ContainsKey(_nextId))
                _nextId++;
            id = _nextId++;
        }

        _keyToId[key] = id;
        _idToKey[id] = key;
        return id;
    }

    public bool TryGetId(string key, out int id) => _keyToId.TryGetValue(key, out id);
    public bool TryGetKey(int id, out string? key) => _idToKey.TryGetValue(id, out key);
}
