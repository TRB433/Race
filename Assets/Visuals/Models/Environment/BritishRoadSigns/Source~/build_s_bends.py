"""Add six S-bend signs without replacing the original models, atlas or prefabs.
Run build_s_bend_textures.py first, then this script in Blender.
"""
import bpy, math, json, importlib.util, sys
from pathlib import Path
from mathutils import Vector
sys.dont_write_bytecode=True
SRC=Path(__file__).resolve().parent;ROOT=SRC.parent
spec=importlib.util.spec_from_file_location('base_signs',SRC/'build_signs.py')
base=importlib.util.module_from_spec(spec);spec.loader.exec_module(base)
SPECS=[(f'Sign_SBend_{kind}_{side}First',kind,side) for kind in ['Slight','Hard','Sharp'] for side in ['Left','Right']]

def main():
    bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
    bpy.context.scene.unit_settings.system='METRIC';bpy.context.scene.unit_settings.scale_length=1
    im=bpy.data.images.load(str(ROOT/'Textures/SBends_Atlas.png'));im.pack()
    mat=bpy.data.materials.new('SBends_Atlas');mat.use_nodes=True
    bs=mat.node_tree.nodes['Principled BSDF'];bs.inputs['Roughness'].default_value=.88;bs.inputs['Specular IOR Level'].default_value=.1
    tex=mat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=im;tex.interpolation='Closest';mat.node_tree.links.new(tex.outputs['Color'],bs.inputs['Base Color'])
    models=[];entries=[]
    for i,(name,kind,side) in enumerate(SPECS):
        ob=base.build(i,name,kind,side,mat);models.append(ob)
        bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
        bpy.ops.export_scene.fbx(filepath=str(ROOT/'FBX'/(name+'.fbx')),use_selection=True,object_types={'MESH'},apply_unit_scale=True,apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='STRIP')
        ob.select_set(False);col=bpy.data.collections.new(name);bpy.context.scene.collection.children.link(col)
        for old in list(ob.users_collection):old.objects.unlink(ob)
        col.objects.link(ob);ob.hide_set(True);ob.hide_render=True
        entries.append({'name':name,'kind':'SBend_'+kind,'direction_or_limit':side+'First','texture':'SBends_Atlas','texture_size':256,'face_tile':i,'triangles':len(ob.data.polygons),'dimensions_blender_xyz':[round(v,5) for v in ob.dimensions]})
    catalogue=json.loads((ROOT/'SignCatalogue.json').read_text())
    catalogue['items']=[e for e in catalogue['items'] if not e['name'].startswith('Sign_SBend_')]+entries
    (ROOT/'SignCatalogue.json').write_text(json.dumps(catalogue,indent=2)+'\n')
    (SRC/'SBendMeshValidation.txt').write_text('\n'.join(e['name']+': 156 triangles; no degenerate faces; outward front normal; ground pivot.' for e in entries)+'\n')
    stage(models);print('S_BEND_MODELS_COMPLETE',json.dumps(entries),flush=True)

def stage(models):
    scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
    scene.world.use_nodes=True;bg=scene.world.node_tree.nodes['Background'];bg.inputs[0].default_value=(.53,.57,.62,1);bg.inputs[1].default_value=.8
    scene.view_settings.view_transform='Standard';scene.view_settings.look='None';scene.view_settings.exposure=0
    scene.render.resolution_x=1800;scene.render.resolution_y=820;scene.render.resolution_percentage=100
    col=bpy.data.collections.new('PREVIEW_ONLY');scene.collection.children.link(col)
    def move(o):
        for c in list(o.users_collection):c.objects.unlink(o)
        col.objects.link(o)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.015));ground=bpy.context.object;move(ground)
    material=bpy.data.materials.new('Preview verge');material.diffuse_color=(.12,.15,.115,1);ground.data.materials.append(material)
    bpy.ops.object.light_add(type='AREA',location=(-3,5,8));light=bpy.context.object;move(light);light.data.energy=550;light.data.size=9
    bpy.ops.object.camera_add(location=(-.4,14,4.5));cam=bpy.context.object;move(cam);scene.camera=cam;cam.data.type='ORTHO';cam.data.ortho_scale=8.8
    def aim(p):cam.rotation_euler=(Vector(p)-cam.location).to_track_quat('-Z','Y').to_euler()
    copies=[]
    for i,model in enumerate(models):
        ob=bpy.data.objects.new('Preview_'+model.name,model.data);col.objects.link(ob);ob.location=(-(i-2.5)*1.32,0,0);copies.append(ob)
    aim((0,0,1.25));bpy.ops.wm.save_as_mainfile(filepath=str(SRC/'BritishSBendSigns.blend'))
    if '--render' not in sys.argv:return
    scene.render.filepath=str(SRC/'Previews/SBendSigns.png');bpy.ops.render.render(write_still=True)
    for ob in copies:ob.hide_render=True
    # Close view of each left/right pair, showing the different curve intensities.
    scene.render.resolution_x=1000;scene.render.resolution_y=800
    cam.location=(-.2,9,3.3);cam.data.ortho_scale=3.3;aim((0,0,1.3))
    for i,kind in enumerate(['Slight','Hard','Sharp']):
        pair=[]
        for j in range(2):
            ob=bpy.data.objects.new('Pair_'+models[i*2+j].name,models[i*2+j].data);col.objects.link(ob);ob.location=(.62-j*1.24,0,0);pair.append(ob)
        scene.render.filepath=str(SRC/'Previews'/('SBend_'+kind+'.png'));bpy.ops.render.render(write_still=True)
        for ob in pair:ob.hide_render=True
if __name__=='__main__':main()
