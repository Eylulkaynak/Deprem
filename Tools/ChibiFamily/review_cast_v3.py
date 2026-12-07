"""Render the five new native 3D characters together, without Unity import."""
import bpy, math, pathlib, sys, json, argparse
from mathutils import Vector

ROOT=pathlib.Path(__file__).resolve().parents[2]
PACK=ROOT/'ArtDirection/ChibiFamily_Expansion_v3'; OUT=PACK/'Review'
sys.path.insert(0,str(pathlib.Path(__file__).parent))
from author_family import mat

p=argparse.ArgumentParser();p.add_argument('--mode',choices=['lineup','portraits','expressions'],default='lineup')
a=p.parse_args(sys.argv[sys.argv.index('--')+1:])
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.preferences.filepaths.save_version=0
sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=64;sc.cycles.use_denoising=True
sc.world=bpy.data.worlds.new('Ivory studio');sc.world.use_nodes=True
sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.72,.77,.82,1)
sc.world.node_tree.nodes['Background'].inputs[1].default_value=.25
font=bpy.data.fonts.load('C:/Windows/Fonts/segoeui.ttf');ink=mat('Labels','#55514B',.9)

def label(name,x,z):
    text=bpy.data.curves.new(name,'FONT');text.body=name;text.align_x='CENTER';text.size=.048;text.font=font
    obj=bpy.data.objects.new('LABEL_'+name,text);sc.collection.objects.link(obj);obj.location=(x,-.38,z);obj.rotation_euler=(math.pi/2,0,0);text.materials.append(ink)

for i,name in enumerate(['Mina','Ali','Deniz','Nermin','Kemal']):
    report=json.loads((PACK/name/'Character.json').read_text(encoding='utf8'))
    with bpy.data.libraries.load(str(PACK/name/(name+'.blend')),link=False) as (src,dst):dst.objects=[name+'_Rig']+report['objects']
    objects=[o for o in dst.objects if o]
    for obj in objects:sc.collection.objects.link(obj)
    rig=next(o for o in objects if o.type=='ARMATURE');rig.animation_data_clear()
    x=(i-2)*(.78 if a.mode=='lineup' else .68)
    rig.location=(x-report['cx'],0,0 if a.mode=='lineup' else .58-report['eye_z'])
    # The rear ponytail and low bun need a three-quarter angle to show their silhouettes.
    angles=[-8,6,-25,26,-10] if a.mode=='lineup' else [-15,12,-34,34,-16]
    rig.rotation_euler.z=math.radians(angles[i])
    for obj in objects:
        if obj.type=='MESH' and obj.data.shape_keys:
            obj.data.shape_keys.animation_data_clear()
            for key in obj.data.shape_keys.key_blocks:key.value=.28 if key.name=='Smile' else 0
    if a.mode=='expressions':
        values=[{'Smile':.8},{'Blink_L':1,'Blink_R':1,'Smile':.45},{'Mouth_A':.65,'Surprised':.5},{'Worried':.6},{'Mouth_O':.6}][i]
        for obj in objects:
            if obj.type=='MESH' and obj.data.shape_keys:
                for key in obj.data.shape_keys.key_blocks:key.value=values.get(key.name,0)
    visible_height=max(obj.data.vertices[index].co.z for obj in objects if obj.type=='MESH' for face in obj.data.polygons for index in face.vertices)
    label(name,x,visible_height+.095 if a.mode=='lineup' else 1.04)

for name,loc,power,size,color in [('Key',(-3,-4,5),700,4,(1,.94,.87)),('Fill',(3,-3,3),180,4,(.90,.95,1)),('Rim',(0,3,4),450,3,(1,.93,.85))]:
    light=bpy.data.lights.new('STUDIO_'+name,'AREA');light.energy=power;light.size=size;light.color=color
    obj=bpy.data.objects.new(light.name,light);sc.collection.objects.link(obj);obj.location=loc;obj.rotation_euler=(Vector((0,0,.8))-obj.location).to_track_quat('-Z','Y').to_euler()

vs=[];fs=[];yz=[(-8,0),(.65,0)]+[(.65+1.2*math.sin(math.pi*.5*i/20),1.2*(1-math.cos(math.pi*.5*i/20))) for i in range(1,21)]+[(1.85,6)]
for y,z in yz:vs.extend([(-8,y,z),(8,y,z)])
for i in range(len(yz)-1):fs.append((2*i,2*i+1,2*i+3,2*i+2))
me=bpy.data.meshes.new('Cyclorama');me.from_pydata(vs,[],fs);me.update()
floor=bpy.data.objects.new('STUDIO_Cyclorama',me);sc.collection.objects.link(floor);me.materials.append(mat('Ivory backdrop','#E8E1D4',.9))
for face in me.polygons:face.use_smooth=True

d=bpy.data.cameras.new('STUDIO_Camera');cam=bpy.data.objects.new('STUDIO_Camera',d);sc.collection.objects.link(cam);sc.camera=cam
d.type='ORTHO';d.ortho_scale=4.25 if a.mode=='lineup' else 3.50
target=Vector((0,0,.88 if a.mode=='lineup' else .60));cam.location=target+Vector((0,-7,.18 if a.mode=='lineup' else 0));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
sc.render.resolution_x=2500;sc.render.resolution_y=1250 if a.mode=='lineup' else 720
sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG'
sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
stem={'lineup':'Five_Characters','portraits':'Five_Faces','expressions':'Expression_Check'}[a.mode]
OUT.mkdir(parents=True,exist_ok=True);sc.render.filepath=str(OUT/(stem+'.png'))
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(stem+'.blend')));bpy.ops.render.render(write_still=True)
print('REVIEW_READY',stem,flush=True)
