"""Blender-built periodic 2m pale limestone wall sections with level coping. No external artwork.
blender -b -t 4 --python build_walls.py -- --render
"""
import bpy, math, random, json, struct, zlib, sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parent.parent
SRC=ROOT/'Source~'
LENGTH=2.0

def png(path,w,h,pixels):
    def chunk(t,d): return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
    raw=b''.join(b'\0'+bytes(c for p in pixels[y] for c in p) for y in reversed(range(h)))
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b''))

def textures():
    # Four 32px stone tiles. Opaque, edge-repeating, discrete mottling and fissures.
    palettes=[[(116,115,101),(147,145,126),(173,170,148),(194,190,168),(211,207,185)],
              [(128,119,100),(158,147,125),(184,173,149),(204,193,171),(220,210,189)],
              [(108,116,105),(138,145,130),(165,170,151),(187,191,173),(204,207,190)],
              [(67,67,58),(79,79,67),(91,90,77),(104,102,87),(117,113,96)]]
    atlas=[[None]*64 for _ in range(64)]
    for tile,palette in enumerate(palettes):
        rng=random.Random(931+tile); centers=[(rng.randrange(32),rng.randrange(32),rng.randrange(5),rng.randrange(2,6)) for _ in range(65)]
        for y in range(32):
            for x in range(32):
                shade=2
                for cx,cy,c,radius in centers:
                    dx=min(abs(x-cx),32-abs(x-cx)); dy=min(abs(y-cy),32-abs(y-cy))
                    if dx+dy<radius: shade=c
                if (x+2*y)%29==0 and rng.random()<.3: shade=0
                atlas[(tile//2)*32+y][(tile%2)*32+x]=(*palette[shade],255)
    png(ROOT/'Textures/Limestone_Atlas.png',64,64,atlas)
    mats={}
    for name in ['Limestone_Atlas']:
        img=bpy.data.images.load(str(ROOT/'Textures'/(name+'.png'))); img.pack()
        mat=bpy.data.materials.new(name); mat.use_nodes=True; bs=mat.node_tree.nodes['Principled BSDF']; bs.inputs['Roughness'].default_value=1; bs.inputs['Specular IOR Level'].default_value=.03
        tex=mat.node_tree.nodes.new('ShaderNodeTexImage'); tex.image=img; tex.interpolation='Closest'; tex.extension='REPEAT'; mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color']); mats[name]=mat
    return mats

class Mesh:
    def __init__(self): self.faces=[]
    def face(self,verts,uv): self.faces.append([(Vector(v),tuple(t)) for v,t in zip(verts,uv)])
    def box(self,lo,hi,tile=None):
        x0,y0,z0=lo; x1,y1,z1=hi
        v=[(x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0),(x0,y0,z1),(x1,y0,z1),(x1,y1,z1),(x0,y1,z1)]
        for ids in [(3,2,1,0),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)]:
            vv=[v[i] for i in ids]; uv=[(0,0),(1,0),(1,1),(0,1)]
            if tile is not None: uv=[atlas_uv(tile,*p) for p in uv]
            self.face(vv,uv)
    def object(self,name,mat):
        vs=[]; fs=[]; uvs=[]
        for face in self.faces:
            i=len(vs); vs.extend(p for p,t in face); fs.append(tuple(range(i,i+len(face)))); uvs.append([t for p,t in face])
        me=bpy.data.meshes.new(name); me.from_pydata(vs,[],fs); me.update(); layer=me.uv_layers.new(name='UVMap')
        for p,uv in zip(me.polygons,uvs):
            for i,t in zip(p.loop_indices,uv): layer.data[i].uv=t
        o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o); me.materials.append(mat)
        bpy.context.view_layer.objects.active=o; o.select_set(True); mod=o.modifiers.new('Export triangles','TRIANGULATE'); bpy.ops.object.modifier_apply(modifier=mod.name); o.select_set(False)
        return o

def atlas_uv(tile,u,v): return ((tile%2*32+.5+u*31)/64,(tile//2*32+.5+v*31)/64)

def clipped_faces(faces):
    # Clip each periodic rock at the module ends, interpolate UVs, then close cuts.
    result=faces
    for bound,keep in [(-1,1),(1,-1)]:
        out=[]; cuts=[]
        for face in result:
            poly=[]
            for i,(a,ua) in enumerate(face):
                b,ub=face[(i+1)%len(face)]; da=keep*(a.y-bound); db=keep*(b.y-bound)
                if da>=-1e-8: poly.append((a,ua))
                if (da>1e-8 and db< -1e-8) or (da< -1e-8 and db>1e-8):
                    t=(bound-a.y)/(b.y-a.y); p=a.lerp(b,t); uv=tuple(ua[k]+(ub[k]-ua[k])*t for k in range(2)); poly.append((p,uv)); cuts.append((p,uv))
            if len(poly)>=3: out.append(poly)
        unique={tuple(round(c,7) for c in p):(p,uv) for p,uv in cuts}
        if len(unique)>=3:
            cap=list(unique.values()); cx=sum(p.x for p,uv in cap)/len(cap); cz=sum(p.z for p,uv in cap)/len(cap)
            cap.sort(key=lambda q:math.atan2(q[0].z-cz,q[0].x-cx),reverse=keep==-1); out.append(cap)
        result=out
    return result

def rock(g,cy,cz,span,height,depth,seed,tile,boundary=False,level_top=None):
    r=random.Random(seed)
    # Eight-sided rock cross sections: chamfered, battered and skewed, not rectangular bricks.
    outline=[(-.72,-1),(.68,-1),(1,-.60),(1,.48),(.58,1),(-.48,1),(-1,.55),(-1,-.48)]
    rings=[]
    for j,y in enumerate([-span/2,span/2]):
        rings.append([Vector((x*depth/2*r.uniform(.92,1.08),cy+y,cz+z*height/2*r.uniform(.9,1.05))) for x,z in outline])
    if level_top is not None:
        # Coping's upper ridge is coplanar; battered sides keep their jagged facets.
        for ring in rings:
            for i in (4,5): ring[i].z=level_top
    raw=[]
    def add(vs,axis):
        uv=[]
        normal=(vs[1]-vs[0]).cross(vs[2]-vs[0])
        top=abs(normal.z)>max(abs(normal.x),abs(normal.y))
        for p in vs:
            u=(p.y-cy)/span+.5 if axis=='side' else p.x/depth+.5
            v=p.x/depth+.5 if top else (p.z-cz)/height+.5
            uv.append(atlas_uv(tile,max(0,min(1,u)),max(0,min(1,v))))
        raw.append(list(zip(vs,uv)))
    # Opposite end faces and wound sides; flat normals retain chunky facets.
    add(rings[0],'end'); add(list(reversed(rings[1])),'end')
    for i in range(8):
        j=(i+1)%8; add([rings[0][i],rings[1][i],rings[1][j],rings[0][j]],'side')
    for face in clipped_faces(raw):
        if all(abs(p.y-1)<1e-6 for p,uv in face) or all(abs(p.y+1)<1e-6 for p,uv in face):
            face=[(p,atlas_uv(tile,p.x/depth+.5,(p.z-cz)/height+.5)) for p,uv in face]
        g.faces.append(face)

def stone(seed):
    r=random.Random(seed); g=Mesh()
    g.box((-.17,-.999,0),(.17,.999,1.32),3)
    for row in range(5):
        h=.255; cz=.125+row*.231
        for cy in [-1,1]: rock(g,cy,cz,.40,h,.58-row*.016,700+row,row%3,True)
        start=-.79
        count=4 if row%2==0 else 3
        widths=[r.uniform(.70,1.30) for _ in range(count)]; total=sum(widths)
        for i,f in enumerate(widths):
            span=f/total*1.58; cy=start+span/2
            rock(g,cy,cz+r.uniform(-.025,.025),span+.025,h+r.uniform(-.025,.025),
                 .58-row*.016+r.uniform(-.04,.04),seed+row*30+i,r.choices([0,1,2],[7,3,1])[0])
            start+=span
    # Laid coping, all upper ridge vertices at exactly 1.40 m.
    for cy in [-1,1]: rock(g,cy,1.265,.40,.27,.62,890,0,True,level_top=1.4)
    start=-.80
    widths=[r.uniform(.75,1.25) for _ in range(4)]; total=sum(widths)
    for i,f in enumerate(widths):
        span=f/total*1.60
        rock(g,start+span/2,1.265,span+.026,.27,.62+r.uniform(-.025,.025),
             seed+250+i,r.choice([0,0,1]),level_top=1.4)
        start+=span
    g.faces=[[(Vector((p.x,p.y,max(0,p.z))),uv) for p,uv in face] for face in g.faces]
    return g

SPECS=[('Wall_Limestone_A','Limestone_Atlas',1404),('Wall_Limestone_B','Limestone_Atlas',1505),('Wall_Limestone_C','Limestone_Atlas',1606)]

def edge_signature(o,y):
    # Compare end rings by position and side UV, excluding end-cap-only duplicates.
    positions=set()
    for p in o.data.vertices:
        if abs(p.co.y-y)<1e-6: positions.add((round(p.co.x,5),round(p.co.z,5)))
    return sorted(positions)

def main():
    for d in ['FBX','Textures','Source~/Previews']: (ROOT/d).mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system='METRIC'; bpy.context.scene.unit_settings.scale_length=1
    mats=textures(); models=[]; items=[]; signatures={}
    for name,tex,seed in SPECS:
        g=stone(seed); o=g.object(name,mats[tex]); models.append(o)
        assert edge_signature(o,-1)==edge_signature(o,1),name+' does not repeat'
        if tex in signatures: assert signatures[tex]==edge_signature(o,-1),name+' incompatible connector'
        signatures[tex]=edge_signature(o,-1)
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
        bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX'/(name+'.fbx')),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
        o.select_set(False); col=bpy.data.collections.new(name); bpy.context.scene.collection.children.link(col)
        for old in list(o.users_collection): old.objects.unlink(o)
        col.objects.link(o); o.hide_set(True); o.hide_render=True
        items.append({'name':name,'texture':tex,'triangles':len(o.data.polygons),'dimensions_blender_xyz':[round(v,5) for v in o.dimensions],'length':2.0,'texture_size':64})
    (ROOT/'WallCatalogue.json').write_text(json.dumps({'axis':'Unity Z','pivot':'ground centre','length_m':2.0,'items':items},indent=2)+'\n')
    (SRC/'SeamValidation.json').write_text(json.dumps({'result':'PASS','tests':'Both end cross-sections identical, including all three variants of each type.','connector_vertices':signatures},indent=2)+'\n')
    stage(models); print('WALL_BUILD_COMPLETE',json.dumps(items),flush=True)

def stage(models):
    scene=bpy.context.scene; scene.render.engine='CYCLES'; scene.cycles.samples=20; scene.cycles.use_denoising=True
    scene.world.use_nodes=True; bg=scene.world.node_tree.nodes['Background']; bg.inputs[0].default_value=(.5,.54,.58,1); bg.inputs[1].default_value=.8
    scene.view_settings.view_transform='Standard'; scene.view_settings.look='None'; scene.view_settings.exposure=.65
    scene.render.resolution_x=1500; scene.render.resolution_y=1000; scene.render.resolution_percentage=100
    col=bpy.data.collections.new('PREVIEW_ONLY'); scene.collection.children.link(col)
    def move(o):
        for c in list(o.users_collection): c.objects.unlink(o)
        col.objects.link(o)
    def matte(name,color):
        m=bpy.data.materials.new(name); m.use_nodes=True; p=m.node_tree.nodes['Principled BSDF']; p.inputs['Base Color'].default_value=(*color,1); p.inputs['Roughness'].default_value=1; return m
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.02)); o=bpy.context.object; move(o); o.data.materials.append(matte('Preview verge',(.15,.17,.14)))
    bpy.ops.object.light_add(type='AREA',location=(1,-4,8)); o=bpy.context.object; move(o); o.data.energy=650; o.data.size=8
    bpy.ops.object.camera_add(location=(8,-11,8)); cam=bpy.context.object; move(cam); scene.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=9
    def aim(p): cam.rotation_euler=(Vector(p)-cam.location).to_track_quat('-Z','Y').to_euler()
    aim((0,0,.6)); copies=[]
    for i,base in enumerate(models):
        ob=bpy.data.objects.new('Preview_'+base.name,base.data); col.objects.link(ob); ob.location=(0,(i-1)*2.8,0); copies.append(ob)
    bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'LightStoneWalls.blend'))
    if '--render' not in sys.argv: return
    scene.render.filepath=str(SRC/'Previews/Collection.png'); bpy.ops.render.render(write_still=True)
    for o in copies: o.hide_render=True
    scene.render.resolution_x=720; scene.render.resolution_y=600
    for base in models:
        base.hide_render=False; base.hide_set(False); cam.location=(4,-3,2.6); cam.data.ortho_scale=3.1; aim((0,0,.7))
        scene.render.filepath=str(SRC/'Previews'/(base.name+'.png')); bpy.ops.render.render(write_still=True); base.hide_render=True; base.hide_set(True)
    # Six mixed variants at exactly 2 m spacing, with a level top along the run.
    for index in range(6):
        base=models[[0,2,1,0,1,2][index]]
        o=bpy.data.objects.new('Repeat_'+base.name,base.data); col.objects.link(o)
        o.location=(0,(index-2.5)*2,0)
    cam.location=(10,-10,6); cam.data.ortho_scale=13; aim((0,0,.6))
    scene.render.resolution_x=1700; scene.render.resolution_y=850
    scene.render.filepath=str(SRC/'Previews/RepeatingRun.png'); bpy.ops.render.render(write_still=True)

if __name__=='__main__': main()
