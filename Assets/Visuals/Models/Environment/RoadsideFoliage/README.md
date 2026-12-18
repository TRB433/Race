# Roadside foliage — British country lanes

Eight original Blender-built assets, designed to sit beside the existing BritishCountrysideTrees and HedgerowFoliage packs. Muted grey bark, olive leaves and tired straw tones; flat-shaded geometry and point-filtered 32×32 textures. All models are in metres with a ground-level origin.

## Place in Unity

Drag assets from **Prefabs/** into the scene at scale 1. HDRP/Lit materials, texture settings, material remaps and LODGroups are supplied. The scoped editor importer also creates missing materials and prefabs after import. If needed, use **Tools → Art → Roadside → Create Missing Prefabs**. Existing materials and prefabs are preserved so artist edits are retained.

| Asset | Height | LOD0 / LOD1 triangles | Suggested use |
|---|---:|---:|---|
| Blackthorn_Bare | 1.50 m | 448 / 224 | Leafless upright bushes in hedge gaps |
| Bramble_Dead | 0.71 m | 320 / 160 | Low, open dead canes on banks |
| Scrub_WindBent | 1.48 m | 448 / 224 | Exposed corners and field edges |
| Hawthorn_Compact | 1.40 m | 112 / 56 | Dense pockets along hedge bases |
| Bramble_Low | 0.88 m | 88 / 44 | Wide spreading greenery at the verge |
| Nettles_Cross | 0.72 m | 4 | Damp ground and shaded hedge feet |
| CowParsley_Dead_Cross | 1.05 m | 4 | Winter seed-head silhouettes |
| Grass_Rough_Cross | 0.52 m | 4 | Rough grass between larger plants |

Each LOD uses one mesh and one material. Bare bushes have solid faceted branches; living shrubs use layered leaf cards; each verge plant uses two crossed quads. Six shared 32×32 RGBA textures use point filtering, uncompressed colour and coverage-preserving mipmaps. HDRP materials use opaque alpha clipping at 0.5, double-sided rendering, zero metallic/smoothness and GPU instancing. No wind animation, colliders or runtime scripts are added.

The larger assets switch LOD at 12% screen height; all cull below 1.2%. Adjust these LODGroup values for your driving camera and target resolution. Hard LOD transitions preserve the retro look. Existing scene dithering/post effects remain responsible for the final screen treatment.

For natural placement, vary yaw and uniform scale around 0.8–1.2, cluster plants unevenly, leave bare gaps, and sink bases a few centimetres into sloping ground. Align the wind-bent scrub consistently along exposed stretches. Blend the dead canes into the leafy shrubs for a tangled hedge. Avoid using the four-triangle plants as large standalone foreground objects.

## Blender sources and rebuilding

`Source~/RoadsideFoliage.blend` contains named collections, both LODs, packed textures and a labelled gallery of linked preview meshes. Export meshes stay at the origin in their own collections. Toggle their visibility in the Outliner to edit them. The `PREVIEW_ONLY` collection is excluded from FBX exports.

Unity ignores the `Source~` folder, avoiding automatic Blender imports and duplicate meshes. The eight FBXs are the game-ready exports, with baked axis conversion, unit scale and no animation/camera/light data.

Rebuild from this directory:

```sh
blender -b -t 4 --python Source~/build_roadside.py -- --render
```

The builder is deterministic and overwrites the generated FBXs, textures, catalogue, blend and preview images. Manual Blender edits should be saved separately before rebuilding.

## Validation

**Tools → Art → Roadside → Validate Pack** verifies prefab root transforms, material shader/keywords, 32×32 point-filtered textures, LOD mesh counts, ground pivots and model heights. It writes `Source~/UnityValidation.txt`. Blender preview renders are in `Source~/Previews/`; they are art previews rather than screenshots of the game's lighting or dithering.
