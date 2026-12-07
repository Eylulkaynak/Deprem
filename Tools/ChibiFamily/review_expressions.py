"""Render six actual mobile-mesh poses together, including bone-only jaw motion."""
import bpy,bmesh,math,pathlib,sys
from mathutils import Vector,Quaternion
ROOT=pathlib.Path(__file__).resolve().parents[2];OUT=ROOT/'ArtDirection/ChibiFamily/Review';SOURCE=ROOT/'ArtDirection/ChibiFamily/Can/Portable/Can_Rigged.blend'
sys.path.insert(0,str(pathlib.Path(__file__).parent));from author_family import mat
bpy.ops.wm.read_factory_settings(use_empty=True);sc=bpy.context.scene;bpy.context.preferences.filepaths.save_version=0
sc.render.engine='CYCLES';sc.cycles.samples=48;sc.cycles.use_denoising=True
sc.world=bpy.data.worlds.new('Ivory');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.72,.77,.82,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.25
font=pathlib.Path('C:/Windows/Fonts/segoeui.ttf');font=bpy.data.fonts.load(str(font)) if font.exists() else None
ink=mat('Labels','#4E514D',.9)
states=[('Dinlenme',{},False),('Gülümseme',{'Smile':.8},False),('Konuşma · A',{'Mouth_A':.85},False),('Konuşma · O',{'Mouth_O':.85},False),('Göz kırpma',{'Blink_L':1,'Blink_R':1},False),('Çene kemiği',{},True)]
for i,(label,values,jaw) in enumerate(states):
    with bpy.data.libraries.load(str(SOURCE),link=False) as (src,dst):dst.objects=['Can_Rig','Can_LOD1']
    rig=next(o for o in dst.objects if o.type=='ARMATURE');obj=next(o for o in dst.objects if o.type=='MESH')
    sc.collection.objects.link(rig);sc.collection.objects.link(obj);rig.animation_data_clear();obj.data.shape_keys.animation_data_clear()
    # Portrait-only geometry in this review file; source assets stay intact.
    bm=bmesh.new();bm.from_mesh(obj.data);priority=bm.verts.layers.float.get('UVPriority');bmesh.ops.delete(bm,geom=[v for v in bm.verts if v.co.z<.785 and (not priority or v[priority]<1.2)],context='VERTS');bm.to_mesh(obj.data);bm.free()
    x=(i%3-1)*.52;eye_z=1.04 if i<3 else .43;rig.location=(x-.0213,0,eye_z-.9062)
    for k in obj.data.shape_keys.key_blocks:k.value=values.get(k.name,0)
    if jaw:
        bone=rig.pose.bones['Jaw'];bone.rotation_mode='QUATERNION';axis=bone.bone.matrix_local.to_3x3().inverted()@Vector((1,0,0));bone.rotation_quaternion=Quaternion(axis,.18)
    d=bpy.data.curves.new(label,'FONT');d.body=label;d.align_x='CENTER';d.size=.032
    if font:d.font=font
    text=bpy.data.objects.new(label,d);sc.collection.objects.link(text);text.location=(x,-.28,eye_z-.235);text.rotation_euler=(math.pi/2,0,0);d.materials.append(ink)
bpy.ops.mesh.primitive_plane_add(size=200,location=(0,.8,0),rotation=(math.pi/2,0,0));bpy.context.object.data.materials.append(mat('Backdrop','#E8E1D4',.9))
for n,loc,power,size in [('Key',(-3,-4,5),700,4),('Fill',(3,-3,3),160,4),('Rim',(0,3,4),350,3)]:
    d=bpy.data.lights.new(n,'AREA');d.energy=power;d.size=size;o=bpy.data.objects.new(n,d);sc.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector((0,0,.8))-o.location).to_track_quat('-Z','Y').to_euler()
d=bpy.data.cameras.new('Expressions');cam=bpy.data.objects.new('Expressions',d);sc.collection.objects.link(cam);sc.camera=cam;d.type='ORTHO';d.ortho_scale=1.68;cam.location=(0,-7,.73);cam.rotation_euler=(Vector((0,0,.73))-cam.location).to_track_quat('-Z','Y').to_euler()
sc.render.resolution_x=1680;sc.render.resolution_y=1260;sc.render.resolution_percentage=100;sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast';sc.render.image_settings.file_format='PNG'
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'Expressions_Review.blend'));sc.render.filepath=str(OUT/'Expressions_Review.png');bpy.ops.render.render(write_still=True)
