"""Round-trip exported FBXs through Blender, verifying geometry and metre scale."""
import bpy
import json
import math
from pathlib import Path

root = Path(__file__).resolve().parent.parent
catalogue = json.loads((root / 'TreeCatalogue.json').read_text())
results = []
for tree in catalogue['trees']:
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    bpy.ops.import_scene.fbx(filepath=str(root / 'FBX' / (tree['name'] + '.fbx')))
    meshes = sorted((o for o in bpy.context.scene.objects if o.type == 'MESH'), key=lambda o: o.name)
    assert len(meshes) == 3, (tree['name'], 'expected three meshes')
    assert [o.name for o in meshes] == tree['lod_meshes']
    for lod, obj in enumerate(meshes):
        mesh = obj.data
        mesh.calc_loop_triangles()
        assert len(mesh.loop_triangles) == tree['triangles'][lod]
        assert len(mesh.materials) == 1
        assert len(mesh.uv_layers) == 1
        assert all(math.isfinite(v) for vertex in mesh.vertices for v in vertex.co)
        assert all(p.area > 1e-11 for p in mesh.polygons), (obj.name, 'degenerate polygon')
        assert all(-.0001 <= v <= 1.0001 for uv in mesh.uv_layers.active.data for v in uv.uv)
        assert obj.matrix_world.translation.length < .001, (obj.name, 'pivot not at origin')
        if lod == 0:
            world = [obj.matrix_world @ v.co for v in mesh.vertices]
            size = [max(p[i] for p in world)-min(p[i] for p in world) for i in range(3)]
            assert all(abs(a-b) < .005 for a,b in zip(size,tree['dimensions_blender_xyz'])), (obj.name,size)
        results.append({'mesh': obj.name, 'triangles':len(mesh.loop_triangles), 'uvs':'valid', 'geometry':'valid'})
(root / 'Source~' / 'BlenderValidation.json').write_text(json.dumps(results,indent=2)+'\n')
print('FBX_VALIDATION_PASSED: 24 meshes, finite non-degenerate geometry, UVs, material slots, pivots and metre-scale bounds.')
