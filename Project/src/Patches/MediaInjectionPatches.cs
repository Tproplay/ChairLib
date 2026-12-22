using System;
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
                try
                {
                    var prefab = skinDef.Prefab;
                    if (prefab == null) continue;

                    var components = sourcePrefab.GetComponents<Component>();
                    if (components != null)
                    {
                        for (int i = 0; i < components.Count; i++)
                        {
                            var comp = components[i];
                            if (comp == null) continue;
                            var il2CppType = comp.GetIl2CppType();
                            if (!prefab.TryGetComponent(il2CppType, out var existing) || existing == null)
                                prefab.AddComponent(il2CppType);
                        }
                    }

                    if (!prefab.TryGetComponent<Bullet>(out var bullet) || bullet == null)
                    {
                        ChairLog.Warn($"Ignoring skin projectile BulletType({(int)skinDef.SkinBulletType}): missing Bullet component.");
                        continue;
                    }

                    bullet.theBulletType = sourceType;
                    rm.bulletPrefabs[skinDef.SkinBulletType] = prefab;
                    if (!rm.allBullets.Contains(skinDef.SkinBulletType))
                        rm.allBullets.Add(skinDef.SkinBulletType);
                }
                catch (Exception ex)
                {
                    ChairLog.Error($"Failed to inject skin BulletType({(int)skinDef.SkinBulletType}): {ex.Message}");
                }
            }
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
            // Late-bind GameAPP.soundManager.sounds so ChairLib builds without UnityEngine.AudioModule.
            var soundMgr = typeof(GameAPP).GetProperty("soundManager", BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
                           ?? typeof(GameAPP).GetField("soundManager", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            if (soundMgr == null) return;

            var soundsDict = soundMgr.GetType().GetProperty("sounds", BindingFlags.Public | BindingFlags.Instance)?.GetValue(soundMgr)
                             ?? soundMgr.GetType().GetField("sounds", BindingFlags.Public | BindingFlags.Instance)?.GetValue(soundMgr);
            if (soundsDict == null) return;

            var indexer = soundsDict.GetType().GetProperty("Item");
            if (indexer == null) return;

            var keyType = indexer.GetIndexParameters()[0].ParameterType;
            foreach (var kvp in Core.Media.Sounds)
            {
                var enumKey = Enum.ToObject(keyType, kvp.Key);
                indexer.SetValue(soundsDict, kvp.Value, new[] { enumKey });
            }
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to inject custom sounds: {ex.Message}");
        }
    }
}
