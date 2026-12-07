"""Native Blender review boards for the ten Cyprus cast additions."""
import bpy,math,pathlib,sys,json,argparse
from mathutils import Vector
ROOT=pathlib.Path(__file__).resolve().parents[2];sys.path.insert(0,str(pathlib.Path(__file__).parent))
from expand_cast_v4 import CAST,OUT,studio,camera
from author_family import mat
GROUPS={'A':['Doga','Ege','Lara','Bora','Selin'],'B':['Ozan','Aylin','Cem','Meral','Rauf']}
p=argparse.ArgumentParser();p.add_argument('--group',choices=GROUPS,required=True);p.add_argument('--mode',choices=['portraits','lineup','expressions'],default='portraits');p.add_argument('--no-render',action='store_true');a=p.parse_args(sys.argv[sys.argv.index('--')+1:])
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.preferences.filepaths.save_version=0;sc=bpy.context.scene;cam=studio();sc.cycles.samples=48
font=bpy.data.fonts.load('C:/Windows/Fonts/segoeui.ttf');ink=mat('Name labels','#3D4645',.9)
for i,name in enumerate(GROUPS[a.group]):
    report=json.loads((OUT/name/'Character.json').read_text(encoding='utf8'))
    with bpy.data.libraries.load(str(OUT/name/(name+'.blend')),link=False) as (src,dst):dst.objects=[name+'_Rig']+report['objects']
    loaded=[o for o in dst.objects if o]
    for obj in loaded:sc.collection.objects.link(obj)
    rig=next(o for o in loaded if o.type=='ARMATURE');rig.animation_data_clear()
    x=(i-2)*(.80 if a.mode=='lineup' else .68);rig.location=(x-report['cx'],0,0 if a.mode=='lineup' else .58-report['eye_z']);rig.rotation_euler.z=math.radians([-10,10,-15,12,-18][i])
    values={'Smile':.28}
    if a.mode=='expressions':values=[{'Smile':.8},{'Blink_L':1,'Blink_R':1,'Smile':.4},{'Mouth_A':.6},{'Worried':.65},{'Mouth_O':.65}][i]
    for obj in loaded:
        if obj.type=='MESH' and obj.data.shape_keys:
            obj.data.shape_keys.animation_data_clear()
            for key in obj.data.shape_keys.key_blocks:key.value=values.get(key.name,0)
    label=bpy.data.curves.new('Name '+name,'FONT');label.body=report['display_name'];label.font=font;label.align_x='CENTER';label.size=.045
    obj=bpy.data.objects.new(label.name,label);sc.collection.objects.link(obj);obj.location=(x,-.39,report['height_m']+.08 if a.mode=='lineup' else 1.04);obj.rotation_euler=(math.pi/2,0,0);label.materials.append(ink)
camera(cam,(0,0,.90 if a.mode=='lineup' else .60),(0,-7,.18 if a.mode=='lineup' else 0),4.35 if a.mode=='lineup' else 3.50)
sc.render.resolution_x=2500;sc.render.resolution_y=1250 if a.mode=='lineup' else 720
stem='Cyprus_'+a.group+'_'+a.mode;folder=OUT/'Review';folder.mkdir(parents=True,exist_ok=True);sc.render.filepath=str(folder/(stem+'.png'))
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(folder/(stem+'.blend')))
if not a.no_render:bpy.ops.render.render(write_still=True)
print('REVIEW_READY',stem,flush=True)
