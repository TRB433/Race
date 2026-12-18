# British countryside trees

Eight original Blender trees for a muted, low-resolution country-road environment. Flat-shaded trunks, angular branches, and pixel-cutout leaf clusters; no high-resolution surface maps.

## Use in Unity

Drag an asset from **Prefabs/** into a scene or your prefab scatter tool. Each prefab has a ground-level trunk pivot, metre scale, three LODs, one shared HDRP material, and a simple capsule around the lower trunk. Disable the capsule for distant scenery if collision is unnecessary. Use uniform scaling; a starting variation of 0.8–1.2 and random Y rotation works well. `Oak_Lane` reaches toward local **+X**: turn that side toward the road and check vehicle clearance.

The editor setup creates missing prefabs automatically after import. It only handles this folder and preserves existing prefab/material edits. A manual fallback is **Tools → Art → British Trees → Create Missing Prefabs**. **Validate Pack** checks the imported assets. Direct FBX placement also has a material remap and LODGroup, but the prefabs include the trunk collider.

| Asset | Character / placement | Height | LOD0 tris | LOD1 tris | LOD2 tris |
|---|---|---:|---:|---:|---:|
| Oak_Field | Broad, heavy crown; isolated pasture and field boundaries | 12.0 m | 827 | 481 | 265 |
| Ash_Tall | Taller, open crown with exposed limbs; hedgerow standards | 16.0 m | 957 | 590 | 286 |
| Oak_Lane | Asymmetric crown reaching over a lane | 11.4 m | 827 | 481 | 265 |
| Hawthorn_Hedge | Low, wide, tangled crown; gateways and hedge gaps | 5.0 m | 741 | 458 | 224 |
| Birch_Young | Slender pale trunk and light crown; younger growth | 9.7 m | 627 | 352 | 198 |
| Beech_Dry | Young beech with retained brown leaves; sparse autumn colour | 8.8 m | 611 | 327 | 255 |
| Ash_Dead | Bare upright tree with exposed fine forks | 13.5 m | 691 | 386 | 240 |
| Hawthorn_Dead | Short, crooked bare tree; neglected field corners | 4.5 m | 559 | 308 | 196 |

Dimensions are geometric bounds, including transparent leaf-card corners. These are deliberately stylised specimens, not botanical scale maxima.

## Rendering and placement

- **Texture:** a shared 128×64 RGBA atlas containing eight **32×32 tiles**: oak bark, birch bark, dead bark, and five leaf palettes. Individual source tiles are in `Source~/TextureTiles/`.
- **Material:** `HDRP/Lit`, opaque alpha clipping at 0.5, double-sided leaf surfaces, zero metallic/smoothness, GPU instancing enabled. One material slot and one renderer per active LOD. Branches use opaque atlas regions.
- **Sampling:** point filtered, uncompressed, sRGB, no mipmaps. This preserves the small pixels and avoids atlas cross-tile bleed. Fine leaves can shimmer in motion; test with the game's actual resolution, anti-aliasing and dithering.
- **LOD:** switches at 25%, 10% and 1.5% screen-relative height, then culls. Transitions are hard cuts. Adjust on the prefab to suit driving speed and sightlines. All levels remain 3D, with no camera-facing scripts.
- **Scatter:** concentrate hawthorn near boundaries, use oaks as larger landmarks, and mix ash and birch along edges. Keep dead trees occasional. Avoid uniformly spaced rows and identical scales. Broad oak crowns need substantial spacing.
- **Shading:** compatible with the scene's post-process dithering. This pack uses HDRP Lit; vertex snapping implemented in another material is not automatically inherited. A replacement shader must preserve UV0, alpha clipping, two-sided foliage and instancing.
- **Scope:** static trees, no wind rig or animation. These are ordinary LOD prefabs, not SpeedTree assets or baked Terrain billboards. Test Terrain painting separately if that is your placement workflow. Triangle counts do not measure alpha overdraw, shadow cost, or the frame rate of a dense forest.

## Blender source and rebuild

`Source~/BritishCountrysideTrees.blend` is the editable master, with a named collection for every species and each LOD at the origin. The atlas is packed. The file opens on the field oak; enable other species in the Outliner to edit them. Preview camera, ground and lights are in a separate collection and are excluded from FBX export.

Unity ignores the `Source~` folder, so opening the project does not require Blender or trigger automatic `.blend` conversion. Runtime imports use the supplied FBX files. FBX export is Y-up, with baked axis conversion, applied metre scale, explicit triangles, UV0 and flat normals. No animation, lights or cameras are exported.

From this repository's root:

```bash
blender -b -noaudio -t 4 --python Assets/Visuals/Models/Environment/BritishCountrysideTrees/Source~/build_trees.py
```

Append `-- --render` to regenerate the individual tree, lineup and country-lane previews. The installed Blender package has an OCIO config/library version mismatch; for consistent sRGB previews here, set:

```bash
export OCIO="$PWD/Assets/Visuals/Models/Environment/BritishCountrysideTrees/Source~/preview_srgb.ocio"
```

The generated PNG bytes are independent of preview colour management. Rebuilding replaces generated geometry/textures; preserve hand-edited source work in a separate file first. `validate_fbx.py` round-trips all eight FBXs through Blender and checks their 24 meshes, UVs, material slots, pivots, non-degenerate faces and dimensions. Validation reports and previews live in `Source~/`.

## Reference

Silhouettes and habitat cues were informed by the Woodland Trust's guides to [English oak](https://www.woodlandtrust.org.uk/trees-woods-and-wildlife/british-trees/a-z-of-british-trees/english-oak/), [ash](https://www.woodlandtrust.org.uk/trees-woods-and-wildlife/british-trees/a-z-of-british-trees/ash/), [hawthorn](https://www.woodlandtrust.org.uk/trees-woods-and-wildlife/british-trees/a-z-of-british-trees/hawthorn/), [silver birch](https://www.woodlandtrust.org.uk/trees-woods-and-wildlife/british-trees/a-z-of-british-trees/silver-birch), and [winter identification / retained beech leaves](https://www.woodlandtrust.org.uk/blog/winter-tree-identification). All geometry and pixel artwork were created for this repository; no third-party models or textures are included.

The country-lane image is a Blender art preview of these meshes, not a screenshot of the game's HDRP scene.
