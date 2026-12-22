# Country boundary walls

Two modular boundary types, each with three compatible variants. Original Blender geometry and pixel textures, designed for the muted PS1 countryside palette.

- **Fence_Planks_A/B/C:** rough posts and two broad horizontal rails, matching the supplied open-fence sketch. Dark, dry, cracked wood with uneven rail edges; 136 triangles each, 1.50 m high and 0.217 m overall thickness. Wood is a repeating 32×32 texture.
- **Wall_Rubble_A/B/C:** individual irregular, faceted stones, recessed dark infill and varied upright coping stones. 852 triangles each; approximately 1.56–1.61 m high and 0.64 m wide. Four 32×32 stone tiles share a 64×64 atlas. This is rubble/dry-stone-style masonry, rather than regular red brickwork.

The existing `Fence_Planks_A/B/C` filenames and GUIDs are retained so placed fences update in place. They now contain the open two-rail design.

## Spline placement

All sections are **exactly 2 metres long along Unity local Z**, matching the orientation of the existing WallPiece prefab. Use **+Z forward, +Y up, scale 1**, with **2 m centre-to-centre spacing**. The pivot is at ground level and centred along the length: connectors are at **Z = -1 and +1**, not at the pivot. Keep random position and length scaling disabled. For a spline API that expects a start pivot, offset the module centre 1 m along its tangent.

Use the ready-made **Prefabs/** for object placement, or **FBX/** mesh assets for mesh deformation. Mix A/B/C in any order within the same type. Boundary rocks are periodic pieces cut at the exact section ends; their geometry and UVs match across all variants. Both horizontal fence rails continue seamlessly. Each section contains half a shared post at each boundary; adjacent halves form a single full post without doubling up. All variants keep the same facing, so avoid flipping only one section by 180 degrees.

These are straight modules. Exact joins are verified for straight placement; simply rotating rigid pieces along a tight curve or a steep change in slope can expose gaps/overlaps. For continuous curved runs, use a spline mesh deformer and weld or miter boundaries, or subdivide the placement route into gentle straight runs. Mesh Read/Write is enabled for deformers. The stock Unity **SplineExtrude** component builds a cross-section along a spline; it does not directly repeat these detailed FBX modules. Use prefab instantiation or your mesh-repeat/deformation system.

The fence is intentionally asymmetric in thickness: rails on the front, posts behind them. Keep its front/back orientation consistent. Fence post centres lie on the joins; the mesh is cut exactly at the section boundary. The outermost post of an open run is a half-post; use an end post or gate pier where that cut is exposed. Rubble sections have filled end faces; the recessed infill avoids coplanar overlap with the stone cut faces. End-cut stones are intended to disappear inside a continuous run; dress exposed ends with a gatepost or a separate end pier if needed.

Each prefab has one simple BoxCollider with a 2 m length. These approximate a solid barrier and ignore openings between fence rails and individual coping stones. If your spline tool generates collision, remove or disable the prefab collider to avoid duplicates. Mesh deformation does not automatically reshape a BoxCollider.

## Unity setup

Opaque HDRP/Lit materials, zero metallic/smoothness, flat shading and GPU instancing enabled. One renderer and material per section; no LODs or runtime scripts. Point-filtered uncompressed textures; mipmaps disabled to avoid stone-atlas bleeding and preserve the existing low-resolution art style. Existing game dithering stays in the scene's rendering setup.

The scoped importer creates missing materials and prefabs automatically. Manual commands:

- **Tools → Art → Country Walls → Create Missing Prefabs**
- **Tools → Art → Country Walls → Validate Pack**

The setup preserves existing materials and prefabs so artist edits survive. The validator checks scale, bounds, ground pivot, triangle counts, connector positions across all variants, materials, textures and colliders. Results are in `Source~/UnityValidation.txt`.

## Blender sources

`Source~/CountryBoundaryWalls.blend` contains packed textures, hidden export meshes at the origin in named collections, and a gallery of linked preview copies in `PREVIEW_ONLY`. Unity ignores `Source~`; use the FBXs for import. Toggle an export object's visibility to edit it. Gallery ground, camera and lights are not exported.

Rebuild from this folder:

```sh
blender -b -t 4 --python Source~/build_walls.py -- --render
# Replace only fence FBXs; preserve stone assets and textures:
blender -b -t 4 --python Source~/build_walls.py -- --fence-only --render
blender -b Source~/CountryBoundaryWalls.blend --python Source~/validate_meshes.py
```

The deterministic builder overwrites generated FBXs, textures, source blend, catalogue and previews; save manual edits separately. Blender's installed colour configuration must be working for previews. On the current machine, Blender's bundled OCIO 2.5 configuration exceeds the installed OCIO 2.4 library; `Source~/preview_srgb.ocio` supplies a simple standard linear/sRGB fallback. If needed, prefix the commands with `OCIO="$PWD/Source~/preview_srgb.ocio"`.

`Source~/Previews/RepeatingRuns.png` shows six modules of each type with exact 2 m spacing, mixed A/C/B/A/B/C. Individual closeups and a collection render are also included. These are Blender previews, not screenshots of Unity lighting or game dithering. `MeshValidation.txt` checks position and UV continuity across seams and rejects degenerate triangles.
