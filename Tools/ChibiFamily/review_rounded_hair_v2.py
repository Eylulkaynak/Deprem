"""Fair, identically lit 3D comparisons for the separate rounded-hair revision."""
import bpy,math,pathlib,sys,json,argparse
from mathutils import Vector
ROOT=pathlib.Path(__file__).resolve().parents[2];BASE=ROOT/'ArtDirection/ChibiFamily';PACK=ROOT/'ArtDirection/ChibiFamily_RoundedHair_v2';OUT=PACK/'Review'
sys.path.insert(0,str(pathlib.Path(__file__).parent))
from author_family import mat,SPECS
p=argparse.ArgumentParser();p.add_argument('--comparison',action='store_true');a=p.parse_args(sys.argv[sys.argv.index('--')+1:])
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.context.preferences.filepaths.save_version=0;sc=bpy.context.scene
sc.render.engine='CYCLES';sc.cycles.samples=48;sc.cycles.use_denoising=True
sc.world=bpy.data.worlds.new('Ivory studio');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.72,.77,.82,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.25

def character(name,x,old=False,angle=0):
    s=SPECS[name]
    if old:
        report=json.loads((BASE/name/'Character.json').read_text());objects=[name+'_Rig']+[o['name'] for o in report['objects']];path=BASE/name/(name+'.blend')
    else:
        report=json.loads((PACK/name/'Revision.json').read_text());objects=[name+'_Rig']+report['objects'];path=PACK/name/(name+'_RoundedHair_v2.blend')
    with bpy.data.libraries.load(str(path),link=False) as (src,dst):dst.objects=objects
    loaded=[o for o in dst.objects if o]
    for o in loaded:sc.collection.objects.link(o)
    rig=next(o for o in loaded if o.type=='ARMATURE');rig.animation_data_clear();rig.location=(x-s['cx'],0,.60-s['ez']);rig.rotation_euler.z=angle
    for o in loaded:
        if o.type=='MESH' and o.data.shape_keys:
            o.data.shape_keys.animation_data_clear()
            for k in o.data.shape_keys.key_blocks:k.value=.28 if k.name=='Smile' else 0
    return loaded

if a.comparison:
    character('Anne',-.43,True,math.radians(-18));character('Anne',.43,False,math.radians(-18))
else:
    for name,x in [('Anne',-1.03),('Can',-.35),('Ece',.30),('Baba',1.00)]:character(name,x,False,math.radians(4 if x<0 else -4))
for name,loc,power,size,color in [('Key',(-3,-4,5),700,4,(1,.94,.87)),('Fill',(3,-3,3),180,4,(.90,.95,1)),('Rim',(0,3,4),450,3,(1,.93,.85))]:
    light=bpy.data.lights.new('STUDIO_'+name,'AREA');light.energy=power;light.size=size;light.color=color;o=bpy.data.objects.new(light.name,light);sc.collection.objects.link(o);o.location=loc;o.rotation_euler=(Vector((0,0,.8))-o.location).to_track_quat('-Z','Y').to_euler()
vs=[];fs=[];yz=[(-8,0),(.65,0)]+[(.65+1.2*math.sin(math.pi*.5*i/20),1.2*(1-math.cos(math.pi*.5*i/20))) for i in range(1,21)]+[(1.85,6)]
for y,z in yz:vs.extend([(-8,y,z),(8,y,z)])
for i in range(len(yz)-1):fs.append((2*i,2*i+1,2*i+3,2*i+2))
me=bpy.data.meshes.new('Cyclorama');me.from_pydata(vs,[],fs);me.update();floor=bpy.data.objects.new('STUDIO_Cyclorama',me);sc.collection.objects.link(floor);me.materials.append(mat('Ivory backdrop','#E8E1D4',.9))
for polygon in me.polygons:polygon.use_smooth=True
d=bpy.data.cameras.new('STUDIO_Camera');cam=bpy.data.objects.new('STUDIO_Camera',d);sc.collection.objects.link(cam);sc.camera=cam;d.type='ORTHO';d.ortho_scale=1.77 if a.comparison else 2.80;cam.location=(0,-7,.70 if a.comparison else .67);cam.rotation_euler=(Vector((0,0,cam.location.z))-cam.location).to_track_quat('-Z','Y').to_euler()
sc.render.resolution_x=1600 if a.comparison else 2000;sc.render.resolution_y=970 if a.comparison else 700;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG';sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
if a.comparison:
    font=bpy.data.fonts.load('C:/Windows/Fonts/segoeui.ttf');ink=mat('Labels','#4E514D',.9)
    for x,label in [(-.43,'Önceki sürüm · korunuyor'),(.43,'Yuvarlak saç · v2')]:
        text=bpy.data.curves.new(label,'FONT');text.body=label;text.align_x='CENTER';text.size=.035;text.font=font;o=bpy.data.objects.new(label,text);sc.collection.objects.link(o);o.location=(x,-.38,1.11);o.rotation_euler=(math.pi/2,0,0);text.materials.append(ink)
stem='Anne_Comparison' if a.comparison else 'Family_RoundedHair_v2';OUT.mkdir(parents=True,exist_ok=True)
sc.render.filepath=str(OUT/(stem+'.png'));bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(stem+'.blend')));bpy.ops.render.render(write_still=True)
print('REVIEW_READY',stem,flush=True)
