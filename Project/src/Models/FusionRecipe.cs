using System;

namespace ChairLib.Models;

/// <summary>
/// Defines a custom fusion recipe injected into MixData after InitMixData().
/// Parents and result can be referenced either by vanilla/custom numeric PlantType ID
/// or by ChairLib namespaced string key (resolved at apply time).
/// </summary>
public sealed class FusionRecipe
{
    public string Key { get; }
    public int? ParentAId { get; }
    public string? ParentAKey { get; }
    public int? ParentBId { get; }
    public string? ParentBKey { get; }
    public int? ResultId { get; }
    public string? ResultKey { get; }

    /// <summary>
    /// If true, registers both (A, B) -> Result and (B, A) -> Result.
    /// If false, registers only ordered (A, B) -> Result.
    /// </summary>
    public bool Unordered { get; }

    public FusionRecipe(
        string key,
        int parentAId,
        int parentBId,
        int resultId,
        bool unordered = true)
    {
        Key = ValidateKey(key);
        ParentAId = parentAId;
        ParentBId = parentBId;
        ResultId = resultId;
        Unordered = unordered;
    }

    public FusionRecipe(
        string key,
        string? parentAKey,
        int? parentAId,
        string? parentBKey,
        int? parentBId,
        string? resultKey,
        int? resultId,
        bool unordered = true)
    {
        Key = ValidateKey(key);
        ParentAKey = parentAKey;
        ParentAId = parentAId;
        ParentBKey = parentBKey;
        ParentBId = parentBId;
        ResultKey = resultKey;
        ResultId = resultId;
        Unordered = unordered;
    }

    private static string ValidateKey(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("Fusion recipe key must be non-empty.", nameof(key));
        return key.Trim();
    }
}
