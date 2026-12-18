"""Original 32px hedge dressing. Blender -b -noaudio -t 4 --python build_foliage.py -- --render"""
import bpy, math, random, json, struct, zlib, sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parent.parent
SRC=ROOT/'Source~'

def png(path,pixels):
    def chunk(t,d): return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
    raw=b''.join(b'\0'+bytes(c for p in pixels[y] for c in p) for y in reversed(range(32)))
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',32,32,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b''))

def texture(name,style,dry=False):
    rng=random.Random(140+style*37)
    pal=[(36,43,25),(49,59,31),(66,76,40),(85,93,51),(108,110,65)] if not dry else [(54,47,34),(76,65,45),(98,84,57),(122,105,73),(143,127,91)]
    px=[[(*pal[1],0) for x in range(32)] for y in range(32)]
    def dot(x,y,c):
        if 0<=x<32 and 0<=y<32: px[y][x]=(*c,255)
    def line(a,b,c):
        n=max(abs(b[0]-a[0]),abs(b[1]-a[1]),1)
        for i in range(n+1): dot(round(a[0]+(b[0]-a[0])*i/n),round(a[1]+(b[1]-a[1])*i/n),c)
    def leaf(x,y,c,w=2,h=2):
        for dy in range(-h,h+1):
            for dx in range(-w,w+1):
                if abs(dx)/(w+.5)+abs(dy)/(h+.5)<1.35: dot(x+dx,y+dy,c)
    if style==0:
        # Ragged leafy clump: clustered pixel leaves with small transparent gaps.
        for i in range(160):
            a=rng.uniform(0,math.tau); r=math.sqrt(rng.random())
            x=round(15.5+math.cos(a)*r*13); y=round(15.5+math.sin(a)*r*13)
            shade=rng.choices(range(5),[10,22,32,27,9])[0]
            leaf(x,y,pal[shade],rng.choice([1,2]),rng.choice([1,2]))
        for y in range(2,20):
            if y%3: dot(15+y//9,y,pal[1])
        for i in range(13):
            x,y=rng.randrange(6,26),rng.randrange(6,26)
            px[y][x]=(*pal[1],0)
    else:
        # Whole-plant silhouettes for the crossed quads, rooted at y=0.
        count=6 if style==1 else 5
        for i in range(count):
            base=(14+rng.randrange(-2,3),0)
            top=(int(4+i*24/max(1,count-1)),rng.randrange(21,31))
            bend=(round((base[0]+top[0])*.5),rng.randrange(10,16))
            line(base,bend,pal[2]); line(bend,top,pal[3])
            for j in range(3):
                t=.35+j*.19
                start=(round(base[0]+(top[0]-base[0])*t),round(top[1]*t))
                side=1 if (i+j)%2 else -1
                tip=(max(1,min(30,start[0]+side*rng.randrange(3,7))),start[1]+rng.randrange(2,6))
                line(start,tip,pal[2])
                if style==1:
                    leaf(*tip,pal[rng.randrange(1,5)],1 if dry else 2,2)
                    if not dry: leaf(start[0],start[1]+2,pal[2],2,2)
                else:
                    line(tip,(tip[0]+side,tip[1]+3),pal[3])
            if dry and style==1: leaf(*top,pal[4],1,1)
    png(ROOT/'Textures'/(name+'.png'),px)
    img=bpy.data.images.load(str(ROOT/'Textures'/(name+'.png'))); img.pack()
    mat=bpy.data.materials.new(name); mat.use_nodes=True
    bs=mat.node_tree.nodes['Principled BSDF']; bs.inputs['Roughness'].default_value=1
    bs.inputs['Specular IOR Level'].default_value=.05
    tex=mat.node_tree.nodes.new('ShaderNodeTexImage'); tex.image=img; tex.interpolation='Closest'
    mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
    mat.node_tree.links.new(tex.outputs['Alpha'],bs.inputs['Alpha'])
    return mat

class Geometry:
    def __init__(self): self.v=[]; self.f=[]
    def quad(self,c,u,v):
        c,u,v=Vector(c),Vector(u),Vector(v)
        i=len(self.v); self.v.extend([c-u-v,c+u-v,c+u+v,c-u+v]); self.f.append((i,i+1,i+2,i+3))
    def clump(self,p,s,a,lod):
        n=3 if lod<2 else 2
        for j in range(n):
            angle=a+j*math.pi/n
            self.quad(p,(math.cos(angle)*s[0],math.sin(angle)*s[1],0),(.07*s[0],-.04*s[1],s[2]))
        if lod==0:
            self.quad(p,(s[0]*.85,0,s[2]*.24),(0,s[1]*.85,s[2]*.32))
    def object(self,name,mat):
        mesh=bpy.data.meshes.new(name); mesh.from_pydata(self.v,[],self.f); mesh.update()
        uv=mesh.uv_layers.new(name='UVMap')
        for p in mesh.polygons:
            for i,coord in zip(p.loop_indices,[(0,0),(1,0),(1,1),(0,1)]): uv.data[i].uv=coord
        obj=bpy.data.objects.new(name,mesh); bpy.context.collection.objects.link(obj); mesh.materials.append(mat)
        bpy.context.view_layer.objects.active=obj; obj.select_set(True)
        mod=obj.modifiers.new('Export triangles','TRIANGULATE'); bpy.ops.object.modifier_apply(modifier=mod.name); obj.select_set(False)
        return obj

SPECS=[('Bush_Green_Full','Leaves_Green','round'),('Scrub_Green_Tall','Leaves_Green','tall'),
       ('Bramble_Green_Wide','Leaves_Green','wide'),('Bush_Dry_Full','Leaves_Dry','round'),
       ('Bramble_Dry_Wide','Leaves_Dry','wide'),('Weeds_Green_Cross','Weeds_Green','cross'),
       ('Weeds_Dry_Cross','Weeds_Dry','cross'),('Twigs_Dry_Cross','Twigs_Dry','twig')]

def make_clumps(shape,seed):
    rng=random.Random(seed); clumps=[]
    if shape=='round':
        for i in range(9):
            a=i*math.tau/9
            clumps.append(((.60*math.cos(a),.49*math.sin(a),.42+rng.uniform(-.06,.08)),(.49,.43,.42),a))
        for i in range(5):
            a=i*math.tau/5
            clumps.append(((.3*math.cos(a),.25*math.sin(a),.86+rng.uniform(-.08,.09)),(.48,.42,.42),a+.4))
        clumps.append(((.05,0,1.04),(.48,.43,.38),.8))
    elif shape=='tall':
        for i in range(12):
            a=i*2.4; z=.36+(i//3)*.39; reach=.32 if i<9 else .22
            clumps.append(((math.cos(a)*reach,math.sin(a)*reach,z),(.4,.35,.39),a))
    else:
        for i in range(11):
            x=(i%4-1.5)*.52+rng.uniform(-.12,.12); y=(i//4-1)*.30
            z=.28+rng.uniform(0,.20)
            clumps.append(((x,y,z),(.53,.42,.32),rng.uniform(0,math.tau)))
    # Every LOD shares the same clump centres and vertical footprint.
    floor=min(p[2]-s[2] for p,s,a in clumps)
    return [((p[0],p[1],p[2]-floor),s,a) for p,s,a in clumps]

def build():
    for folder in ['Textures','FBX','Source~/Previews']: (ROOT/folder).mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system='METRIC'; bpy.context.scene.unit_settings.scale_length=1
    materials={name:texture(name,style,dry) for name,style,dry in [('Leaves_Green',0,False),('Leaves_Dry',0,True),('Weeds_Green',1,False),('Weeds_Dry',1,True),('Twigs_Dry',2,True)]}
    catalogue=[]
    for index,(name,tex,shape) in enumerate(SPECS):
        cheap=shape in ('cross','twig'); objects=[]
        clumps=[] if cheap else make_clumps(shape,74+index*31)
        for lod in range(1 if cheap else 3):
            g=Geometry()
            if cheap:
                n=2 if shape=='twig' else 3; height=1.35 if shape=='twig' else (1.1 if 'Dry' in name else .85)
                for j in range(n):
                    a=.3+j*math.pi/n
                    g.quad((0,0,height/2),(.48*math.cos(a),.48*math.sin(a),0),(0,0,height/2))
            else:
                for p,s,a in clumps: g.clump(p,s,a,lod)
            objects.append(g.object(name+'_LOD'+str(lod),materials[tex]))
        bpy.ops.object.select_all(action='DESELECT')
        for obj in objects: obj.select_set(True)
        bpy.context.view_layer.objects.active=objects[0]
        bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX'/(name+'.fbx')),use_selection=True,object_types={'MESH'},
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,
            mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
        bpy.ops.object.select_all(action='DESELECT')
        col=bpy.data.collections.new(name); bpy.context.scene.collection.children.link(col)
        for o in objects:
            for old in list(o.users_collection): old.objects.unlink(o)
            col.objects.link(o); o.hide_render=True; o.hide_set(True)
        catalogue.append({'name':name,'texture':tex,'triangles':[len(o.data.polygons) for o in objects],
            'dimensions_blender_xyz':[round(v,4) for v in objects[0].dimensions]})
    (ROOT/'FoliageCatalogue.json').write_text(json.dumps({'items':catalogue},indent=2)+'\n')
    stage(catalogue)

def stage(items):
    scene=bpy.context.scene; scene.render.engine='CYCLES'; scene.cycles.samples=24; scene.cycles.use_denoising=True
    scene.cycles.transparent_max_bounces=24
    scene.world.use_nodes=True; bg=scene.world.node_tree.nodes['Background']; bg.inputs[0].default_value=(.5,.54,.58,1); bg.inputs[1].default_value=.8
    scene.view_settings.view_transform='Standard'; scene.view_settings.look='None'; scene.view_settings.exposure=.6
    scene.render.resolution_x=1400; scene.render.resolution_y=850; scene.render.resolution_percentage=100
    col=bpy.data.collections.new('PREVIEW_ONLY'); scene.collection.children.link(col)
    def move(o):
        for old in list(o.users_collection): old.objects.unlink(o)
        col.objects.link(o)
    mat=bpy.data.materials.new('Preview ground'); mat.use_nodes=True
    mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.17,.185,.155,1)
    mat.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=1
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.015)); o=bpy.context.object; o.data.materials.append(mat); move(o)
    bpy.ops.object.light_add(type='AREA',location=(-4,-6,8)); o=bpy.context.object; o.data.energy=500; o.data.size=8; move(o)
    bpy.ops.object.camera_add(location=(4,-12,9)); cam=bpy.context.object; move(cam); scene.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=11.5
    cam.rotation_euler=(Vector((0,0,.7))-cam.location).to_track_quat('-Z','Y').to_euler()
    bpy.data.objects[items[0]['name']+'_LOD0'].hide_set(False)
    bpy.data.objects[items[0]['name']+'_LOD0'].hide_render=False
    bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'HedgerowFoliage.blend'))
    if '--render' not in sys.argv: return
    positions=[(-3.6,1.6,0),(-1.2,1.6,0),(1.2,1.6,0),(3.6,1.6,0),(-3.6,-1.4,0),(-.8,-1.4,0),(1.5,-1.4,0),(3.4,-1.4,0)]
    for entry,pos in zip(items,positions):
        o=bpy.data.objects[entry['name']+'_LOD0']; o.hide_render=False; o.hide_set(False); o.location=pos
    scene.render.filepath=str(SRC/'Previews/FoliageCollection.png'); bpy.ops.render.render(write_still=True)
    for entry in items: bpy.data.objects[entry['name']+'_LOD0'].hide_render=True
    for entry in items:
        o=bpy.data.objects[entry['name']+'_LOD0']; o.location=(0,0,0); o.hide_render=False
        cam.location=(3,-6,2.8); cam.data.ortho_scale=max(o.dimensions)*1.35
        cam.rotation_euler=(Vector((0,0,o.dimensions.z*.48))-cam.location).to_track_quat('-Z','Y').to_euler()
        scene.render.resolution_x=480; scene.render.resolution_y=480
        scene.render.filepath=str(SRC/'Previews'/(entry['name']+'.png')); bpy.ops.render.render(write_still=True); o.hide_render=True
    print('HEDGEROW_BUILD_COMPLETE',flush=True)

if __name__=='__main__': build()
