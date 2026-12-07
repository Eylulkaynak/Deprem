import bpy,sys,pathlib,json,argparse,struct,math
from mathutils import Vector
ROOT=pathlib.Path(__file__).resolve().parents[2];PACK=ROOT/'ArtDirection/ChibiFamily'
sys.path.insert(0,str(pathlib.Path(__file__).parent));from author_family import SPECS
p=argparse.ArgumentParser();p.add_argument('--name',required=True);p.add_argument('--render',action='store_true');a=p.parse_args(sys.argv[sys.argv.index('--')+1:]);name=a.name;folder=PACK/name/'Portable';report={}
# Inspect the exported glTF container, then independently reimport both formats.
raw=(folder/(name+'_Mobile.glb')).read_bytes();length,kind=struct.unpack_from('<II',raw,12);g=json.loads(raw[20:20+length].decode('utf8'))
assert len(g['skins'])==1 and len(g['skins'][0]['joints'])==39
assert len(g['materials'])==1 and len(g['meshes'][0]['primitives'])==1
assert len(g['meshes'][0]['primitives'][0]['targets'])==8
report['glb_structure']={'joints':39,'materials':1,'primitives':1,'morphs':8,'animation_count':len(g.get('animations',[]))}
paths={c['target']['path'] for anim in g.get('animations',[]) for c in anim['channels']};assert 'weights' in paths and 'rotation' in paths
for ext in ['glb','fbx']:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    if ext=='glb':bpy.ops.import_scene.gltf(filepath=str(folder/(name+'_Mobile.glb')))
    else:bpy.ops.import_scene.fbx(filepath=str(folder/(name+'_Mobile.fbx')),use_anim=True)
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and any(m.type=='ARMATURE' for m in o.modifiers)];rigs=[o for o in bpy.context.scene.objects if o.type=='ARMATURE']
    assert len(meshes)==1 and len(rigs)==1
    obj=meshes[0];rig=rigs[0];shapes=[k.name for k in obj.data.shape_keys.key_blocks[1:]]
    assert len(shapes)==8 and len(rig.data.bones)==39
    assert all(any(g.weight>0 for g in v.groups) for v in obj.data.vertices)
    points=[obj.matrix_world@v.co for v in obj.data.vertices];bounds=[[min(v[k] for v in points),max(v[k] for v in points)] for k in range(3)]
    assert max(len([w for w in v.groups if w.weight>1e-5]) for v in obj.data.vertices)<=4
    report[ext+'_reimport']={'bones':len(rig.data.bones),'shapes':shapes,'triangles':sum(len(f.vertices)-2 for f in obj.data.polygons),'images':len([i for i in bpy.data.images if i.source=='FILE']),'bounds_m':bounds}
    print('ROUNDTRIP_OK',name,ext,flush=True)
assert max(abs(report['glb_reimport']['bounds_m'][k][j]-report['fbx_reimport']['bounds_m'][k][j]) for k in range(3) for j in range(2))<.001
(folder/'ExportVerification.json').write_text(json.dumps(report,indent=2),encoding='utf8')
if a.render:
    bpy.ops.wm.open_mainfile(filepath=str(folder/(name+'_Rigged.blend')));sc=bpy.context.scene;cam=sc.camera;s=SPECS[name];z=s['ez']+.015;cam.data.ortho_scale=.55*s['scale'];cam.location=(s['cx']+.35,-5,z+.025);cam.rotation_euler=(Vector((s['cx'],0,z))-cam.location).to_track_quat('-Z','Y').to_euler();sc.render.resolution_x=800;sc.render.resolution_y=800;sc.cycles.samples=32
    for title,frame in [('Mobile_Neutral',1),('Jaw_Bone_Only',20),('Mobile_Smile',60),('Mobile_A',80),('Mobile_Blink',120)]:
        sc.frame_set(frame);sc.render.filepath=str(folder/(title+'.png'));bpy.ops.render.render(write_still=True)
        print('PORTABLE_POSE',title,flush=True)
