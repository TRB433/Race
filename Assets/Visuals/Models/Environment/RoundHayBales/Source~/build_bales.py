"""Blender authoring/export script for original PS1-style round hay bales.
blender -b -noaudio -t 4 --python build_bales.py -- --render
"""
import bpy
import math
import random
import struct
import zlib
import json
import sys
from pathlib import Path
from mathutils import Vector

ROOT=Path(__file__).resolve().parent.parent
SOURCE=ROOT/'Source~'
TAU=math.tau


def png(path,w,h,pixels):
    def chunk(kind,data):
        return struct.pack('>I',len(data))+kind+data+struct.pack('>I',zlib.crc32(kind+data)&0xffffffff)
    rows=[b'\0'+bytes(pixels[y*w*4:(y+1)*w*4]) for y in reversed(range(h))]
    path.write_bytes(b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))
        +chunk(b'IDAT',zlib.compress(b''.join(rows),9))+chunk(b'IEND',b''))


def atlas():
    rng=random.Random(4881)
    # Desaturated dried grass, with a second darker, rain-weathered palette.
    palettes=[[(89,77,50),(112,96,61),(137,118,77),(159,139,94),(181,160,112),(195,176,130)],
              [(65,62,48),(86,81,61),(108,99,73),(130,118,87),(149,137,104),(165,153,119)]]
    pixels=[0]*(64*64*4)
    names=['Hay_Side','Hay_RollEnd','Weathered_Side','Weathered_RollEnd']
    for tile in range(4):
        pal=palettes[tile//2]
        data=[[list((*pal[2],255)) for x in range(32)] for y in range(32)]
        if tile%2==0:
            # Circumferential straw fibres: broken horizontal pixels, with two
            # narrow twine lines baked in so distant LODs need no extra geometry.
            for y in range(32):
                x=0
                while x<32:
                    length=rng.randrange(2,8)
                    c=pal[rng.choices(range(6),[7,14,23,29,21,6])[0]]
                    for xx in range(x,min(32,x+length)):
                        data[y][xx]=list((*c,255))
                    x+=length
            for y in [9,23]:
                for x in range(32):
                    data[y][x]=list((*pal[0 if x%7<5 else 1],255))
                    if x%5<3: data[y+1][x]=list((*pal[4],255))
        else:
            # Compressed rolled straw: uneven spirals, a small dark centre and
            # tangential fibre fragments rather than smooth wood-like rings.
            for y in range(32):
                for x in range(32):
                    dx,dy=x-15.2,y-15.7
                    radius=math.hypot(dx,dy)
                    angle=math.atan2(dy,dx)
                    roll=radius*1.52-angle*.44+.20*math.sin(angle*5+radius)
                    fraction=roll%2.4
                    index=1 if fraction<.55 else (3 if fraction<1.55 else 4)
                    if rng.random()<.31: index=max(0,min(5,index+rng.choice([-1,1])))
                    if radius<1.5: index=0
                    data[y][x]=list((*pal[index],255))
        ox,oy=(tile%2)*32,(tile//2)*32
        for y in range(32):
            for x in range(32):
                i=((oy+y)*64+ox+x)*4
                pixels[i:i+4]=data[y][x]
        png(SOURCE/'TextureTiles'/(names[tile]+'.png'),32,32,[c for row in data for p in row for c in p])
    path=ROOT/'Textures/HayBales_Atlas.png'
    png(path,64,64,pixels)
    image=bpy.data.images.load(str(path))
    image.pack()
    return image


def make_material(image):
    material=bpy.data.materials.new('HayBales_HDRP')
    material.use_nodes=True
    p=material.node_tree.nodes.get('Principled BSDF')
    p.inputs['Roughness'].default_value=1
    p.inputs['Specular IOR Level'].default_value=.08
    tex=material.node_tree.nodes.new('ShaderNodeTexImage')
    tex.image=image
    tex.interpolation='Closest'
    material.node_tree.links.new(tex.outputs['Color'],p.inputs['Base Color'])
    return material


def tile_uv(tile,u,v):
    return (((tile%2)*32+.5+31*u)/64,((tile//2)*32+.5+31*v)/64)


class MeshBuilder:
    def __init__(self): self.vertices=[]; self.faces=[]; self.uvs=[]

    def face(self,points,uvs,tile):
        start=len(self.vertices)
        self.vertices.extend(points)
        self.faces.append(tuple(range(start,start+len(points))))
        self.uvs.append([tile_uv(tile,*uv) for uv in uvs])

    def bale(self,radius,width,weathered,lod,offset=(0,0,0),seed=0):
        sides=[12,8,6][lod]
        side_tile=2 if weathered else 0
        end_tile=side_tile+1
        zscale=.91 if weathered else 1
        # An edge sits on the ground; the origin remains at the placement base.
        angles=[TAU*i/sides+math.pi/sides for i in range(sides)]
        def ring(y,scale):
            out=[]
            for a in angles:
                ripple=1+(.028 if weathered else .012)*math.sin(3*a+seed)
                out.append(Vector((math.sin(a)*radius*scale*ripple,y,math.cos(a)*radius*scale*ripple*zscale)))
            return out
        rings=[ring(-width*.5,.92),ring(-width*.5+.065,1),ring(width*.5-.065,1),ring(width*.5,.92)] if lod<2 else [ring(-width*.5,1),ring(width*.5,1)]
        minz=min(v.z for r in rings for v in r)
        translation=Vector(offset)+Vector((0,0,-minz))
        for r in rings:
            for v in r: v+=translation
        # Map four repetitions around the roll, keeping twine continuous.
        for j in range(len(rings)-1):
            v0=(rings[j][0].y-offset[1])/width+.5
            v1=(rings[j+1][0].y-offset[1])/width+.5
            for i in range(sides):
                k=(i+1)%sides
                repeat=4 if sides%4==0 else 3
                u0=(i%(sides//repeat))/(sides//repeat)
                u1=u0+1/(sides//repeat)
                self.face([rings[j][i],rings[j][k],rings[j+1][k],rings[j+1][i]],[(u0,v0),(u1,v0),(u1,v1),(u0,v1)],side_tile)
        for end in [0,-1]:
            center=Vector((offset[0],rings[end][0].y,translation.z))
            rim=rings[end]
            def cap_uv(p):
                return (.5+(p.x-offset[0])/(radius*2.12),.5+(p.z-translation.z)/(radius*zscale*2.12))
            for i in range(sides):
                k=(i+1)%sides
                points=[center,rim[i],rim[k]] if end==0 else [center,rim[k],rim[i]]
                self.face(points,[cap_uv(p) for p in points],end_tile)

    def object(self,name,material):
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(self.vertices,[],self.faces)
        mesh.update()
        uv=mesh.uv_layers.new(name='UVMap')
        for p,coords in zip(mesh.polygons,self.uvs):
            for i,coord in zip(p.loop_indices,coords): uv.data[i].uv=coord
        obj=bpy.data.objects.new(name,mesh)
        bpy.context.collection.objects.link(obj)
        mesh.materials.append(material)
        bpy.context.view_layer.objects.active=obj
        obj.select_set(True)
        mod=obj.modifiers.new('Explicit export triangles','TRIANGULATE')
        bpy.ops.object.modifier_apply(modifier=mod.name)
        # Recalculate outside normals, including the solid cylindrical ends.
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.remove_doubles(threshold=.000001)
        bpy.ops.mesh.normals_make_consistent(inside=False)
        bpy.ops.object.mode_set(mode='OBJECT')
        obj.select_set(False)
        return obj


SPECS=[('HayBale_Round',.75,1.2,False,1),('HayBale_Small',.575,1.0,False,3),
       ('HayBale_Weathered',.8,1.3,True,6),('HayBales_Stack3',.75,1.2,False,1)]


def build():
    for directory in ['FBX','Textures','Source~/TextureTiles','Source~/Previews']:
        (ROOT/directory).mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system='METRIC'
    bpy.context.scene.unit_settings.scale_length=1
    material=make_material(atlas())
    entries=[]
    for name,radius,width,weathered,seed in SPECS:
        objects=[]
        positions=[(0,0,0)] if name!='HayBales_Stack3' else [(-.74,0,0),(.74,.05,0),(0,.02,1.26)]
        for lod in range(3):
            geo=MeshBuilder()
            for i,position in enumerate(positions): geo.bale(radius,width,weathered,lod,position,seed+i)
            obj=geo.object(name+'_LOD'+str(lod),material)
            obj['units']='metres'
            obj['pivot']='ground centre'
            objects.append(obj)
        bpy.ops.object.select_all(action='DESELECT')
        for o in objects: o.select_set(True)
        bpy.context.view_layer.objects.active=objects[0]
        bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX'/(name+'.fbx')),use_selection=True,
            object_types={'MESH'},global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',
            axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',
            add_leaf_bones=False,bake_anim=False,path_mode='STRIP',use_custom_props=True)
        bpy.ops.object.select_all(action='DESELECT')
        collection=bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(collection)
        for o in objects:
            for old in list(o.users_collection): old.objects.unlink(o)
            collection.objects.link(o)
            o.hide_render=o!=objects[0]
            o.hide_set(o!=objects[0])
        entries.append({'name':name,'triangles':[len(o.data.polygons) for o in objects],
            'dimensions_blender_xyz':[round(v,4) for v in objects[0].dimensions],
            'radius':radius,'width':width,'bale_positions':positions})
    (ROOT/'BaleCatalogue.json').write_text(json.dumps({'bales':entries},indent=2)+'\n')
    preview(entries)


def preview(entries):
    scene=bpy.context.scene
    scene.render.engine='CYCLES'
    scene.cycles.samples=32
    scene.cycles.use_denoising=True
    scene.view_settings.view_transform='Standard'
    scene.view_settings.look='None'
    scene.world.use_nodes=True
    bg=scene.world.node_tree.nodes.get('Background')
    bg.inputs[0].default_value=(.48,.52,.56,1)
    bg.inputs[1].default_value=.85
    scene.view_settings.exposure=.7
    scene.render.resolution_x=1200
    scene.render.resolution_y=700
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    stage=bpy.data.collections.new('PREVIEW_ONLY')
    scene.collection.children.link(stage)
    def move(obj):
        for old in list(obj.users_collection): old.objects.unlink(obj)
        stage.objects.link(obj)
    ground=bpy.data.materials.new('Preview ground')
    ground.diffuse_color=(.16,.18,.14,1)
    ground.use_nodes=True
    ground.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.16,.18,.14,1)
    ground.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value=1
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.015))
    plane=bpy.context.object
    plane.data.materials.append(ground)
    move(plane)
    bpy.ops.object.light_add(type='AREA',location=(-3,-4,7))
    lamp=bpy.context.object
    lamp.data.energy=650
    lamp.data.size=6
    move(lamp)
    bpy.ops.object.camera_add(location=(5,-8,4))
    camera=bpy.context.object
    camera.data.type='ORTHO'
    camera.data.ortho_scale=8.5
    camera.rotation_euler=(Vector((0,0,.8))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.camera=camera
    move(camera)
    for entry in entries:
        for lod in range(3):
            o=bpy.data.objects[entry['name']+'_LOD'+str(lod)]
            o.hide_render=True
            o.hide_set(True)
    bpy.data.objects['HayBale_Round_LOD0'].hide_render=False
    bpy.data.objects['HayBale_Round_LOD0'].hide_set(False)
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'RoundHayBales.blend'))
    if '--render' not in sys.argv: return
    locations=[(-2.25,-.6,0),(-.3,-1.1,0),(1.4,-.6,0),(-.4,2.1,0)]
    for entry,position in zip(entries,locations):
        o=bpy.data.objects[entry['name']+'_LOD0']
        o.hide_render=False
        o.hide_set(False)
        o.location=position
        o.rotation_euler.z=.12 if entry['name']=='HayBale_Weathered' else -.15
    camera.location=(6,-10,6)
    camera.rotation_euler=(Vector((0,.5,1.0))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath=str(SOURCE/'Previews/HayBales.png')
    bpy.ops.render.render(write_still=True)
    for entry in entries:
        bpy.data.objects[entry['name']+'_LOD0'].hide_render=True
    for entry in entries:
        o=bpy.data.objects[entry['name']+'_LOD0']
        o.location=(0,0,0)
        o.rotation_euler=(0,0,0)
        o.hide_render=False
        camera.location=(4,-6,3)
        camera.data.ortho_scale=4.6 if 'Stack' in entry['name'] else 2.7
        camera.rotation_euler=(Vector((0,0,o.dimensions.z*.5))-camera.location).to_track_quat('-Z','Y').to_euler()
        scene.render.resolution_x=640
        scene.render.resolution_y=640
        scene.render.filepath=str(SOURCE/'Previews'/(entry['name']+'.png'))
        bpy.ops.render.render(write_still=True)
        o.hide_render=True
    print('HAY_BALES_BUILD_COMPLETE',flush=True)


if __name__=='__main__': build()
