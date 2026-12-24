"""Run with Blender on LightStoneWalls.blend; verifies exported source seams."""
import bpy,json
from pathlib import Path
ROOT=Path(__file__).resolve().parent.parent
items=json.loads((ROOT/'WallCatalogue.json').read_text())['items']
reference={}; report=[]
for entry in items:
    o=bpy.data.objects[entry['name']]; mesh=o.data
    def signature(end):
        result=set()
        for loop in mesh.loops:
            p=mesh.vertices[loop.vertex_index].co
            if abs(p.y-end)>1e-6: continue
            uv=mesh.uv_layers.active.data[loop.index].uv
            # Wood repeats UV periods; stone uses absolute atlas coordinates.
            tex=tuple((round(float(v),5)%1 if entry['texture']=='Wood_Dry' else round(float(v),5)) for v in uv)
            result.add((round(p.x,5),round(p.z,5),*tex))
        return sorted(result)
    assert abs(max(v.co.z for v in mesh.vertices)-1.4)<1e-6, 'Coping height'
    a,b=signature(-1),signature(1)
    assert a and a==b,(entry['name'],'UV or position mismatch')
    key=entry['texture']
    if key in reference: assert a==reference[key],(entry['name'],'incompatible variant')
    reference[key]=a
    assert all(len(p.vertices)==3 and p.area>1e-10 for p in mesh.polygons),entry['name']+' degenerate face'
    volume=sum(mesh.vertices[p.vertices[0]].co.dot(mesh.vertices[p.vertices[1]].co.cross(mesh.vertices[p.vertices[2]].co))/6 for p in mesh.polygons)
    assert volume>0,entry['name']+' winding'
    report.append(entry['name']+': position and UV seam matches both ends and all same-type variants; no degenerate triangles; positive signed volume.')
(ROOT/'Source~/MeshValidation.txt').write_text('\n'.join(report)+'\n')
print('MESH_AND_UV_SEAMS_PASSED\n'+'\n'.join(report))
