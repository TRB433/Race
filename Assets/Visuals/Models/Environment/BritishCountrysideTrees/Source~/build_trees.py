"""Original low-poly British lane trees. Run with Blender 4.5+ / 5.x:
blender -b -t 4 --python build_trees.py -- [--render]
All geometry, UVs and pixel art are generated here; no external artwork is used.
"""
import bpy
import math
import random
import json
import sys
import struct
import zlib
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parent.parent
SOURCE = ROOT / "Source~"
TAU = math.tau

# Tile positions use Blender's bottom-left image origin.
TILES = ["Bark_Oak", "Bark_Birch", "Bark_Dead", "Leaves_Oak",
         "Leaves_Ash", "Leaves_Hawthorn", "Leaves_Birch", "Leaves_DryBeech"]
PALETTES = [
    [(43,44,39), (58,57,47), (73,69,56), (89,83,66), (66,72,51)],
    [(67,69,62), (111,111,98), (144,144,128), (172,170,150), (92,99,83)],
    [(48,48,43), (71,69,58), (93,88,73), (112,106,88), (82,88,69)],
    [(34,43,32), (49,60,40), (64,74,49), (82,89,59), (99,101,70)],
    [(39,48,37), (55,66,46), (72,82,57), (88,96,68), (109,111,81)],
    [(32,43,34), (43,58,40), (59,74,49), (75,88,58), (94,101,69)],
    [(46,54,39), (65,75,48), (82,91,59), (98,104,73), (114,116,84)],
    [(59,49,39), (78,65,48), (97,79,55), (118,96,68), (136,114,84)],
]


def write_png(path, width, height, pixels):
    """Write exact sRGB byte art, independent of Blender's display transform."""
    def chunk(kind, data):
        return struct.pack('>I', len(data)) + kind + data + struct.pack('>I', zlib.crc32(kind + data) & 0xffffffff)
    # Image pixel buffers in this script run bottom to top.
    rows = [bytes([0]) + bytes(pixels[y*width*4:(y+1)*width*4]) for y in reversed(range(height))]
    path.write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB',width,height,8,6,0,0,0))
                     + chunk(b'IDAT', zlib.compress(b''.join(rows),9)) + chunk(b'IEND',b''))


def make_atlas():
    rng = random.Random(805)
    pixels = [0.0] * (128 * 64 * 4)
    tile_data = []
    for index, palette in enumerate(PALETTES):
        pix = [[(*palette[1], 0) for x in range(32)] for y in range(32)]
        if index < 3:
            for y in range(32):
                for x in range(32):
                    groove = (x + int(1.4 * math.sin(y * .24 + x))) % 7
                    shade = 0 if groove == 0 else (1 if groove < 3 else 2)
                    if rng.random() < .11:
                        shade = min(4, shade + 1)
                    if index == 1:
                        shade = 2 + int((x + y // 6) % 5 == 0)
                        if (y + (x // 8) * 3) % 11 < 2 and x % 13 < 8:
                            shade = 0
                    if index != 1 and y < 8 and rng.random() < .28:
                        shade = 4
                    pix[y][x] = (*palette[shade], 255)
        else:
            # Clusters of two-to-four-pixel leaves, with a broken silhouette.
            # A small number of woody lines help the same tile read as a sprig.
            for y in range(5, 26):
                x = 15 + int(2 * math.sin(y * .19))
                pix[y][x] = (*PALETTES[0][2], 255)
            for n in range(155):
                angle = rng.uniform(0, TAU)
                radius = math.sqrt(rng.random())
                cx = int(15.5 + math.cos(angle) * radius * 13)
                cy = int(16 + math.sin(angle) * radius * 13)
                shade = rng.choices(range(5), [12, 25, 31, 23, 9])[0]
                if cy < 12:
                    shade = max(0, shade - 1)
                width = rng.choice([1, 2, 2, 3])
                height = rng.choice([2, 3, 4]) if index in (4, 7) else rng.choice([2, 2, 3])
                for dy in range(-height // 2, height // 2 + 1):
                    for dx in range(-width // 2, width // 2 + 1):
                        x, y = cx + dx, cy + dy
                        if 2 <= x <= 29 and 2 <= y <= 29:
                            if abs(dx) + abs(dy) > (width + height) * .43:
                                continue
                            pix[y][x] = (*palette[shade], 255)
            # Deliberate holes larger than one pixel survive at a distance.
            for n in range(9):
                x, y = rng.randrange(6, 26), rng.randrange(6, 26)
                pix[y][x] = (*palette[1], 0)
                if n % 2 == 0:
                    pix[y][x + 1] = (*palette[1], 0)
        tile_data.append(pix)
        ox, oy = (index % 4) * 32, (index // 4) * 32
        for y in range(32):
            for x in range(32):
                dest = ((oy + y) * 128 + ox + x) * 4
                pixels[dest:dest + 4] = pix[y][x]
    path = ROOT / "Textures" / "BritishTrees_Atlas.png"
    write_png(path,128,64,pixels)
    img = bpy.data.images.load(str(path))
    img.name = "BritishTrees_32px_Atlas"
    for name, pix in zip(TILES, tile_data):
        write_png(SOURCE / "TextureTiles" / (name + ".png"),32,32,
                  [v for row in pix for rgba in row for v in rgba])
    return img


def material(img):
    mat = bpy.data.materials.new("BritishTrees_HDRP")
    mat.use_nodes = True
    mat.diffuse_color = (.2, .25, .15, 1)
    bsdf = mat.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Roughness'].default_value = 1
    bsdf.inputs['Specular IOR Level'].default_value = .08
    tex = mat.node_tree.nodes.new('ShaderNodeTexImage')
    tex.image = img
    tex.interpolation = 'Closest'
    mat.node_tree.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
    mat.node_tree.links.new(tex.outputs['Alpha'], bsdf.inputs['Alpha'])
    return mat


def uv_tile(tile, u, v):
    # Bark is inset for its two-pixel gutter; foliage retains its transparent edge.
    low, span = (2.5, 27) if tile < 3 else (.5, 31)
    return (((tile % 4) * 32 + low + u * span) / 128,
            ((tile // 4) * 32 + low + v * span) / 64)


class Geometry:
    def __init__(self):
        self.vertices, self.faces, self.uvs = [], [], []

    def face(self, coords, tile, uvs=None):
        start = len(self.vertices)
        self.vertices.extend(coords)
        self.faces.append(tuple(range(start, start + len(coords))))
        if uvs is None:
            uvs = [(0, 0), (1, 0), (1, 1), (0, 1)][:len(coords)]
        self.uvs.append([uv_tile(tile, u, v) for u, v in uvs])

    def branch(self, path, radii, sides, tile, cap_start=False):
        path = [Vector(p) for p in path]
        rings = []
        for i, (p, radius) in enumerate(zip(path, radii)):
            tangent = path[min(i + 1, len(path) - 1)] - path[max(0, i - 1)]
            tangent.normalize()
            cross = tangent.cross(Vector((0, 1, 0))).normalized()
            if cross.length < .1:
                cross = tangent.cross(Vector((1, 0, 0))).normalized()
            other = tangent.cross(cross).normalized()
            rings.append([p + radius * (math.cos(TAU * j / sides) * cross + math.sin(TAU * j / sides) * other)
                          for j in range(sides)])
        for i in range(len(rings) - 1):
            for j in range(sides):
                k = (j + 1) % sides
                self.face([rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]], tile)
        if cap_start:
            self.face(list(reversed(rings[0])), tile,
                      [(.5 + .45 * math.cos(TAU * j / sides), .5 + .45 * math.sin(TAU * j / sides)) for j in reversed(range(sides))])
        self.face(rings[-1], tile,
                  [(.5 + .45 * math.cos(TAU * j / sides), .5 + .45 * math.sin(TAU * j / sides)) for j in range(sides)])

    def twig_tip(self, start, end, radius, tile):
        # Three-triangle taper preserves the bare-tree silhouette at far LOD.
        start,end=Vector(start),Vector(end)
        direction=(end-start).normalized()
        u=direction.cross(Vector((0,1,0))).normalized()
        v=direction.cross(u).normalized()
        ring=[start+radius*(math.cos(TAU*j/3)*u+math.sin(TAU*j/3)*v) for j in range(3)]
        for j in range(3):
            self.face([ring[j],ring[(j+1)%3],end],tile,[(0,0),(1,0),(.5,1)])

    def crown(self, center, scale, angle, tile, lod, seed):
        rng = random.Random(seed)
        c = Vector(center)
        sx, sy, sz = scale
        count = 3 if lod < 2 else 2
        for j in range(count):
            a = angle + j * math.pi / count
            u = Vector((math.cos(a) * sx, math.sin(a) * sy, 0))
            v = Vector((.15 * math.cos(a + 1) * sx, .15 * math.sin(a + 1) * sy, sz))
            norm = u.cross(v).normalized()
            corners = [c - u - v, c + u - v, c + u + v, c - u + v]
            if lod == 0:
                mid = c + norm * .19 * min(sx, sy)
                uv = [(0, 0), (1, 0), (1, 1), (0, 1)]
                for k in range(4):
                    self.face([corners[k], corners[(k + 1) % 4], mid], tile,
                              [uv[k], uv[(k + 1) % 4], (.5, .5)])
            else:
                self.face(corners, tile)
        if lod == 0:
            a = angle + .6
            u = Vector((math.cos(a) * sx, math.sin(a) * sy, sz * .16))
            v = Vector((-math.sin(a) * sx, math.cos(a) * sy, sz * .25))
            self.face([c - u - v, c + u - v, c + u + v, c - u + v], tile)

    def object(self, name, mat):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.vertices, [], self.faces)
        mesh.update()
        uv_layer = mesh.uv_layers.new(name="UVMap")
        for polygon, uvs in zip(mesh.polygons, self.uvs):
            for loop, uv in zip(polygon.loop_indices, uvs):
                uv_layer.data[loop].uv = uv
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        mesh.materials.append(mat)
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        # Triangulate explicitly so Unity and Blender use identical faces.
        mod = obj.modifiers.new("Export triangles", 'TRIANGULATE')
        bpy.ops.object.modifier_apply(modifier=mod.name)
        obj.select_set(False)
        return obj


def tree_design(kind, seed):
    rng = random.Random(seed)
    branches, crowns = [], []
    def limb(points, radii, tier=0):
        branches.append((points, radii, tier))
    def crown(p, s, tile):
        crowns.append((p, s, rng.uniform(0, TAU), tile, rng.randrange(100000)))

    if kind in ('Oak_Field', 'Oak_Lane'):
        lane = kind == 'Oak_Lane'
        h, spread = (10.7, 5.0) if lane else (11.8, 6.4)
        lean = 1.8 if lane else .2
        trunk = [(0,0,0),(-.18,.07,1.6),(.14,-.08,3.3),(lean*.48,.1,5.3),(lean,.1,7.8)]
        limb(trunk, [.62,.48,.39,.29,.07])
        for i in range(9):
            a = i * TAU / 9 + rng.uniform(-.22, .22)
            reach = spread * rng.uniform(.63, 1)
            x = math.cos(a) * reach + (2.4 if lane else 0)
            y = math.sin(a) * reach * .8
            z = rng.uniform(6.3, 8.5)
            start = (lean*.28, 0, 3.7 + (i%3)*.6)
            elbow = (x*.5, y*.48, z-.8)
            end = (x,y,z)
            limb([start, elbow, end], [.26, .15, .045])
            for j in range(3):
                p = (x+rng.uniform(-1.2,1.2), y+rng.uniform(-1,1), z+rng.uniform(-.1,1.3))
                if j:
                    limb([elbow,p], [.095,.016], 1)
                crown(p, (rng.uniform(1.65,2.25),rng.uniform(1.4,2.0),rng.uniform(1.4,1.85)), 3)
        for i in range(5):
            crown((lean+rng.uniform(-1.5,1.5),rng.uniform(-1.6,1.6),h-1.6+rng.uniform(-.7,.3)), (2.0,1.7,1.6), 3)
        radius, collision_h = .46, 3.7
    elif kind in ('Ash_Tall', 'Ash_Dead'):
        dead = kind == 'Ash_Dead'
        h = 12.4 if dead else 15.6
        limb([(0,0,0),(.15,.1,3),(-.15,0,5.9),(.25,.2,8.6),(.7,.3,h)], [.43,.34,.26,.16,.025])
        for i in range(10):
            a = i * 2.39
            base_z = 4.4 + (i % 5)*1.15
            reach = rng.uniform(2.6,4.7) * (1 - (base_z-5)*.05)
            p0 = (0,0,base_z)
            p1 = (math.cos(a)*reach*.55, math.sin(a)*reach*.55,base_z+1.0)
            p2 = (math.cos(a)*reach, math.sin(a)*reach,base_z+rng.uniform(2.2,3.5))
            limb([p0,p1,p2],[.17,.10,.024])
            for j in range(3):
                aa = a+rng.uniform(-.65,.65)
                end = (p2[0]+math.cos(aa)*rng.uniform(.5,1.6), p2[1]+math.sin(aa)*rng.uniform(.5,1.6),p2[2]+rng.uniform(.6,1.5))
                limb([p1 if j==0 else p2,end],[.055,.009], 1)
                if dead:
                    twig=(end[0]+rng.uniform(-.55,.55),end[1]+rng.uniform(-.55,.55),end[2]+rng.uniform(.3,.8))
                    limb([end,twig],[.016,.003],2)
                else:
                    crown(end,(1.35,1.25,1.3),4)
        if not dead:
            for i in range(4):
                crown((rng.uniform(-.8,1.4),rng.uniform(-.8,.8),h-1.3+rng.uniform(-.9,.3)),(1.5,1.3,1.5),4)
        radius, collision_h = .34, 4.4
    elif kind in ('Hawthorn_Hedge', 'Hawthorn_Dead'):
        dead = kind == 'Hawthorn_Dead'
        limb([(0,0,0),(-.25,.05,.7),(.05,0,1.6),(.65,.1,2.8)],[.26,.22,.15,.04])
        for i in range(8):
            a = i * TAU/8 + .3
            reach = rng.uniform(1.5,2.8)
            p1=(.5+math.cos(a)*reach*.5,math.sin(a)*reach*.5,1.9)
            p2=(.5+math.cos(a)*reach,math.sin(a)*reach*.8,rng.uniform(2.3,3.4))
            limb([(.0,0,.95+(i%2)*.5),p1,p2],[.13,.085,.025])
            for j in range(3):
                end=(p2[0]+rng.uniform(-.5,.7),p2[1]+rng.uniform(-.65,.65),p2[2]+rng.uniform(.2,.8))
                limb([p1 if j==0 else p2,end],[.04,.008],1)
                if dead:
                    limb([end,(end[0]+.35,end[1]-.15,end[2]+.4)],[.013,.002],2)
                else:
                    crown(end,(1.1, .95, .95),5)
        if not dead:
            crown((.4,0,3.7),(1.35,1.2,1.05),5)
        radius, collision_h = .2, 1.65
    elif kind == 'Birch_Young':
        h = 9.5
        limb([(0,0,0),(-.12,0,2),(.0,.1,4.3),(.3,0,6.8),(.65,.1,9.3)],[.18,.15,.11,.06,.009])
        for i in range(12):
            a=i*2.4
            z=3.1+i*.4
            reach=2.1-(z-3.1)*.22
            p1=(math.cos(a)*reach*.6,math.sin(a)*reach*.6,z+.6)
            p2=(math.cos(a)*reach,math.sin(a)*reach,z+.35)
            limb([(.0,0,z),p1,p2],[.06,.032,.008], 0 if i%2==0 else 1)
            for j in range(2):
                p=(p2[0]+rng.uniform(-.35,.35),p2[1]+rng.uniform(-.35,.35),p2[2]+j*.5)
                crown(p,(.85,.75,1.25),6)
        crown((.6,.1,8.5),(.8,.7,1.2),6)
        radius, collision_h = .14, 2.8
    else:  # Young beech with retained dry leaves.
        limb([(0,0,0),(.08,0,2),(-.1,.1,4),(.2,0,6.1),(.25,.1,7.8)],[.28,.22,.16,.095,.012])
        for i in range(11):
            a=i*2.4
            z=2.3+(i%4)*.95
            reach=3.1-(z-2.3)*.35
            p1=(math.cos(a)*reach*.55,math.sin(a)*reach*.55,z+.2)
            p2=(math.cos(a)*reach,math.sin(a)*reach,z+.75)
            limb([(.0,0,z),p1,p2],[.1,.06,.012])
            for j in range(2):
                p=(p2[0]+rng.uniform(-.5,.5),p2[1]+rng.uniform(-.5,.5),p2[2]+j*.8)
                crown(p,(1.2,1.05,1.25),7)
        crown((.2,0,7.5),(1.2,1.05,1.3),7)
        radius, collision_h = .22, 2.2
    # Root flare: five short angular buttresses, included only in the near LOD.
    for i in range(5):
        a=i*TAU/5+.2
        limb([(0,0,.35),(math.cos(a)*radius*2,math.sin(a)*radius*2,.04)],[radius*.7,.035],2)
    return branches, crowns, radius, collision_h


def make_tree(name, seed, mat):
    branches, crowns, radius, collision_h = tree_design(name,seed)
    objects=[]
    wood=1 if name=='Birch_Young' else (2 if 'Dead' in name else 0)
    for lod in range(3):
        geo=Geometry()
        for i,(points,radii,tier) in enumerate(branches):
            if lod==2 and 'Dead' in name and tier==1:
                geo.twig_tip(points[0],points[-1],radii[0],wood)
                continue
            if tier > 2-lod:
                continue
            sides = ([6,5,4][lod] if i==0 else ([4,3,3][lod] if tier==0 else 3))
            if lod==2 and len(points)>3:
                indices=[0,2,len(points)-1]
                points=[points[j] for j in indices]
                radii=[radii[j] for j in indices]
            geo.branch(points,radii,sides,wood,cap_start=i==0)
        for p,s,a,tile,cseed in crowns:
            geo.crown(p,s,a,tile,lod,cseed)
        obj=geo.object(name+f'_LOD{lod}',mat)
        obj['tree_species']=name
        obj['lod_level']=lod
        obj['units']='metres'
        obj['pivot']='ground / trunk centre'
        obj['collider_radius']=radius
        obj['collider_height']=collision_h
        objects.append(obj)
    return objects,radius,collision_h


def export_tree(name, objects):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects:
        obj.hide_set(False)
        obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX'/(name+'.fbx')),
        use_selection=True, object_types={'MESH'}, global_scale=1,
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', use_space_transform=True,
        bake_space_transform=True, mesh_smooth_type='FACE',
        use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False,
        use_custom_props=True, path_mode='STRIP', embed_textures=False)
    bpy.ops.object.select_all(action='DESELECT')


def flat_mat(name,color):
    m=bpy.data.materials.new(name)
    m.diffuse_color=(*color,1)
    m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value=(*color,1)
    p.inputs['Roughness'].default_value=1
    return m


def stage(all_trees):
    scene=bpy.context.scene
    scene.render.engine='CYCLES'
    scene.cycles.samples=24
    scene.cycles.use_denoising=True
    scene.cycles.transparent_max_bounces=20
    scene.render.resolution_x=1600
    scene.render.resolution_y=900
    scene.render.resolution_percentage=100
    scene.render.image_settings.file_format='PNG'
    scene.world.color=(.25,.25,.25)
    scene.world.use_nodes=True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.51,.56,.60,1)
    scene.world.node_tree.nodes['Background'].inputs[1].default_value=.8
    scene.view_settings.view_transform='Standard'
    scene.view_settings.look='Medium High Contrast' if 'Medium High Contrast' in [] else 'None'
    scene.view_settings.exposure=1.2
    stage_collection=bpy.data.collections.new('PREVIEW_ONLY — excluded from FBX')
    scene.collection.children.link(stage_collection)
    def to_stage(obj):
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        stage_collection.objects.link(obj)
    ground=flat_mat('Preview — wet muted verge',(.14,.155,.12))
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.05))
    plane=bpy.context.object
    plane.name='Preview ground'
    plane.data.materials.append(ground)
    to_stage(plane)
    bpy.ops.object.light_add(type='AREA',location=(-15,-12,25))
    light=bpy.context.object
    light.data.energy=2500
    light.data.shape='DISK'
    light.data.size=25
    to_stage(light)
    bpy.ops.object.camera_add(location=(17,-32,16))
    camera=bpy.context.object
    to_stage(camera)
    scene.camera=camera
    camera.data.type='ORTHO'
    def aim(target,scale):
        camera.rotation_euler=(Vector(target)-camera.location).to_track_quat('-Z','Y').to_euler()
        camera.data.ortho_scale=scale
    aim((0,0,6),22)
    for _,objects,_,_ in all_trees:
        for obj in objects:
            obj.hide_render=True
            obj.hide_set(True)
    # Save an editable, clearly organised source file with all geometry at origin.
    for name,objects,_,_ in all_trees:
        coll=bpy.data.collections.new(name)
        scene.collection.children.link(coll)
        for obj in objects:
            for c in list(obj.users_collection):
                c.objects.unlink(obj)
            coll.objects.link(obj)
        objects[0].hide_set(False)
    # The source opens on a single tree; the other species remain in named collections.
    for _,objects,_,_ in all_trees[1:]:
        objects[0].hide_set(True)
    all_trees[0][1][0].hide_render=False
    for image in bpy.data.images:
        if image.source=='FILE':
            image.pack()
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'BritishCountrysideTrees.blend'))
    if '--render' not in sys.argv:
        return
    preview=SOURCE/'Previews'
    preview.mkdir(exist_ok=True)
    for name,objects,_,_ in all_trees:
        objects[0].hide_render=False
        objects[0].hide_set(False)
        scene.render.resolution_x=640
        scene.render.resolution_y=640
        h=objects[0].dimensions.z
        width=max(objects[0].dimensions.x,objects[0].dimensions.y)
        camera.location=(17,-32,12)
        aim((1 if name=='Oak_Lane' else 0,0,h*.48),max(h,width)*1.22)
        scene.render.filepath=str(preview/(name+'.png'))
        bpy.ops.render.render(write_still=True)
        objects[0].hide_render=True
        objects[0].hide_set(True)
    # Same-scale lineup, with species at alternating depths for visual separation.
    for i,(name,objects,_,_) in enumerate(all_trees):
        o=objects[0]
        o.hide_render=False
        o.hide_set(False)
        o.location=(i*16-56,0,0)
    scene.render.resolution_x=2400
    scene.render.resolution_y=650
    camera.location=(0,-90,22)
    aim((0,0,6.5),133)
    scene.render.filepath=str(preview/'Lineup.png')
    bpy.ops.render.render(write_still=True)
    # Return to source positions; preview layout never enters the exports.
    for _,objects,_,_ in all_trees:
        objects[0].location=(0,0,0)
        objects[0].hide_render=True
    # A road-level art preview made with these exact exported meshes.
    # This staging is deliberately kept out of the game's scenes and exports.
    road=flat_mat('Preview — unmarked tarmac',(.10,.108,.105))
    shoulder=flat_mat('Preview — earth verge',(.19,.18,.145))
    def strip(name,width,z,mat):
        verts=[]
        for y in range(-55,151,4):
            x=4*math.sin((y+12)*.032)
            verts.extend([(x-width,y,z),(x+width,y,z)])
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(verts,[],[(i,i+1,i+3,i+2) for i in range(0,len(verts)-2,2)])
        mesh.materials.append(mat)
        o=bpy.data.objects.new(name,mesh)
        stage_collection.objects.link(o)
    strip('Preview narrow road verge',2.25,.012,shoulder)
    strip('Preview narrow road',1.83,.025,road)
    rng=random.Random(251)
    by_name={n:objects[0] for n,objects,_,_ in all_trees}
    for side in [-1,1]:
        for i,y in enumerate([-3,12,27,43,60,80,105]):
            name=['Oak_Lane','Oak_Field','Ash_Tall','Beech_Dry','Ash_Dead','Oak_Field','Birch_Young'][(i+(1 if side==1 else 0))%7]
            base=by_name[name]
            obj=bpy.data.objects.new('PREVIEW_'+name,base.data)
            stage_collection.objects.link(obj)
            x=4*math.sin((y+12)*.032)
            obj.location=(x+side*rng.uniform(5.3,8),y,0)
            obj.rotation_euler.z=rng.uniform(-.5,.5)+(math.pi if side==1 else 0)
            size=rng.uniform(.78,1.06)
            obj.scale=(size,)*3
        for y in range(-12,110,5):
            obj=bpy.data.objects.new('PREVIEW_hedge',by_name['Hawthorn_Hedge'].data)
            stage_collection.objects.link(obj)
            obj.location=(4*math.sin((y+12)*.032)+side*rng.uniform(3.6,4.3),y,0)
            obj.rotation_euler.z=rng.uniform(0,TAU)
            obj.scale=(.44,.48,rng.uniform(.28,.40))
    camera.data.type='PERSP'
    camera.data.lens=36
    camera.location=(-.5,-24,2.1)
    camera.rotation_euler=(Vector((1,14,5.0))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.render.resolution_x=1280
    scene.render.resolution_y=800
    scene.render.filepath=str(preview/'CountryLane.png')
    bpy.ops.render.render(write_still=True)


def main():
    for folder in [SOURCE/'TextureTiles',SOURCE/'Previews',ROOT/'Textures',ROOT/'FBX']:
        folder.mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    scene=bpy.context.scene
    scene.unit_settings.system='METRIC'
    scene.unit_settings.scale_length=1
    atlas=make_atlas()
    mat=material(atlas)
    trees=[]
    stats=[]
    names=['Oak_Field','Ash_Tall','Oak_Lane','Hawthorn_Hedge','Birch_Young','Beech_Dry','Ash_Dead','Hawthorn_Dead']
    for i,name in enumerate(names):
        objects,radius,height=make_tree(name,1979+i*53,mat)
        export_tree(name,objects)
        bounds=[list(objects[0].dimensions)]
        stats.append({'name':name,'triangles':[len(o.data.polygons) for o in objects],
                      'dimensions_blender_xyz':[round(v,3) for v in objects[0].dimensions],
                      'collider_radius':radius,'collider_height':height,
                      'lod_meshes':[o.name for o in objects]})
        trees.append((name,objects,radius,height))
    (ROOT/'TreeCatalogue.json').write_text(json.dumps({'texture':'128x64 atlas of eight 32x32 tiles',
        'units':'metres','trees':stats},indent=2)+'\n')
    stage(trees)
    print('TREE_BUILD_COMPLETE '+json.dumps(stats))


if __name__=='__main__':
    main()
