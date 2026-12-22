using System;
using System.Collections.Generic;
using System.Reflection;
using ChairLib.Platform;
using UnityEngine;

namespace ChairLib.Patches;

/// <summary>
/// Injects custom bullets, skin projectiles, particles, sprites, and sounds
/// into PvZ Fusion's runtime resource tables.
/// </summary>
internal static class MediaInjectionPatches
{
    private static readonly HashSet<BulletType> InjectedSkinBullets = new();

    private static bool _soundReflectionResolved;
    private static object? _soundDictCache;
    private static PropertyInfo? _soundIndexerCache;
    private static Type? _soundKeyTypeCache;

    internal static void ApplyAll(ResourcesManager rm)
    {
        if (rm == null) return;

        ApplyBullets(rm);
        ApplySkinBullets(rm);
        ApplyParticles(rm);
        ApplySprites();
        ApplySounds();
    }

    private static void ApplyBullets(ResourcesManager rm)
    {
        if (rm.bulletPrefabs == null || rm.allBullets == null) return;

        foreach (var kvp in Core.Bullets.Bullets)
        {
            try
            {
                var bulletType = kvp.Key;
                var prefab = kvp.Value.Prefab;
                if (prefab == null) continue;

                rm.bulletPrefabs[bulletType] = prefab;
                if (!rm.allBullets.Contains(bulletType))
                    rm.allBullets.Add(bulletType);
            }
            catch (Exception ex)
            {
                ChairLog.Error($"Failed to inject BulletType({(int)kvp.Key}): {ex.Message}");
            }
        }
    }

    private static void ApplySkinBullets(ResourcesManager rm)
    {
        if (rm.bulletPrefabs == null || rm.allBullets == null) return;

        foreach (var kvp in Core.Bullets.SkinBullets)
        {
            var sourceType = kvp.Key;
            if (!rm.bulletPrefabs.ContainsKey(sourceType))
            {
                ChairLog.Warn($"Cannot create skin projectiles: source BulletType({(int)sourceType}) is not loaded.");
                continue;
            }

            var sourcePrefab = rm.bulletPrefabs[sourceType];
            if (sourcePrefab == null)
            {
                ChairLog.Warn($"Cannot create skin projectiles: source BulletType({(int)sourceType}) has no prefab.");
                continue;
            }

            foreach (var skinDef in kvp.Value)
            {
                if (InjectedSkinBullets.Contains(skinDef.SkinBulletType))
                    continue;

                try
                {
                    var prefab = skinDef.Prefab;
                    if (prefab == null) continue;

                    CopyMissingBulletComponents(sourcePrefab, prefab);

                    if (!prefab.TryGetComponent<Bullet>(out var bullet) || bullet == null)
                    {
                        ChairLog.Warn($"Ignoring skin projectile BulletType({(int)skinDef.SkinBulletType}): missing Bullet component.");
                        continue;
                    }

                    bullet.theBulletType = sourceType;
                    rm.bulletPrefabs[skinDef.SkinBulletType] = prefab;
                    if (!rm.allBullets.Contains(skinDef.SkinBulletType))
                        rm.allBullets.Add(skinDef.SkinBulletType);

                    InjectedSkinBullets.Add(skinDef.SkinBulletType);
                }
                catch (Exception ex)
                {
                    ChairLog.Error($"Failed to inject skin BulletType({(int)skinDef.SkinBulletType}): {ex.Message}");
                }
            }
        }
    }

    private static void CopyMissingBulletComponents(GameObject sourcePrefab, GameObject targetPrefab)
    {
        var components = sourcePrefab.GetComponents<Component>();
        if (components == null) return;

        for (int i = 0; i < components.Count; i++)
        {
            var comp = components[i];
            if (comp == null) continue;

            var il2CppType = comp.GetIl2CppType();
            string typeName = il2CppType.Name;
            // Skip core transform/visual components so we do not corrupt a skin prefab's hierarchy or renderer.
            if (typeName == nameof(Transform) || typeName == nameof(RectTransform) || typeName == nameof(SpriteRenderer))
                continue;

            if (!targetPrefab.TryGetComponent(il2CppType, out var existing) || existing == null)
                targetPrefab.AddComponent(il2CppType);
        }
    }

    private static void ApplyParticles(ResourcesManager rm)
    {
        if (rm.particlePrefabs == null || rm.allParticles == null) return;

        foreach (var kvp in Core.Media.Particles)
        {
            try
            {
                if (kvp.Value == null) continue;
                rm.particlePrefabs[kvp.Key] = kvp.Value;
                if (!rm.allParticles.Contains(kvp.Key))
                    rm.allParticles.Add(kvp.Key);
            }
            catch (Exception ex)
            {
                ChairLog.Error($"Failed to inject ParticleType({(int)kvp.Key}): {ex.Message}");
            }
        }
    }

    private static void ApplySprites()
    {
        if (GameAPP.spritePrefab == null) return;

        foreach (var kvp in Core.Media.Sprites)
        {
            try
            {
                if (kvp.Value == null) continue;
                GameAPP.spritePrefab[kvp.Key] = kvp.Value;
            }
            catch (Exception ex)
            {
                ChairLog.Error($"Failed to inject Sprite({kvp.Key}): {ex.Message}");
            }
        }
    }

    private static void ApplySounds()
    {
        if (Core.Media.Sounds.Count == 0) return;

        try
        {
            if (!_soundReflectionResolved)
            {
                _soundReflectionResolved = true;
                var soundMgr = typeof(GameAPP).GetProperty("soundManager", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                               ?? typeof(GameAPP).GetField("soundManager", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                if (soundMgr != null)
                {
                    _soundDictCache = soundMgr.GetType().GetProperty("sounds", BindingFlags.Public | BindingFlags.Instance)?.GetValue(soundMgr)
                                      ?? soundMgr.GetType().GetField("sounds", BindingFlags.Public | BindingFlags.Instance)?.GetValue(soundMgr);
                    _soundIndexerCache = _soundDictCache?.GetType().GetProperty("Item");
                    if (_soundIndexerCache != null)
                        _soundKeyTypeCache = _soundIndexerCache.GetIndexParameters()[0].ParameterType;
                }
            }

            if (_soundDictCache == null || _soundIndexerCache == null || _soundKeyTypeCache == null)
                return;

            foreach (var kvp in Core.Media.Sounds)
            {
                var enumKey = Enum.ToObject(_soundKeyTypeCache, kvp.Key);
                _soundIndexerCache.SetValue(_soundDictCache, kvp.Value, new[] { enumKey });
            }
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to inject custom sounds: {ex.Message}");
        }
    }
}
