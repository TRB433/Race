# Tree-line shrubs

Seven original Blender-built shrubs for the gaps below and between BritishCountrysideTrees. Dark olive and grey-green foliage uses the exact same pixel palette and 32×32 tiles as the existing trees, packed in one 128×64 RGBA atlas. The atlas is intentionally local to this pack so it can be moved independently.

## Placement

Drag assets from **Prefabs/** into Unity at scale 1. Units are metres; pivots are centred at ground level. HDRP/Lit cutout materials and three LODs are configured. The scoped editor importer creates any missing materials and prefabs automatically; **Tools → Art → TreeLine → Create Missing Prefabs** is the manual fallback. Existing materials/prefabs are preserved so your edits are retained.

| Prefab | Height | Width × depth | LOD0 / LOD1 / LOD2 triangles | Construction |
|---|---:|---:|---:|---|
| Hazel_Large | 6.0 m | 7.2 × 6.0 m | 630 / 290 / 226 | Multiple stems, broad leafy crown |
| Hawthorn_Large | 5.7 m | 7.0 × 5.8 m | 588 / 272 / 214 | Dense rounded shrub with woody stems |
| Sallow_Tall | 8.0 m | 6.4 × 5.6 m | 588 / 272 / 214 | Tall upright shrub with woody stems |
| Blackthorn_Medium | 3.6 m | 5.4 × 4.4 m | 560 / 260 / 206 | Smaller dense thicket with woody stems |
| Elder_Quads | 4.5 m | 6.0 × 4.8 m | 84 / 56 / 18 | Leaf quads only |
| Scrub_Quads | 2.8 m | 4.6 × 3.8 m | 84 / 56 / 18 | Leaf quads only |
| Bramble_Bank_Quads | 2.0 m | 6.4 × 3.8 m | 84 / 56 / 18 | Low, wide leaf quads only |

The 6 m hazel is half the height of Oak_Field (11.99 m); the 5.7 m hawthorn is half Oak_Lane (11.38 m); the 8 m sallow is half Ash_Tall (16.02 m). Smaller variants fill the step down to the existing roadside foliage. Names describe stylised silhouettes, rather than botanical detail.

Use the fuller bushes near the camera and the quad clusters to fill the tree-line behind them. Stagger placement in depth, overlap neighbouring crowns by roughly 15–30%, vary yaw and uniform scale around 0.85–1.15, and interrupt long rows with gaps. Keep the lower shrubs in front of the larger shrubs and tree trunks. Sink bases about 10–25 cm into uneven terrain to hide transparent card borders. These are free-standing shrub meshes, not terrain-tree billboards.

## Rendering and performance

One mesh and one shared material per active LOD. Flat normals, explicit triangles, point sampling, uncompressed sRGB atlas, coverage-preserving mipmaps, double-sided opaque alpha clipping at 0.5, zero metallic/smoothness, and GPU instancing enabled. All leaves remain deliberately pixelated. No wind, colliders, runtime scripts or new screen effects are added.

LOD screen-height thresholds are 20%, 7.5%, and 0.6% (cull). Adjust the final threshold for long views; trees and shrubs should disappear consistently along a distant skyline. Hard switches preserve the existing retro treatment. Quad-only variants have angled top cards at LOD0; their final LOD is deliberately sparse and intended for distant views. GPU instancing is enabled on the material; actual batching depends on the project's HDRP rendering configuration.

## Source and previews

`Source~/TreeLineShrubs.blend` includes packed artwork, named collections with all LODs at the export origin, and a labelled gallery of linked preview copies. Export meshes are hidden initially; toggle the desired collection's objects in the Outliner to edit. `PREVIEW_ONLY` contains the gallery, ground, labels, light and camera; these do not enter FBX exports. Unity ignores `Source~`, avoiding duplicate automatic Blender imports.

The supplied previews are Blender renders, not screenshots of Unity lighting or the game's dithering:

- `Source~/Previews/Collection.png` — complete collection.
- `Source~/Previews/TreeScaleComparison.png` — actual Oak_Field and Ash_Tall alongside the shrubs, all at the same scale.
- `Source~/Previews/TreeLineContext.png` — placement example with the existing trees.
- Individual named images — close views of each shrub.

Rebuild from this folder with:

```sh
blender -b -t 4 --python Source~/build_shrubs.py -- --render
```

The builder overwrites generated geometry, artwork and previews. Save manual edits separately before rebuilding. Geometry and artwork generation is self-contained; the comparison/context renders load the sibling BritishCountrysideTrees Blender file. Omit `--render` to rebuild without that preview dependency.

## Verification

**Tools → Art → TreeLine → Validate Pack** checks root transforms, LOD triangle counts, one material per mesh, HDRP alpha-test/double-sided keywords, point-filtered atlas dimensions, grounded bounds and consistent heights across LODs. It writes `Source~/UnityValidation.txt`.
