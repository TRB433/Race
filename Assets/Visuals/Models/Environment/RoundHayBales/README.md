# Round hay bales

Four farmland props made in Blender for the game's low-poly / PS1 aesthetic. Desaturated straw, coarse rolled ends, baked twine lines, flat shading and subtly irregular rims.

Drag the **Prefabs/** assets into the scene or a prefab scatter tool. Their pivots sit at ground level, scale is in metres, and the cylinder axis runs along local Unity Z. Rotate around Y to vary placement. They are static props; no Rigidbody is added.

| Prefab | Approximate size (width × height × depth) | Triangles: near / mid / far |
|---|---|---|
| HayBale_Round | 1.46 × 1.46 × 1.20 m | 96 / 64 / 24 |
| HayBale_Small | 1.11 × 1.12 × 1.00 m | 96 / 64 / 24 |
| HayBale_Weathered | 1.55 × 1.43 × 1.30 m | 96 / 64 / 24 |
| HayBales_Stack3 | 2.95 × 2.72 × 1.25 m | 288 / 192 / 72 |

Each prefab uses one mesh renderer per active LOD and one shared **HDRP/Lit** material with GPU instancing enabled. The material is opaque, single-sided, non-metallic and fully rough. No alpha cards or normal maps are used. A single convex collider uses the middle-detail mesh; the stack's collider is a combined hull, so the small gaps between bales are filled for collision. LOD changes switch renderers only, keeping the collider active.

The shared **64×64** atlas holds four **32×32** tiles: straw side, rolled end, weathered side and weathered end. Sampling is point filtered, uncompressed, sRGB, with mipmaps disabled to preserve the small tiles and prevent cross-tile bleed. LOD screen-height thresholds are 15%, 5.5% and 0.8%, then cull. Adjust these on the prefabs for your map's sightlines. Scene dithering can still be applied; a separate vertex-snapping material is not inherited by HDRP/Lit.

The importer is scoped to this folder. Missing materials/prefabs are created on import without overwriting existing prefab or material edits. Menu fallback: **Tools → Art → Hay Bales → Create Missing Prefabs**. **Validate Pack** verifies the Unity imports.

## Source

`Source~/RoundHayBales.blend` is the editable master, with packed texture and separate collections for each prop. All meshes retain their origin and LODs; the preview ground, camera and lighting are excluded from the exports. Unity ignores `Source~`, so it imports the FBXs without requiring Blender. Individual pixel tiles, renders and validation reports are in this folder too.

Rebuild from the repository root:

```bash
export OCIO="$PWD/Assets/Visuals/Models/Environment/RoundHayBales/Source~/preview_srgb.ocio"
blender -b -noaudio -t 4 --python Assets/Visuals/Models/Environment/RoundHayBales/Source~/build_bales.py -- --render
```

The small OCIO configuration works around the installed Blender package's colour-config mismatch and affects only previews. Texture PNG bytes are written directly as sRGB pixel artwork. Rebuilding replaces generated assets; save hand-edited versions separately first.

`validate_bales.py` round-trips the FBXs through Blender to check closed geometry, outward normals, UVs, triangle counts, metre scale and ground pivots. All models and textures are original generated artwork. Preview images are Blender renders, not screenshots of the game's HDRP scene.
