"""Render the existing editable props for the shared UI. Run with Blender -b -P."""
import bpy,math,sys
from pathlib import Path
from mathutils import Vector
args=sys.argv[sys.argv.index('--')+1:]
root=Path(args[0]).resolve(); output=Path(args[1]).resolve();output.mkdir(parents=True,exist_ok=True)
props={'item-emergency-bag':'BackpackClosed','item-emergency-bag-open':'BackpackOpen','item-first-aid':'FirstAid','item-flashlight':'Flashlight','item-radio':'Radio','item-water':'Water','item-canfood':'Food','item-whistle':'Whistle','item-battery':'Battery','item-blanket':'Blanket'}
for icon,model in props.items():
    bpy.ops.wm.open_mainfile(filepath=str(root/'ArtDirection/YanYana/Props'/f'{model}.blend'))
    scene=bpy.context.scene
    # The two authored cross bars share a front plane. Separate it for a clean bake.
    if model=='FirstAid' and 'MedicalBarH' in bpy.data.objects:
        bpy.data.objects['MedicalBarH'].location.y-=.001
    for obj in list(scene.objects):
        if obj.type in {'LIGHT','CAMERA'}:bpy.data.objects.remove(obj,do_unlink=True)
    meshes=[o for o in scene.objects if o.type=='MESH' and not o.hide_render]
    points=[o.matrix_world@Vector(corner) for o in meshes for corner in o.bound_box]
    low=Vector(tuple(min(p[i] for p in points) for i in range(3)))
    high=Vector(tuple(max(p[i] for p in points) for i in range(3)))
    center=(low+high)/2; radius=(high-low).length/2
    bpy.ops.object.camera_add(location=center+Vector((.95,-1.8,.8)).normalized()*radius*5)
    camera=bpy.context.object;camera.rotation_euler=(center-camera.location).to_track_quat('-Z','Y').to_euler()
    camera.data.type='ORTHO';camera.data.ortho_scale=radius*2.25;scene.camera=camera
    for at,power,size in [((-2,-3,4),180,3),((3,-1,2),95,3),((0,3,3),150,2)]:
        bpy.ops.object.light_add(type='AREA',location=center+Vector(at)*max(radius,.25))
        light=bpy.context.object;light.data.energy=power*max(radius,.25)**2;light.data.shape='DISK';light.data.size=size*max(radius,.25)
        light.rotation_euler=(center-light.location).to_track_quat('-Z','Y').to_euler()
    scene.world=bpy.data.worlds.new('Shared prop studio');scene.world.use_nodes=True
    scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.7,.78,.75,1)
    scene.world.node_tree.nodes['Background'].inputs[1].default_value=.5
    scene.render.engine='CYCLES';scene.cycles.samples=32;scene.cycles.use_denoising=True
    scene.render.resolution_x=512;scene.render.resolution_y=512;scene.render.resolution_percentage=100
    scene.render.film_transparent=True;scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA'
    scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast'
    scene.render.filepath=str(output/f'{icon}.png')
    bpy.ops.render.render(write_still=True)
    print('SHARED_PROP_RENDERED '+icon,flush=True)
