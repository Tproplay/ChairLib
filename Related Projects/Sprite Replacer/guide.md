# UnitySpriteReplacer — User Guide

`UnitySpriteReplacer.exe` replaces `Texture2D` sprite sheets and individual `Sprite` images inside Unity's `data.unity3d` bundle, automatically converts tight sprite render meshes into full rectangles (preventing old cutout holes from showing through), and lets you export reusable `.usrpatch` packs that work across game updates without needing PathIDs.

---

## Requirements

- Windows (x64)
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) installed on the PC
- `UnitySpriteReplacer.exe` (single standalone executable — `classdata.tpk` and all libraries are embedded inside)

---

## 1. Load `data.unity3d`

1. Open `UnitySpriteReplacer.exe` (or drag and drop `data.unity3d` onto `UnitySpriteReplacer.exe`).
2. Click **Browse...**, select your game's `data.unity3d`, and click **Load Bundle**.
3. Use the **Search** box to filter by texture name, sprite name, or PathID (e.g., `CactusPumpkin`).
   - **Tight mesh only**: hides sprites that already use a 4-vertex / 6-index rectangle mesh.
   - **Modified only**: shows only textures/sprites with unsaved queued edits.

---

## 2. Replace a Texture Sheet or Individual Sprite

### Option A: Replace a Full Sprite Sheet (`Texture2D`)
Use this when you have a complete sprite sheet PNG (e.g., `cactuspumpkin.png`).
1. Select the `Texture2D` in the left panel (or double-click it / click **Edit Texture Sheet...**).
2. Click **Upload Custom PNG...** and choose your custom sheet.
3. Compare **Old (Current)** and **After (Custom)** side by side:
   - **Left-drag** to pan both views together.
   - **Mouse wheel** to zoom both views together.
   - Click **Reset View** to fit the image back to the window.
   - Toggle **Show sprite rects** to verify your custom sprites sit inside their orange `Texture Rect` boxes.
   - Keep **Auto-fix sprite masks** checked so every sprite using this sheet gets its mesh fixed automatically.
4. Click **Apply** to queue the edit.

### Option B: Replace a Single Sprite (`Sprite`)
Use this when you only want to swap one piece on a sheet.
1. Select a `Sprite` in the right table and double-click it (or click **Edit Data...**).
2. Click **Upload Custom PNG...** and choose the cropped PNG for that sprite.
3. Verify alignment in **After (Custom)** (toggle **Auto-fit to original size** if needed) and keep **Auto-fix sprite mask** checked.
4. Click **Apply** to composite it onto the sheet and queue the edit.

---

## 3. Save `data.unity3d`

1. Once all edits are queued (marked with `*` in the Texture2D list), click **Save Bundle**.
2. Confirm the prompt. The app will:
   - Encode the modified textures and fix all queued sprite meshes.
   - Create a timestamped `.bak` backup next to `data.unity3d`.
   - Write the updated, LZ4-compressed `data.unity3d`.

---

## 4. Re-apply Mods After a Game Update (No PathIDs Needed)

PathIDs change whenever the game updates, so save your edits as a **Patch Pack** (`.usrpatch`):

### Create the Patch Pack
1. Queue all your texture/sprite edits in `UnitySpriteReplacer.exe`.
2. **Before clicking Save Bundle**, click **Export Patch Pack...** and save the `.usrpatch` file (e.g., `my_pumpkins.usrpatch`).
   *(Clicking **Save Bundle** clears the pending queue, so always export first.)*
3. Click **Save Bundle** to patch your current `data.unity3d`.

### Apply to a Newer Game Version
1. Open the new `data.unity3d` in `UnitySpriteReplacer.exe` and click **Load Bundle**.
2. Click **Apply Patch Pack...** and select your `.usrpatch` file.
3. The app automatically matches every `Texture2D` (by name + dimensions) and `Sprite` (by name) in the new bundle and queues all custom PNGs and mesh fixes.
4. Click **Save Bundle**.

---

## Notes & Tips

- **Stay inside `Texture Rect` bounds**: Any art drawn outside a sprite's `Texture Rect` on a sheet will be cropped in-game.
- **Tightly packed sheets**: Because the sprite mesh becomes a full rectangle, neighbouring sprites that overlap inside the same `Texture Rect` could become visible.
- **Restoring a backup**: If anything looks wrong in-game, delete `data.unity3d` and rename the `data.unity3d.<timestamp>.bak` file back to `data.unity3d`.
