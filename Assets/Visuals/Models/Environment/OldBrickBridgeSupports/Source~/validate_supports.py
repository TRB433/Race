"""Check exported support meshes at metre scale with a ground pivot."""
import bpy,math,json
from pathlib import Path
root=Path(__file__).resolve().parent.parent
report=[]
for e in json.loads((root/'SupportCatalogue.json').read_text())['items']:
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    bpy.ops.import_scene.fbx(filepath=str(root/'FBX'/(e['name']+'.fbx')))
    obs=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert len(obs)==1
    o=obs[0];bpy.context.view_layer.update();m=o.data;m.calc_loop_triangles()
    assert len(m.loop_triangles)==e['triangles'] and len(m.materials)==1
    assert all(p.area>1e-9 for p in m.polygons)
    assert all(math.isfinite(c) for v in m.vertices for c in v.co)
    assert m.uv_layers and all(math.isfinite(c) for uv in m.uv_layers.active.data for c in uv.uv)
    points=[o.matrix_world@v.co for v in m.vertices]
    size=[max(p[k] for p in points)-min(p[k] for p in points) for k in range(3)]
    assert all(abs(a-b)<.001 for a,b in zip(size,e['dimensions_blender_xyz']))
    assert abs(min(p.z for p in points))<.001 and o.matrix_world.translation.length<.001
    report.append({'name':e['name'],'triangles':len(m.loop_triangles),'dimensions':size,'valid_uvs':True,'ground_pivot':True,'nondegenerate':True})
(root/'Source~/BlenderValidation.json').write_text(json.dumps(report,indent=2)+'\n')
print('SUPPORT_FBX_VALIDATION_PASSED',report,flush=True)
