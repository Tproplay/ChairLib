using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ChairLib.Models;
using ChairLib.Platform;

namespace ChairLib.Registry;

/// <summary>
/// Registry for custom plant skins with stable string-key persistence.
/// Selections are stored in ChairLib/skins.json keyed by PlantType int -> skin Key,
/// so removing or reordering skin mods never corrupts vanilla plantSkinData.
/// </summary>
public sealed class SkinRegistry
{
    private readonly Dictionary<string, PlantSkinDefinition> _byKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, List<PlantSkinDefinition>> _byPlantId = new();
    private readonly Dictionary<int, string> _savedSkinKeyByPlantId = new();

    public IReadOnlyCollection<PlantSkinDefinition> All => _byKey.Values;

    public void Register(PlantSkinDefinition definition)
    {
        if (definition is null) throw new ArgumentNullException(nameof(definition));
        if (_byKey.ContainsKey(definition.Key))
            throw new InvalidOperationException($"Duplicate skin key '{definition.Key}'.");

        _byKey[definition.Key] = definition;
        ChairLog.Info($"Registered skin '{definition.Key}' ({definition.SourceMode}).");
    }

    public bool TryGet(string key, out PlantSkinDefinition? definition) => _byKey.TryGetValue(key, out definition);

    /// <summary>Gets all skins registered for a resolved PlantType ID.</summary>
    public IReadOnlyList<PlantSkinDefinition> GetForPlant(int plantId)
        => _byPlantId.TryGetValue(plantId, out var list) ? list : Array.Empty<PlantSkinDefinition>();

    internal void IndexForPlant(int plantId, PlantSkinDefinition skin)
    {
        if (!_byPlantId.TryGetValue(plantId, out var list))
        {
            list = new List<PlantSkinDefinition>();
            _byPlantId[plantId] = list;
        }
        if (!list.Contains(skin))
            list.Add(skin);
    }

    /// <summary>Records the user's active skin selection for a plant by stable key (or clears when vanilla index 0).</summary>
    public void SetSelectedSkin(int plantId, int skinIndex)
    {
        if (_byPlantId.TryGetValue(plantId, out var list))
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].AssignedSkinIndex == skinIndex)
                {
                    _savedSkinKeyByPlantId[plantId] = list[i].Key;
                    return;
                }
            }
        }

        // Vanilla skin selected — remove ChairLib override.
        _savedSkinKeyByPlantId.Remove(plantId);
    }

    /// <summary>Resolves the saved custom skin index for a plant, or null if vanilla/missing.</summary>
    public int? GetSavedSkinIndex(int plantId)
    {
        if (!_savedSkinKeyByPlantId.TryGetValue(plantId, out string? savedKey))
            return null;

        if (_byKey.TryGetValue(savedKey, out var def) && def.AssignedSkinIndex >= 0)
            return def.AssignedSkinIndex;

        // Skin mod was removed — safely fall back to vanilla without crashing.
        return null;
    }

    public void LoadPersistence(string path)
    {
        _savedSkinKeyByPlantId.Clear();
        if (!File.Exists(path)) return;

        try
        {
            string json = File.ReadAllText(path);
            var parsed = JsonSerializer.Deserialize<Dictionary<int, string>>(json);
            if (parsed is null) return;

            foreach (var kv in parsed)
            {
                if (!string.IsNullOrWhiteSpace(kv.Value))
                    _savedSkinKeyByPlantId[kv.Key] = kv.Value;
            }
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to read skin persistence '{path}': {ex.Message}");
        }
    }

    public void SavePersistence(string path)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            string json = JsonSerializer.Serialize(_savedSkinKeyByPlantId, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(path, json);
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to write skin persistence '{path}': {ex.Message}");
        }
    }
}
