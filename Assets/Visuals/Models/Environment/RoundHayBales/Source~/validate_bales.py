"""Round-trip the final FBXs and check closed geometry, normals, UVs and scale."""
import bpy
import bmesh
import json
import math
from pathlib import Path

root=Path(__file__).resolve().parent.parent
catalogue=json.loads((root/'BaleCatalogue.json').read_text())['bales']
report=[]
for entry in catalogue:
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    bpy.ops.import_scene.fbx(filepath=str(root/'FBX'/(entry['name']+'.fbx')))
    objects=sorted([o for o in bpy.context.scene.objects if o.type=='MESH'],key=lambda o:o.name)
    assert len(objects)==3
    for lod,obj in enumerate(objects):
        mesh=obj.data
        mesh.calc_loop_triangles()
        assert obj.name==entry['name']+'_LOD'+str(lod)
        assert len(mesh.loop_triangles)==entry['triangles'][lod]
        assert len(mesh.materials)==1 and len(mesh.uv_layers)==1
        assert all(math.isfinite(v) for vertex in mesh.vertices for v in vertex.co)
        assert all(p.area>1e-10 for p in mesh.polygons)
        assert all(0<=v<=1 for uv in mesh.uv_layers.active.data for v in uv.uv)
        points=[obj.matrix_world@v.co for v in mesh.vertices]
        assert abs(min(v.z for v in points))<.0001
        assert obj.matrix_world.translation.length<.0001
        size=[max(v[i] for v in points)-min(v[i] for v in points) for i in range(3)]
        if lod==0:
            assert all(abs(a-b)<.001 for a,b in zip(size,entry['dimensions_blender_xyz']))
        bm=bmesh.new()
        bm.from_mesh(mesh)
        # FBX may split vertices at UV seams, so weld for the topology audit.
        bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001)
        assert all(e.is_manifold for e in bm.edges),(obj.name,'open or non-manifold edge')
        volume=bm.calc_volume(signed=True)
        assert volume>0,(obj.name,'inside-out normals')
        bm.free()
        report.append({'mesh':obj.name,'triangles':len(mesh.loop_triangles),'closed':True,'outward_normals':True,'volume':round(volume,5)})
(root/'Source~/BlenderValidation.json').write_text(json.dumps(report,indent=2)+'\n')
print('HAY_BALES_FBX_VALIDATION_PASSED: 12 closed meshes, outward normals, UVs, triangle counts, metre scale and ground pivots.',flush=True)
