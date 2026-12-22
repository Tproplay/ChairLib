# Handoff: batch fix for pumpkin sprite holes (PvZ Fusion)

## Goal
A friend (UŁTRA_Badlander 400) swaps pumpkin images in their mod. The game still cuts holes where the **old** eyes and mouth were. Build a one-click C# tool that fixes all listed sprites and saves once.

## Current workflow
1. Replace the Texture2D image with another app (likely UABEA).
2. Fix each sprite in a Python editor ("Unified Sprite Editor", by denis; the zip is labelled "by SHEL"): Custom Outline, Apply Outline Changes, Save to Container. It is slow and saves one at a time.

The editor is a PyInstaller build: Python 3.12, PyQt5, UnityPy. Main script: `unified_sprite_editor2_fixed.pyc` (not yet inspected).

## Findings (from the BASE GAME dump of `pumpkin_damage1`, path ID 12810)
- The outline is the render mesh in `m_RD`: 139 vertices, 474 indices (UInt16). `m_PhysicsShape` is empty.
- Vertex channels: position float3 in stream 0, UV float2 in stream 1 (starts at a 16-byte boundary). All stored UVs are zero.
- `textureRect`: x 4, y 652, 479 x 292. `uvTransform`: (100, 243.5, 100, 798). `settingsRaw`: 64. `m_PixelsToUnits`: 100. Pivot (0.5, 0.5).
- Texture: FileID 0, PathID 445.

## Fix
Replace the mesh with a rectangle:
- Positions from `x = (textureRect.x[+width] - uvTransform.y) / uvTransform.x`, and likewise for y with `.w` and `.z`
- Vertex order TL, TR, BL, BR; indices 0,1,2, 2,1,3
- UV stream: 32 zero bytes; total vertex data 80 bytes
- Submesh: `vertexCount` 4, `indexCount` 6

## Files so far
- `pumpkin_damage1-fixed.json`: patched base game dump
- `Program.cs`: AssetsTools.NET batch tool. Usage: `dotnet run -- <data.unity3d> <ids.txt>`; needs `classdata.tpk` next to the exe

**Neither has been compiled or tested in game.**

## Open items
- Get the friend's own Sprite dump and custom PNG. Do not import the patched base game file into their mod before comparing.
- Confirm the container is a bundle holding `resources.assets` (assumed by `Program.cs`).
- Get the sprite IDs as typed text (handwritten list: about 14 pumpkins, about 40 sprites). Verify names before saving; IDs may change between game versions.
- Test one sprite on a backup before running the batch.
- A custom image larger than `textureRect` would be cropped. A rectangle could also show neighbouring art if sprites are packed tightly.
