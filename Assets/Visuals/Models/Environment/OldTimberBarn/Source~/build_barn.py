"""Small weathered timber farm barn. Blender; original procedural pixel artwork."""
import bpy, math, random, json, struct, zlib, sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parent.parent;SRC=ROOT/'Source~'
def png(path,w,h,pixels):
    def chunk(t,d):return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
    raw=b''.join(b'\0'+bytes(c for p in pixels[y] for c in p) for y in reversed(range(h)))
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b''))
def texture():
    atlas=[[None]*64 for _ in range(64)]
    palettes=[[(19,23,20),(32,36,29),(44,47,37),(58,59,46),(76,73,56)],
              [(21,24,20),(37,38,29),(50,50,38),(66,63,48),(82,77,58)],
              [(16,21,19),(25,30,26),(35,39,32),(46,49,39),(60,60,46)]]
    for tile,pal in enumerate(palettes):
        r=random.Random(291+tile);pixels=[]
        boardtones=[r.choice([1,2,2,3]) for _ in range(4)]
        for y in range(32):
            row=[]
            for x in range(32):
                b=x//8;groove=(x+int(.65*math.sin(y*.28+b)))%8
                shade=boardtones[b]
                if groove==0:shade=0
                elif groove==1:shade=min(4,shade+1)
                elif groove in (4,6) and r.random()<.5:shade=max(1,shade-1)
                if r.random()<.09:shade=min(4,shade+1)
                color=pal[shade]
                # Damp, decayed ends and sparse desaturated moss.
                if y<5+(x*3%7) and r.random()<.32:color=pal[max(0,shade-1)]
                if y<7 and r.random()<.09:color=(44,48,31) if tile<2 else (45,49,31)
                row.append((*color,255))
            pixels.append(row)
        for bx,cy in [(4,12),(20,24),(28,7)]:
            for dy in range(-2,3):
                for dx in range(-1,2):
                    if abs(dx)*2+abs(dy) in (2,3):pixels[(cy+dy)%32][(bx+dx)%32]=(*pal[0],255)
            for k in range(6):pixels[(cy+k)%32][(bx+(k//4))%32]=(*pal[0],255)
        for x,start,n in [(12,2,13),(27,18,11)]:
            for k in range(n):pixels[(start+k)%32][(x+int(k>7))%32]=(*pal[0],255)
        for y in range(32):
            for x in range(32):atlas[tile//2*32+y][tile%2*32+x]=pixels[y][x]
    # Tile 3: stone, iron, recess and old bolt/latch swatches at 16px each.
    r=random.Random(339)
    for y in range(32):
        for x in range(32):
            q=(y//16)*2+x//16;base=[(59,61,50),(29,32,29),(12,16,14),(66,58,42)][q]
            n=r.choice([-8,-4,0,0,4,7]) if q!=2 else r.choice([-1,0,1])
            if q==1 and r.random()<.12:base=(61,48,33)
            atlas[32+y][32+x]=(*(max(0,c+n) for c in base),255)
    png(ROOT/'Textures/Barn_Atlas.png',64,64,atlas)
    im=bpy.data.images.load(str(ROOT/'Textures/Barn_Atlas.png'));im.pack()
    mat=bpy.data.materials.new('Barn_Atlas');mat.use_nodes=True
    bs=mat.node_tree.nodes['Principled BSDF'];bs.inputs['Roughness'].default_value=1;bs.inputs['Specular IOR Level'].default_value=.03
    tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=im;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
    return mat

def uv(tile,u,v):return ((tile%2*32+.5+u*31)/64,(tile//2*32+.5+v*31)/64)
def coords(tile):return [uv(tile,0,0),uv(tile,1,0),uv(tile,1,1),uv(tile,0,1)]
def swatch(q):
    x=q%2*.5;y=q//2*.5
    return [uv(3,x+.03,y+.03),uv(3,x+.47,y+.03),uv(3,x+.47,y+.47),uv(3,x+.03,y+.47)]
class Mesh:
    def __init__(self):self.v=[];self.f=[];self.tex=[]
    def face(self,ps,ts):
        k=len(self.v);self.v.extend(tuple(p) for p in ps);self.f.append(list(range(k,k+len(ps))));self.tex.append(ts)
    def plain(self,ps,tile=0,q=None):
        ts=coords(tile) if q is None else swatch(q);self.face(ps,[ts[i%4] for i in range(len(ps))])
    def box(self,lo,hi,tile=0,q=None):
        x,y,z=lo;X,Y,Z=hi;v=[(x,y,z),(X,y,z),(X,Y,z),(x,Y,z),(x,y,Z),(X,y,Z),(X,Y,Z),(x,Y,Z)]
        for ids in [(3,2,1,0),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)]:self.plain([v[i] for i in ids],tile,q)
    def beam(self,a,b,width,thick,tile=0):
        a,b=Vector(a),Vector(b);d=(b-a).normalized();normal=Vector((0,1,0));w=normal.cross(d).normalized()*width/2;n=normal*thick/2
        v=[a-w-n,a+w-n,a+w+n,a-w+n,b-w-n,b+w-n,b+w+n,b-w+n]
        for ids in [(3,2,1,0),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)]:
            self.face([v[i] for i in ids],[uv(tile,.05,0),uv(tile,.21,0),uv(tile,.21,1),uv(tile,.05,1)])
    def object(self,name,mat=None):
        me=bpy.data.meshes.new(name);me.from_pydata(self.v,[],self.f);me.update();layer=me.uv_layers.new(name='UVMap')
        for face,ts in zip(me.polygons,self.tex):
            for l,t in zip(face.loop_indices,ts):layer.data[l].uv=t
        ob=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(ob)
        if mat:me.materials.append(mat)
        ob.select_set(True);bpy.context.view_layer.objects.active=ob
        mod=ob.modifiers.new('Game triangles','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name);ob.select_set(False)
        return ob

def body(g):
    # The exterior is a compact closed prop. The interior is deliberately omitted.
    g.box((-1.60,-2.10,0),(1.60,2.10,.15),q=0)
    for side in [-1,1]:
        for j in range(4):
            y0=-2.10+j*1.05;y1=y0+1.05
            for k in range(2):
                z0=.12+k*1.04;z1=z0+1.04
                ps=[(side*1.6,y0,z0),(side*1.6,y1,z0),(side*1.6,y1,z1),(side*1.6,y0,z1)]
                ts=coords((j+k+(side==1))%2)
                if side<0:ps.reverse();ts.reverse()
                g.face(ps,ts)
    for j in range(4):
        x0=-1.6+j*.8;x1=x0+.8
        for k in range(2):
            z0=.12+k*1.04;z1=z0+1.04
            g.plain([(x0,-2.1,z0),(x1,-2.1,z0),(x1,-2.1,z1),(x0,-2.1,z1)],(j+k)%2)
    for x0,x1 in [(-1.6,-.84),(.84,1.6)]:
        for k in range(2):
            z0=.12+k*1.04;z1=z0+1.04
            g.plain([(x1,2.1,z0),(x0,2.1,z0),(x0,2.1,z1),(x1,2.1,z1)],k%2)
    g.plain([(.84,2.1,2),(-.84,2.1,2),(-.84,2.1,2.2),(.84,2.1,2.2)],0)
    # Dark door recess ensures small chips and the centre gap never show sky.
    g.plain([(.85,2.115,.12),(-.85,2.115,.12),(-.85,2.115,2.03),(.85,2.115,2.03)],q=2)
    for side in [-1,1]:
        for j in range(4):
            x0=-1.6+j*.8;x1=x0+.8
            roof=lambda x:3.00-abs(x)*.5
            ps=[(x0,side*2.1,2.2),(x1,side*2.1,2.2),(x1,side*2.1,roof(x1)),(x0,side*2.1,roof(x0))]
            # Remove duplicate tips rather than exporting zero-area triangles.
            ps=[p for i,p in enumerate(ps) if (Vector(p)-Vector(ps[(i-1)%len(ps)])).length>1e-7]
            ts=[uv(j%2,(p[0]-x0)/.8,(p[2]-2.2)/.8) for p in ps]
            if side>0:ps.reverse();ts.reverse()
            g.face(ps,ts)
    for x in [-1.58,1.58]:
        for y in [-2.08,2.08]:g.box((x-.065,y-.065,.1),(x+.065,y+.065,2.21),0)

def doors(g):
    for side in [-1,1]:
        # A modest chip at the lower edge, plus one hanging corner on the right leaf.
        xs=[-.80,-.58,-.48,-.42,-.035,-.035,-.80] if side<0 else [.035,.39,.43,.53,.80,.80,.035]
        zs=[.17,.15,.27,.16,.18,1.99,2.015] if side<0 else [.14,.15,.23,.17,.16,1.975,1.99]
        front=[(x,2.182,z) for x,z in zip(xs,zs)];back=[(x,2.13,z) for x,z in zip(xs,zs)]
        # CCW in X/Z faces -Y, reverse for the front (+Y).
        tex=[uv(1,(x-min(xs))/(max(xs)-min(xs)),(z-.14)/1.88) for x,z in zip(xs,zs)]
        g.face(list(reversed(front)),list(reversed(tex)));g.face(back,tex)
        for i in range(len(front)):
            j=(i+1)%len(front);g.plain([front[i],front[j],back[j],back[i]],1)
        xa,xb=min(xs)+.025,max(xs)-.025
        for z in [.48,1.70]:g.beam((xa,2.221,z),(xb,2.221,z-.025*side),.10,.055,0)
        g.beam((xa,2.224,.52),(xb,2.224,1.66),.10,.050,0)
        # Thin blackened strap hinges; painted iron and rust, no tiny cylinders.
        for z in [.49,1.7]:
            outer=-.78 if side<0 else .78;inner=outer+.23 if side<0 else outer-.23
            ps=[(outer,2.252,z-.026),(inner,2.252,z-.026),(inner,2.252,z+.026),(outer,2.252,z+.026)]
            if side<0:ps.reverse()
            g.plain(ps,q=1)
    g.box((-.14,2.235,.98),(.17,2.275,1.035),q=1)
    g.beam((-.91,2.17,2.04),(.91,2.17,2.04),.13,.12,0)
    g.box((-.9,2.08,.10),(.9,2.24,.17),0)

def roof(g):
    ys=[-2.28,-1.14,0,1.14,2.28]
    ridge=[3.05,3.015,2.99,3.01,3.03]
    for side in [-1,1]:
        eaves=[2.18,2.15,2.13,2.145,2.16] if side<0 else [2.19,2.18,2.17,2.16,2.15]
        top0=[Vector((0,y,z)) for y,z in zip(ys,ridge)]
        top1=[Vector((side*1.78,y,z)) for y,z in zip(ys,eaves)]
        bot0=[v-Vector((0,0,.065)) for v in top0];bot1=[v-Vector((0,0,.065)) for v in top1]
        for i in range(4):
            ps=[top0[i],top1[i],top1[i+1],top0[i+1]];ts=[uv(2,0,1),uv(2,0,0),uv(2,1,0),uv(2,1,1)]
            if side<0:ps.reverse();ts.reverse()
            g.face(ps,ts)
            ps=[bot0[i],bot0[i+1],bot1[i+1],bot1[i]]
            if side<0:ps.reverse()
            g.plain(ps,2)
            for a,b in [(top1,bot1),(bot0,top0)]:
                ps=[a[i],b[i],b[i+1],a[i+1]]
                if side<0:ps.reverse()
                g.plain(ps,2)
        for idx in [0,4]:
            ps=[top0[idx],bot0[idx],bot1[idx],top1[idx]]
            if (idx==4)==(side>0):ps.reverse()
            g.plain(ps,2)
        for i in [0,4]:g.beam((0,ys[i],ridge[i]-.025),(side*1.79,ys[i],eaves[i]-.025),.105,.08,0)

def collider():
    g=Mesh();profile=[(-1.6,0),(1.6,0),(1.6,2.2),(0,3.03),(-1.6,2.2)]
    a=[(x,-2.1,z) for x,z in profile];b=[(x,2.1,z) for x,z in profile]
    g.plain(a);g.plain(list(reversed(b)))
    for i in range(5):j=(i+1)%5;g.plain([a[i],b[i],b[j],a[j]])
    return g.object('OldTimberBarn_Collider')
def export(ob,path):
    bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='STRIP');ob.select_set(False)
def hide(ob,name):
    col=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(col)
    for old in list(ob.users_collection):old.objects.unlink(ob)
    col.objects.link(ob);ob.hide_set(True);ob.hide_render=True

def main():
    for d in ['Textures','FBX','Collision','Source~/Previews']:(ROOT/d).mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system='METRIC';bpy.context.scene.unit_settings.scale_length=1
    mat=texture();g=Mesh();body(g);doors(g);roof(g)
    barn=g.object('Barn_Timber_Small',mat);col=collider()
    for ob in [barn,col]:
        bad=[(p.index,[tuple(ob.data.vertices[i].co) for i in p.vertices]) for p in ob.data.polygons if p.area<=1e-10]
        assert not bad,(ob.name,'degenerate faces',bad)
    assert len(barn.data.polygons)<500
    export(barn,ROOT/'FBX/Barn_Timber_Small.fbx');export(col,ROOT/'Collision/OldTimberBarn_Collider.fbx')
    hide(barn,'EXPORT_BARN');hide(col,'COLLISION_ONLY')
    entry={'name':barn.name,'texture':'Barn_Atlas','texture_size':64,'triangles':len(barn.data.polygons),'collision_triangles':len(col.data.polygons),'dimensions_blender_xyz':[round(v,5) for v in barn.dimensions]}
    (ROOT/'BarnCatalogue.json').write_text(json.dumps({'front':'Unity +Z','pivot':'ground centre','items':[entry]},indent=2)+'\n')
    stage(barn);print('OLD_BARN_BUILD_COMPLETE',json.dumps(entry),flush=True)
def stage(barn):
    scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
    scene.world.use_nodes=True;bg=scene.world.node_tree.nodes['Background'];bg.inputs[0].default_value=(.52,.56,.59,1);bg.inputs[1].default_value=.85
    scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.view_settings.exposure=.55
    scene.render.resolution_x=1400;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
    preview=bpy.data.collections.new('PREVIEW_ONLY');scene.collection.children.link(preview)
    def move(o):
        for c in list(o.users_collection):c.objects.unlink(o)
        preview.objects.link(o)
    ob=bpy.data.objects.new('Preview_Barn',barn.data);preview.objects.link(ob)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.015));ground=bpy.context.object;move(ground)
    mat=bpy.data.materials.new('Preview ground');mat.use_nodes=True;p=mat.node_tree.nodes['Principled BSDF'];p.inputs['Base Color'].default_value=(.13,.155,.115,1);p.inputs['Roughness'].default_value=1;ground.data.materials.append(mat)
    bpy.ops.object.light_add(type='AREA',location=(-4,5,8));light=bpy.context.object;move(light);light.data.energy=650;light.data.size=8
    bpy.ops.object.camera_add(location=(-7,9,5.0));cam=bpy.context.object;move(cam);scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=7.4
    def aim():cam.rotation_euler=(Vector((0,0,1.25))-cam.location).to_track_quat('-Z','Y').to_euler()
    aim();bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'OldTimberBarn.blend'))
    if '--render' not in sys.argv:return
    for name,loc,scale in [('FrontThreeQuarter',(-7,9,5),7.4),('RearThreeQuarter',(7,-9,4.6),7.4),('Front',(0,10,3.0),5.0)]:
        cam.location=loc;cam.data.ortho_scale=scale;aim();scene.render.filepath=str(SRC/'Previews'/(name+'.png'));bpy.ops.render.render(write_still=True)
if __name__=='__main__':main()
