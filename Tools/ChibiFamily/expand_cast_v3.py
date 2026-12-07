"""Five distinct, rigged art-review characters derived from the accepted v2.

Offline Blender authoring only. Originals and Unity Assets are never written.
"""
from __future__ import annotations
import bpy,bmesh,math,pathlib,sys,json,argparse,hashlib
import numpy as np
from mathutils import Vector
ROOT=pathlib.Path(__file__).resolve().parents[2]
BASE=ROOT/'ArtDirection/ChibiFamily_RoundedHair_v2';OUT=ROOT/'ArtDirection/ChibiFamily_Expansion_v3'
sys.path.insert(0,str(pathlib.Path(__file__).parent))
from author_family import SPECS,activate,mesh,mat,rgba,smooth,recalc
from rounded_hair_v2 import new_scalp,head_surface,on_head,lock,catmull

CAST={
 'Mina':dict(source='Ece',role='Kız çocuk',style='double_buns',skin='#EABA92',hair='#513129',brows='#644237',iris='#6A5433',cloth='#9A82B3',body_z=.96,body_width=.97,head_z=.98,head_width=1.035,jaw=1.025),
 'Ali':dict(source='Can',role='Erkek çocuk',style='short_curls',skin='#B9825A',hair='#30231E',brows='#423026',iris='#38251B',cloth='#CEA04A',body_z=1.03,body_width=1.015,head_z=1.00,head_width=.99,jaw=.985),
 'Deniz':dict(source='Baba',role='Genç',style='ponytail',skin='#D39A73',hair='#3F2B24',brows='#4A332A',iris='#5E432A',cloth='#BD7663',pants='#465764',body_z=.82,body_width=.88,head_z=.96,head_width=.94,jaw=.98),
 'Nermin':dict(source='Baba',role='Büyükanne',style='low_bun',skin='#E8B78F',hair='#C3BFB4',brows='#918A7D',iris='#65503A',cloth='#71948C',body_z=.91,body_width=1.08,head_z=1.01,head_width=1.055,jaw=1.025,glasses=True),
 'Kemal':dict(source='Baba',role='Büyükbaba',style='silver_sweep',skin='#D4A27B',hair='#B8B6AD',brows='#868477',iris='#6D5739',cloth='#6C7D59',body_z=.99,body_width=1.055,head_z=1.01,head_width=1.04,jaw=1.06,moustache=True),
}

def world(s,p):return Vector((s['cx']+p[0]*s['scale'],s['cy']+p[1]*s['scale'],s['ez']+p[2]*s['scale']))

def blob(name,s,center,radii,material,angle=0):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=40,ring_count=24,location=world(s,center))
    obj=bpy.context.object;obj.name=name;obj.scale=tuple(v*s['scale'] for v in radii);obj.rotation_euler.y=angle
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);obj.data.materials.append(material)
    for p in obj.data.polygons:p.use_smooth=True
    return obj

def tube(name,points,radius,material,rig=None,closed=False):
    curve=bpy.data.curves.new(name,'CURVE');curve.dimensions='3D';curve.bevel_depth=radius;curve.bevel_resolution=3;curve.resolution_u=8
    spline=curve.splines.new('POLY');spline.points.add(len(points)-1)
    for p,co in zip(spline.points,points):p.co=(*co,1)
    spline.use_cyclic_u=closed;obj=bpy.data.objects.new(name,curve);bpy.context.scene.collection.objects.link(obj);curve.materials.append(material)
    activate(obj);bpy.ops.object.convert(target='MESH')
    if rig:skin_to(obj,rig)
    return obj

def skin_to(obj,rig,bone='Head'):
    obj.parent=rig;obj.vertex_groups.clear();obj.vertex_groups.new(name=bone).add(list(range(len(obj.data.vertices))),1.,'REPLACE')
    obj.modifiers.clear();mod=obj.modifiers.new('Family skin','ARMATURE');mod.object=rig

def tapered_tail(name,s,material,path,width,depth):
    vs=[];fs=[];rings=48;sides=28;centers=[catmull(path,j/rings) for j in range(rings+1)]
    for j,p in enumerate(centers):
        t=j/rings;tan=(centers[min(rings,j+1)]-centers[max(0,j-1)]).normalized();across=Vector((1,0,0));normal=tan.cross(across).normalized();across=normal.cross(tan).normalized()
        taper=.15+.85*math.sin(math.pi*t)**.5
        for i in range(sides):
            a=math.tau*i/sides;co=p+across*width*taper*math.cos(a)+normal*depth*taper*math.sin(a);vs.append(world(s,co))
    for j in range(rings):
        for i in range(sides):fs.append((j*sides+i,j*sides+(i+1)%sides,(j+1)*sides+(i+1)%sides,(j+1)*sides+i))
    fs.extend([tuple(reversed(range(sides))),tuple(rings*sides+i for i in range(sides))]);return mesh(name,vs,fs,material)

def groom(name,cfg,s,rig,head):
    old=bpy.data.objects[cfg['source']+'_RoundedHair'];bpy.data.objects.remove(old,do_unlink=True)
    m=mat(name+' / soft hair',cfg['hair'],.66);m.node_tree.nodes['Principled BSDF'].inputs['Specular IOR Level'].default_value=.22
    bvh=head_surface(head);parts=[new_scalp(cfg['source'],s,bvh,m)];style=cfg['style']
    if style=='double_buns':
        parts.append(lock(name+'_SideFringe',s,bvh,m,[(-.85,.228),(-.43,.206),(.0,.174),(.42,.134),(.91,.077)],.032,.013))
        parts.append(lock(name+'_ShortFringe',s,bvh,m,[(-.85,.228),(-.95,.183),(-1.07,.126),(-1.24,.050)],.024,.011))
    elif style=='ponytail':
        parts.append(lock(name+'_SideFringe',s,bvh,m,[(.85,.228),(.43,.206),(.0,.177),(-.42,.148),(-.91,.104)],.035,.010))
        parts.append(lock(name+'_ShortFringe',s,bvh,m,[(.85,.228),(.95,.183),(1.07,.126),(1.24,.050)],.023,.009))
    elif style=='low_bun':
        for side in (-1,1):parts.append(lock(name+'_CenterPart',s,bvh,m,[(side*.08,.232),(side*.35,.214),(side*.62,.168),(side*.92,.106),(side*1.20,.050)],.028,.009))
    if style=='double_buns':
        for sign in (-1,1):
            parts.append(blob(name+'_Bun',s,(sign*.162,.065,.187),(.075,.065,.072),m,sign*.12))
            parts.append(blob(name+'_BunFold',s,(sign*.189,.069,.203),(.050,.052,.049),m))
    elif style=='short_curls':
        # Overlapping, staggered curls form a single soft volume across the crown.
        for row,(height,count,r) in enumerate([(.127,15,.042),(.171,14,.045),(.208,10,.043),(.229,6,.039)]):
            for i in range(count):
                angle=math.tau*(i+.43*(row%2))/count;z=min(.231,height+.004*math.sin(i*2.3+row))
                p,n=on_head(bvh,s,angle,z,-.009);center=((p.x-s['cx'])/s['scale'],(p.y-s['cy'])/s['scale'],(p.z-s['ez'])/s['scale']);parts.append(blob(name+'_Curl',s,center,(r,r*.92,r*.85),m))
    elif style=='ponytail':
        parts.append(blob(name+'_PonyRoot',s,(0,.158,.175),(.060,.065,.063),m))
        parts.append(tapered_tail(name+'_Ponytail',s,m,[(0,.177,.180),(.010,.245,.155),(.025,.275,.055),(.035,.268,-.065),(.010,.232,-.150)],.065,.055))
    elif style=='low_bun':
        parts.append(blob(name+'_LowBun',s,(.02,.189,.071),(.096,.079,.081),m))
        parts.append(blob(name+'_BunFold',s,(.024,.222,.085),(.069,.050,.054),m))
    elif style=='silver_sweep':
        for sign in (-1,1):parts.append(lock(name+'_SweptSide',s,bvh,m,[(sign*.85,.130),(sign*.66,.176),(sign*.45,.215),(sign*2.1,.226),(sign*2.5,.179)],.026,.009))
        parts.append(lock(name+'_SweptCrown',s,bvh,m,[(0,.151),(.08,.192),(.15,.225),(2.8,.230),(math.pi,.184)],.029,.009))
    activate(parts[0])
    for part in parts:part.select_set(True)
    bpy.ops.object.join();hair=bpy.context.object;hair.name=name+'_RoundedHair';recalc(hair.data)
    remesh=hair.modifiers.new('Connected groom','REMESH');remesh.mode='VOXEL';remesh.voxel_size=.0018*s['scale'];remesh.use_smooth_shade=True;bpy.ops.object.modifier_apply(modifier=remesh.name)
    polish=hair.modifiers.new('Soft curves','SMOOTH');polish.factor=.5;polish.iterations=5;bpy.ops.object.modifier_apply(modifier=polish.name)
    tri=sum(len(p.vertices)-2 for p in hair.data.polygons);dec=hair.modifiers.new('Review hair budget','DECIMATE');dec.ratio=min(1,9000/tri);dec.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=dec.name)
    for p in hair.data.polygons:p.use_smooth=True;p.material_index=0
    hair.data.materials.clear();hair.data.materials.append(m);skin_to(hair,rig)
    return hair

def palette(name,cfg,s,body):
    original=next(n.image for m in body.data.materials if m and m.use_nodes for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image)
    m=mat(name+' / wardrobe', '#FFFFFF',.82);nodes=m.node_tree.nodes;links=m.node_tree.links
    tex=nodes.new('ShaderNodeTexImage');tex.image=original;source=tex.outputs['Color'];sep=nodes.new('ShaderNodeSeparateColor');links.new(source,sep.inputs[0]);r,g,b=sep.outputs[:3]
    def op(kind,a,c=None):
        n=nodes.new('ShaderNodeMath');n.operation=kind
        for socket,val in zip(n.inputs[:2],(a,c)):
            if val is None:continue
            if isinstance(val,(float,int)):socket.default_value=val
            else:links.new(val,socket)
        return n.outputs[0]
    def blend(f,a,b):
        n=nodes.new('ShaderNodeMixRGB')
        for socket,val in zip(n.inputs[:3],(f,a,b)):
            if hasattr(val,'is_output'):links.new(val,socket)
            else:socket.default_value=val
        return n.outputs[0]
    def multiply(a,b):
        n=nodes.new('ShaderNodeMixRGB');n.blend_type='MULTIPLY';n.inputs[0].default_value=1
        for socket,val in zip(n.inputs[1:3],(a,b)):
            if hasattr(val,'is_output'):links.new(val,socket)
            else:socket.default_value=val
        return n.outputs[0]
    def field(label,values):
        attr=body.data.attributes.new(name=label,type='FLOAT',domain='POINT')
        for d,v in zip(attr.data,values):d.value=v
        n=nodes.new('ShaderNodeAttribute');n.attribute_name=label;return n.outputs['Fac']
    bw=nodes.new('ShaderNodeRGBToBW');links.new(source,bw.inputs[0]);lum=bw.outputs[0]
    if s['child']:
        cloth=op('MULTIPLY',op('GREATER_THAN',g,op('MULTIPLY',r,1.5)),op('GREATER_THAN',g,op('MULTIPLY',b,1.08)));cloth=op('MULTIPLY',cloth,op('GREATER_THAN',g,.08))
        shade=op('MINIMUM',op('MAXIMUM',op('ADD',.65,op('MULTIPLY',op('DIVIDE',lum,.42),.35)),.7),1.25)
    else:
        # The original sweater is uniformly dark; using brightness includes
        # neutral seam texels too, avoiding black speckling at the collar.
        upper=field('V3_UpperGarment',[float(v.co.z>.88) for v in body.data.vertices])
        blue=op('MULTIPLY',op('GREATER_THAN',b,op('ADD',r,.001)),op('GREATER_THAN',b,op('ADD',g,.001)))
        cloth=op('MULTIPLY',op('LESS_THAN',lum,.19),op('MAXIMUM',upper,blue))
        shade=op('MINIMUM',op('MAXIMUM',op('ADD',.87,op('MULTIPLY',op('SQRT',op('DIVIDE',lum,.016)),.10)),.88),1.06)
    result=blend(cloth,source,multiply(rgba(cfg['cloth']),shade))
    group_names={g.index:g.name for g in body.vertex_groups};skin_weights=[]
    for v in body.data.vertices:
        hands=min(1,sum(q.weight for q in v.groups if 'Hand' in group_names[q.group])*2)
        shin=1. if s['child'] and .10<v.co.z<.34 else 0.
        neck=1. if v.co.z>s['neck']-.025 and abs(v.co.x-s['cx'])<.085 else 0.
        skin_weights.append(max(hands,shin,neck))
    skin_region=field('V3_SkinRegion',skin_weights)
    warm=op('MULTIPLY',op('GREATER_THAN',r,op('MULTIPLY',g,1.15)),op('GREATER_THAN',g,op('MULTIPLY',b,1.08)))
    skin_mask=op('MULTIPLY',skin_region,warm);ratio=tuple(np.array(rgba(cfg['skin'])[:3])/np.array(rgba(s['skin'])[:3]))+(1.,)
    result=blend(skin_mask,result,multiply(source,ratio))
    if cfg.get('pants'):
        region=field('V3_TrouserRegion',[float(.09<v.co.z<.87 and abs(v.co.x-s['cx'])<.27 and not any(('Hand' in group_names[q.group] or 'Arm' in group_names[q.group]) and q.weight>.001 for q in v.groups)) for v in body.data.vertices])
        cream=op('MULTIPLY',op('GREATER_THAN',r,op('MULTIPLY',b,1.15)),op('GREATER_THAN',g,op('MULTIPLY',b,1.08)))
        mask=op('MULTIPLY',region,cream);shade=op('MINIMUM',op('MAXIMUM',op('SQRT',op('DIVIDE',lum,.60)),.55),1.20);result=blend(mask,result,multiply(rgba(cfg['pants']),shade))
    links.new(result,nodes['Principled BSDF'].inputs['Base Color']);nodes['Principled BSDF'].inputs['Specular IOR Level'].default_value=.15
    body.data.materials[0]=m

def complexion(name,cfg,s,objects):
    ratio=np.array(rgba(cfg['skin'])[:3])/np.array(rgba(s['skin'])[:3])
    for obj in objects:
        if obj.type!='MESH':continue
        colors=obj.data.color_attributes.get('SkinColor')
        if colors:
            for c in colors.data:c.color=(*np.clip(np.array(c.color[:3])*ratio,0,1),c.color[3])
        for m in obj.data.materials:
            if not m or not m.use_nodes:continue
            p=m.node_tree.nodes.get('Principled BSDF')
            if not p:continue
            if '/ brows' in m.name:p.inputs['Base Color'].default_value=rgba(cfg['brows'])
            elif '/ chestnut iris' in m.name:p.inputs['Base Color'].default_value=rgba(cfg['iris'])

def accessories(name,cfg,s,rig):
    made=[]
    if cfg.get('glasses'):
        frame=mat(name+' / warm bronze frames','#76634E',.48)
        for side in (-1,1):
            pts=[]
            for i in range(72):
                x=side*.061+.040*math.cos(math.tau*i/72);z=.034*math.sin(math.tau*i/72)
                pts.append(world(s,(x,-.182+.032*(abs(x)/.105)**2,z)))
            made.append(tube(name+'_GlassesLensFrame',pts,.0019*s['scale'],frame,rig,True))
            pts=[world(s,p) for p in [(side*.101,-.152,.005),(side*.144,-.103,.006),(side*.173,-.037,.010),(side*.176,-.015,-.008)]];made.append(tube(name+'_GlassesArm',pts,.0017*s['scale'],frame,rig))
        pts=[world(s,(-.021+.042*i/20,-.183,.010+.008*math.sin(math.pi*i/20))) for i in range(21)];made.append(tube(name+'_GlassesBridge',pts,.0017*s['scale'],frame,rig))
        gold=mat(name+' / small earrings','#B6934F',.48)
        for side in (-1,1):
            obj=blob(name+'_Earring',s,(side*.174,-.013,-.062),(.005,.004,.005),gold);skin_to(obj,rig);made.append(obj)
    if cfg.get('moustache'):
        m=mat(name+' / moustache',cfg['hair'],.7)
        for side in (-1,1):
            obj=blob(name+'_Moustache',s,(side*.022,-.181,-.063),(.025,.010,.009),m,side*.14);skin_to(obj,rig,'LipUpper');made.append(obj)
    if cfg['style']=='double_buns':
        ties=mat(name+' / hair ties','#D9B05E',.75)
        for side in (-1,1):
            pts=[world(s,(side*.159+.008*math.cos(math.tau*i/48),.059+.038*math.cos(math.tau*i/48),.174+.038*math.sin(math.tau*i/48))) for i in range(48)]
            made.append(tube(name+'_HairTie',pts,.0035*s['scale'],ties,rig,True))
    return made

def proportion(cfg,s,rig,objects):
    neck=s['neck'];bz=cfg['body_z'];hw=cfg['head_width'];hz=cfg['head_z'];bw=cfg['body_width']
    def warp(co):
        p=co.copy();t=smooth((p.z-(neck-.035))/.080);jaw=smooth(((s['ez']-p.z)/s['scale']-.015)/.13)
        width=bw*(1-t)+hw*(1+(cfg['jaw']-1)*jaw)*t
        p.x=s['cx']+(p.x-s['cx'])*width;p.y=s['cy']+(p.y-s['cy'])*(bw*(1-t)+.5*(hw+hz)*t)
        p.z=p.z*bz if p.z<neck else neck*bz+(p.z-neck)*hz
        return p
    for obj in objects:
        if obj.type!='MESH':continue
        if obj.data.shape_keys:
            for key in obj.data.shape_keys.key_blocks:
                for v in key.data:v.co=warp(v.co)
        else:
            for v in obj.data.vertices:v.co=warp(v.co)
        obj.data.update()
    activate(rig);bpy.ops.object.mode_set(mode='EDIT')
    for bone in rig.data.edit_bones:bone.head=warp(bone.head);bone.tail=warp(bone.tail)
    bpy.ops.object.mode_set(mode='OBJECT')
    return float(warp(Vector((s['cx'],s['cy'],s['ez']))).z)

def normalize_weights(objects):
    changed=0;maximum_dropped=0.
    for obj in objects:
        for v in obj.data.vertices:
            weights=sorted([(g.group,g.weight) for g in v.groups if g.weight>1e-6],key=lambda p:p[1],reverse=True)
            assert weights,obj.name+' has an unweighted vertex'
            if len(weights)<=4 and abs(sum(w for _,w in weights)-1)<1e-6:continue
            maximum_dropped=max(maximum_dropped,sum(w for _,w in weights[4:]));kept=weights[:4];total=sum(w for _,w in kept)
            for g in list(v.groups):obj.vertex_groups[g.group].remove([v.index])
            for index,w in kept:obj.vertex_groups[index].add([v.index],w/total,'REPLACE')
            changed+=1
    return dict(max_influences=4,normalized_vertices=changed,maximum_discarded_weight=maximum_dropped)

def finish_existing(name):
    folder=OUT/name;path=folder/(name+'.blend');bpy.ops.wm.open_mainfile(filepath=str(path));bpy.context.preferences.filepaths.save_version=0
    rig=bpy.data.objects[name+'_Rig'];objects=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig]
    report=json.loads((folder/'Character.json').read_text(encoding='utf8'));report['skinning']=normalize_weights(objects)
    (folder/'Character.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
    bpy.ops.wm.save_as_mainfile(filepath=str(path));print('SKINNING_FINISHED',name,report['skinning'],flush=True)

def render_character(name,eye_z,height,scale):
    sc=bpy.context.scene;cam=sc.camera;sc.cycles.samples=32;folder=OUT/'Review'/name;folder.mkdir(parents=True,exist_ok=True)
    cam.data.ortho_scale=height*1.18;target=Vector((0,0,height*.50));cam.location=(.25,-5,height*.57);cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();sc.render.resolution_x=760;sc.render.resolution_y=960;sc.render.filepath=str(folder/'FullBody.png');bpy.ops.render.render(write_still=True)
    cam.data.ortho_scale=.70*scale;sc.render.resolution_x=860;sc.render.resolution_y=860;target=Vector((.025,0,eye_z+.035*scale))
    for label,a in [('Front',0),('ThreeQuarter',math.pi/4),('Profile',math.pi/2)]:
        cam.location=target+Vector((4*math.sin(a),-4*math.cos(a),.025));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();sc.render.filepath=str(folder/(label+'.png'));bpy.ops.render.render(write_still=True)

def build(name,render=True):
    cfg=CAST[name];base=cfg['source'];source=BASE/base/(base+'_RoundedHair_v2.blend');before=hashlib.sha256(source.read_bytes()).hexdigest();bpy.ops.wm.open_mainfile(filepath=str(source));bpy.context.preferences.filepaths.save_version=0
    s=SPECS[base];rig=bpy.data.objects[base+'_Rig'];head=bpy.data.objects[base+'_Face_Quad'];body=bpy.data.objects[base+'_GarmentsBody']
    groom(name,cfg,s,rig,head);palette(name,cfg,s,body);complexion(name,cfg,s,[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig]);accessories(name,cfg,s,rig)
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig];eye_z=proportion(cfg,s,rig,objects)
    skinning=normalize_weights(objects)
    for o in [rig]+objects:
        if o.name.startswith(base+'_'):o.name=name+o.name[len(base):]
    for m in bpy.data.materials:
        if m.name.startswith(base+' /'):m.name=name+m.name[len(base):]
    rig.name=name+'_Rig';height=max(v.co.z for o in objects for v in o.data.vertices)
    report=dict(character=name,role=cfg['role'],hairstyle=cfg['style'],source=str(source),source_sha256=before,height_m=height,eye_z=eye_z,scale=s['scale']*cfg['head_z'],cx=s['cx'],cy=s['cy'],bones=len(rig.data.bones),expressions=[k.name for k in head.data.shape_keys.key_blocks[1:]],objects=[o.name for o in objects],skinning=skinning,review_only=True,unity_integrated=False,build_produced=False)
    folder=OUT/name;folder.mkdir(parents=True,exist_ok=True);(folder/'Character.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
    sc=bpy.context.scene;sc.camera.data.ortho_scale=height*1.18;target=Vector((0,0,height*.50));sc.camera.location=(.25,-5,height*.57);sc.camera.rotation_euler=(target-sc.camera.location).to_track_quat('-Z','Y').to_euler()
    bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(folder/(name+'.blend')));assert hashlib.sha256(source.read_bytes()).hexdigest()==before
    print('CHARACTER_READY',json.dumps({k:v for k,v in report.items() if k!='objects'},ensure_ascii=False),flush=True)
    if render:render_character(name,eye_z,height,report['scale'])

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--name',choices=CAST,required=True);p.add_argument('--no-render',action='store_true');p.add_argument('--finish-existing',action='store_true');a=p.parse_args(sys.argv[sys.argv.index('--')+1:])
    if a.finish_existing:finish_existing(a.name)
    else:build(a.name,not a.no_render)
