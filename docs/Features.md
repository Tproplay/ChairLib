# ChairLib Gameplay & Content API

Reference for ChairLib's domain registries exposed on `ChairLib.Core` (PvZ Fusion 4.2, dual `MelonLoader` and `BepInEx` builds).

For skins, see [SkinModGuide.md](SkinModGuide.md) (C# DLL mods) and [ChairFile.md](ChairFile.md) (DLL-free `.chair` packs).

---

## Registry Overview

| Property | Class | Purpose |
| --- | --- | --- |
| `Core.TypeTags` | `TypeTagRegistry` | Plant/zombie `TypeMgr` trait flags & skin-scoped overrides |
| `Core.Almanac` | `AlmanacRegistry` | Custom plant/zombie almanac text & display names |
| `Core.Gameplay` | `GameplayRegistry` | Ultimate plants, super skills, `MixBomb` fusions, `BanMix` rules, `OnMix` hooks |
| `Core.Bullets` | `BulletRegistry` | Custom bullets, skin projectiles, custom `MoveWay` ticks |
| `Core.Media` | `MediaRegistry` | Custom particles, sprites, cherry-bomb prefabs, audio clips |
| `Core.Buffs` | `BuffRegistry` | Custom Travel buffs, debuffs, text overrides |
| `Core.Interactions` | `InteractionRegistry` | Bucket/item usage and fertilize upgrade callbacks |
| `Core.Levels` | `LevelRegistry` | Custom levels on board type `66` |
| — | `ExtensionDataStore` | Per-`GameObject` (native `GetInstanceID()`) and per-type key-value metadata |

---

## 1. Type Tags (`Core.TypeTags`)

Replaces scattered mutable trait lists with `[Flags]` enums (`PlantTypeTag`, `ZombieTypeTag`) and skin-scoped tri-state overrides.

```csharp
using ChairLib;
using ChairLib.Models;

// Force plant traits on TypeMgr and Plant.plantTag
Core.TypeTags.AddPlantTags(myPlantType, PlantTypeTag.Nut | PlantTypeTag.Fire | PlantTypeTag.Uncrashable);

// Override a trait only when skin index 1 is active (null = inherit native)
Core.TypeTags.SetPlantSkinOverride(myPlantType, skinIndex: 1, PlantTypeTag.Flying, true);

// Zombie traits
Core.TypeTags.AddZombieTags(myZombieType, ZombieTypeTag.Big | ZombieTypeTag.Driver);
```

- `PlantTypeTag.Uncrashable` is injected directly into `TypeMgr.UncrashablePlants` during `ResourcesManager.LoadSkin`.
- **Note**: Only `ZombieTypeTag.Big` and `ZombieTypeTag.Driver` currently have backing `TypeMgr` predicates in PvZ Fusion 4.2. The other 7 enum flags (`Elite`, `Air`, `NotRandomBungi`, `NotRandom`, `Ultimate`, `UselessHypno`, `Water`) are reserved.

---

## 2. Almanac & Display Names (`Core.Almanac`)

Injects entries on `AlmanacDataLoader.LoadPlantData` / `LoadZombieData` and overrides `Lawnf.GetName(...)`.

```csharp
Core.Almanac.RegisterPlant(
    plantType: myPlantType,
    name: "Frost Pea",
    info: "Fires chilling peas.",
    introduce: "Born in the freezer.",
    cost: "175"
);

Core.Almanac.RegisterZombie(
    zombieType: myZombieType,
    name: "Bucket Bot",
    info: "Reinforced armor.",
    introduce: "Built for endurance."
);

// Standalone display name override
Core.Almanac.SetPlantName(myPlantType, "Frost Pea+");
Core.Almanac.SetZombieName(myZombieType, "Bucket Bot Mk.II");
```

---

## 3. Gameplay Hooks (`Core.Gameplay`)

```csharp
// Ultimate / StrongUltimate Travel flags
Core.Gameplay.AddUltimatePlant(myPlantType);
Core.Gameplay.RegisterStrongUltimatePlant(myPlantType, travelUnlockId: 12);

// Custom SuperSkill (invoked via Money.ReinforcePlant)
Core.Gameplay.RegisterSuperSkill(
    myPlantType,
    costSelector: plant => 500,
    action: plant => { /* trigger ability */ }
);

// 3-plant horizontal MixBomb fusion (indexed by center PlantType)
Core.Gameplay.RegisterMixBombFusion(
    left: PlantType.Peashooter,
    center: PlantType.SunFlower,
    right: PlantType.WallNut,
    resultPlantType: myPlantType
);

// Or with custom success/fail callbacks
Core.Gameplay.RegisterMixBombFusion(
    left, center, right,
    onSuccess: (l, c, r) => { /* spawn custom result */ },
    onFail: (l, c, r) => { /* optional failure effect */ }
);

// Conditional BanMix rule (suppresses native unlock toast via scoped depth counter)
Core.Gameplay.RegisterBanMix(
    myPlantType,
    canMix: () => someCondition,
    onAllowed: () => { },
    onBlocked: () => { }
);

// Post-fusion callback on Plant.Start
Core.Gameplay.RegisterOnMixEvent(PlantType.Peashooter, PlantType.SunFlower, plant =>
{
    // runs when a plant with those parents initializes
});
```

- **Note**: `RegisterCard` / `CardRegistration` metadata is stored on `Core.Gameplay.Cards`, but the custom card-picker UI page is **deferred**.

---

## 4. Bullets & Moving Ways (`Core.Bullets`)

```csharp
// Register a custom bullet prefab
Core.Bullets.Register(myBulletType, bulletPrefab);

// Register a skin projectile cloned from a source BulletType
// (skips Transform/RectTransform/SpriteRenderer when copying missing components)
Core.Bullets.RegisterSkinBullet(BulletType.Pea, mySkinBulletType, skinBulletPrefab);

// Custom movement behavior called on Bullet.Tick
Core.Bullets.RegisterMovingWay(moveWayId: 1001, bullet =>
{
    // update bullet.transform.position
});
```

Skin bullet injection is idempotent across repeated `ResourcesManager.LoadSkin` calls.

---

## 5. Media (`Core.Media`)

```csharp
Core.Media.RegisterParticle(myParticleType, particlePrefab);
Core.Media.RegisterSprite(spriteId: 10001, sprite);
Core.Media.RegisterCherryBomb(myCherryBombType, explosionPrefab);

// AudioClip passed as UnityEngine.Object (late-bound to avoid UnityEngine.AudioModule dependency)
Core.Media.RegisterSound(soundId: 10001, audioClipObject);
```

- `BoardAction.CreateCherryExplode` spawns `explosionPrefab` directly via `ParticleManager`.
- Instant explosions (`immediately == true`) currently log a warning instead of calling `Explode(null)` to avoid NRE.

---

## 6. Buffs & Debuffs (`Core.Buffs`)

Uses `IdAllocator` with optional stable string keys and locks registration after `Core.State == RegistrationState.Applied`.

```csharp
int advId = Core.Buffs.RegisterAdvancedBuff(
    text: "+25% attack speed",
    canUnlock: () => true,
    cost: 0,
    plantType: PlantType.Peashooter,
    key: "author.mod.fast_attack"
);

int ultiId = Core.Buffs.RegisterUltimateBuff(
    text: "Double projectiles",
    plantType: PlantType.Peashooter,
    key: "author.mod.double_shot"
);

int debuffId = Core.Buffs.RegisterDebuff(
    text: "Zombies move 20% faster",
    zombieType: ZombieType.NormalZombie,
    key: "author.mod.fast_zombies"
);
```

Wired into:
- `TravelMgr.GetAdvancedBuffPool` & `GetDebuffPool`
- `TravelMgr.GetText`
- `TravelLookMenu.GetAdvBuffs`, `GetDebuffs`, `GetUltiBuffs` (when `showAll` is true)
- `TravelBuffOptionButton.SetBuff` & `SetPlant()`

- **Note**: `SetAlmanacCategory` / `AlmanacBuffMenu` category rendering is **deferred**.

---

## 7. Plant Interactions (`Core.Interactions`)

```csharp
// Bucket / item usage on a plant
Core.Interactions.RegisterUseItem(PlantType.WallNut, myBucketType, plant =>
{
    // handle item usage; bucket GameObject is destroyed after callback
});

// Fertilize upgrade (callback or target PlantType overload)
Core.Interactions.RegisterUseFertilize(PlantType.Peashooter, myUpgradedPlantType);
```

Unlike CustomizeLib, `Fertilize.Upgrade` only destroys the fertilizer object when a custom handler actually runs.

---

## 8. Custom Levels (`Core.Levels`)

Custom levels run on board type `66` (`LevelRegistry.CustomBoardType`) and use `IdAllocator` for collision-safe IDs.

```csharp
int levelId = Core.Levels.Register(new CustomLevelDefinition
{
    Name = "My Custom Level",
    StartingSun = 750,
    WaveCount = 12,
    IsConveyor = false,
    PreSelectCards = () => new() { PlantType.Peashooter, PlantType.SunFlower },
    ConveyBeltPlants = () => new(),
    AllowedZombies = () => new() { ZombieType.NormalZombie, ZombieType.ConeheadZombie },
    InitialPlants = () => new() { (0, 2, PlantType.SunFlower) },
    AdvBuffs = () => new() { advId },
    UltiBuffs = () => new() { (ultiId, 1) },
    Debuffs = () => new() { debuffId },
    OnInitBoard = initBoard => { },
    OnBoardStart = board => { },
}, key: "author.mod.level_1");
```

Wired into `WaveManager.GetMaxWave`, `ConveyManager.Awake` / `GetCardPool`, `InitZombieList.PickZombie`, `Board.Start`, `InitBoard.Start` / `PreSelectCard` / `RightMoveCamera`, `InGameUI.SetUniqueText`, and `SynergyDisplay.Start`.

---

## 9. Metadata Store (`ExtensionDataStore`)

Thread-safe key-value storage keyed by native Unity `GetInstanceID()` so values stay consistent across distinct Il2CppInterop managed wrappers for the same `GameObject`.

```csharp
using ChairLib.Runtime;

gameObject.SetData("my_mod.charge", 3);
int charge = gameObject.GetData<int>("my_mod.charge");

// Reclaim entries when cleaning up
ExtensionDataStore.Remove(gameObject);
ExtensionDataStore.ClearInstances();

// Per-type static data
ExtensionDataStore.SetStaticData<MyMod>("loaded_count", 5);
int count = ExtensionDataStore.GetStaticData<int>("loaded_count");
```
