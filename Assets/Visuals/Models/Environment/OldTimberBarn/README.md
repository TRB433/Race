# Small old timber barn

**Barn_Timber_Small** is a compact, dark wooden farm shed with a simple pitched roof, closed double doors, timber braces, blackened iron straps and a low stone footing. Pixel-painted cracks, knots, damp staining and moss suggest rotting wood; chipped door bottoms, slightly crooked braces and a shallow roof sag add restrained geometric wear.

The main footprint is **3.2 × 4.2 m**. Including the roof overhang and trim, its dimensions are approximately **3.63 m wide × 3.07 m high × 4.64 m deep**. The render mesh uses **416 triangles**. It is a static exterior prop: doors do not open and there is no modelled interior.

## Unity placement

Use **Prefabs/Barn_Timber_Small.prefab** at scale 1. The pivot is at the ground centre; **+Y is up and the doors face +Z**. No runtime behaviour or Rigidbody is included.

One renderer and one opaque **HDRP/Lit** material. Four **32×32 tiles** share a **64×64 atlas**: two dark timber treatments, roof boards and small stone/iron/recess swatches. Point-filtered, uncompressed sRGB, no mipmaps to avoid atlas bleeding. Flat shading, zero metallic and smoothness; GPU instancing enabled. The game's existing rendering supplies the dithering. No LODs are needed for this small mesh budget.

The prefab uses a separate **16-triangle convex MeshCollider** following the main gabled building shape. It covers the solid building and roof slope; decorative roof overhangs and thin trim are excluded. The collision FBX contains no visible mesh in the prefab. Remove or disable collision if the barn is only distant scenery.

The folder-scoped importer creates missing materials and prefabs while preserving existing artist edits. Manual commands:

- **Tools → Art → Old Timber Barn → Create Missing Prefabs**
- **Tools → Art → Old Timber Barn → Validate Pack**

`Source~/UnityValidation.txt` records imported triangle counts, bounds, ground pivot, door orientation, material and collision checks. `Source~/BlenderValidation.json` records FBX round-trip validation, including the closed, outward-facing convex collision hull.

## Blender source

`Source~/OldTimberBarn.blend` includes packed texture, a hidden export mesh in `EXPORT_BARN`, a hidden collision mesh in `COLLISION_ONLY`, and a visible preview copy in `PREVIEW_ONLY`. Unity ignores `Source~`, so it imports the FBXs without launching Blender. Ground, camera and lights are excluded from exports.

Rebuild from this folder:

```sh
OCIO="$PWD/Source~/preview_srgb.ocio" blender -b -noaudio -t 4 --python Source~/build_barn.py -- --render
OCIO="$PWD/Source~/preview_srgb.ocio" blender -b -noaudio -t 2 --python Source~/validate_barn.py
```

The included OCIO configuration avoids the installed Blender/library mismatch. The builder replaces generated assets; save manual edits separately. Omit `--render` to skip previews. `Source~/Previews/` contains front, front three-quarter and rear three-quarter Blender renders, without the game's final lighting or dithering.
