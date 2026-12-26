"""Round-trip check of exported tractor geometry."""
import bpy, math, json
from pathlib import Path
root=Path(__file__).resolve().parent.parent
e=json.loads((root/'TractorCatalogue.json').read_text())
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.fbx(filepath=str(root/'FBX/Tractor_Old_Field.fbx'))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert len(meshes)==1
o=meshes[0];m=o.data;m.calc_loop_triangles()
assert len(m.loop_triangles)==e['triangles']
assert len(m.materials)==1
assert all(p.area>1e-9 for p in m.polygons)
assert all(math.isfinite(c) for v in m.vertices for c in v.co)
assert all(0<=c<=1 for uv in m.uv_layers.active.data for c in uv.uv)
bpy.context.view_layer.update()
points=[o.matrix_world@v.co for v in m.vertices]
dimensions=[max(p[k] for p in points)-min(p[k] for p in points) for k in range(3)]
assert all(abs(a-b)<.001 for a,b in zip(dimensions,e['dimensions_blender_xyz'])),dimensions
assert o.matrix_world.translation.length<.001
assert abs(min((o.matrix_world@v.co).z for v in m.vertices))<.001
report={'triangles':len(m.loop_triangles),'one_material':True,'valid_uvs':True,'nondegenerate':True,'ground_pivot':True,'dimensions':dimensions}
(root/'Source~/BlenderValidation.json').write_text(json.dumps(report,indent=2)+'\n')
print('TRACTOR_FBX_VALIDATION_PASSED',report,flush=True)
