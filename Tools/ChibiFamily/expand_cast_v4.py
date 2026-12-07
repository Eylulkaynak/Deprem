"""Ten new Cyprus-resident fictional characters, derived from the accepted family.

Offline Blender authoring. This module never writes to previous packs or Assets.
"""
from __future__ import annotations
import bpy,bmesh,math,pathlib,sys,json,argparse,hashlib
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=pathlib.Path(__file__).resolve().parents[2]
OUT=ROOT/'ArtDirection/ChibiFamily_Cyprus_v4'
BASE=ROOT/'ArtDirection/ChibiFamily_RoundedHair_v2'
sys.path.insert(0,str(pathlib.Path(__file__).parent))
import expand_cast_v3 as family
from author_family import SPECS,activate,mesh,mat,rgba,smooth,recalc
from rounded_hair_v2 import new_scalp,head_surface,on_head,lock,catmull
from expand_cast_v3 import blob,tube,skin_to,tapered_tail,world

def spec(source,role,style,skin,hair,cloth,**kw):
    data=dict(source=source,role=role,style=style,skin=skin,hair=hair,brows=hair,iris='#57442C',cloth=cloth,body_z=1.,body_width=1.,head_z=1.,head_width=1.,jaw=1.)
    data.update(kw);return data

CAST={
 'Doga':spec('Ece','Kız çocuk','low_pigtails','#E3B28B','#684332','#D98C77',display='Doğa',accent='#F0C18C',pattern='pocket',body_z=.92,body_width=.96,head_z=.98,head_width=1.045,jaw=1.045,freckles=True),
 'Ege':spec('Can','Erkek çocuk','low_side_wave','#D6A176','#493226','#619AAE',display='Ege',accent='#E1D5B8',pattern='sleeves',body_z=1.04,body_width=.98,head_z=1.03,head_width=.98,jaw=.97,iris='#74603D'),
 'Lara':spec('Ece','Kız çocuk','rounded_bob','#F0C29D','#764F35','#D6AC52',display='Lara',accent='#F4D8A0',pattern='chest',body_z=.99,body_width=1.035,head_z=.97,head_width=1.045,jaw=1.03,clip=True,iris='#6F6945'),
 'Bora':spec('Can','Erkek çocuk','soft_tousle','#BE8E68','#30251F','#7D9A7A',display='Bora',accent='#E5D9B7',pattern='stripes',body_z=1.065,body_width=1.045,head_z=1.01,head_width=1.01,jaw=1.04,glasses='teal'),
 'Selin':spec('Baba','Genç kadın','shoulder_waves','#D7A77F','#423027','#83AAA2',display='Selin',accent='#E6D7B8',pattern='none',pants='#BBA887',body_z=.84,body_width=.86,head_z=.99,head_width=.96,jaw=.96,buttons=True,earrings=True),
 'Ozan':spec('Baba','Genç erkek','curtains','#C79269','#59402E','#536F8B',display='Ozan',accent='#DAD0B7',pattern='stripes',pants='#8C8170',body_z=.89,body_width=.91,head_z=1.03,head_width=.985,jaw=.97),
 'Aylin':spec('Baba','Yetişkin kadın','soft_pixie','#E4B58C','#543627','#C38B7E',display='Aylin',accent='#E9DCC1',pattern='none',pants='#545F69',body_z=.94,body_width=.92,head_z=1.015,head_width=1.01,jaw=.96,collar=True,buttons=True,earrings=True,iris='#717247'),
 'Cem':spec('Baba','Yetişkin erkek','cropped_part','#BD8962','#3C2D24','#C1B28F',display='Cem',accent='#EAE0C6',pattern='none',pants='#51706E',body_z=1.045,body_width=1.09,head_z=1.045,head_width=1.025,jaw=1.075,collar=True,buttons=True,chin_beard=True),
 'Meral':spec('Baba','Orta yaşlı kadın','curly_bob','#D5A780','#72523E','#8D839E',display='Meral',accent='#BFB5C8',pattern='panel',pants='#536963',body_z=.90,body_width=1.06,head_z=.98,head_width=1.06,jaw=1.04,buttons=True,earrings=True),
 'Rauf':spec('Baba','Orta yaşlı erkek','receding_sweep','#D2A078','#8B8174','#829377',display='Rauf',brows='#645848',accent='#DAD1B7',pattern='none',pants='#88745F',body_z=1.015,body_width=1.06,head_z=1.055,head_width=1.00,jaw=1.07,glasses='bronze',collar=True,buttons=True),
}

def cap(name,s,bvh,m,front=.15,back=-.058):
    n=112;rows=30;vs=[];fs=[]
    for inner in (False,True):
        for j in range(rows+1):
            t=j/rows
            for i in range(n):
                a=math.tau*i/n;aa=(a+math.pi)%math.tau-math.pi;f=1-smooth((abs(aa)-.55)/1.43)
                low=back+(front-back)*f+f*.004*math.cos(3*aa)
                z=low+(.233-low)*t;dist=-.015 if inner else .002+.009*math.sin(math.pi*t)
                p,normal=on_head(bvh,s,a,z,dist)
                if not inner:p.z+=.013*s['scale']*t**6
                vs.append(p)
    stride=(rows+1)*n
    for side in range(2):
        off=side*stride
        for j in range(rows):
            for i in range(n):
                q=(off+j*n+i,off+j*n+(i+1)%n,off+(j+1)*n+(i+1)%n,off+(j+1)*n+i);fs.append(q if side==0 else tuple(reversed(q)))
        fs.append(tuple(off+rows*n+i for i in (range(n) if side==0 else reversed(range(n)))))
    for i in range(n):fs.append((i,(i+1)%n,stride+(i+1)%n,stride+i))
    return mesh(name+'_Scalp',vs,fs,m)

def bob_shell(name,s,m,length=.16,width=.195,wave=.003):
    # Closed, thick curved sheet wrapping around the back and both temples.
    ns=80;nr=30;vs=[];fs=[]
    for inner in (False,True):
        for j in range(nr+1):
            t=j/nr
            for i in range(ns+1):
                a=1.02+(math.tau-2.04)*i/ns
                radius=.145*(1-t)+(width-.010*t**5)*t+wave*math.sin(5*a+5*t)*math.sin(math.pi*t)
                if inner:radius-=.035
                z=.173*(1-t)-length*t+.012*math.cos(a*2)*t**4
                vs.append(world(s,(radius*math.sin(a),.013-radius*.94*math.cos(a),z)))
    stride=(ns+1)*(nr+1)
    for side in range(2):
        off=side*stride
        for j in range(nr):
            for i in range(ns):
                q=(off+j*(ns+1)+i,off+j*(ns+1)+i+1,off+(j+1)*(ns+1)+i+1,off+(j+1)*(ns+1)+i);fs.append(q if side==0 else tuple(reversed(q)))
    for j in (0,nr):
        for i in range(ns):
            k=j*(ns+1)+i;fs.append((k,k+1,stride+k+1,stride+k))
    for i in (0,ns):
        for j in range(nr):
            k=j*(ns+1)+i;fs.append((k,k+ns+1,stride+k+ns+1,stride+k))
    obj=mesh(name+'_HairHem',vs,fs,m);recalc(obj.data);activate(obj)
    bevel=obj.modifiers.new('Round the hair hem','BEVEL');bevel.width=.013*s['scale'];bevel.segments=5;bevel.limit_method='ANGLE';bevel.angle_limit=.42;bpy.ops.object.modifier_apply(modifier=bevel.name)
    return obj

def groom(name,cfg,s,rig,head):
    bpy.data.objects.remove(bpy.data.objects[cfg['source']+'_RoundedHair'],do_unlink=True)
    m=mat(name+' / soft hair',cfg['hair'],.68);m.node_tree.nodes['Principled BSDF'].inputs['Specular IOR Level'].default_value=.20
    bvh=head_surface(head);style=cfg['style'];front={'rounded_bob':.155,'soft_tousle':.133,'curly_bob':.145,'receding_sweep':.188,'cropped_part':.140,'low_pigtails':.125,'soft_pixie':.130}.get(style,.150)
    parts=[cap(name,s,bvh,m,front,back=-.028 if style=='soft_pixie' else -.058)]
    def strand(label,path,w=.030,d=.012):parts.append(lock(name+'_'+label,s,bvh,m,path,w,d))
    def part_fringe(w=.031):
        for sign in (-1,1):strand('PartedFringe',[(sign*.06,.228),(sign*.28,.209),(sign*.58,.165),(sign*.91,.112),(sign*1.19,.055)],w,.011)
    if style=='low_pigtails':
        strand('CurvedFringe',[(-.7,.220),(-.4,.193),(.0,.160),(.45,.131),(.95,.085)],.036,.010)
        for sign in (-1,1):
            parts.append(blob(name+'_TailRoot',s,(sign*.157,.060,.055),(.044,.043,.052),m))
            parts.append(tapered_tail(name+'_LowTail',s,m,[(sign*.151,.052,.082),(sign*.197,.076,.035),(sign*.220,.090,-.038),(sign*.202,.100,-.111)],.045,.040))
    elif style=='low_side_wave':
        strand('SideWave',[(-.85,.218),(-.5,.203),(.0,.177),(.60,.130),(1.18,.058)],.033,.013)
        strand('LowWave',[(-.62,.210),(-.32,.228),(.15,.226),(.73,.198),(1.20,.139)],.034,.017)
    elif style=='rounded_bob':
        parts.append(bob_shell(name,s,m,.164,.195))
        for angle in (-.58,-.20,.20,.58):strand('RoundBang',[(angle*.75,.216),(angle*.9,.184),(angle,.146),(angle*1.08,.112)],.034,.010)
    elif style=='soft_tousle':
        strand('WaveA',[(-1.2,.105),(-.9,.158),(-.54,.201),(-.10,.225),(.55,.204)],.037,.019)
        strand('WaveB',[(-.50,.134),(-.15,.177),(.21,.221),(.55,.218),(1.10,.159)],.040,.019)
        strand('WaveC',[(.20,.125),(.59,.154),(.88,.192),(1.6,.200),(2.1,.165)],.034,.015)
    elif style=='shoulder_waves':
        parts.append(bob_shell(name,s,m,.235,.186,.010));part_fringe(.036)
        for sign in (-1,1):
            parts.append(tapered_tail(name+'_SideWave',s,m,[(sign*.135,.015,.155),(sign*.174,.000,.065),(sign*.196,.010,-.065),(sign*.202,.035,-.185),(sign*.170,.065,-.285)],.049,.044))
            parts.append(tapered_tail(name+'_BackWave',s,m,[(sign*.140,.090,.135),(sign*.185,.105,.025),(sign*.205,.110,-.105),(sign*.185,.115,-.240)],.042,.044))
    elif style=='curtains':
        part_fringe(.040)
        for sign in (-1,1):strand('TempleWave',[(sign*.38,.218),(sign*.86,.200),(sign*1.3,.139),(sign*1.55,.040)],.027,.014)
    elif style=='soft_pixie':
        strand('LongPixieFringe',[(-.72,.224),(-.4,.197),(.0,.160),(.50,.111),(.99,.066)],.040,.011)
        strand('PixieCrown',[(-1.0,.167),(-.8,.212),(-.2,.228),(.5,.219),(1.2,.170)],.026,.012)
    elif style=='cropped_part':
        strand('ShortPart',[(-.86,.212),(-.42,.192),(.02,.171),(.56,.130),(1.05,.08)],.026,.009)
        strand('ShortCrown',[(-.9,.18),(-.5,.216),(.1,.228),(.8,.204),(1.5,.15)],.028,.011)
    elif style=='curly_bob':
        parts.append(bob_shell(name,s,m,.140,.185,.005))
        for row,(z,count,r) in enumerate([(-.130,13,.040),(-.080,14,.041),(-.030,13,.042),(.020,14,.042),(.070,14,.043),(.120,16,.043),(.165,15,.045),(.205,11,.043),(.230,6,.039)]):
            for i in range(count):
                a=(1.00+(math.tau-2.0)*(i+.42*(row%2))/(count-1+.42*(row%2))) if z<.12 else math.tau*(i+.45*(row%2))/count
                if z<.12:center=(.175*math.sin(a),.013-.169*math.cos(a),z+.008*math.sin(2.2*i+.9*row))
                else:
                    p,n=on_head(bvh,s,a,min(.231,z+.003*math.sin(i)),-.009);center=((p.x-s['cx'])/s['scale'],(p.y-s['cy'])/s['scale'],(p.z-s['ez'])/s['scale'])
                parts.append(blob(name+'_SoftCurl',s,center,(r,r*.93,r*.92),m))
    elif style=='receding_sweep':
        for sign in (-1,1):strand('RecedingSide',[(sign*.35,.224),(sign*.80,.195),(sign*1.2,.139),(sign*1.6,.063),(sign*2.0,.008)],.025,.008)
        strand('LowCrown',[(.1,.202),(.1,.224),(1.7,.226),(2.7,.195)],.028,.009)
    activate(parts[0])
    for part in parts:part.select_set(True)
    bpy.ops.object.join();hair=bpy.context.object;hair.name=name+'_RoundedHair';recalc(hair.data)
    rem=hair.modifiers.new('Joined soft groom','REMESH');rem.mode='VOXEL';rem.voxel_size=.0018*s['scale'];rem.use_smooth_shade=True;bpy.ops.object.modifier_apply(modifier=rem.name)
    polish=hair.modifiers.new('Rounded finish','SMOOTH');polish.factor=.5;polish.iterations=7;bpy.ops.object.modifier_apply(modifier=polish.name)
    # Only submillimetre detached voxel crumbs are removed; a detached hairstyle
    # is an error rather than something to silently discard.
    bm=bmesh.new();bm.from_mesh(hair.data);unseen=set(bm.verts);components=[]
    while unseen:
        stack=[unseen.pop()];component=[]
        while stack:
            v=stack.pop();component.append(v)
            for e in v.link_edges:
                other=e.other_vert(v)
                if other in unseen:unseen.remove(other);stack.append(other)
        components.append(component)
    tiny=[v for part in components if len(part)<25 for v in part]
    if tiny:bmesh.ops.delete(bm,geom=tiny,context='VERTS')
    bm.to_mesh(hair.data);bm.free()
    tri=sum(len(p.vertices)-2 for p in hair.data.polygons);d=hair.modifiers.new('Hair triangle budget','DECIMATE');d.ratio=min(1,(11000 if style in ('shoulder_waves','curly_bob') else 9000)/tri);d.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=d.name)
    recalc(hair.data)
    for p in hair.data.polygons:p.use_smooth=True;p.material_index=0
    hair.data.materials.clear();hair.data.materials.append(m);skin_to(hair,rig)
    return hair

def wardrobe(name,cfg,s,body):
    family.palette(name,cfg,s,body)
    pattern=cfg.get('pattern','none')
    if pattern=='none':return
    # Interpolate rest-space coordinates, then evaluate the bands per pixel.
    # This prevents triangulated edges and keeps the pattern attached when posed.
    attr=body.data.attributes.new(name='V4_RestPosition',type='FLOAT_VECTOR',domain='POINT')
    for d,v in zip(attr.data,body.data.vertices):d.vector=v.co
    m=body.data.materials[0];n=m.node_tree.nodes;l=m.node_tree.links;p=n['Principled BSDF'];old=p.inputs['Base Color'].links[0].from_socket
    first_mix=next(node for node in n if node.type=='MIX_RGB' and node.blend_type=='MIX');cloth=first_mix.inputs[0].links[0].from_socket
    a=n.new('ShaderNodeAttribute');a.attribute_name='V4_RestPosition';sep=n.new('ShaderNodeSeparateXYZ');l.new(a.outputs['Vector'],sep.inputs[0])
    def op(kind,a,b=0):
        node=n.new('ShaderNodeMath');node.operation=kind
        for socket,value in zip(node.inputs,(a,b)):
            if isinstance(value,(float,int)):socket.default_value=value
            else:l.new(value,socket)
        return node.outputs[0]
    z=sep.outputs['Z'];x=op('ABSOLUTE',op('SUBTRACT',sep.outputs['X'],s['cx']))
    def band(lo,hi):return op('MULTIPLY',op('GREATER_THAN',z,lo),op('LESS_THAN',z,hi))
    if s['child']:
        if pattern=='pocket':region=op('MULTIPLY',band(.45,.54),op('LESS_THAN',x,.115))
        elif pattern=='chest':region=band(.60,.635)
        elif pattern=='sleeves':region=op('MULTIPLY',op('GREATER_THAN',x,.145),op('GREATER_THAN',z,.43))
        else:region=op('MAXIMUM',band(.575,.591),band(.620,.636))
    else:region=op('MAXIMUM',band(.985,1.008),band(1.075,1.098)) if pattern=='stripes' else op('MULTIPLY',band(.84,1.215),op('LESS_THAN',x,.053))
    mul=n.new('ShaderNodeMath');mul.operation='MULTIPLY';l.new(region,mul.inputs[0]);l.new(cloth,mul.inputs[1])
    mix=n.new('ShaderNodeMixRGB');l.new(mul.outputs[0],mix.inputs[0]);l.new(old,mix.inputs[1]);mix.inputs[2].default_value=rgba(cfg['accent']);l.new(mix.outputs[0],p.inputs['Base Color'])

def bind_facial_surface(obj,face):
    """Transfer face expressions and blended bone weights onto fitted facial hair."""
    face.data.calc_loop_triangles();triangles=[tuple(t.vertices) for t in face.data.loop_triangles]
    basis=face.data.shape_keys.key_blocks['Basis'];points=[v.co.copy() for v in basis.data]
    tree=BVHTree.FromPolygons(points,triangles,all_triangles=True);bindings=[]
    for v in obj.data.vertices:
        p,normal,index,distance=tree.find_nearest(v.co);ids=triangles[index];a,b,c=[points[i] for i in ids]
        e0=b-a;e1=c-a;q=p-a;d00=e0.dot(e0);d01=e0.dot(e1);d11=e1.dot(e1);d20=q.dot(e0);d21=q.dot(e1);den=d00*d11-d01*d01
        if abs(den)<1e-15:weights=(1.,0.,0.)
        else:
            u=(d11*d20-d01*d21)/den;w=(d00*d21-d01*d20)/den;raw=[max(0.,1-u-w),max(0.,u),max(0.,w)];total=sum(raw);weights=tuple(t/total for t in raw)
        bindings.append((ids,weights))
    neutral=[v.co.copy() for v in obj.data.vertices];obj.shape_key_add(name='Basis').value=0
    for source_key in face.data.shape_keys.key_blocks[1:]:
        key=obj.shape_key_add(name=source_key.name);key.value=0
        for i,(ids,weights) in enumerate(bindings):
            delta=sum(((source_key.data[j].co-points[j])*w for j,w in zip(ids,weights)),Vector());key.data[i].co=neutral[i]+delta
    source_groups={g.index:g.name for g in face.vertex_groups};obj.vertex_groups.clear();groups={}
    for i,(ids,weights) in enumerate(bindings):
        combined={}
        for j,w in zip(ids,weights):
            for g in face.data.vertices[j].groups:
                name=source_groups[g.group];combined[name]=combined.get(name,0)+w*g.weight
        kept=sorted(combined.items(),key=lambda p:p[1],reverse=True)[:4];total=sum(w for _,w in kept)
        for name,w in kept:
            if w<1e-7:continue
            if name not in groups:groups[name]=obj.vertex_groups.new(name=name)
            groups[name].add([i],w/total,'REPLACE')

def accessory_set(name,cfg,s,rig,head,body):
    if cfg.get('glasses'):
        frame=mat(name+' / frame','#3E6666' if cfg['glasses']=='teal' else '#73604A',.55)
        for sign in (-1,1):
            pts=[]
            for i in range(96):
                a=math.tau*i/96;u=math.copysign(abs(math.cos(a))**.72,math.cos(a));v=math.copysign(abs(math.sin(a))**.72,math.sin(a));x=sign*.061+.039*u;z=.030*v
                pts.append(world(s,(x,-.182+.032*(abs(x)/.105)**2,z)))
            tube(name+'_GlassesFrame',pts,.0024*s['scale'],frame,rig,True)
            tube(name+'_GlassesArm',[world(s,p) for p in [(sign*.100,-.153,.005),(sign*.141,-.107,.007),(sign*.172,-.038,.010),(sign*.175,-.015,-.008)]],.0020*s['scale'],frame,rig)
        tube(name+'_GlassesBridge',[world(s,(-.022+.044*i/20,-.183,.009+.009*math.sin(math.pi*i/20))) for i in range(21)],.0022*s['scale'],frame,rig)
    if cfg.get('earrings') and cfg['style'] not in ('shoulder_waves','curly_bob'):
        metal=mat(name+' / earrings','#C69D5F',.5)
        for side in (-1,1):
            obj=blob(name+'_Earring',s,(side*.174,-.013,-.063),(.0045,.004,.005),metal);skin_to(obj,rig)
    if cfg.get('clip'):
        metal=mat(name+' / coral hair clip','#CB806F',.7);p,n=on_head(head_surface(head),s,-1.13,.12,.030)
        center=((p.x-s['cx'])/s['scale'],(p.y-s['cy'])/s['scale'],(p.z-s['ez'])/s['scale']);obj=blob(name+'_HairClip',s,center,(.008,.009,.028),metal,-.25);skin_to(obj,rig)
    if cfg['style']=='low_pigtails':
        ties=mat(name+' / yellow hair ties','#E9BF66',.72)
        for side in (-1,1):
            obj=blob(name+'_HairTie',s,(side*.184,.020,.028),(.013,.009,.024),ties,side*.18);skin_to(obj,rig)
    if cfg.get('freckles'):
        pigment=mat(name+' / subtle freckles','#BA8461',.75);bvh=head_surface(head)
        for side in (-1,1):
            for x,z,r in [(.089,-.048,.0018),(.102,-.053,.0015),(.113,-.046,.0016)]:
                p,n,_,_=bvh.ray_cast(world(s,(side*x,-.5,z)),Vector((0,1,0)),s['scale'])
                if p:
                    c=((p.x-s['cx'])/s['scale'],(p.y-s['cy'])/s['scale']-.0006,(p.z-s['ez'])/s['scale']);obj=blob(name+'_Freckle',s,c,(r,.001,r),pigment);skin_to(obj,rig,'Cheek.L' if side>0 else 'Cheek.R')
    if cfg.get('chin_beard'):
        bvh=head_surface(head);vs=[];fs=[];rings=10;sides=56;m=mat(name+' / short chin beard',cfg['hair'],.85)
        for j in range(rings+1):
            r=max(.001,j/rings)
            for i in range(sides):
                a=math.tau*i/sides;x=.035*r*math.cos(a);z=-.123+.019*r*math.sin(a)
                p,n,_,_=bvh.ray_cast(world(s,(x,-.5,z)),Vector((0,1,0)),s['scale']);assert p is not None
                vs.append(p+n*(.0010+.0032*math.sin(math.pi*r))*s['scale'])
        for j in range(rings):
            for i in range(sides):fs.append((j*sides+i,j*sides+(i+1)%sides,(j+1)*sides+(i+1)%sides,(j+1)*sides+i))
        obj=mesh(name+'_ChinBeard',vs,fs,m);skin_to(obj,rig,'Jaw');bind_facial_surface(obj,head)
        for side in (-1,1):
            obj=blob(name+'_ShortMoustache',s,(side*.016,-.180,-.065),(.018,.006,.0055),m,side*.14);skin_to(obj,rig,'LipUpper');bind_facial_surface(obj,head)
    if cfg.get('collar') or cfg.get('buttons'):
        bvh=head_surface(body);m=mat(name+' / linen details',cfg['accent'],.83)
        def hit(x,z,offset=.003):
            p,n,_,_=bvh.ray_cast(Vector((s['cx']+x,-1,z)),Vector((0,1,0)),2)
            assert p is not None,('missing garment surface',x,z)
            return p+Vector((0,-offset,0))
        if cfg.get('collar'):
            for side in (-1,1):
                vs=[];fs=[];rows=8;cols=8
                for j in range(rows+1):
                    t=j/rows
                    for i in range(cols+1):
                        u=i/cols;x=side*((.018+.045*u)*(1-t)+(.032+.043*u)*t);z=s['neck']-.022-.030*u-t*(.055+.008*math.sin(math.pi*u));vs.append(hit(x,z,.006))
                for j in range(rows):
                    for i in range(cols):k=j*(cols+1)+i;fs.append((k,k+1,k+cols+2,k+cols+1))
                obj=mesh(name+'_SoftCollar',vs,fs,m);recalc(obj.data);activate(obj)
                sub=obj.modifiers.new('Soft collar corners','SUBSURF');sub.levels=2;bpy.ops.object.modifier_apply(modifier=sub.name)
                solid=obj.modifiers.new('Fabric thickness','SOLIDIFY');solid.thickness=.002;bpy.ops.object.modifier_apply(modifier=solid.name)
                skin_to(obj,rig,'Chest')
        if cfg.get('buttons'):
            for j in range(3):
                p=hit(0,s['neck']-.085-j*.037,.006)
                bpy.ops.mesh.primitive_uv_sphere_add(segments=20,ring_count=12,location=p);obj=bpy.context.object;obj.name=name+'_Button';obj.scale=(.0048,.003,.0048);bpy.ops.object.transform_apply(location=True,rotation=True,scale=True);obj.data.materials.append(m)
                for face in obj.data.polygons:face.use_smooth=True
                skin_to(obj,rig,'Chest')

def studio():
    sc=bpy.context.scene
    for obj in list(sc.objects):
        if obj.name.startswith('STUDIO_'):bpy.data.objects.remove(obj,do_unlink=True)
    sc.render.engine='CYCLES';sc.cycles.samples=32;sc.cycles.use_denoising=True
    sc.world=bpy.data.worlds.new('Warm ivory studio');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.72,.77,.82,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.25
    for name,loc,power,size,color in [('Key',(-3,-4,5),700,4,(1,.94,.87)),('Fill',(3,-3,3),180,4,(.90,.95,1)),('Rim',(0,3,4),450,3,(1,.93,.85))]:
        light=bpy.data.lights.new('STUDIO_'+name,'AREA');light.energy=power;light.size=size;light.color=color;obj=bpy.data.objects.new(light.name,light);sc.collection.objects.link(obj);obj.location=loc;obj.rotation_euler=(Vector((0,0,.8))-obj.location).to_track_quat('-Z','Y').to_euler()
    yz=[(-8,0),(.65,0)]+[(.65+1.2*math.sin(math.pi*.5*i/20),1.2*(1-math.cos(math.pi*.5*i/20))) for i in range(1,21)]+[(1.85,6)];vs=[];fs=[]
    for y,z in yz:vs.extend([(-8,y,z),(8,y,z)])
    for i in range(len(yz)-1):fs.append((2*i,2*i+1,2*i+3,2*i+2))
    floor=mesh('STUDIO_Cyclorama',vs,fs,mat('Ivory backdrop','#E8E1D4',.9))
    d=bpy.data.cameras.new('STUDIO_Camera');cam=bpy.data.objects.new(d.name,d);sc.collection.objects.link(cam);sc.camera=cam;d.type='ORTHO'
    sc.view_settings.view_transform='AgX';sc.view_settings.look='AgX - Medium High Contrast';sc.render.resolution_percentage=100;sc.render.image_settings.file_format='PNG'
    return cam

def camera(cam,target,distance,ortho):
    cam.location=Vector(target)+Vector(distance);cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler();cam.data.ortho_scale=ortho

def build(name,render=True):
    cfg=CAST[name];base=cfg['source'];source=BASE/base/(base+'_RoundedHair_v2.blend');before=hashlib.sha256(source.read_bytes()).hexdigest();bpy.ops.wm.open_mainfile(filepath=str(source));bpy.context.preferences.filepaths.save_version=0
    s=SPECS[base];rig=bpy.data.objects[base+'_Rig'];head=bpy.data.objects[base+'_Face_Quad'];body=bpy.data.objects[base+'_GarmentsBody']
    groom(name,cfg,s,rig,head);wardrobe(name,cfg,s,body);family.complexion(name,cfg,s,[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig]);accessory_set(name,cfg,s,rig,head,body)
    if cfg['style'] in ('rounded_bob','shoulder_waves','curly_bob'):
        # These silhouettes cover the ears; avoid skin patches poking through the groom.
        for obj in bpy.context.scene.objects:
            if obj.name.startswith(base+'_Ear.'):obj.hide_render=True;obj.hide_viewport=True
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig];eye_z=family.proportion(cfg,s,rig,objects);skinning=family.normalize_weights(objects)
    for obj in [rig]+objects:
        if obj.name.startswith(base+'_'):obj.name=name+obj.name[len(base):]
    for m in bpy.data.materials:
        if m.name.startswith(base+' /'):m.name=name+m.name[len(base):]
    rig.name=name+'_Rig';bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get();height=0.
    for obj in objects:
        ev=obj.evaluated_get(deps);me=ev.to_mesh();height=max(height,max((ev.matrix_world@v.co).z for v in me.vertices));ev.to_mesh_clear()
    folder=OUT/name;folder.mkdir(parents=True,exist_ok=True)
    report=dict(character=name,display_name=cfg['display'],role=cfg['role'],setting='Kıbrıs’ta yaşayan kurgusal karakter',hairstyle=cfg['style'],source=str(source),source_sha256=before,height_m=height,eye_z=eye_z,scale=s['scale']*cfg['head_z'],cx=s['cx'],cy=s['cy'],bones=len(rig.data.bones),expressions=[k.name for k in head.data.shape_keys.key_blocks[1:]],objects=[o.name for o in objects],skinning=skinning,review_only=True,unity_integrated=False,build_produced=False)
    (folder/'Character.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
    cam=studio();sc=bpy.context.scene;sc.render.resolution_x=760;sc.render.resolution_y=960;camera(cam,(s['cx'],0,height*.51),(.15,-5,.04),height*1.16)
    bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(folder/(name+'.blend')));assert hashlib.sha256(source.read_bytes()).hexdigest()==before
    print('READY',name,'height',round(height,3),flush=True)
    if render:
        target=OUT/'Review'/name;target.mkdir(parents=True,exist_ok=True);sc.render.filepath=str(target/'FullBody.png');bpy.ops.render.render(write_still=True)
        sc.render.resolution_x=800;sc.render.resolution_y=800
        for label,a in [('Front',0),('ThreeQuarter',math.pi/4),('Profile',math.pi/2)]:
            camera(cam,(s['cx'],s['cy'],eye_z+.025*s['scale']),(4*math.sin(a),-4*math.cos(a),.025),.68*s['scale']);sc.render.filepath=str(target/(label+'.png'));bpy.ops.render.render(write_still=True)

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--name',choices=CAST,required=True);p.add_argument('--no-render',action='store_true');a=p.parse_args(sys.argv[sys.argv.index('--')+1:]);build(a.name,not a.no_render)
