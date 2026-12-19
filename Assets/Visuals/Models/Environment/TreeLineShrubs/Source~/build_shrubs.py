"""Large British tree-line shrubs; shared 32px palette with the existing trees. Run with Blender 4.5+ / 5.x:
blender -b -t 4 --python build_shrubs.py -- [--render]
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
    path = ROOT / "Textures" / "TreeLine_Atlas.png"
    write_png(path,128,64,pixels)
    img = bpy.data.images.load(str(path))
    img.name = "TreeLine_32px_Atlas"
    for name, pix in zip(TILES, tile_data):
        write_png(SOURCE / "TextureTiles" / (name + ".png"),32,32,
                  [v for row in pix for rgba in row for v in rgba])
    return img


def material(img):
    mat = bpy.data.materials.new("TreeLine_HDRP")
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


# name, height, width, depth, leaf tile, form, seed
SPECS = [
    ('Hazel_Large',6.0,7.2,6.0,3,'vase',100),
    ('Hawthorn_Large',5.7,7.0,5.8,5,'round',201),
    ('Sallow_Tall',8.0,6.4,5.6,4,'tall',302),
    ('Blackthorn_Medium',3.6,5.4,4.4,5,'thicket',403),
    ('Elder_Quads',4.5,6.0,4.8,4,'cards',504),
    ('Scrub_Quads',2.8,4.6,3.8,3,'cards',605),
    ('Bramble_Bank_Quads',2.0,6.4,3.8,5,'bank',706),
]

def design(form,seed):
    rng=random.Random(seed); clumps=[]; stems=[]
    # Clumps are authored in a unit envelope then fitted to exact real-world dimensions.
    rings=[(.42,.25,9),(.63,.53,10),(.42,.80,7),(.16,.99,3)]
    if form=='vase': rings=[(.30,.22,7),(.60,.49,10),(.64,.77,10),(.30,1.0,5)]
    if form=='tall': rings=[(.36,.20,8),(.43,.48,8),(.42,.76,8),(.22,1.04,5)]
    if form=='thicket': rings=[(.60,.20,10),(.62,.48,10),(.36,.76,7)]
    if form in ('cards','bank'): rings=[(.46,.25,6),(.42,.58,5),(.15,.84,3)]
    for ring,(radius,z,count) in enumerate(rings):
        for i in range(count):
            a=i*TAU/count+ring*1.1+rng.uniform(-.2,.2)
            p=Vector((math.cos(a)*radius+rng.uniform(-.07,.07),math.sin(a)*radius*.85,z+rng.uniform(-.075,.075)))
            if form=='vase': p.x+=.11*p.z
            if form=='bank': p.x*=1.35
            scale=(rng.uniform(.27,.37),rng.uniform(.27,.36),rng.uniform(.25,.34))
            clumps.append((p,scale,a))
    if form not in ('cards','bank'):
        for i in range(7):
            a=i*2.4; end=Vector((math.cos(a)*.5,math.sin(a)*.45,.75+(i%3)*.12))
            base=Vector((math.cos(a)*.10,math.sin(a)*.1,0))
            mid=base.lerp(end,.42); mid.z-=.04
            stems.append(([base,mid,end],[.027,.019,.0035]))
    return clumps,stems

def build_model(spec,mat):
    name,height,width,depth,tile,form,seed=spec
    clumps,stems=design(form,seed); objects=[]
    for lod in range(3):
        g=Geometry()
        for path,radii in stems:
            g.branch(path,radii,5 if lod==0 else 3,0,cap_start=True)
        for i,(p,scale,a) in enumerate(clumps):
            if form in ('cards','bank'):
                # Purely planar leaf cards, including angled caps at near LOD.
                if lod==2 and i%3==1: continue
                count=2 if lod<2 else 1
                c=Vector(p); sx,sy,sz=scale
                for j in range(count):
                    angle=a+j*math.pi/2; u=Vector((math.cos(angle)*sx,math.sin(angle)*sy,0)); v=Vector((.03,0,sz))
                    g.face([c-u-v,c+u-v,c+u+v,c-u+v],tile)
                if lod==0:
                    u=Vector((sx*.85,0,.06)); v=Vector((0,sy*.85,.10)); g.face([c-u-v,c+u-v,c+u+v,c-u+v],tile)
            else:
                g.crown(p,scale,a,tile,lod,seed+i)
        # Grounded pivot and identical full dimensions for every LOD.
        lo=[min(v[k] for v in g.vertices) for k in range(3)]
        hi=[max(v[k] for v in g.vertices) for k in range(3)]
        size=(width,depth,height)
        g.vertices=[Vector(((v[0]-(lo[0]+hi[0])*.5)*size[0]/(hi[0]-lo[0]),(v[1]-(lo[1]+hi[1])*.5)*size[1]/(hi[1]-lo[1]),(v[2]-lo[2])*size[2]/(hi[2]-lo[2]))) for v in g.vertices]
        o=g.object(name+'_LOD'+str(lod),mat); objects.append(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects: o.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX'/(name+'.fbx')),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
    bpy.ops.object.select_all(action='DESELECT')
    col=bpy.data.collections.new(name); bpy.context.scene.collection.children.link(col)
    for o in objects:
        for c in list(o.users_collection): c.objects.unlink(o)
        col.objects.link(o); o.hide_set(True); o.hide_render=True
    return objects

def stage(models):
    scene=bpy.context.scene; scene.render.engine='CYCLES'; scene.cycles.samples=24; scene.cycles.use_denoising=True; scene.cycles.transparent_max_bounces=40
    scene.world.use_nodes=True; bg=scene.world.node_tree.nodes['Background']; bg.inputs[0].default_value=(.50,.54,.58,1); bg.inputs[1].default_value=.8
    scene.view_settings.view_transform='Standard'; scene.view_settings.look='None'; scene.view_settings.exposure=.7
    scene.render.resolution_percentage=100; scene.render.resolution_x=1600; scene.render.resolution_y=1100
    col=bpy.data.collections.new('PREVIEW_ONLY'); scene.collection.children.link(col)
    def move(o):
        for c in list(o.users_collection): c.objects.unlink(o)
        col.objects.link(o)
    def matte(name,color):
        m=bpy.data.materials.new(name); m.use_nodes=True; bs=m.node_tree.nodes['Principled BSDF']; bs.inputs['Base Color'].default_value=(*color,1); bs.inputs['Roughness'].default_value=1; return m
    ground=matte('Preview damp verge',(.14,.16,.13)); ink=matte('Preview label',(.035,.045,.034))
    bpy.ops.mesh.primitive_plane_add(size=400,location=(0,0,-.03)); o=bpy.context.object; o.data.materials.append(ground); move(o)
    bpy.ops.object.light_add(type='AREA',location=(-15,-20,35)); o=bpy.context.object; o.data.energy=4000; o.data.size=32; move(o)
    bpy.ops.object.camera_add(location=(0,-40,30)); cam=bpy.context.object; move(cam); scene.camera=cam; cam.data.type='ORTHO'; cam.data.ortho_scale=30
    def aim(target): cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    aim((0,1,2))
    pos=[(-9,7,0),(0,7,0),(9,7,0),(-9,-3,0),(0,-3,0),(8,-3,0),(0,-11,0)]; previews=[]; labels=[]
    def label(body,x,y,size=.33):
        cu=bpy.data.curves.new('Label','FONT'); cu.body=body; cu.align_x='CENTER'; cu.size=size; cu.materials.append(ink)
        ob=bpy.data.objects.new('Label',cu); col.objects.link(ob); ob.location=(x,y,.015); labels.append(ob)
    for spec,objs,p in zip(SPECS,models,pos):
        ob=bpy.data.objects.new('Preview_'+spec[0],objs[0].data); col.objects.link(ob); ob.location=p; previews.append(ob)
        label(spec[0].replace('_',' ')+' / '+str(spec[1])+' m',p[0],p[1]-spec[3]/2-.65)
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'TreeLineShrubs.blend'))
    if '--render' not in sys.argv: return
    scene.render.filepath=str(SOURCE/'Previews/Collection.png'); bpy.ops.render.render(write_still=True)
    for o in labels+previews: o.hide_render=True
    scene.render.resolution_x=640; scene.render.resolution_y=640
    for spec,o in zip(SPECS,previews):
        o.hide_render=False; o.location=(0,0,0); cam.location=(11,-19,9); cam.data.ortho_scale=max(spec[1:4])*1.35; aim((0,0,spec[1]*.47))
        scene.render.filepath=str(SOURCE/'Previews'/(spec[0]+'.png')); bpy.ops.render.render(write_still=True); o.hide_render=True
    # Compare actual existing tree geometry and the new shrubs at the same scale.
    source=ROOT.parent/'BritishCountrysideTrees/Source~/BritishCountrysideTrees.blend'
    with bpy.data.libraries.load(str(source),link=False) as (available,loaded):
        loaded.objects=[n for n in ['Oak_Field_LOD0','Ash_Tall_LOD0'] if n in available.objects]
    refs=[]
    for ob,x in zip(loaded.objects,[-20,20]):
        col.objects.link(ob); ob.hide_render=False; ob.hide_set(False); ob.location=(x,3,0); refs.append(ob)
        label(ob.name.replace('_LOD0','').replace('_',' ')+' / '+str(round(ob.dimensions.z,1))+' m',x,-5,.5)
    for index,x in [(0,-7),(2,3),(5,10)]:
        o=previews[index]; o.location=(x,-1,0); o.hide_render=False
        label(SPECS[index][0].replace('_',' ')+' / '+str(SPECS[index][1])+' m',x,-5,.35)
    cam.location=(0,-65,25); cam.data.ortho_scale=60; aim((0,0,6)); scene.render.resolution_x=1800; scene.render.resolution_y=700
    scene.render.filepath=str(SOURCE/'Previews/TreeScaleComparison.png'); bpy.ops.render.render(write_still=True)
    for o in col.objects:
        if o.name.startswith('Label') or o in refs or o in previews: o.hide_render=True
    # A staging scene demonstrating interleaving trees, large shrubs and smaller fillers.
    rng=random.Random(802)
    for i,y in enumerate(range(-4,47,7)):
        for side in [-1,1]:
            index=(i+(1 if side<0 else 0))%len(previews); base=previews[index]
            o=bpy.data.objects.new('Staged_shrub',base.data); col.objects.link(o); o.location=(side*rng.uniform(5.0,7.5),y,0); o.rotation_euler.z=rng.random()*TAU; o.scale=(rng.uniform(.85,1.1),)*3
            if i%2==0:
                o=bpy.data.objects.new('Staged_tree',refs[i%len(refs)].data); col.objects.link(o); o.location=(side*rng.uniform(9,12),y+3,0); o.rotation_euler.z=rng.random()*TAU
    road=matte('Preview unmarked lane',(.075,.08,.078))
    bpy.ops.mesh.primitive_plane_add(size=2,location=(0,22,.005)); o=bpy.context.object; o.scale=(2,60,1); o.data.materials.append(road); move(o)
    cam.data.type='PERSP'; cam.data.lens=32; cam.location=(0,-19,2.2); aim((0,14,3.0)); scene.render.resolution_x=1280; scene.render.resolution_y=800
    scene.render.filepath=str(SOURCE/'Previews/TreeLineContext.png'); bpy.ops.render.render(write_still=True)

def main():
    for d in ['FBX','Textures','Source~/TextureTiles','Source~/Previews']: (ROOT/d).mkdir(parents=True,exist_ok=True)
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system='METRIC'; bpy.context.scene.unit_settings.scale_length=1
    img=make_atlas(); img.pack(); mat=material(img); models=[build_model(spec,mat) for spec in SPECS]
    items=[{'name':spec[0],'texture':'TreeLine_Atlas','material':'TreeLine_HDRP','construction':'quads only' if spec[5] in ('cards','bank') else 'faceted wood and leaf cards','triangles':[len(o.data.polygons) for o in objs],'dimensions_blender_xyz':[round(v,4) for v in objs[0].dimensions]} for spec,objs in zip(SPECS,models)]
    (ROOT/'FoliageCatalogue.json').write_text(json.dumps({'units':'metres','texture':'128x64 atlas, eight 32x32 tiles; same palette as BritishCountrysideTrees','items':items},indent=2)+'\n')
    stage(models); print('SHRUB_BUILD_COMPLETE',json.dumps(items),flush=True)

if __name__=='__main__': main()
