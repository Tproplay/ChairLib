using System.Collections.Generic;
using ChairLib.Models;
using ChairLib.Platform;
using UnityEngine;

namespace ChairLib.Registry;

/// <summary>
/// Centralized registry for custom particles, sprites, cherry bomb explosion prefabs, and audio clips.
/// Audio clips are stored as <see cref="UnityEngine.Object"/> and injected via reflection so ChairLib
/// does not require a hard compile-time reference to <c>UnityEngine.AudioModule</c>.
/// </summary>
public sealed class MediaRegistry
{
    public const int CherryParticleBaseId = 10000;

    private readonly Dictionary<ParticleType, GameObject> _particles = new();
    private readonly Dictionary<int, Sprite> _sprites = new();
    private readonly Dictionary<CherryBombType, CherryBombDefinition> _cherries = new();
    private readonly Dictionary<int, UnityEngine.Object> _sounds = new();

    public IReadOnlyDictionary<ParticleType, GameObject> Particles => _particles;
    public IReadOnlyDictionary<int, Sprite> Sprites => _sprites;
    public IReadOnlyDictionary<CherryBombType, CherryBombDefinition> Cherries => _cherries;
    public IReadOnlyDictionary<int, UnityEngine.Object> Sounds => _sounds;

    public void RegisterParticle(ParticleType particleType, GameObject prefab)
    {
        if (prefab == null)
        {
            ChairLog.Warn($"Ignoring null prefab for ParticleType({(int)particleType}).");
            return;
        }
        _particles[particleType] = prefab;
    }

    public void RegisterSprite(int spriteId, Sprite sprite)
    {
        if (sprite == null)
        {
            ChairLog.Warn($"Ignoring null Sprite for id {spriteId}.");
            return;
        }
        _sprites[spriteId] = sprite;
    }

    public void RegisterCherryBomb(CherryBombType bombType, GameObject prefab)
    {
        if (prefab == null)
        {
            ChairLog.Warn($"Ignoring null prefab for CherryBombType({(int)bombType}).");
            return;
        }

        int particleId = CherryParticleBaseId + (int)bombType;
        _cherries[bombType] = new CherryBombDefinition
        {
            BombType = bombType,
            Prefab = prefab,
            ParticleId = particleId,
        };
        _particles[(ParticleType)particleId] = prefab;
    }

    public bool TryGetCherryBomb(CherryBombType bombType, out CherryBombDefinition definition)
        => _cherries.TryGetValue(bombType, out definition!);

    public void RegisterSound(int soundId, UnityEngine.Object audioClip)
    {
        if (audioClip == null)
        {
            ChairLog.Warn($"Ignoring null AudioClip for sound id {soundId}.");
            return;
        }

        if (_sounds.ContainsKey(soundId))
        {
            ChairLog.Warn($"Duplicate sound id {soundId}; ignoring override.");
            return;
        }
        _sounds[soundId] = audioClip;
    }
}
