# Flowering hedge spline sections

Three compatible 2 m modules: **Hedge_Flowering_A/B/C**. Tallest growth reaches **2.91–3.04 m**, well above CountryBoundaryWalls. Asymmetric crowns, deep dips, leaning tops and irregular side bulges give each variant a loose, natural outline. Dense bright green foliage combines seven leaf shades with small white flowers and occasional pale pink, purple and yellow flower heads on projecting or trailing sprigs. The proportions and pixel treatment match the existing low-poly countryside assets, with deliberately brighter foliage as requested.

## Place along a spline

Use **Prefabs/** at scale 1, **+Z forward / +Y up**, and **2 m centre-to-centre spacing**. The ground-level pivot is centred along the length; endpoints are Z = -1 and +1. A/B/C share boundary geometry and texture coordinates and can be mixed freely while keeping the same orientation. Do not randomise length scale or longitudinal position. Tight curves need a mesh deformer or mitered joins; rotating rigid modules alone can expose gaps.

Each hedge has a closed, opaque leafy centre with a shared connector profile approximately 1.3 m wide and 2.3 m high; its interior swells and rises between the joins. Cutout leaf clumps, scattered crown shoots and hanging leafy lobes extend the overall width to 2.28–2.51 m. Leaf and flower borders intentionally break up the outline without letting the viewer see through the centre. The flat cut ends disappear inside a continuous run; hide a visible terminal cut in a separate bush if required.

A **1.0 × 2.16 × 2.0 m BoxCollider** sits inside the dense centre. Decorative leaves and flowers extend beyond it. Remove the prefab collider if your spline system builds its own collision. Mesh Read/Write is enabled for spline mesh deformers; a BoxCollider is not deformed automatically.

## Technical details

574 triangles per section, one renderer and one shared HDRP/Lit material. A single 64×64 atlas holds four 32×32 tiles: opaque leaf mass, cutout leaf clump, white-flowered sprig and coloured-flowered sprig. Point-filtered, uncompressed sRGB; mipmaps disabled to keep opaque and transparent atlas tiles separate. Alpha clip 0.5, double-sided rendering, zero metallic/smoothness and GPU instancing enabled. No wind, runtime scripts or LODs. Existing scene dithering supplies the final screen treatment.

The importer is scoped to this folder. It creates missing materials and prefabs while preserving artist edits to existing ones. Manual commands:

- **Tools → Art → Flowering Hedge → Create Missing Prefabs**
- **Tools → Art → Flowering Hedge → Validate Pack**

The Unity validator checks mesh counts, identity root transforms, ground pivots, 2 m endpoints, compatibility between variants, HDRP keywords, texture size/filtering and collider dimensions. The report is `Source~/UnityValidation.txt`.

## Blender source and previews

`Source~/FloweringHedge.blend` has packed textures, hidden export meshes in named collections and a visible gallery of linked copies in `PREVIEW_ONLY`. Export meshes remain at the origin. Unity ignores `Source~`, avoiding duplicate automatic Blender imports. The FBXs contain only the hedge meshes.

Rebuild from this folder:

```sh
blender -b -t 4 --python Source~/build_hedge.py -- --render
blender -b Source~/FloweringHedge.blend --python Source~/validate_meshes.py
```

The builder replaces generated files; save manual edits separately. The comparison render loads the existing CountryBoundaryWalls Blender source as a read-only scale reference. Omit `--render` to rebuild without this preview dependency. If this machine's Blender/OCIO version mismatch prevents correct colour management, prefix the commands with `OCIO="$PWD/Source~/preview_srgb.ocio"` to use the included standard linear/sRGB configuration.

`Source~/Previews/RepeatingHedge.png` shows five modules at exact 2 m spacing beside the existing fence and wall. Collection and individual views are also supplied. These are Blender previews rather than Unity screenshots. `Source~/MeshValidation.txt` records geometry and UV checks across all variants; opposing edge texels on the opaque leaf tile are equal.
