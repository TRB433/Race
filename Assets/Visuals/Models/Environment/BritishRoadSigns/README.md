# British roadside signs

Eleven low-poly roadside signs for the UK countryside racing game:

- **Sign_Slight_Left / Right** — shallow bend arrows.
- **Sign_Hard_Left / Right** — tighter bend arrows.
- **Sign_Hairpin_Left / Right** — returning hairpin arrows.
- **Sign_NationalSpeedLimit** — white circular sign with one black diagonal band rising from bottom-left to top-right, without a red rim.
- **Sign_Speed_30 / 40 / 50 / 60** — black numerals on white discs with red borders. UK values are in mph; no unit lettering appears on the sign face.

## Design reference

Reference: [Department for Transport, Highway Code: traffic signs](https://www.gov.uk/guidance/the-highway-code/traffic-signs), inspected 24 December 2026. The page illustrates maximum speed, national speed limit and bend warning signs. Original vector-authored artwork follows those UK forms and colours. The separate slight/hard/hairpin arrow severities are **game-specific UK-style variants**, not a claim that Britain has an official three-tier bend-sign system. The low-resolution numerals are hand-drawn approximations of UK road-sign lettering.

Faded red, warm white, restrained edge chips, bottom-edge grime, mottled galvanized steel, a weathered post foot, rear mounting channels and small bolt heads add age. Plate roll is at most two degrees; the shaft leans less than one degree. Distortion is baked into the geometry, leaving clean prefab transforms. Symbols stay clear and readable.

## Unity use

Place **Prefabs/** at scale 1. The root is at the **ground centre of the post**, with **+Y up and the printed face looking along local +Z**. Point the blue axis towards approaching traffic. Left/right refers to the arrow as seen from the printed front. The model is approximately 2.32–2.37 m tall, with warning plates 0.9 m wide and circular plates 0.7 m in diameter.

Each prefab has one mesh renderer, one shared opaque **HDRP/Lit** material and a simple vertical post **CapsuleCollider** (2.16 m tall, 0.075 m radius). Collision approximates the post, not the wide sign plate. Remove or disable it for non-colliding decoration. No gameplay speed enforcement, breakaway behaviour, wind, runtime scripts or LODs are included.

Warning signs have **156 triangles** each; circular signs have **216 triangles** each. The common **256×256 atlas** contains eleven **64×64 sign faces** plus small steel/backing patches. The 64px faces preserve readable arrows and two-digit limits while retaining the PS1 pixel treatment. Point filtering, uncompressed sRGB and disabled mipmaps prevent cross-tile bleeding. Material metallic/smoothness are zero; GPU instancing is enabled. Final dithering comes from the game's renderer.

The scoped importer creates missing prefabs and materials while preserving subsequent artist edits. Manual commands:

- **Tools → Art → British Road Signs → Create Missing Prefabs**
- **Tools → Art → British Road Signs → Validate Pack**

The validator checks all eleven meshes, triangle counts, bounds, ground pivots, material/texture settings, collider dimensions and printed-face direction. It explicitly checks that the artwork is upright and unmirrored after FBX import. Reports are in `Source~/MeshValidation.txt` and `Source~/UnityValidation.txt`.

## Source and previews

`Source~/BritishRoadSigns.blend` contains packed textures, named export collections at the origin and a visible gallery of linked preview copies under `PREVIEW_ONLY`. Unity ignores `Source~` to avoid duplicate Blender imports. The FBXs contain only the game meshes.

Rebuild from this folder (Python 3 with Pillow, plus Blender):

```sh
python3 Source~/build_textures.py
OCIO="$PWD/Source~/preview_srgb.ocio" blender -b -t 4 --python Source~/build_signs.py -- --render
```

The included OCIO configuration avoids the current machine's Blender/library mismatch. Builders are deterministic and replace generated files; save manual edits separately. Omit `--render` to skip previews. `Source~/Previews/` includes the full collection, turn and speed rows, front/back details and a labelled face sheet. These are Blender previews without the game's final lighting or dithering.
