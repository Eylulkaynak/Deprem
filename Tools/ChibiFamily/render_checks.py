import bpy,sys,pathlib,argparse,math
from mathutils import Vector
ROOT=pathlib.Path(__file__).resolve().parents[2]
parser=argparse.ArgumentParser();parser.add_argument('--name',default='Can');args=parser.parse_args(sys.argv[sys.argv.index('--')+1:])
sys.path.insert(0,str(pathlib.Path(__file__).parent));from author_family import SPECS
s=SPECS[args.name];folder=ROOT/'ArtDirection/ChibiFamily'/args.name
bpy.ops.wm.open_mainfile(filepath=str(folder/(args.name+'.blend')))
sc=bpy.context.scene;cam=sc.camera;cam.data.ortho_scale=.55*s['scale'];z=s['ez']-s.get('body_shorten',0)+.015
sc.render.resolution_x=800;sc.render.resolution_y=800;sc.cycles.samples=32
checks=[('ThreeQuarter',{},.55),('Smile',{'Smile':.85},.12),('Speaking_A',{'Mouth_A':.85},.12),('Speaking_O',{'Mouth_O':.9},.12),('Blink',{'Blink_L':1,'Blink_R':1},.12),('Worried',{'Worried':.8},.12),('Surprised',{'Surprised':.8},.12)]
for title,values,angle in checks:
    for o in sc.objects:
        if o.type=='MESH' and o.data.shape_keys:
            for key in o.data.shape_keys.key_blocks:key.value=values.get(key.name,0)
    cam.location=(s['cx']+5*math.sin(angle),-5*math.cos(angle),z+.035);cam.rotation_euler=(Vector((s['cx'],0,z))-cam.location).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath=str(folder/(title+'.png'));bpy.ops.render.render(write_still=True)
    print('CHECK_RENDERED',title,flush=True)
