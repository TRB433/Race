"""Original low-poly static field tractor, Blender source and Unity FBX."""
import bpy, math, random, json, struct, zlib, sys
from pathlib import Path
from mathutils import Vector
ROOT=Path(__file__).resolve().parent.parent
for d in ['FBX','Textures','Source~/Previews']: (ROOT/d).mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
scene=bpy.context.scene; scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
# Four pixel-painted tiles: sun-faded red, dirty rubber, aged grey metal, dark grille.
r=random.Random(67); bases=[(108,46,35),(30,31,25),(104,104,85),(29,34,29)]
pixels=[]
for y in range(32):
    row=[]
    for x in range(32):
        t=x//16+2*(y//16);b=bases[t];n=r.choice([-10,-5,0,0,3,7])
        if t==0 and r.random()<.13:b=(70,52,32)
        if t==1 and (x+y*2)%9<2:b=(47,45,32)
        if t==3 and x%4==1:b=(83,83,65)
        row.extend([max(0,min(255,c+n)) for c in b]+[255])
    pixels.append(bytes(row))
def chunk(t,d):return struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d)&0xffffffff)
raw=b''.join(b'\0'+row for row in reversed(pixels))
(ROOT/'Textures/Tractor_Atlas.png').write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',32,32,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(raw))+chunk(b'IEND',b''))
mat=bpy.data.materials.new('Tractor_Atlas');mat.use_nodes=True
bs=mat.node_tree.nodes.get('Principled BSDF');bs.inputs['Roughness'].default_value=1
im=bpy.data.images.load(str(ROOT/'Textures/Tractor_Atlas.png'));im.pack()
tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=im;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
parts=[]
def finish(o,name,t):
    o.name=name;o.data.materials.clear();o.data.materials.append(mat)
    uv=o.data.uv_layers.active or o.data.uv_layers.new()
    coords=[(.5,.5),(15.5,.5),(15.5,15.5),(.5,15.5)]
    for p in o.data.polygons:
        p.use_smooth=False
        for i,li in enumerate(p.loop_indices):
            u,v=coords[i%4];uv.data[li].uv=((t%2*16+u)/32,(t//2*16+v)/32)
    parts.append(o);return o

def box(name,loc,size,t=0):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc);o=bpy.context.object;o.dimensions=size;bpy.ops.object.transform_apply(location=False,rotation=False,scale=True);return finish(o,name,t)
def cyl(name,loc,radius,depth,t=2,axis='Z',n=8):
    bpy.ops.mesh.primitive_cylinder_add(vertices=n,radius=radius,depth=depth,location=loc,rotation=(0,math.pi/2,0) if axis=='X' else (0,0,0));return finish(bpy.context.object,name,t)
def beam(name,a,b,radius,t=2,n=6):
    a,b=Vector(a),Vector(b);o=cyl(name,(a+b)/2,radius,(b-a).length,t,n=n);o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler();return o

def tire(name,x,y,r,w,n):
    vs=[];fs=[]
    for xx,rr in [(-w/2,.58*r),(-w*.48,.88*r),(-w*.32,r),(w*.32,r),(w*.48,.88*r),(w/2,.58*r)]:
        for i in range(n):
            a=2*math.pi*i/n;vs.append((x+xx,y+math.sin(a)*rr,r+math.cos(a)*rr))
    for j in range(5):
        for i in range(n):fs.append((j*n+i,j*n+(i+1)%n,(j+1)*n+(i+1)%n,(j+1)*n+i))
    me=bpy.data.meshes.new(name);me.from_pydata(vs,[],fs);me.update();o=bpy.data.objects.new(name,me);scene.collection.objects.link(o);finish(o,name,1)
    # Closed central hub conceals the tyre opening, large simple red hub caps.
    cyl(name+'_hub',(x,y,r),r*.59,w*.98,2,'X',n)
    for s in [-1,1]:cyl(name+'_cap',(x+s*w*.51,y,r),r*.31,.035,0,'X',8)

# Vintage open-seat tractor. Forward is Blender +Y / Unity +Z.
box('Chassis',(0,-.08,.64),(.59,2.8,.25),2)
box('Engine',(0,.63,1.10),(.77,1.62,.79))
box('Bonnet',(0,.61,1.53),(.85,1.72,.14))
box('Radiator',(0,1.448,1.12),(.65,.025,.59),3)
box('FrontBumper',(0,1.64,.64),(1.13,.21,.17),2)
beam('FrontAxle',(-.84,1.04,.43),(.84,1.04,.43),.075)
beam('RearAxle',(-1,-.91,.8),(1,-.91,.8),.12)
for s in [-1,1]:
    tire('RearTyre',s*.91,-.91,.8,.45,12)
    tire('FrontTyre',s*.76,1.04,.43,.24,10)
    box('RearMudguard',(s*.84,-.91,1.65),(.62,1.49,.09))
    box('MudguardInner',(s*.56,-.91,1.34),(.055,1.25,.58))
    box('Footplate',(s*.48,-.40,.80),(.28,.70,.075),2)
    cyl('Headlamp',(s*.31,1.47,1.41),.085,.065,2,n=8).rotation_euler=(math.pi/2,0,0)
box('SeatStem',(0,-.94,1.06),(.16,.17,.49),2)
box('Seat',(0,-.94,1.32),(.48,.45,.11),1)
back=box('SeatBack',(0,-1.14,1.50),(.48,.08,.32),1);back.rotation_euler.x=-.15
box('Dashboard',(0,-.28,1.32),(.58,.15,.41))
beam('SteeringColumn',(0,-.32,1.23),(0,-.58,1.64),.025)
bpy.ops.mesh.primitive_torus_add(major_segments=10,minor_segments=3,location=(0,-.58,1.64),major_radius=.19,minor_radius=.022,rotation=(.56,0,0));finish(bpy.context.object,'SteeringWheel',1)
beam('SteeringSpoke',(-.17,-.58,1.64),(.17,-.58,1.64),.012,1)
cyl('Exhaust',(-.24,.76,1.96),.045,.79,3,n=6)
cyl('ExhaustMuffler',(-.24,.76,1.76),.075,.30,2,n=6)
box('Towbar',(0,-1.63,.52),(.16,.36,.10),2)
# Join into one draw call; apply scale and triangulate for deterministic export.
bpy.ops.object.select_all(action='DESELECT')
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();tractor=bpy.context.object;tractor.name='Tractor_Old_Field'
scene.cursor.location=(0,0,0);bpy.ops.object.origin_set(type='ORIGIN_CURSOR');bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
mod=tractor.modifiers.new('Triangulate','TRIANGULATE');bpy.ops.object.modifier_apply(modifier=mod.name)
# Recalculate face winding, including custom tyre ring geometry.
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.normals_make_consistent(inside=False);bpy.ops.object.mode_set(mode='OBJECT')
assert all(p.area>1e-9 for p in tractor.data.polygons)
assert len(tractor.data.polygons)<1500
bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX/Tractor_Old_Field.fbx'),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
entry={'name':tractor.name,'triangles':len(tractor.data.polygons),'dimensions_blender_xyz':list(tractor.dimensions)}
(ROOT/'TractorCatalogue.json').write_text(json.dumps(entry,indent=2)+'\n')
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.world.use_nodes=True;bg=scene.world.node_tree.nodes['Background'];bg.inputs[0].default_value=(.53,.56,.61,1);bg.inputs[1].default_value=.8
scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.view_settings.exposure=.5
scene.render.resolution_x=1200;scene.render.resolution_y=900;scene.render.resolution_percentage=100
preview=bpy.data.collections.new('PREVIEW_ONLY');scene.collection.children.link(preview)
def stage(o):
    for c in list(o.users_collection):c.objects.unlink(o)
    preview.objects.link(o)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.012));o=bpy.context.object;stage(o)
g=bpy.data.materials.new('PreviewGround');g.diffuse_color=(.17,.18,.11,1);o.data.materials.append(g)
bpy.ops.object.light_add(type='AREA',location=(-3,4,7));o=bpy.context.object;stage(o);o.data.energy=650;o.data.size=6
bpy.ops.object.camera_add(location=(-5,6,3.7));cam=bpy.context.object;stage(cam);scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=5
cam.rotation_euler=(Vector((0,0,1))-cam.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Source~/OldFieldTractor.blend'))
if '--render' in sys.argv:
    for name,loc in [('FrontThreeQuarter',(-5,6,3.7)),('RearThreeQuarter',(5,-6,3.7))]:
        cam.location=loc;cam.rotation_euler=(Vector((0,0,1))-cam.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(ROOT/'Source~/Previews'/(name+'.png'));bpy.ops.render.render(write_still=True)
print('TRACTOR_BUILD_PASSED',entry,flush=True)
