"""Open FloweringHedge.blend in background Blender and run this script."""
import bpy,importlib.util,json
from pathlib import Path
SRC=Path(__file__).resolve().parent
spec=importlib.util.spec_from_file_location('hedge_builder',SRC/'build_hedge.py'); module=importlib.util.module_from_spec(spec); spec.loader.exec_module(module)
items=json.loads((SRC.parent/'HedgeCatalogue.json').read_text())['items']; ref=None; report=[]
for entry in items:
    obj=bpy.data.objects[entry['name']]; a=module.signature(obj,-1); b=module.signature(obj,1)
    assert a==b,(entry['name'],'UV seam',set(a)-set(b),set(b)-set(a))
    if ref is not None: assert a==ref,entry['name']+' variant UV mismatch'
    ref=a
    assert all(p.area>1e-10 for p in obj.data.polygons),entry['name']+' degenerate triangle'
    report.append(entry['name']+': boundary positions and UVs match +/-Z and every variant; core tile edges are identical; no degenerate faces.')
(SRC/'MeshValidation.txt').write_text('\n'.join(report)+'\n')
print('HEDGE_MESH_VALIDATION_PASSED\n'+'\n'.join(report))
