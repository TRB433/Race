"""Original chipped masonry bridge piers, low-poly Blender and Unity assets."""
import bpy, math, random, json, struct, zlib, sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parent.parent
for d in ['FBX','Textures','Source~/Previews']: (ROOT/d).mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene;scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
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
    png(ROOT/'Textures/OldBrick.png',64,64,atlas)
    mats={}
    for name in ['OldBrick']:
        img=bpy.data.images.load(str(ROOT/'Textures'/(name+'.png'))); img.pack()
        mat=bpy.data.materials.new(name); mat.use_nodes=True; bs=mat.node_tree.nodes['Principled BSDF']; bs.inputs['Roughness'].default_value=1; bs.inputs['Specular IOR Level'].default_value=.03
        tex=mat.node_tree.nodes.new('ShaderNodeTexImage'); tex.image=img; tex.interpolation='Closest'; tex.extension='REPEAT'; mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color']); mats[name]=mat
    return mats


mat=textures()['OldBrick']
class Mesh:
    def __init__(self):self.v=[];self.f=[];self.uv=[]
    def face(self,vs,uv):
        k=len(self.v);self.v.extend(vs);self.f.append(list(range(k,k+len(vs))));self.uv.append(uv)
    def ring(self,w,d,z,r,rough=.035,shift=0):
        c=min(.13,w*.22,d*.22);xy=[(-w/2+c,-d/2),(w/2-c,-d/2),(w/2,-d/2+c),(w/2,d/2-c),(w/2-c,d/2),(-w/2+c,d/2),(-w/2,d/2-c),(-w/2,-d/2+c)]
        return [(x+r.uniform(-rough,rough)+shift,y+r.uniform(-rough,rough),z) for x,y in xy]
    def strip(self,a,b):
        u=0
        for i in range(8):
            j=(i+1)%8;length=(Vector(a[j])-Vector(a[i])).length
            self.face([a[i],a[j],b[j],b[i]],[(u/.8,a[i][2]/.8),((u+length)/.8,a[j][2]/.8),((u+length)/.8,b[j][2]/.8),(u/.8,b[i][2]/.8)])
            u+=length
    def cap(self,a,reverse=False):
        self.face(list(reversed(a)) if reverse else a,[(.24,.15)]*len(a))
    def box(self,x,y,z,w,d,h):
        a=self.ring(w,d,z,random.Random(int(z*1000)),0);a=[(px+x,py+y,pz) for px,py,pz in a]
        b=[(px,py,pz+h) for px,py,pz in a];self.strip(a,b);self.cap(a,True);self.cap(b)
    def object(self,name):
        me=bpy.data.meshes.new(name);me.from_pydata(self.v,[],self.f);me.update();o=bpy.data.objects.new(name,me);scene.collection.objects.link(o);me.materials.append(mat)
        uv=me.uv_layers.new()
        for p,coords in zip(me.polygons,self.uv):
            for li,co in zip(p.loop_indices,coords):uv.data[li].uv=co
        bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
        bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT')
        mod=o.modifiers.new('Triangulate','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
        assert all(p.area>1e-9 for p in me.polygons)
        return o
def stone(g,cx,cy,cz,w,d,h,r,tile=0,bottom=None,top=None):
    # Individual battered stone blocks, broad chamfers and irregular upper edges.
    a=g.ring(w,d,cz-h/2,r,min(.06,w*.08,d*.08));b=g.ring(w*r.uniform(.90,1.04),d*r.uniform(.90,1.04),cz+h/2,r,min(.06,w*.08,d*.08))
    a=[(x+cx,y+cy,max(bottom,z+r.uniform(-.055,.055)) if bottom is not None else z+r.uniform(-.055,.055)) for x,y,z in a]
    b=[(x+cx,y+cy,top if top is not None else z+r.uniform(-.07,.07)) for x,y,z in b]
    faces=[list(reversed(a)),b]+[[a[i],a[(i+1)%8],b[(i+1)%8],b[i]] for i in range(8)]
    for face in faces:
        normal=(Vector(face[1])-Vector(face[0])).cross(Vector(face[2])-Vector(face[0]));axis=max(range(3),key=lambda k:abs(normal[k]));axes=[k for k in range(3) if k!=axis]
        center=[cx,cy,cz];sizes=[w,d,h]
        uv=[]
        for v in face:
            u=max(0,min(1,(v[axes[0]]-center[axes[0]])/sizes[axes[0]]+.5));vv=max(0,min(1,(v[axes[1]]-center[axes[1]])/sizes[axes[1]]+.5))
            uv.append(((tile%2*32+.5+u*31)/64,(tile//2*32+.5+vv*31)/64))
        g.face(face,uv)
entries=[];objects=[]
for name,w,d,h,seed in [('BridgePier_Short',1.25,1.5,3.0,31),('BridgePier_Tall',1.35,1.6,4.2,73),('BridgeSupport_Wide',3.4,1.5,3.0,116)]:
    g=Mesh();r=random.Random(seed)
    # Dark solid infill prevents see-through gaps between the chunky facing stones.
    stone(g,0,0,(h-.15)/2,w-.22,d-.22,h-.15,r,3,bottom=0,top=h-.15)
    rows=round(h/.60);rh=h/rows
    for row in range(rows):
        cz=(row+.5)*rh;cap=row==rows-1;foot=row==0
        ww=w+(.16 if cap or foot else 0);dd=d+(.16 if cap or foot else 0)
        if cap:
            n=max(2,round(ww/.85));x=-ww/2
            for i in range(n):
                span=ww/n
                stone(g,x+span/2,0,cz,span+.025,dd,rh+.025,r,r.choice([0,0,1,2]),top=h);x+=span
            continue
        for side in [-1,1]:
            n=max(2,round(ww/.77));weights=[r.uniform(.7,1.35) for _ in range(n)];total=sum(weights);x=-ww/2
            for weight in weights:
                span=weight/total*ww
                stone(g,x+span/2,side*(dd/2-.16),cz,span+.035,.42,rh+.025,r,r.choice([0,0,1,2]),bottom=0 if foot else None,top=h if cap else None);x+=span
        for side in [-1,1]:
            length=dd-.55;n=max(1,round(length/.65));weights=[r.uniform(.8,1.2) for _ in range(n)];total=sum(weights);y=-length/2
            for weight in weights:
                span=weight/total*length
                stone(g,side*(ww/2-.16),y+span/2,cz,.42,span+.04,rh+.025,r,r.choice([0,0,1,2]),bottom=0 if foot else None,top=h if cap else None);y+=span
    o=g.object(name);objects.append(o)
    bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX'/(name+'.fbx')),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
    entries.append({'name':name,'triangles':len(o.data.polygons),'dimensions_blender_xyz':list(o.dimensions),'collider_size':[w,h,d]})
    o.hide_render=True;o.hide_set(True)
(ROOT/'SupportCatalogue.json').write_text(json.dumps({'items':entries},indent=2)+'\n')
preview=bpy.data.collections.new('PREVIEW_ONLY');scene.collection.children.link(preview)
def stage(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    preview.objects.link(o)
for o,x in zip(objects,[-3,0,3.4]):
    ob=bpy.data.objects.new('Preview_'+o.name,o.data);preview.objects.link(ob);ob.location.x=x
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.world.use_nodes=True;bg=scene.world.node_tree.nodes['Background'];bg.inputs[0].default_value=(.52,.56,.59,1);bg.inputs[1].default_value=.8
scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.view_settings.exposure=.5
scene.render.resolution_x=1500;scene.render.resolution_y=950;scene.render.resolution_percentage=100
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.015));o=bpy.context.object;stage(o)
ground=bpy.data.materials.new('Preview ground');ground.diffuse_color=(.16,.18,.12,1);o.data.materials.append(ground)
bpy.ops.object.light_add(type='AREA',location=(-4,-5,9));o=bpy.context.object;stage(o);o.data.energy=1000;o.data.size=8
bpy.ops.object.camera_add(location=(9,-16,8));cam=bpy.context.object;stage(cam);scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=12.8;cam.rotation_euler=(Vector((.6,0,1.7))-cam.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Source~/OldBrickBridgeSupports.blend'))
if '--render' in sys.argv:
    scene.render.filepath=str(ROOT/'Source~/Previews/Supports.png');bpy.ops.render.render(write_still=True)
print('BRIDGE_SUPPORT_BUILD_PASSED',entries,flush=True)
