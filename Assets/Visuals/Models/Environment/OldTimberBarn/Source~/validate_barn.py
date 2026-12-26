"""Reimport FBXs and validate scale, pivot, UVs and the low-poly convex hull."""
import bpy,bmesh,json,math
from pathlib import Path
ROOT=Path(__file__).resolve().parent.parent
entry=json.loads((ROOT/'BarnCatalogue.json').read_text())['items'][0];report=[]
for kind,path,count,size in [
    ('render',ROOT/'FBX/Barn_Timber_Small.fbx',entry['triangles'],entry['dimensions_blender_xyz']),
    ('collider',ROOT/'Collision/OldTimberBarn_Collider.fbx',entry['collision_triangles'],[3.2,4.2,3.03])]:
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    bpy.ops.import_scene.fbx(filepath=str(path))
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH'];assert len(meshes)==1
    ob=meshes[0];me=ob.data;me.calc_loop_triangles()
    assert len(me.loop_triangles)==count
    assert all(p.area>1e-10 for p in me.polygons)
    assert all(math.isfinite(c) for v in me.vertices for c in v.co)
    assert me.uv_layers and all(-1e-6<=c<=1.000001 for t in me.uv_layers.active.data for c in t.uv)
    pts=[ob.matrix_world@v.co for v in me.vertices]
    dimensions=[max(p[k] for p in pts)-min(p[k] for p in pts) for k in range(3)]
    assert all(abs(a-b)<.001 for a,b in zip(dimensions,size)),(kind,dimensions,size)
    assert abs(min(p.z for p in pts))<.0001 and ob.matrix_world.translation.length<.0001
    if kind=='collider':
        bm=bmesh.new();bm.from_mesh(me);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.000001)
        assert all(e.is_manifold for e in bm.edges),'Open collision hull'
        assert bm.calc_volume(signed=True)>0,'Inverted collision hull'
        bm.normal_update()
        for face in bm.faces:
            p=face.verts[0].co
            assert all((v.co-p).dot(face.normal)<.0001 for v in bm.verts),'Non-convex collider'
        bm.free()
    report.append({'mesh':ob.name,'triangles':count,'dimensions':dimensions,'ground_pivot':True,'nondegenerate':True,'valid_uvs':True,'convex_closed_hull':kind=='collider'})
(ROOT/'Source~/BlenderValidation.json').write_text(json.dumps(report,indent=2)+'\n')
print('OLD_BARN_FBX_VALIDATION_PASSED: render mesh and closed convex collision hull.',flush=True)
