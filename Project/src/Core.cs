using System;
using System.IO;
using ChairLib.Assets;
using ChairLib.Platform;
using ChairLib.Registry;
using HarmonyLib;

namespace ChairLib;

/// <summary>
/// Central bootstrap for ChairLib
/// </summary>
public static class Core
{
    public const string Guid = "com.chairlib.pvzfusion";
    public const string Name = "ChairLib";
    public const string Version = "1.0.0";
    public const string Author = "Tproplay";

    private static bool _initialized;
    private static HarmonyLib.Harmony? _harmony;

    /// <summary>Current lifecycle state of the registration registries.</summary>
    public static Models.RegistrationState State { get; internal set; } = Models.RegistrationState.Open;

    /// <summary>Directory where ChairLib stores persistent configs (e.g. skin selections).</summary>
    public static string DataDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "ChairLib");

    /// <summary>Directory recursively scanned for DLL-free <c>.chair</c> skin packs.</summary>
    public static string SkinsDirectory => Path.Combine(DataDirectory, "Skins");

    public static PlantRegistry Plants { get; } = new();
    public static ZombieRegistry Zombies { get; } = new();
    public static FusionRegistry Fusions { get; } = new();
    public static SkinRegistry Skins { get; } = new();
    public static TypeTagRegistry TypeTags { get; } = new();
    public static AlmanacRegistry Almanac { get; } = new();
    public static GameplayRegistry Gameplay { get; } = new();
    public static BulletRegistry Bullets { get; } = new();
    public static MediaRegistry Media { get; } = new();
    public static BuffRegistry Buffs { get; } = new();
    public static InteractionRegistry Interactions { get; } = new();
    public static LevelRegistry Levels { get; } = new();

    internal static void Initialize(HarmonyLib.Harmony harmony)
    {
        if (_initialized) return;
        _initialized = true;
        _harmony = harmony;

        Directory.CreateDirectory(DataDirectory);
        Skins.LoadPersistence(Path.Combine(DataDirectory, "skins.json"));

        // Discover DLL-free .chair skin packs recursively under ChairLib/Skins/.
        ChairPackLoader.LoadAll(SkinsDirectory, Path.Combine(DataDirectory, ".cache", "skins"));

        // Apply all Harmony patches
        _harmony.PatchAll(typeof(Core).Assembly);
    }

    internal static void Shutdown()
    {
        try
        {
            Skins.SavePersistence(Path.Combine(DataDirectory, "skins.json"));
        }
        catch (Exception ex)
        {
            ChairLog.Warn($"Failed to save skin persistence on shutdown: {ex.Message}");
        }
    }
}
