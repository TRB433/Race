# Old stone bridge supports

Three solid masonry piers for countryside bridges. Large individually modelled, irregular limestone blocks, using the same mottled stone palette as LightStoneWalls. Uneven courses, chipped corners and recessed dark infill. Flat bearing surfaces and a broad footing make placement straightforward.

- **BridgePier_Short**: 3 m tall, nominal 1.25 × 1.5 m shaft.
- **BridgePier_Tall**: 4.2 m tall, nominal 1.35 × 1.6 m shaft.
- **BridgeSupport_Wide**: 3 m tall, nominal 3.4 × 1.5 m shaft.

Footings and caps extend beyond those shaft dimensions. See `SupportCatalogue.json` for exact exported bounds and triangle counts.

Drag the matching prefab from `Prefabs/` into the scene. Scale 1 uses metres; the pivot is at ground centre, Unity +Y is up, and the broad side of the wide support runs along X. Each prefab has a simple BoxCollider covering the shaft, excluding chipped trim. No runtime scripts or Rigidbody.

One renderer and one shared opaque HDRP/Lit material per prefab. A **64×64 atlas with four 32×32 stone tiles** uses point filtering, flat normals, zero metallic/smoothness and no mipmaps for the retro style. Each visible stone has a battered low-poly outline; texture mottling matches the existing limestone walls. Existing asset names are retained to preserve scene references.

`Source~/OldBrickBridgeSupports.blend` contains packed texture, hidden export meshes at the origin, and a visible gallery in `PREVIEW_ONLY`. Unity ignores `Source~` and imports only the exported FBXs. The gallery ground/camera/light are excluded from export. Previews are Blender renders without the game's dithering.

Rebuild from this folder:

```sh
OCIO="$PWD/Source~/preview_srgb.ocio" blender -b -noaudio -t 4 --python Source~/build_supports.py -- --render
```

The generator overwrites its outputs; save manual edits separately. The folder-scoped Unity importer creates missing prefabs/materials and preserves existing edits. Use **Tools → Art → Old Brick Bridge Supports → Validate Pack** to check the imported meshes, HDRP material, pivots and collision. Validation reports live under `Source~/`.
