"""Deterministic Blender source builder. blender -b -t 4 --python build_roadside.py -- --render"""
import bpy, math, random, struct, zlib, json, sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parent.parent
SRC=ROOT/'Source~'
TAU=math.tau

def png(path,px):
    def chunk(t,d): return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
    raw=b''.join(b'\0'+bytes(c for p in px[y] for c in p) for y in reversed(range(32)))
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',32,32,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b''))

def texture(name,kind):
    r=random.Random(702+kind)
    palettes=[[(43,42,36),(58,55,46),(76,71,59),(95,89,74),(112,105,89)],
              [(27,36,28),(40,51,35),(55,66,44),(74,82,54),(92,97,66)],
              [(32,38,27),(46,54,33),(65,71,43),(83,85,53),(102,100,66)],
              [(34,43,30),(47,59,37),(62,73,46),(79,86,56),(97,100,69)],
              [(53,48,37),(72,65,47),(93,83,59),(113,101,75),(132,119,91)],
              [(47,49,32),(65,67,41),(85,84,52),(105,100,66),(125,117,83)]]
    pal=palettes[kind]; px=[[(*pal[1],0) for x in range(32)] for y in range(32)]
    def dot(x,y,c):
        x,y=round(x),round(y)
        if 0<=x<32 and 0<=y<32: px[y][x]=(*c,255)
    def line(a,b,c):
        n=max(int(abs(a[0]-b[0])),int(abs(a[1]-b[1])),1)
        for i in range(n+1): dot(a[0]+(b[0]-a[0])*i/n,a[1]+(b[1]-a[1])*i/n,c)
    def leaf(x,y,w,h,c):
        for dy in range(-h,h+1):
            for dx in range(-w,w+1):
                if abs(dx)/(w+.5)+abs(dy)/(h+.5)<1.2: dot(x+dx,y+dy,c)
    if kind==0:
        for x in range(32):
            shade=r.choice([1,1,2,2,3])
            for y in range(32): dot(x,y,pal[max(0,min(4,shade+(1 if r.random()<.13 else 0)))])
        for i in range(20):
            x,y=r.randrange(32),r.randrange(32); line((x,y),(x+r.choice([-1,0,1]),y+r.randrange(2,8)),pal[0])
    elif kind in (1,2):
        # Several uneven lobes with genuine holes; no smooth spherical canopy.
        for cx,cy,rx,ry in [(10,12,8,9),(21,13,8,8),(15,23,9,6),(23,23,5,5)]:
            for i in range(33):
                a=r.random()*TAU; q=math.sqrt(r.random())
                x=round(cx+math.cos(a)*q*rx); y=round(cy+math.sin(a)*q*ry)
                leaf(x,y,r.choice([1,2]),r.choice([1,2]),pal[r.choices(range(5),[10,25,32,25,8])[0]])
        for i in range(18):
            x,y=r.randrange(5,28),r.randrange(6,27); px[y][x]=(*pal[0],0)
    elif kind==3: # Nettles: opposed leaves and long pointed tops.
        for j,(x,h) in enumerate([(7,21),(14,30),(23,25)]):
            base=12+j*2; line((base,0),(x,h),pal[1])
            for y in range(6,h-2,5):
                sx=base+(x-base)*y/h
                for sign in [-1,1]:
                    tip=(sx+sign*(4 if y<h-8 else 3),y+3)
                    line((sx,y),tip,pal[2]); leaf(round(tip[0]),tip[1],2,2,pal[2+j%2])
            leaf(x,h,1,2,pal[3])
    elif kind==4: # Dead umbellifers, familiar on winter British verges.
        for x,h,base in [(6,22,11),(17,28,16),(26,20,21)]:
            line((base,0),(x,h-4),pal[2])
            for dx in [-5,-2,1,4]:
                tip=(x+dx,h-abs(dx)//3)
                line((x,h-7),tip,pal[2]); leaf(*tip,1,1,pal[3])
            for sign,y in [(-1,9),(1,14)]: line((base+(x-base)*y/h,y),(x+sign*5,y+4),pal[1])
    else: # Coarse bent grass with a few seed heads.
        for i in range(16):
            base=r.randrange(10,23); top=r.randrange(2,30); h=r.randrange(10,30)
            bend=(round((base+top)*.5),round(h*.75))
            line((base,0),bend,pal[r.randrange(1,4)]); line(bend,(top,h),pal[3])
            if i%3==0: leaf(top,h,1,2,pal[4])
    path=ROOT/'Textures'/(name+'.png'); png(path,px)
    img=bpy.data.images.load(str(path)); img.pack()
    mat=bpy.data.materials.new(name); mat.use_nodes=True
    bs=mat.node_tree.nodes['Principled BSDF']; bs.inputs['Roughness'].default_value=1; bs.inputs['Specular IOR Level'].default_value=.05
    t=mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image=img; t.interpolation='Closest'
    mat.node_tree.links.new(t.outputs['Color'],bs.inputs['Base Color']); mat.node_tree.links.new(t.outputs['Alpha'],bs.inputs['Alpha'])
    return mat

class Mesh:
    def __init__(self): self.v=[]; self.f=[]; self.uv=[]
    def face(self,vs,uv):
        i=len(self.v); self.v.extend(vs); self.f.append(tuple(range(i,i+len(vs)))); self.uv.append(uv)
    def quad(self,c,u,v):
        c,u,v=Vector(c),Vector(u),Vector(v)
        self.face([c-u-v,c+u-v,c+u+v,c-u+v],[(0,0),(1,0),(1,1),(0,1)])
    def stem(self,a,b,r0,r1,n):
        a,b=Vector(a),Vector(b); direction=(b-a).normalized(); u=direction.cross(Vector((0,1,0))).normalized(); v=direction.cross(u)
        rings=[[p+(u*math.cos(i*TAU/n)+v*math.sin(i*TAU/n))*radius for i in range(n)] for p,radius in [(a,r0),(b,r1)]]
        for i in range(n):
            j=(i+1)%n
            self.face([rings[0][i],rings[0][j],rings[1][j],rings[1][i]],[(i/n,0),((i+1)/n,0),((i+1)/n,1),(i/n,1)])
        self.face(list(reversed(rings[0])),[(.5,.5)]*n); self.face(rings[1],[(.5,.5)]*n)
    def object(self,name,mat):
        mesh=bpy.data.meshes.new(name); mesh.from_pydata(self.v,[],self.f); mesh.update(); uv=mesh.uv_layers.new(name='UVMap')
        for p,coords in zip(mesh.polygons,self.uv):
            for i,xy in zip(p.loop_indices,coords): uv.data[i].uv=xy
        o=bpy.data.objects.new(name,mesh); bpy.context.collection.objects.link(o); mesh.materials.append(mat)
        bpy.context.view_layer.objects.active=o; o.select_set(True); mod=o.modifiers.new('Triangles','TRIANGULATE'); bpy.ops.object.modifier_apply(modifier=mod.name); o.select_set(False)
        return o

def woody(g,shape,lod):
    rng=random.Random(232+shape); n=4 if lod==0 else 3
    stems=7 if shape!=1 else 5
    for i in range(stems):
        a=i*2.4+rng.uniform(-.2,.2); length=rng.uniform(.85,1.5) if shape!=1 else rng.uniform(.65,1.05)
        reach=rng.uniform(.55,.85) if shape!=1 else rng.uniform(.55,1.05)
        lean=.5 if shape==2 else 0
        base=Vector((.09*math.cos(a),.09*math.sin(a),.035))
        bend=Vector((math.cos(a)*reach*.45+lean*.35,math.sin(a)*reach*.45,length*.48))
        end=Vector((math.cos(a)*reach+lean,math.sin(a)*reach,length))
        if shape==1: end.z*=.65; bend.z*=.65
        g.stem(base,bend,.033,.023,n); g.stem(bend,end,.023,.006,n)
        for j in range(2):
            t=.35+j*.35; start=bend.lerp(end,t); angle=a+(-1 if j==0 else 1)*.9
            tip=start+Vector((math.cos(angle)*.26,math.sin(angle)*.26,.25 if shape!=1 else .15))
            g.stem(start,tip,.014,.003,n)
            if lod==0:
                split=start.lerp(tip,.55); twig=split+Vector((math.cos(angle+.9)*.13,math.sin(angle+.9)*.13,.12))
                g.stem(split,twig,.006,.0015,3)
    floor=min(v.z for v in g.v)
    g.v=[v-Vector((0,0,floor)) for v in g.v]

def leafy(g,wide,lod):
    rng=random.Random(121+wide)
    clumps=[]
    for i in range(11 if wide else 14):
        a=i*2.4
        if wide: p=(math.cos(a)*(.68 if i<8 else .32),math.sin(a)*.35,.31+(i%3)*.12); s=(.48,.38,.32)
        else: p=(math.cos(a)*(.40 if i<9 else .22),math.sin(a)*.40,.38+(i//5)*.30); s=(.43,.39,.4)
        clumps.append((Vector(p),s,a+rng.uniform(-.25,.25)))
    floor=min(p.z-s[2] for p,s,a in clumps)
    for p,s,a in clumps:
        p.z-=floor
        for j in range(2 if lod else 3):
            ang=a+j*math.pi/(2 if lod else 3)
            g.quad(p,(s[0]*math.cos(ang),s[1]*math.sin(ang),0),(.05,0,s[2]))
        if not lod: g.quad(p,(s[0]*.85,0,.08),(0,s[1]*.85,.12))

SPECS=[('Blackthorn_Bare','Bark_Grey',0),('Bramble_Dead','Bark_Grey',1),('Scrub_WindBent','Bark_Grey',2),('Hawthorn_Compact','Leaf_Hawthorn',3),('Bramble_Low','Leaf_Bramble',4),('Nettles_Cross','Nettle',5),('CowParsley_Dead_Cross','Umbel_Dry',6),('Grass_Rough_Cross','Grass_Dull',7)]

def build():
    for d in ['FBX','Textures','Source~/Previews']: (ROOT/d).mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system='METRIC'; bpy.context.scene.unit_settings.scale_length=1
    mats={name:texture(name,i) for i,name in enumerate(['Bark_Grey','Leaf_Hawthorn','Leaf_Bramble','Nettle','Umbel_Dry','Grass_Dull'])}
    items=[]; models=[]
    for name,tex,kind in SPECS:
        objs=[]
        for lod in range(1 if kind>=5 else 2):
            g=Mesh()
            if kind<3: woody(g,kind,lod)
            elif kind<5: leafy(g,kind==4,lod)
            else:
                height=[.72,1.05,.52][kind-5]; width=[.62,.78,.72][kind-5]
                for j in range(2):
                    a=.25+j*math.pi/2; g.quad((0,0,height/2),(math.cos(a)*width/2,math.sin(a)*width/2,0),(0,0,height/2))
            objs.append(g.object(name+'_LOD'+str(lod),mats[tex]))
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active=objs[0]
        bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX'/(name+'.fbx')),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
        bpy.ops.object.select_all(action='DESELECT')
        col=bpy.data.collections.new(name); bpy.context.scene.collection.children.link(col)
        for o in objs:
            for c in list(o.users_collection): c.objects.unlink(o)
            col.objects.link(o); o.hide_render=True; o.hide_set(True)
        items.append({'name':name,'texture':tex,'triangles':[len(o.data.polygons) for o in objs],'dimensions_blender_xyz':[round(x,4) for x in objs[0].dimensions]}); models.append(objs)
    (ROOT/'FoliageCatalogue.json').write_text(json.dumps({'units':'metres','texture_size':'32x32','items':items},indent=2)+'\n')
    stage(models)
    print('ROADSIDE_BUILD_COMPLETE',json.dumps(items),flush=True)

def stage(models):
    s=bpy.context.scene; s.render.engine='CYCLES'; s.cycles.samples=24; s.cycles.use_denoising=True; s.cycles.transparent_max_bounces=32
    s.world.use_nodes=True; bg=s.world.node_tree.nodes['Background']; bg.inputs[0].default_value=(.49,.53,.57,1); bg.inputs[1].default_value=.8
    s.view_settings.view_transform='Standard'; s.view_settings.look='None'; s.view_settings.exposure=.7
    s.render.resolution_x=1600; s.render.resolution_y=960; s.render.resolution_percentage=100
    col=bpy.data.collections.new('PREVIEW_ONLY'); s.collection.children.link(col)
    def move(o):
        for c in list(o.users_collection): c.objects.unlink(o)
        col.objects.link(o)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.012)); o=bpy.context.object; move(o)
    mat=bpy.data.materials.new('Preview damp soil'); mat.use_nodes=True; mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.14,.16,.13,1); mat.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=1; o.data.materials.append(mat)
    bpy.ops.object.light_add(type='AREA',location=(-3,-5,9)); o=bpy.context.object; o.data.energy=550; o.data.size=9; move(o)
    bpy.ops.object.camera_add(location=(0,-13,9)); cam=bpy.context.object; move(cam); s.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=10.4
    def aim(p): cam.rotation_euler=(Vector(p)-cam.location).to_track_quat('-Z','Y').to_euler()
    aim((0,0,.5))
    # Sources retain export positions. The visible gallery uses linked preview copies.
    positions=[(-3.5,1.3,0),(-1.2,1.3,0),(1.2,1.3,0),(3.5,1.3,0),(-3.3,-1.7,0),(-.8,-1.7,0),(1.4,-1.7,0),(3.5,-1.7,0)]
    previews=[]
    for objs,pos in zip(models,positions):
        base=objs[0]; o=bpy.data.objects.new('Preview_'+base.name,base.data); col.objects.link(o); o.location=pos; previews.append(o)
        # Small labels lie on the ground in front of each specimen.
        curve=bpy.data.curves.new('Label','FONT'); curve.body=base.name.replace('_LOD0','').replace('_',' '); curve.align_x='CENTER'; curve.size=.12; curve.extrude=0
        label=bpy.data.objects.new('Label',curve); col.objects.link(label); label.location=(pos[0],pos[1]-.98,.003)
        ink=bpy.data.materials.get('Label ink') or bpy.data.materials.new('Label ink'); ink.use_nodes=True; ink.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.025,.032,.024,1); curve.materials.append(ink)
    bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'RoadsideFoliage.blend'))
    if '--render' not in sys.argv: return
    s.render.filepath=str(SRC/'Previews/RoadsideCollection.png'); bpy.ops.render.render(write_still=True)
    for o in col.objects:
        if o.name.startswith('Label'): o.hide_render=True
    for o in previews: o.hide_render=True
    s.render.resolution_x=640; s.render.resolution_y=640
    for o in previews:
        o.hide_render=False; o.location=(0,0,0); cam.location=(2.6,-5,2.25); cam.data.ortho_scale=max(o.dimensions)*1.4; aim((0,0,o.dimensions.z*.46))
        s.render.filepath=str(SRC/'Previews'/(o.name.removeprefix('Preview_').replace('_LOD0','')+'.png')); bpy.ops.render.render(write_still=True); o.hide_render=True

if __name__=='__main__': build()
