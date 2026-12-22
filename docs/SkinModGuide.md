# Making a Skin Mod (DLL) with ChairLib

This guide covers building a **C# DLL skin mod** against ChairLib.

> If you only need to swap PNG sprites, atlases, or AssetBundle prefabs without custom runtime logic, use the DLL-free [`.chair` skin pack format](./ChairFile.md) instead.

---

## 1. Prerequisites & Project Setup

Target **`net6.0`** and reference the ChairLib assembly matching your loader:
- **BepInEx**: `ChairLib.BepInEx.dll` (`BepInEx.Unity.IL2CPP` plugin)
- **MelonLoader**: `ChairLib.MelonLoader.dll` (`MelonMod`)

Add a hard dependency on ChairLib so your mod initializes **after** ChairLib and **before** `ResourcesManager.LoadSkin()` runs.

### BepInEx Entry Point

```csharp
using BepInEx;
using BepInEx.Unity.IL2CPP;
using ChairLib;

namespace MySkinMod;

[BepInPlugin("author.myskinmod", "My Skin Mod", "1.0.0")]
[BepInDependency(Core.Guid)]
public sealed class Plugin : BasePlugin
{
    public override void Load()
    {
        RegisterSkins();
    }

    private static void RegisterSkins()
    {
        // Call Core.Skins.Register(...) here (see Section 3).
    }
}
```

### MelonLoader Entry Point

```csharp
using ChairLib;
using MelonLoader;

[assembly: MelonInfo(typeof(MySkinMod.Mod), "My Skin Mod", "1.0.0", "Author")]
[assembly: MelonGame("LanPiaoPiao", "PlantsVsZombiesRH")]

namespace MySkinMod;

public sealed class Mod : MelonMod
{
    public override void OnInitializeMelon()
    {
        RegisterSkins();
    }

    private static void RegisterSkins()
    {
        // Call Core.Skins.Register(...) here (see Section 3).
    }
}
```

---

## 2. Namespaces & Interop Tip

MelonLoader wraps game types in the `Il2Cpp` namespace; BepInEx exposes them globally. If you compile for both loaders from one project, add a `GlobalUsings.cs`:

```csharp
#if MELONLOADER
global using Il2Cpp;
#endif
```

---

## 3. Registering Skins

All skins are registered via `Core.Skins.Register(PlantSkinDefinition)` using a **stable namespaced key** (e.g. `"author.mod.peashooter_gold"`). ChairLib stores user selections in `ChairLib/skins.json` keyed by `PlantType` ID → skin `Key`, so removing or reordering mods never corrupts vanilla save data.

You can target a plant by:
- **Numeric `PlantType` ID** (`int targetPlantId`, e.g. `(int)PlantType.Peashooter`)
- **ChairLib custom plant key** (`string targetPlantKey`, e.g. `"author.othermod.custom_pea"`)

### Mode A: `prefabBuilder` / `previewBuilder` (Recommended for cloning vanilla)

During `ResourcesManager.LoadSkin()`, `ResourcesManager.Instance` may still be `null`. Use `prefabBuilder` / `previewBuilder` so ChairLib passes the vanilla base prefab and preview directly from `_plantPrefabs[id][0]` / `_plantPreviews[id][0]`:

```csharp
using ChairLib;
using ChairLib.Assets;
using ChairLib.Models;
using UnityEngine;

Core.Skins.Register(new PlantSkinDefinition(
    key: "author.myskinmod.golden_pea",
    targetPlantId: (int)PlantType.Peashooter,
    displayName: "Golden Peashooter",
    author: "Author",
    version: "1.0.0",
    prefabBuilder: basePrefab =>
    {
        var clone = Object.Instantiate(basePrefab, TextureSkinBuilder.GetPrefabHolder());
        clone.name = "GoldenPea_Prefab";
        // Modify renderers, colors, materials, scripts, etc.
        foreach (var sr in clone.GetComponentsInChildren<SpriteRenderer>(true))
            sr.color = new Color(1f, 0.85f, 0.25f, 1f);
        return clone;
    },
    previewBuilder: basePreview =>
    {
        var clone = Object.Instantiate(basePreview, TextureSkinBuilder.GetPrefabHolder());
        clone.name = "GoldenPea_Preview";
        foreach (var sr in clone.GetComponentsInChildren<SpriteRenderer>(true))
            sr.color = new Color(1f, 0.85f, 0.25f, 1f);
        return clone;
    }));
```

> ChairLib automatically calls `TextureSkinBuilder.ParkTemplate(...)` on returned prefabs/previews, keeping `activeSelf = true` under an inactive `DontDestroyOnLoad` holder so Almanac and lawn `Instantiate()` calls spawn them visible.

### Mode B: AssetBundle (`prefabFactory` / `previewFactory`)

Use `BundleLoader` to load prefabs safely on both BepInEx and MelonLoader (handles non-generic `LoadAsset(name, Il2CppType.Of<T>())` and sets `HideFlags`):

```csharp
using System.IO;
using ChairLib;
using ChairLib.Assets;
using ChairLib.Models;
using UnityEngine;

string bundlePath = Path.Combine(modFolder, "my_skins.bundle");
AssetBundle? bundle = BundleLoader.LoadBundle(bundlePath);

if (bundle != null)
{
    Core.Skins.Register(new PlantSkinDefinition(
        key: "author.myskinmod.neon_sunflower",
        targetPlantId: (int)PlantType.SunFlower,
        displayName: "Neon Sunflower",
        author: "Author",
        version: "1.0.0",
        prefabFactory: () => BundleLoader.LoadPrefab(bundle, "NeonSunflowerPrefab")!,
        previewFactory: () => BundleLoader.LoadPrefab(bundle, "NeonSunflowerPreview")!));
}
```

### Mode C: PNG Sprite Swap (`spriteOverrides`)

Map `Sprite.name` or `GameObject.name` (on a `SpriteRenderer`) to absolute PNG file paths. ChairLib clones the vanilla prefab and replaces matching sprites automatically:

```csharp
using System.Collections.Generic;
using System.IO;
using ChairLib;
using ChairLib.Models;

Core.Skins.Register(new PlantSkinDefinition(
    key: "author.myskinmod.ice_pea",
    targetPlantId: (int)PlantType.Peashooter,
    displayName: "Ice Peashooter",
    author: "Author",
    version: "1.0.0",
    spriteOverrides: new Dictionary<string, string>
    {
        ["Peashooter_head"] = Path.Combine(modFolder, "head.png"),
        ["Peashooter_body"] = Path.Combine(modFolder, "body.png"),
    }));
```

### Mode D: Multi-Sprite Atlas Swap (`AtlasSkinCloner`)

If you are re-slicing full `Texture2D` sprite atlases by `(textureName, width, height)`, reuse `ChairLib.Assets.AtlasSkinCloner`:

```csharp
using System.Collections.Generic;
using ChairLib;
using ChairLib.Assets;
using ChairLib.Models;

var cloner = new AtlasSkinCloner(
    skinKey: "author.myskinmod.big_pumpkin",
    entries: new List<AtlasReplacementEntry>
    {
        new("BigPumpkin", 2048, 2048, Path.Combine(modFolder, "001_BigPumpkin.png")),
    });

Core.Skins.Register(new PlantSkinDefinition(
    key: "author.myskinmod.big_pumpkin",
    targetPlantId: 1169,
    displayName: "Fancy Big Pumpkin",
    author: "Author",
    version: "1.0.0",
    prefabBuilder: basePrefab => cloner.BuildClonedVariant(basePrefab, "BigPumpkin_Prefab")!,
    previewBuilder: basePreview => cloner.BuildClonedVariant(basePreview, "BigPumpkin_Preview")!));
```

---

## 4. Overriding Bullets (Optional)

Pass `bulletOverrides` (`IReadOnlyDictionary<int, Func<GameObject>>`) to override bullet prefabs when the skin is applied:

```csharp
bulletOverrides: new Dictionary<int, Func<GameObject>>
{
    [(int)BulletType.Pea] = () => BundleLoader.LoadPrefab(bundle, "CustomPeaBullet")!,
}
```

---

## 5. Rules & Best Practices

- **Never mutate vanilla assets**: Always clone `basePrefab` / `basePreview` and create new `Texture2D` / `Sprite` instances.
- **Do not call `clone.SetActive(false)`** on template clones — parent them to `TextureSkinBuilder.GetPrefabHolder()` with `activeSelf = true`. Calling `SetActive(false)` causes the Almanac preview to spawn blank/inactive.
- **Keep keys unique**: Duplicate keys throw `InvalidOperationException` in `Core.Skins.Register(...)`. Prefix keys with `<author>.<mod>.<skin>`.
- **Register early**: Always register during `Load()` / `OnInitializeMelon()` before `ResourcesManager.LoadSkin()` runs.
- **Do not call `AssetBundle.LoadFromFile` twice** on the same file path — cache loaded `AssetBundle` references once.

---

## 6. Quick Troubleshooting

| Symptom | Cause / Fix |
| --- | --- |
| Skin arrow missing in Almanac | No skin was applied to that `PlantType` during `LoadSkin()`. Check logs for `Skipping skin '...'`. |
| Skin switches to blank/invisible | Template clone had `activeSelf = false`, or `prefabBuilder`/`prefabFactory` returned `null`. Parent clones under `TextureSkinBuilder.GetPrefabHolder()` with `activeSelf = true`. |
| `prefabFactory` gets null `ResourcesManager.Instance` | Switch from `prefabFactory` to `prefabBuilder` (receives vanilla `basePrefab` directly). |
| `Duplicate skin key` error | Another mod or `.chair` pack already registered the same `key`. |
