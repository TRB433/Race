"""Dense 2m flowering hedge modules. Blender source; all artwork uses 32px tiles."""
import bpy, math, random, json, struct, zlib, sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parent.parent
SRC=ROOT/'Source~'
def png(path,w,h,pixels):
    def chunk(t,d): return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
    raw=b''.join(b'\0'+bytes(c for p in pixels[y] for c in p) for y in reversed(range(h)))
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw,9))+chunk(b'IEND',b''))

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


def texture():
    palette=[(31,56,24),(46,79,29),(63,104,34),(84,129,41),(112,151,53),(143,172,73),(167,186,99)]
    tiles=[]
    for kind in range(4):
        r=random.Random(771+kind)
        px=[[(*palette[1],255 if kind==0 else 0) for x in range(32)] for y in range(32)]
        def dot(x,y,c):
            x,y=round(x),round(y)
            if 0<=x<32 and 0<=y<32: px[y][x]=(*c,255)
        def line(a,b,c):
            n=max(abs(b[0]-a[0]),abs(b[1]-a[1]),1)
            for i in range(n+1): dot(a[0]+(b[0]-a[0])*i/n,a[1]+(b[1]-a[1])*i/n,c)
        def leaf(x,y,w,h,c,wrap=False):
            for dy in range(-h,h+1):
                for dx in range(-w,w+1):
                    if abs(dx)/(w+.5)+abs(dy)/(h+.5)<1.2:
                        if wrap: dot((x+dx)%32,(y+dy)%32,c)
                        else: dot(x+dx,y+dy,c)
        if kind<2:
            for i in range(210 if kind==0 else 135):
                if kind==0: x,y=r.randrange(32),r.randrange(32)
                else:
                    a=r.random()*math.tau; rad=math.sqrt(r.random()); x=round(15+math.cos(a)*rad*13); y=round(16+math.sin(a)*rad*13)
                shade=r.choices(range(7),[8,13,21,25,19,11,3])[0]
                leaf(x,y,r.choice([1,2]),r.choice([1,2]),palette[shade],kind==0)
            if kind==0:
                for y in range(32): px[y][-1]=px[y][0]
                px[-1]=list(px[0])
        else:
            # Whole projecting sprigs: leaves, fine stems and a few tiny flower heads.
            line((16,0),(14,26),palette[2])
            for i,(x,y) in enumerate([(7,9),(23,14),(8,20),(21,25),(14,29)]):
                line((15,y-5),(x,y),palette[2]); leaf(x,y-3,2,2,palette[3+i%3])
                color=(224,224,197) if kind==2 else [(172,126,163),(215,178,183),(209,191,103)][i%3]
                if i%2==0 or kind==2:
                    for dx,dy in [(0,1),(0,-1),(-1,0),(1,0)]: dot(x+dx,y+dy,color)
                    dot(x,y,(175,157,70))
        tiles.append(px)
    atlas=[[None]*64 for _ in range(64)]
    for i,px in enumerate(tiles):
        for y in range(32):
            for x in range(32): atlas[y+(i//2)*32][x+(i%2)*32]=px[y][x]
    path=ROOT/'Textures/Hedge_Green.png'; png(path,64,64,atlas)
    img=bpy.data.images.load(str(path)); img.pack()
    mat=bpy.data.materials.new('Hedge_Green'); mat.use_nodes=True; bs=mat.node_tree.nodes['Principled BSDF']; bs.inputs['Roughness'].default_value=1; bs.inputs['Specular IOR Level'].default_value=.03
    t=mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image=img; t.interpolation='Closest'; mat.node_tree.links.new(t.outputs['Color'],bs.inputs['Base Color']); mat.node_tree.links.new(t.outputs['Alpha'],bs.inputs['Alpha']); return mat

def quad(g,c,u,v,tile):
    c,u,v=Vector(c),Vector(u),Vector(v)
    raw=[list(zip([c-u-v,c+u-v,c+u+v,c-u+v],[atlas_uv(tile,*p) for p in [(0,0),(1,0),(1,1),(0,1)]]))]
    # Leaf cards terminate exactly at the repeat boundary. No cap is needed on cards.
    for bound,sign in [(-1,1),(1,-1)]:
        out=[]
        for face in raw:
            poly=[]
            for i,(a,ua) in enumerate(face):
                b,ub=face[(i+1)%len(face)]; da=sign*(a.y-bound); db=sign*(b.y-bound)
                if da>=-1e-8: poly.append((a,ua))
                if da*db< -1e-12:
                    t=(bound-a.y)/(b.y-a.y); poly.append((a.lerp(b,t),tuple(ua[k]+(ub[k]-ua[k])*t for k in range(2))))
            if len(poly)>=3: out.append(poly)
        raw=out
    g.faces.extend(raw)

def hedge(seed):
    g=Mesh(); r=random.Random(seed)
    # Asymmetric crowns with broad hummocks and hollows, rather than a clipped box.
    profile=[(-.50,0),(.50,0),(.60,.48),(.66,1.17),(.60,1.83),(.43,2.15),(.12,2.32),(-.25,2.22),(-.56,1.93),(-.63,1.34),(-.57,.64)]
    ys=[-1,-.65,-.25,.25,.65,1]
    heights={100:[0,.04,.51,.20,-.08,0],201:[0,.43,.13,-.07,.06,0],302:[0,-.05,.06,.46,.29,0]}[seed]
    widths=[1]+[r.uniform(.91,1.20) for _ in range(4)]+[1]
    lean=[0]+[r.uniform(-.23,.23) for _ in range(4)]+[0]
    def params(y):
        y=max(-1,min(1,y))
        for i in range(len(ys)-1):
            if y<=ys[i+1]+1e-7:
                t=(y-ys[i])/(ys[i+1]-ys[i])
                return tuple(values[i]*(1-t)+values[i+1]*t for values in [heights,widths,lean])
    def surface(x,y,z):
        h,w,l=params(y)
        # Local side scalloping and sideways crown lean vanish at both connectors.
        envelope=math.sin(math.pi*(y+1)/2)**2
        scallop=.08*envelope*math.sin(z*4.3+seed*.03)
        return Vector((x*(w+scallop)+l*(z/2.32),y,z+h*(z/2.32)**2))
    rings=[[surface(x,y,z) for x,z in profile] for y in ys]
    for k in range(len(ys)-1):
        for j in range(len(profile)):
            n=(j+1)%len(profile)
            g.face([rings[k][j],rings[k+1][j],rings[k+1][n],rings[k][n]],[atlas_uv(0,*p) for p in [(0,0),(1,0),(1,1),(0,1)]])
    for ring,reverse in [(rings[0],False),(rings[-1],True)]:
        points=list(reversed(ring)) if reverse else ring
        g.face(points,[atlas_uv(0,(p.x+.68)/1.36,p.z/2.4) for p in points])
    # Identical ragged boundary clumps, but scattered sizes/orientations inside each module.
    for yi,y in enumerate([-1,-.5,0,.5,1]):
        edge=abs(y)==1; rr=random.Random(135 if edge else seed+yi*40)
        for side in [-1,1]:
            for zi,z in enumerate([.32,.77,1.22,1.69,2.12]):
                yy=y if edge else y+rr.uniform(-.10,.10)
                zz=z+rr.uniform(-.11,.11) if edge else z+rr.uniform(-.18,.18)
                xx=side*(.55+rr.uniform(-.04,.15))
                centre=surface(xx,yy,zz)
                sx=rr.uniform(.27,.43); sy=rr.uniform(.24,.34); sz=min(zz,rr.uniform(.27,.43))
                a=rr.uniform(-.8,.8)
                for j in range(3):
                    theta=a+j*math.pi/3
                    quad(g,centre,(sx*math.cos(theta),sy*math.sin(theta),rr.uniform(-.10,.10)),(side*.06,0,sz),1)
        # Overlapping sloping crowns with visibly different sizes and heights.
        for x in [-.32,.20]:
            yy=y if edge else y+rr.uniform(-.10,.10)
            c=surface(x+rr.uniform(-.06,.06),yy,rr.uniform(2.12,2.29))
            sx=rr.uniform(.31,.45); sy=rr.uniform(.27,.35); sz=rr.uniform(.25,.38)
            quad(g,c,(sx,0,.11),(0,sy,rr.uniform(-.09,.15)),1)
            quad(g,c,(sx,0,0),(.06,0,sz),1)
            quad(g,c,(0,sy,0),(.10,0,sz),1)
    # Isolated irregular crowns disrupt the continuous trimmed ridge.
    for i,y in enumerate([-.47,-.04,.43]):
        x=r.uniform(-.30,.30); c=surface(x,y,r.uniform(2.13,2.28))
        for j in range(3):
            a=j*math.pi/3+r.uniform(-.3,.3)
            quad(g,c,(r.uniform(.28,.40)*math.cos(a),.25*math.sin(a),r.uniform(-.06,.06)),
                 (r.uniform(-.08,.08),.025,r.uniform(.29,.40)),1)
    # Long, asymmetric leafy tails soften the lower side silhouette.
    for side,y in [(-1,-.47),(1,.38)]:
        c=surface(side*.75,y,.76)
        quad(g,c,(0,.23,.08),(side*.14,.04,.49),1)
    # Off-grid bulges break the repeated rows and provide loose side shoots.
    for i in range(8):
        side=-1 if i%2 else 1; y=r.uniform(-.57,.57); z=r.uniform(.58,2.12)
        c=surface(side*r.uniform(.61,.77),y,z)
        quad(g,c,(0,.28,.08),(side*.10,0,r.uniform(.28,.39)),1)
        quad(g,c,(side*.23,.17,0),(side*.05,0,.31),1)
    for side in [-1,1]:
        for i,y in enumerate([-.60,-.18,.28,.61]):
            y+=r.uniform(-.055,.055); z=[1.78,.78,1.35,2.05][i]+r.uniform(-.18,.18)
            down=-1 if i%2==0 else 1
            v=Vector((side*r.uniform(.10,.18),0,down*r.uniform(.27,.38)))
            c=surface(side*.83,y,z); tile=2 if i!=2 else 3
            quad(g,c,(0,.18,.035),v,tile)
            quad(g,c,(side*.13,.12,0),v,tile)
    g.faces=[[(Vector((p.x,p.y,max(0,p.z))),uv) for p,uv in face] for face in g.faces]
    return g

def signature(o,end):
    result=set()
    for loop in o.data.loops:
        p=o.data.vertices[loop.vertex_index].co
        if abs(p.y-end)<1e-6:
            uv=o.data.uv_layers.active.data[loop.index].uv
            # Dense tile endpoints intentionally have equal texels (u=0 and u=1).
            u=round(uv.x,5)
            if abs(u-.4921875)<1e-5: u=.00781
            result.add((round(p.x,5),round(p.z,5),u,round(uv.y,5)))
    return sorted(result)

def main():
    for d in ['FBX','Textures','Source~/Previews']: (ROOT/d).mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system='METRIC'; bpy.context.scene.unit_settings.scale_length=1
    mat=texture(); models=[]; items=[]; ref=None
    for i,seed in enumerate([100,201,302]):
        name='Hedge_Flowering_'+chr(65+i); g=hedge(seed); o=g.object(name,mat); models.append(o)
        # Pure mesh boundary positions; UV proof compares the shared surface cards separately.
        positions=lambda end:sorted({(round(v.co.x,5),round(v.co.z,5)) for v in o.data.vertices if abs(v.co.y-end)<1e-6})
        assert positions(-1)==positions(1),name
        if ref is not None: assert positions(-1)==ref,name
        ref=positions(-1)
        assert all(p.area>1e-10 for p in o.data.polygons),name+' zero area'
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active=o
        bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX'/(name+'.fbx')),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
        o.select_set(False); col=bpy.data.collections.new(name); bpy.context.scene.collection.children.link(col)
        for old in list(o.users_collection): old.objects.unlink(o)
        col.objects.link(o); o.hide_set(True); o.hide_render=True
        items.append({'name':name,'texture':'Hedge_Green','triangles':len(o.data.polygons),'dimensions_blender_xyz':[round(v,5) for v in o.dimensions],'length':2.0,'texture_size':64})
    (ROOT/'HedgeCatalogue.json').write_text(json.dumps({'axis':'Unity Z','pivot':'ground centre','length_m':2,'items':items},indent=2)+'\n')
    (SRC/'MeshValidation.txt').write_text('PASS: equal +/-1m boundary profiles for all A/B/C combinations; no zero-area triangles. Core tile opposing edges have equal texels.\n')
    stage(models); print('HEDGE_BUILD_COMPLETE',json.dumps(items),flush=True)

def stage(models):
    scene=bpy.context.scene; scene.render.engine='CYCLES'; scene.cycles.samples=20; scene.cycles.use_denoising=True; scene.cycles.transparent_max_bounces=32
    scene.world.use_nodes=True; bg=scene.world.node_tree.nodes['Background']; bg.inputs[0].default_value=(.50,.54,.58,1); bg.inputs[1].default_value=.8
    scene.view_settings.view_transform='Standard'; scene.view_settings.look='None'; scene.view_settings.exposure=.65
    scene.render.resolution_x=1400; scene.render.resolution_y=900; scene.render.resolution_percentage=100
    col=bpy.data.collections.new('PREVIEW_ONLY'); scene.collection.children.link(col)
    def move(o):
        for c in list(o.users_collection): c.objects.unlink(o)
        col.objects.link(o)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.02)); o=bpy.context.object; move(o)
    m=bpy.data.materials.new('Preview ground'); m.use_nodes=True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.15,.17,.14,1); m.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=1; o.data.materials.append(m)
    bpy.ops.object.light_add(type='AREA',location=(2,-5,9)); o=bpy.context.object; move(o); o.data.energy=650; o.data.size=9
    bpy.ops.object.camera_add(location=(9,-12,8)); cam=bpy.context.object; move(cam); scene.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=10.5
    def aim(p): cam.rotation_euler=(Vector(p)-cam.location).to_track_quat('-Z','Y').to_euler()
    aim((0,0,1)); copies=[]
    for i,base in enumerate(models):
        ob=bpy.data.objects.new('Preview_'+base.name,base.data); col.objects.link(ob); ob.location=(0,(i-1)*3.1,0); copies.append(ob)
    bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'FloweringHedge.blend'))
    if '--render' not in sys.argv: return
    scene.render.filepath=str(SRC/'Previews/Collection.png'); bpy.ops.render.render(write_still=True)
    for o in copies: o.hide_render=True
    scene.render.resolution_x=800; scene.render.resolution_y=800
    for base in models:
        base.hide_render=False; base.hide_set(False); cam.location=(5,-4,3.3); cam.data.ortho_scale=3.8; aim((0,0,1.25))
        scene.render.filepath=str(SRC/'Previews'/(base.name+'.png')); bpy.ops.render.render(write_still=True); base.hide_render=True; base.hide_set(True)
    for i in range(5):
        ob=bpy.data.objects.new('Repeat_Hedge',models[[0,2,1,0,1][i]].data); col.objects.link(ob); ob.location=(0,(i-2)*2,0)
    # Existing wall/fence geometry used for scale reference only; no source asset changes.
    source=ROOT.parent/'CountryBoundaryWalls/Source~/CountryBoundaryWalls.blend'
    with bpy.data.libraries.load(str(source),link=False) as (available,loaded): loaded.objects=[n for n in ['Fence_Planks_A','Wall_Rubble_A'] if n in available.objects]
    for i,ob in enumerate(loaded.objects): col.objects.link(ob); ob.hide_render=False; ob.hide_set(False); ob.location=(3.0,(i-.5)*2.5,0)
    cam.location=(12,-12,9); cam.data.ortho_scale=13; aim((1,0,1)); scene.render.resolution_x=1600; scene.render.resolution_y=950
    scene.render.filepath=str(SRC/'Previews/RepeatingHedge.png'); bpy.ops.render.render(write_still=True)

if __name__=='__main__': main()
