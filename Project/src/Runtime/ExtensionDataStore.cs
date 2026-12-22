using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace ChairLib.Runtime;

/// <summary>
/// Leak-free per-object and per-type key-value metadata store.
/// Uses <see cref="ConditionalWeakTable{TKey, TValue}"/> so destroyed Unity/managed objects
/// are automatically collected instead of pinned in global dictionaries.
/// </summary>
public static class ExtensionDataStore
{
    private static readonly ConditionalWeakTable<object, Dictionary<string, object?>> InstanceData = new();
    private static readonly Dictionary<Type, Dictionary<string, object?>> StaticData = new();

    public static void SetData(this Component component, string key, object? value)
    {
        if (component == null || component.gameObject == null) return;
        SetObjectData(component.gameObject, key, value);
    }

    public static object? GetData(this Component component, string key)
    {
        if (component == null || component.gameObject == null) return null;
        return GetObjectData(component.gameObject, key);
    }

    public static T? GetData<T>(this Component component, string key)
    {
        var raw = component.GetData(key);
        return raw is T typed ? typed : default;
    }

    public static void SetData(this GameObject gameObject, string key, object? value)
    {
        if (gameObject == null) return;
        SetObjectData(gameObject, key, value);
    }

    public static object? GetData(this GameObject gameObject, string key)
    {
        if (gameObject == null) return null;
        return GetObjectData(gameObject, key);
    }

    public static T? GetData<T>(this GameObject gameObject, string key)
    {
        var raw = gameObject.GetData(key);
        return raw is T typed ? typed : default;
    }

    public static void SetStaticData<T>(string key, object? value) => SetStaticData(typeof(T), key, value);

    public static void SetStaticData(Type ownerType, string key, object? value)
    {
        if (!StaticData.TryGetValue(ownerType, out var map))
        {
            map = new Dictionary<string, object?>();
            StaticData[ownerType] = map;
        }
        map[key] = value;
    }

    public static T? GetStaticData<T>(string key)
    {
        if (StaticData.TryGetValue(typeof(T), out var map) && map.TryGetValue(key, out var raw) && raw is T typed)
            return typed;
        return default;
    }

    private static void SetObjectData(object target, string key, object? value)
    {
        var map = InstanceData.GetOrCreateValue(target);
        map[key] = value;
    }

    private static object? GetObjectData(object target, string key)
    {
        if (InstanceData.TryGetValue(target, out var map) && map.TryGetValue(key, out var value))
            return value;
        return null;
    }
}
