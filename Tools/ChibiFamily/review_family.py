import bpy,math,pathlib,json,sys
from mathutils import Vector,Quaternion
ROOT=pathlib.Path(__file__).resolve().parents[2];PACK=ROOT/'ArtDirection/ChibiFamily';OUT=PACK/'Review'
portable='--portable' in sys.argv
hair_review='--hair-review' in sys.argv
sys.path.insert(0,str(pathlib.Path(__file__).parent));from author_family import mat,SPECS
bpy.ops.wm.read_factory_settings(use_empty=True);sc=bpy.context.scene
bpy.context.preferences.filepaths.save_version=0
sc.render.engine='CYCLES';sc.cycles.samples=64;sc.cycles.use_denoising=True
sc.world=bpy.data.worlds.new('Ivory studio');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.72,.77,.82,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.25
loaded={}
for name,x in [('Anne',-1.03),('Can',-.35),('Ece',.30),('Baba',1.00)]:
    manifest=json.loads((PACK/name/'Character.json').read_text());wanted=[name+'_Rig',name+'_LOD1'] if portable else [name+'_Rig']+[o['name'] for o in manifest['objects']]
    source=PACK/name/'Portable'/(name+'_Rigged.blend') if portable else PACK/name/(name+'.blend')
    with bpy.data.libraries.load(str(source),link=False) as (src,dst):dst.objects=wanted
    objs=[o for o in dst.objects if o]
    for o in objs:sc.collection.objects.link(o)
    rig=next(o for o in objs if o.type=='ARMATURE');rig.animation_data_clear();rig.location.x=x-SPECS[name]['cx'];loaded[name]=(rig,objs)
    if hair_review:rig.location.z=.60-SPECS[name]['ez']
    for o in objs:
        if o.type=='MESH' and o.data.shape_keys:
            o.data.shape_keys.animation_data_clear()
            for k in o.data.shape_keys.key_blocks:k.value=.28 if k.name=='Smile' else 0
    rig.rotation_euler.z=math.radians(4 if x<0 else -4)
vs=[];fs=[];yz=[(-8,0),(.65,0)]+[(.65+1.2*math.sin(math.pi*.5*i/20),1.2*(1-math.cos(math.pi*.5*i/20))) for i in range(1,21)]+[(1.85,6)]
for y,z in yz:vs.extend([(-8,y,z),(8,y,z)])
for i in range(len(yz)-1):fs.append((2*i,2*i+1,2*i+3,2*i+2))
me=bpy.data.meshes.new('Cyclorama');me.from_pydata(vs,[],fs);me.update();floor=bpy.data.objects.new('STUDIO_Cyclorama',me);sc.collection.objects.link(floor);me.materials.append(mat('Warm ivory backdrop','#E8E1D4',.9))
for p in me.polygons:p.use_smooth=True
for n,pos,power,size,color in [('Key',(-3,-4,5),700,4,(1,.94,.87)),('Fill',(3,-3,3),180,4,(.90,.95,1)),('Rim',(0,3,4),450,3,(1,.93,.85))]:
    d=bpy.data.lights.new('STUDIO_'+n,'AREA');d.energy=power;d.size=size;d.color=color;o=bpy.data.objects.new(d.name,d);sc.collection.objects.link(o);o.location=pos;o.rotation_euler=(Vector((0,0,.8))-o.location).to_track_quat('-Z','Y').to_euler()
d=bpy.data.cameras.new('STUDIO_Review');cam=bpy.data.objects.new(d.name,d);sc.collection.objects.link(cam);sc.camera=cam;d.type='ORTHO';d.ortho_scale=3.24;cam.location=(0,-7,1.18);cam.rotation_euler=(Vector((0,0,.87))-cam.location).to_track_quat('-Z','Y').to_euler()
sc.render.resolution_x=1800;sc.render.resolution_y=1200;sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG';sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast'
stem='Family_Mobile' if portable else 'Family_Review'
if hair_review:
    stem='HairFit_Family';d.ortho_scale=2.80;cam.location=(0,-7,.67);cam.rotation_euler=(Vector((0,0,.67))-cam.location).to_track_quat('-Z','Y').to_euler();sc.render.resolution_x=2000;sc.render.resolution_y=700
bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(OUT/(stem+'.blend')));sc.render.filepath=str(OUT/(stem+'.png'));bpy.ops.render.render(write_still=True)
print('FAMILY_REVIEW_READY',flush=True)
