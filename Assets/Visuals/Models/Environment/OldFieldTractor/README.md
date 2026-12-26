# Old field tractor

Small, vintage open-seat tractor for background farm scenery: faded red paint, dark muddy tyres, grey wheel hubs, simple bonnet, rear mudguards and tall exhaust. Original low-poly Blender geometry and procedural pixel artwork. No branding, driver, animation or driving behaviour.

**1,252 triangles**, approximately **2.31 m wide × 3.56 m long × 2.36 m high** including the exhaust.

Place `Prefabs/Tractor_Old_Field.prefab` at scale 1. Metre units, ground-centred pivot, front faces Unity +Z. A single mesh and opaque HDRP/Lit material use one 32×32 point-filtered atlas. Flat normals, zero smoothness, no mipmaps to prevent atlas bleed. A coarse BoxCollider covers the body and wheels; remove it for purely distant scenery. No Rigidbody.

`TractorCatalogue.json` records the exact triangle count and Blender XYZ dimensions (Unity dimensions swap Y/Z). `Source~/UnityValidation.txt` records import validation. The editor importer only affects this pack and preserves existing prefabs/materials.

Blender source: `Source~/OldFieldTractor.blend`. Texture is packed. `PREVIEW_ONLY` holds the ground, camera and light; export only `Tractor_Old_Field`. Unity ignores `Source~` and imports the FBX directly. Previews show Blender lighting, without the game's dithering.

Rebuild from this folder:

```sh
OCIO="$PWD/Source~/preview_srgb.ocio" blender -b -noaudio -t 4 --python Source~/build_tractor.py -- --render
```

The generator overwrites generated files; save manual edits separately. Unity menu: **Tools → Art → Old Field Tractor → Validate Pack**.
