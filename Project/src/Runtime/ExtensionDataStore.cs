using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChairLib.Runtime;

/// <summary>
/// Per-object and per-type key-value metadata store keyed by Unity native instance ID
/// (<see cref="UnityEngine.Object.GetInstanceID"/>), so lookups remain consistent across
/// distinct Il2CppInterop managed wrapper objects pointing to the same native <see cref="GameObject"/>.
/// Call <see cref="Remove(GameObject)"/> or <see cref="ClearInstances"/> to reclaim entries.
/// </summary>
public static class ExtensionDataStore
{
    private static readonly object SyncRoot = new();
    private static readonly Dictionary<int, Dictionary<string, object?>> InstanceData = new();
    private static readonly Dictionary<Type, Dictionary<string, object?>> StaticData = new();

    public static void SetData(this Component component, string key, object? value)
    {
        if (component == null || component.gameObject == null) return;
        SetObjectData(component.gameObject.GetInstanceID(), key, value);
    }

    public static object? GetData(this Component component, string key)
    {
        if (component == null || component.gameObject == null) return null;
        return GetObjectData(component.gameObject.GetInstanceID(), key);
    }

    public static T? GetData<T>(this Component component, string key)
    {
        var raw = component.GetData(key);
        return raw is T typed ? typed : default;
    }

    public static void SetData(this GameObject gameObject, string key, object? value)
    {
        if (gameObject == null) return;
        SetObjectData(gameObject.GetInstanceID(), key, value);
    }

    public static object? GetData(this GameObject gameObject, string key)
    {
        if (gameObject == null) return null;
        return GetObjectData(gameObject.GetInstanceID(), key);
    }

    public static T? GetData<T>(this GameObject gameObject, string key)
    {
        var raw = gameObject.GetData(key);
        return raw is T typed ? typed : default;
    }

    /// <summary>Removes all stored metadata for a specific <see cref="GameObject"/>.</summary>
    public static void Remove(GameObject gameObject)
    {
        if (gameObject == null) return;
        lock (SyncRoot)
            InstanceData.Remove(gameObject.GetInstanceID());
    }

    /// <summary>Clears all instance metadata (e.g. on scene/board unload).</summary>
    public static void ClearInstances()
    {
        lock (SyncRoot)
            InstanceData.Clear();
    }

    public static void SetStaticData<T>(string key, object? value) => SetStaticData(typeof(T), key, value);

    public static void SetStaticData(Type ownerType, string key, object? value)
    {
        lock (SyncRoot)
        {
            if (!StaticData.TryGetValue(ownerType, out var map))
            {
                map = new Dictionary<string, object?>();
                StaticData[ownerType] = map;
            }
            map[key] = value;
        }
    }

    public static T? GetStaticData<T>(string key)
    {
        lock (SyncRoot)
        {
            if (StaticData.TryGetValue(typeof(T), out var map) && map.TryGetValue(key, out var raw) && raw is T typed)
                return typed;
            return default;
        }
    }

    private static void SetObjectData(int instanceId, string key, object? value)
    {
        lock (SyncRoot)
        {
            if (!InstanceData.TryGetValue(instanceId, out var map))
            {
                map = new Dictionary<string, object?>();
                InstanceData[instanceId] = map;
            }
            map[key] = value;
        }
    }

    private static object? GetObjectData(int instanceId, string key)
    {
        lock (SyncRoot)
        {
            if (InstanceData.TryGetValue(instanceId, out var map) && map.TryGetValue(key, out var value))
                return value;
            return null;
        }
    }
}
