# Light stone spline walls

Three pale limestone variants: **Wall_Limestone_A/B/C**. Rough, faceted stones retain the low-poly countryside style, with warmer cream, grey and weathered green-grey variation. Laid coping has a **level 1.40 m top** throughout each module; its battered sides retain an irregular outline. These are separate assets from the original dark rubble wall.

## Placement

Use **Prefabs/** at scale 1 with **+Z forward / +Y up** and **2 m centre-to-centre spacing**. Ground-level pivots sit at the centre of each section; connectors are at Z = -1 and +1. Mix A/B/C with the same orientation. Geometry and UVs match at both ends across all three variants. Overall width is approximately 0.66–0.69 m.

The wall is solid, with recessed infill behind the stones. Each prefab includes a **0.56 × 1.40 × 2.0 m BoxCollider**. Remove it if your spline system generates collision. Mesh Read/Write is enabled for spline deformers; BoxColliders do not deform with the mesh. Rigid modules can gap on tight curves or abrupt slopes; use mesh deformation or mitered joins there. End-cut stones are intended for continuous runs; dress exposed terminal cuts with an end pier if required.

## Art and import

**964 triangles per section**, one renderer and one shared opaque **HDRP/Lit** material. Four **32×32** stone tiles share one **64×64** atlas, point-filtered and uncompressed with mipmaps disabled to prevent tile bleeding. Zero metallic and smoothness; GPU instancing enabled. No runtime scripts or LODs.

The scoped importer creates missing prefabs/materials and preserves existing artist edits. Manual commands:

- **Tools → Art → Light Stone Walls → Create Missing Prefabs**
- **Tools → Art → Light Stone Walls → Validate Pack**

`Source~/UnityValidation.txt` records Unity mesh, bounds, connector, material and collider checks. `Source~/MeshValidation.txt` records Blender geometry and UV checks. The original wall and fence assets are not modified.

## Blender source

`Source~/LightStoneWalls.blend` contains packed textures, hidden export meshes at the origin and linked gallery copies under `PREVIEW_ONLY`. Unity ignores `Source~`, avoiding duplicate automatic Blender imports. FBXs contain only the wall mesh.

Rebuild from this folder:

```sh
OCIO="$PWD/Source~/preview_srgb.ocio" blender -b -t 4 --python Source~/build_walls.py -- --render
OCIO="$PWD/Source~/preview_srgb.ocio" blender -b Source~/LightStoneWalls.blend --python Source~/validate_meshes.py
```

The included OCIO configuration works around the installed Blender/library version mismatch. The deterministic builder overwrites generated assets; save manual edits separately. Omit `--render` to skip previews. `Source~/Previews/RepeatingRun.png` shows six mixed sections at exact 2 m spacing; individual and collection renders are also included. Previews use Blender lighting, without the game's final dithering.
