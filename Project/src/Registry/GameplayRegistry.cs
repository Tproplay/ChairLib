using System;
using System.Collections.Generic;
using ChairLib.Models;
using UnityEngine;

namespace ChairLib.Registry;

/// <summary>
/// Centralized registry for Phase 1 gameplay extensions:
/// ultimate / strong-ultimate plants, super skills, 3-plant MixBomb fusions (indexed by center plant),
/// conditional BanMix rules, OnMix callbacks, and custom card registrations.
/// </summary>
public sealed class GameplayRegistry
{
    private readonly HashSet<PlantType> _ultimatePlants = new();
    private readonly Dictionary<PlantType, int> _strongUltimatePlants = new();
    private readonly Dictionary<PlantType, SuperSkillDefinition> _superSkills = new();
    private readonly Dictionary<(PlantType Left, PlantType Center, PlantType Right), MixBombRecipe> _mixBombFusions = new();
    private readonly Dictionary<PlantType, List<MixBombRecipe>> _mixBombByCenter = new();
    private readonly Dictionary<PlantType, BanMixRule> _banMixRules = new();
    private readonly Dictionary<(PlantType First, PlantType Second), List<Action<Plant>>> _onMixEvents = new();
    private readonly List<CardRegistration> _cards = new();

    public IReadOnlyCollection<PlantType> UltimatePlants => _ultimatePlants;
    public IReadOnlyDictionary<PlantType, int> StrongUltimatePlants => _strongUltimatePlants;
    public IReadOnlyDictionary<PlantType, SuperSkillDefinition> SuperSkills => _superSkills;
    public IReadOnlyDictionary<(PlantType Left, PlantType Center, PlantType Right), MixBombRecipe> MixBombFusions => _mixBombFusions;
    public IReadOnlyDictionary<PlantType, BanMixRule> BanMixRules => _banMixRules;
    public IReadOnlyList<CardRegistration> Cards => _cards;

    public void AddUltimatePlant(PlantType plantType)
    {
        _ultimatePlants.Add(plantType);
    }

    public bool IsUltimatePlant(PlantType plantType) => _ultimatePlants.Contains(plantType);

    public void RegisterStrongUltimatePlant(PlantType plantType, int travelUnlockId)
    {
        _strongUltimatePlants[plantType] = travelUnlockId;
    }

    public void RegisterSuperSkill(PlantType plantType, Func<Plant, int> costSelector, Action<Plant> action)
    {
        _superSkills[plantType] = new SuperSkillDefinition
        {
            PlantType = plantType,
            CostSelector = costSelector ?? (static _ => 0),
            Action = action ?? (static _ => { }),
        };
    }

    public bool TryGetSuperSkill(PlantType plantType, out SuperSkillDefinition skill)
        => _superSkills.TryGetValue(plantType, out skill!);

    public void RegisterMixBombFusion(
        PlantType left,
        PlantType center,
        PlantType right,
        Action<Plant?, Plant, Plant?> onSuccess,
        Action<Plant?, Plant, Plant?>? onFail = null)
    {
        var key = (left, center, right);
        if (!_mixBombFusions.TryGetValue(key, out var recipe))
        {
            recipe = new MixBombRecipe { Left = left, Center = center, Right = right };
            _mixBombFusions[key] = recipe;

            if (!_mixBombByCenter.TryGetValue(center, out var byCenter))
            {
                byCenter = new List<MixBombRecipe>();
                _mixBombByCenter[center] = byCenter;
            }
            byCenter.Add(recipe);
        }

        if (onSuccess != null) recipe.OnSuccess.Add(onSuccess);
        if (onFail != null) recipe.OnFail.Add(onFail);
    }

    public void RegisterMixBombFusion(
        PlantType left,
        PlantType center,
        PlantType right,
        PlantType resultPlantType)
    {
        RegisterMixBombFusion(left, center, right, (_, mid, _) =>
        {
            if (mid == null || CreatePlant.Instance == null) return;
            CreatePlant.Instance.SetPlant(mid.thePlantColumn, mid.thePlantRow, resultPlantType);
        });
    }

    public bool TryGetMixBombRecipes(PlantType centerPlantType, out IReadOnlyList<MixBombRecipe> recipes)
    {
        if (_mixBombByCenter.TryGetValue(centerPlantType, out var list))
        {
            recipes = list;
            return true;
        }
        recipes = Array.Empty<MixBombRecipe>();
        return false;
    }

    public void RegisterBanMix(
        PlantType plantType,
        Func<bool> canMix,
        Action? onAllowed = null,
        Action? onBlocked = null)
    {
        _banMixRules[plantType] = new BanMixRule
        {
            PlantType = plantType,
            CanMix = canMix ?? (static () => true),
            OnAllowed = onAllowed,
            OnBlocked = onBlocked,
        };
    }

    public bool TryGetBanMixRule(PlantType plantType, out BanMixRule rule)
        => _banMixRules.TryGetValue(plantType, out rule!);

    public void RegisterOnMixEvent(PlantType firstParent, PlantType secondParent, Action<Plant> action)
    {
        if (action == null) return;
        var key = (firstParent, secondParent);
        if (!_onMixEvents.TryGetValue(key, out var list))
        {
            list = new List<Action<Plant>>();
            _onMixEvents[key] = list;
        }
        list.Add(action);
    }

    public bool TryGetOnMixEvents(PlantType firstParent, PlantType secondParent, out IReadOnlyList<Action<Plant>> actions)
    {
        if (_onMixEvents.TryGetValue((firstParent, secondParent), out var list))
        {
            actions = list;
            return true;
        }
        actions = Array.Empty<Action<Plant>>();
        return false;
    }

    public void RegisterCard(PlantType plantType, int repeatTime = 1, bool isColorful = false, bool isNormal = false, List<Func<Transform?>>? parentSelectors = null)
    {
        _cards.Add(new CardRegistration
        {
            PlantType = plantType,
            RepeatTime = Math.Max(1, repeatTime),
            IsColorful = isColorful,
            IsNormal = isNormal,
            ParentSelectors = parentSelectors ?? new List<Func<Transform?>>(),
        });
    }
}
