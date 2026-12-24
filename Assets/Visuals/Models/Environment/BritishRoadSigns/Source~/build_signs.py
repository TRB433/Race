"""Build the UK-style roadside sign pack with Blender. Run build_textures.py first."""
import bpy, math, random, json, sys
from pathlib import Path
from mathutils import Vector, Matrix
ROOT=Path(__file__).resolve().parent.parent
SRC=ROOT/'Source~'
SPECS=[(f'Sign_{kind}_{side}',kind,side) for kind in ['Slight','Hard','Hairpin'] for side in ['Left','Right']]
SPECS += [('Sign_NationalSpeedLimit','National','')]+[(f'Sign_Speed_{n}','Speed',str(n)) for n in [30,40,50,60]]
TRI=[(30.5,5.7),(32,5),(33.5,5.7),(60,52),(61,54),(59,55),(5,55),(3,54),(4,52)]
def uv(tile,x,y): return ((tile%4*64+x)/256,1-(tile//4*64+y)/256)
class Mesh:
    def __init__(self):self.v=[];self.faces=[];self.tex=[]
    def face(self,points,coords):
        k=len(self.v);self.v.extend(tuple(p) for p in points);self.faces.append(list(range(k,k+len(points))));self.tex.append(coords)
    def plain(self,points,tile):
        coords=[(5,5),(59,5),(59,59),(5,59)]
        self.face(points,[uv(tile,*coords[i%4]) for i in range(len(points))])
    def box(self,lo,hi,tile,transform=lambda p:p):
        x,y,z=lo;X,Y,Z=hi
        v=[(x,y,z),(X,y,z),(X,Y,z),(x,Y,z),(x,y,Z),(X,y,Z),(X,Y,Z),(x,Y,Z)]
        for ids in [(3,2,1,0),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)]:self.plain([transform(Vector(v[i])) for i in ids],tile)
    def object(self,name,material):
        me=bpy.data.meshes.new(name);me.from_pydata(self.v,[],self.faces);me.update();layer=me.uv_layers.new(name='UVMap')
        for face,coords in zip(me.polygons,self.tex):
            for l,t in zip(face.loop_indices,coords):layer.data[l].uv=t
        ob=bpy.data.objects.new(name,me);bpy.context.collection.objects.link(ob);me.materials.append(material)
        ob.select_set(True);bpy.context.view_layer.objects.active=ob
        mod=ob.modifiers.new('Triangulated export','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name);ob.select_set(False)
        return ob

def build(index,name,kind,side,mat):
    r=random.Random(500+index);g=Mesh();lean=r.uniform(-.014,.014);depthlean=r.uniform(-.006,.006)
    centre=1.95 if index<6 else 1.97
    rotation=Matrix.Rotation(math.radians(r.uniform(-2,2)),3,'Y')
    def warp(p):return Vector((p.x+lean*p.z,p.y+depthlean*p.z,p.z))
    def plate(p):return warp(rotation@(p-Vector((0,0,centre)))+Vector((0,0,centre)))
    polygon=TRI if index<6 else [(32+30*math.cos(a*math.tau/24),32+30*math.sin(a*math.tau/24)) for a in range(24)]
    unit=.9/58 if index<6 else .7/60
    front=[plate(Vector(((x-32)*unit,-.070,centre+(32-y)*unit))) for x,y in polygon]
    back=[plate(Vector(((x-32)*unit,-.052,centre+(32-y)*unit))) for x,y in polygon]
    # Input pixels are clockwise in screen coordinates. Reverse for outward -Y face.
    g.face(list(reversed(front)),[uv(index,x,y) for x,y in reversed(polygon)])
    g.face(back,[uv(11,x,y) for x,y in polygon])
    for j in range(len(polygon)):
        k=(j+1)%len(polygon);g.plain([front[j],front[k],back[k],back[j]],11)
    # Eight-sided steel tube with a subtly bent, textured shaft and weathered foot.
    rings=[]
    for z in [0,.13,1.15,2.16]:
        rings.append([warp(Vector((.033*math.cos(a*math.tau/8),.033*math.sin(a*math.tau/8),z))) for a in range(8)])
    g.plain(list(reversed(rings[0])),13);g.plain(rings[-1],12)
    for band in range(len(rings)-1):
        for a in range(8):
            b=(a+1)%8;tile=13 if band==0 else 12
            g.face([rings[band][a],rings[band][b],rings[band+1][b],rings[band+1][a]],
                   [uv(tile,4+a*7,59),uv(tile,4+(a+1)*7,59),uv(tile,4+(a+1)*7,5),uv(tile,4+a*7,5)])
    # Rear mounting channels; physical separation makes rear views believable.
    for z in [centre-.20,centre+.17]:g.box((-.085,-.052,z-.020),(.085,.045,z+.020),11,plate)
    # Small mounting bolt heads on the clear margins, away from arrows and digits.
    positions=[centre-.31,centre+.32] if index<6 else [centre-.28,centre+.28]
    for z in positions:
        vs=[]
        for y in [-.075,-.070]:vs.append([plate(Vector((.007*math.cos(a*math.tau/6),y,z+.007*math.sin(a*math.tau/6)))) for a in range(6)])
        g.plain(vs[0],14);g.plain(list(reversed(vs[1])),14)
        for a in range(6):b=(a+1)%6;g.plain([vs[0][a],vs[1][a],vs[1][b],vs[0][b]],14)
    ob=g.object(name,mat)
    # Bake a half-turn so the imported printed face points along Unity +Z.
    ob.data.transform(Matrix.Rotation(math.pi,4,'Z'));ob.data.update()
    assert all(p.area>1e-10 for p in ob.data.polygons), name+' degenerate face'
    # Front artwork faces +Y in Blender, exported to +Z in Unity.
    face_uv=ob.data.uv_layers.active.data
    front_normals=[]
    for p in ob.data.polygons:
        u=sum(face_uv[l].uv.x for l in p.loop_indices)/3;v=sum(face_uv[l].uv.y for l in p.loop_indices)/3
        if int(u*4)==index%4 and int((1-v)*4)==index//4:front_normals.append(p.normal.y)
    assert front_normals and min(front_normals)>.99, name+' reversed front'
    return ob

def main():
    for d in ['FBX','Source~/Previews']:(ROOT/d).mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system='METRIC';bpy.context.scene.unit_settings.scale_length=1
    image=bpy.data.images.load(str(ROOT/'Textures/Signs_Atlas.png'));image.pack()
    mat=bpy.data.materials.new('Signs_Atlas');mat.use_nodes=True
    bs=mat.node_tree.nodes['Principled BSDF'];bs.inputs['Roughness'].default_value=.88;bs.inputs['Specular IOR Level'].default_value=.1
    tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=image;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
    models=[];entries=[]
    for i,(name,kind,side) in enumerate(SPECS):
        ob=build(i,name,kind,side,mat);models.append(ob)
        bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
        bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX'/(name+'.fbx')),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
        ob.select_set(False);collection=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(collection)
        for old in list(ob.users_collection):old.objects.unlink(ob)
        collection.objects.link(ob);ob.hide_set(True);ob.hide_render=True
        entries.append({'name':name,'kind':kind,'direction_or_limit':side,'texture':'Signs_Atlas','texture_size':256,'face_tile':i,'triangles':len(ob.data.polygons),'dimensions_blender_xyz':[round(v,5) for v in ob.dimensions]})
    (ROOT/'SignCatalogue.json').write_text(json.dumps({'front':'Unity +Z','pivot':'ground centre of post','face_resolution':64,'items':entries},indent=2)+'\n')
    (SRC/'MeshValidation.txt').write_text('\n'.join(e['name']+': '+str(e['triangles'])+' triangles; no degenerate faces; outward front normal; ground pivot.' for e in entries)+'\n')
    stage(models);print('ROAD_SIGNS_BUILD_COMPLETE',json.dumps(entries),flush=True)

def stage(models):
    scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
    scene.world.use_nodes=True;bg=scene.world.node_tree.nodes['Background'];bg.inputs[0].default_value=(.53,.57,.62,1);bg.inputs[1].default_value=.8
    scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.view_settings.exposure=0
    scene.render.resolution_x=1800;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
    col=bpy.data.collections.new('PREVIEW_ONLY');scene.collection.children.link(col)
    def move(o):
        for c in list(o.users_collection):c.objects.unlink(o)
        col.objects.link(o)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.015));ground=bpy.context.object;move(ground)
    material=bpy.data.materials.new('Preview verge');material.diffuse_color=(.12,.15,.115,1);ground.data.materials.append(material)
    bpy.ops.object.light_add(type='AREA',location=(-3,-5,8));light=bpy.context.object;move(light);light.data.energy=750;light.data.size=9
    bpy.ops.object.camera_add(location=(-4,15,7));cam=bpy.context.object;move(cam);scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=10.5
    def aim(p):cam.rotation_euler=(Vector(p)-cam.location).to_track_quat('-Z','Y').to_euler()
    copies=[]
    for i,base in enumerate(models):
        o=bpy.data.objects.new('Preview_'+base.name,base.data);col.objects.link(o)
        o.location=(-((i if i<6 else i-6)*1.3-(3.25 if i<6 else 2.6)),0 if i<6 else 3.4,0);copies.append(o)
    aim((0,1.5,1.0));bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'BritishRoadSigns.blend'))
    if '--render' not in sys.argv:return
    scene.render.filepath=str(SRC/'Previews/Collection.png');bpy.ops.render.render(write_still=True)
    for ob in copies:ob.hide_render=True
    scene.render.resolution_x=1800;scene.render.resolution_y=820
    # Separate rows let players assess all signs without occlusion.
    for name,selected in [('TurnWarnings',models[:6]),('SpeedLimits',models[6:])]:
        temp=[]
        for i,base in enumerate(selected):
            o=bpy.data.objects.new('Row_'+base.name,base.data);col.objects.link(o);o.location=(-(i-(len(selected)-1)/2)*1.32,0,0);temp.append(o)
        cam.location=(-.4,14,4.5);cam.data.ortho_scale=8.8;aim((0,0,1.25))
        scene.render.filepath=str(SRC/'Previews'/(name+'.png'));bpy.ops.render.render(write_still=True)
        for o in temp:o.hide_render=True
    # Front and rear detail uses the very same game mesh.
    scene.render.resolution_x=1000;scene.render.resolution_y=850
    for i,angle in [(2,0),(7,math.pi)]:
        o=bpy.data.objects.new('Detail_'+str(i),models[i].data);col.objects.link(o);o.location=(.65 if angle==0 else -.65,0,0);o.rotation_euler.z=angle
    cam.location=(-2,9,3.5);cam.data.ortho_scale=3.5;aim((0,0,1.2))
    scene.render.filepath=str(SRC/'Previews/FrontAndBack.png');bpy.ops.render.render(write_still=True)
if __name__=='__main__':main()
