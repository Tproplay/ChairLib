# `.chair` Skin Pack Format

A `.chair` file is a standard **ZIP archive** renamed to `.chair` that lets you distribute one or more custom plant skins **without compiling a mod DLL**.

---

## Folder Location

Place `.chair` files anywhere inside:

```text
<GameRoot>/ChairLib/Skins/
```

ChairLib scans this directory **recursively** in alphabetical order on startup, so you can organize packs into subfolders:

```text
ChairLib/
  Skins/
    peashooter_gold.chair
    holiday/
      winter_pack.chair
  skins.json          # Saved per-plant skin selections (managed by ChairLib)
  .cache/skins/       # Auto-managed extraction cache
```

---

## Archive Structure

Every `.chair` archive must contain a `manifest.json` file at its **root**.

```text
my_pack.chair (ZIP)
├── manifest.json
├── pea/
│   ├── head.png
│   └── body.png
└── bundles/
    └── neon.bundle
```

> Paths inside `manifest.json` are always relative to the root of the archive and use forward slashes (`/`). Paths that escape the archive root (e.g. `../`) are blocked.

---

## `manifest.json` Schema

ChairLib supports two layouts:
- **Multi-skin pack**: top-level `"skins"` array.
- **Single-skin pack**: skin fields placed directly at the root (no `"skins"` array).

### Top-Level Fields

| Field | Type | Required | Description |
| --- | --- | --- | --- |
| `author` | `string` | No | Default author for entries that omit `author` (defaults to `"Unknown"`). |
| `version` | `string` | No | Default version for entries that omit `version` (defaults to `"1.0.0"`). |
| `skins` | `array` | Multi-skin | List of skin entry objects. |

### Skin Entry Fields

| Field | Type | Required | Description |
| --- | --- | --- | --- |
| `key` | `string` | **Yes** | Unique, stable namespaced ID (e.g. `"author.pack.skin_name"`). Used for persistence in `skins.json`. |
| `plant` | `string` | Yes\* | Target plant as a `PlantType` enum name (case-insensitive, e.g. `"Peashooter"`), numeric string (e.g. `"0"`), or ChairLib custom plant key. |
| `plantId` | `int` | Yes\* | Target plant as a numeric `PlantType` ID (e.g. `0`). |
| `displayName` | `string` | No | Human-readable skin name (defaults to `key`). |
| `author` | `string` | No | Overrides pack-level `author`. |
| `version` | `string` | No | Overrides pack-level `version`. |
| `mode` | `string` | No | `"sprite_swap"`, `"atlas_swap"`, or `"asset_bundle"` (alias `"prefab"`). Auto-detected from `sprites`, `atlases`, or `bundle` when omitted. |
| `sprites` | `object` | `sprite_swap` | Map of `SpriteRenderer` sprite name or GameObject name → relative PNG path. |
| `atlases` | `array` | `atlas_swap` | List of `{ textureName, width, height, png }` objects for re-slicing multi-sprite `Texture2D` atlases. |
| `bundle` | `string` | `asset_bundle` | Relative path to the Unity AssetBundle file. |
| `prefab` | `string` | `asset_bundle` | Prefab asset name inside `bundle`. |
| `preview` | `string` | No | Optional Almanac preview prefab asset name inside `bundle` (falls back to `prefab`). |
| `bullets` | `object` | No | Optional map of `BulletType` ID/name → bullet prefab asset name inside `bundle`. |

\* Provide either `plant` or `plantId`.

JSON comments (`// ...`) and trailing commas are allowed, and property names are case-insensitive.

---

## Examples

### Single-Skin Pack (`sprite_swap`)

```json
{
  "key": "tproplay.mypack.pea_ice",
  "plant": "Peashooter",
  "displayName": "Ice Peashooter",
  "author": "Tproplay",
  "version": "1.0.0",
  "sprites": {
    "Peashooter_head": "head.png",
    "Peashooter_body": "body.png"
  }
}
```

### Atlas Swap Pack (`atlas_swap`)

Use `atlas_swap` for full multi-sprite `Texture2D` atlases (e.g. converted `UnitySpriteReplacer` packs). Sprites are automatically re-sliced using scaled `rect`, `border`, normalized `pivot`, and adjusted `pixelsPerUnit`, without mutating vanilla textures.

```json
{
  "author": "ULTRA_Badlander 400",
  "version": "1.0.0",
  "skins": [
    {
      "key": "ultrabadlander.fancysprites.big_pumpkin",
      "plant": "BigPumpkin",
      "plantId": 1169,
      "displayName": "Fancy Big Pumpkin",
      "mode": "atlas_swap",
      "atlases": [
        { "textureName": "BigPumpkin", "width": 2048, "height": 2048, "png": "images/001_BigPumpkin.png" },
        { "textureName": "BigPumpkin", "width": 904,  "height": 384,  "png": "images/002_BigPumpkin.png" }
      ]
    }
  ]
}
```

Matching order:
1. Exact `(textureName, width, height)`
2. Case-insensitive `(textureName, width, height)`
3. Single-entry fallback by `textureName` only when exactly one entry exists for that name

Multiple skins in the same pack share cached `Texture2D` instances per PNG path.

### Multi-Skin Pack (`sprite_swap` + `asset_bundle`)

```json
{
  "author": "Tproplay",
  "version": "1.0.0",
  "skins": [
    {
      "key": "tproplay.mypack.pea_gold",
      "plant": "Peashooter",
      "displayName": "Golden Peashooter",
      "mode": "sprite_swap",
      "sprites": {
        "Peashooter_head": "pea/head.png"
      }
    },
    {
      "key": "tproplay.mypack.sun_neon",
      "plantId": 1,
      "displayName": "Neon Sunflower",
      "mode": "asset_bundle",
      "bundle": "bundles/neon.bundle",
      "prefab": "NeonSunflowerPrefab",
      "preview": "NeonSunflowerPreview",
      "bullets": {
        "0": "NeonBulletPrefab"
      }
    }
  ]
}
```

Multiple skins in the same pack can share a single `bundle` file—ChairLib caches each loaded `AssetBundle` once to avoid Unity double-load errors.

---

## Creating a `.chair` File

1. Put `manifest.json` and your PNG / `.bundle` files into a folder.
2. Zip the **contents** of that folder (not the outer folder itself), so `manifest.json` sits at the root of the zip.
3. Rename the file extension from `.zip` to `.chair`.
4. Drop it into `ChairLib/Skins/` and launch the game.

---

## Caching & Updates

- ChairLib extracts each `.chair` archive into `ChairLib/.cache/skins/<name>_<hash>/`, where `<hash>` is derived from the archive's path, file size, and last-modified timestamp.
- Replacing or editing a `.chair` file automatically extracts the updated version on the next launch.
- Deleting a `.chair` file automatically removes its stale cache folder on the next launch and safely falls back to vanilla for any plant that had that skin selected.
- Duplicate `key` values are skipped with a warning in the log.

---

## Troubleshooting

- **Missing root `manifest.json`**: Make sure you zipped the *contents* of your pack folder, not the folder itself.
- **Skin skipped with invalid target**: Verify `plant` matches a `PlantType` enum name, numeric ID, or registered ChairLib plant key.
- **Sprite didn't swap (`matched 0 SpriteRenderers`)**: Keys in `sprites` must match either the `Sprite.name` or the `GameObject.name` on a `SpriteRenderer` in the target plant prefab hierarchy.
- **Duplicate skin key**: Two packs (or a C# mod) registered the same `key`. Prefix keys with `<author>.<pack>.<skin>`.
