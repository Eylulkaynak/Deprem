"""Separate, reversible hair art revision. Never writes to the v1 pack or Unity.

Uses the approved v1 character/rig, and rebuilds only the hair in a new folder.
The scalp rim, soft forelocks and joined surface are actual editable 3D meshes.
"""
from __future__ import annotations
import bpy,bmesh,math,pathlib,sys,argparse,json,hashlib
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=pathlib.Path(__file__).resolve().parents[2]
BASE=ROOT/'ArtDirection/ChibiFamily'
OUT=ROOT/'ArtDirection/ChibiFamily_RoundedHair_v2'
sys.path.insert(0,str(pathlib.Path(__file__).parent))
from author_family import SPECS,activate,mesh,recalc,smooth

def head_surface(head):
    return BVHTree.FromPolygons([v.co for v in head.data.vertices],[tuple(p.vertices) for p in head.data.polygons])

def on_head(bvh,s,a,z,offset=0.):
    center=Vector((s['cx'],s['cy']+.012*s['scale'],s['ez']+z*s['scale']))
    ray=Vector((math.sin(a),-math.cos(a),0))
    p,n,_,_=bvh.ray_cast(center,ray,.50*s['scale'])
    if p is None:
        p=center+ray*.003*s['scale'];n=Vector((0,0,1))
    return p+n*offset*s['scale'],n

def new_scalp(name,s,bvh,material):
    # Its rim rises underneath the forelocks instead of forming a straight,
    # visible band. A closed inner wall seats the volume inside the skull.
    front={'Anne':.158,'Baba':.163,'Can':.131,'Ece':.136}[name]
    n=112;r=30;vs=[];fs=[]
    for inner in (False,True):
        for j in range(r+1):
            t=j/r
            for i in range(n):
                a=math.tau*i/n;aa=(a+math.pi)%math.tau-math.pi
                f=1-smooth((abs(aa)-.55)/1.43)
                low=-.058+(front+.058)*f
                low+=f*(.010*math.sin(2.2*aa)-.006*math.cos(4*aa))
                z=low+(.233-low)*t
                distance=-.014 if inner else (.002+.009*math.sin(math.pi*t))
                p,normal=on_head(bvh,s,a,z,distance)
                if not inner:p.z+=.013*s['scale']*t**6
                vs.append(p)
    stride=(r+1)*n
    for side in range(2):
        off=side*stride
        for j in range(r):
            for i in range(n):
                q=(off+j*n+i,off+j*n+(i+1)%n,off+(j+1)*n+(i+1)%n,off+(j+1)*n+i)
                fs.append(q if side==0 else tuple(reversed(q)))
        fs.append(tuple(off+r*n+i for i in (range(n) if side==0 else reversed(range(n)))))
    for i in range(n):fs.append((i,(i+1)%n,stride+(i+1)%n,stride+i))
    return mesh(name+'_NewScalp',vs,fs,material)

def catmull(values,t):
    k=min(len(values)-2,int(t*(len(values)-1)));u=t*(len(values)-1)-k
    p0=Vector(values[max(0,k-1)]);p1=Vector(values[k]);p2=Vector(values[k+1]);p3=Vector(values[min(len(values)-1,k+2)])
    return .5*((2*p1)+(-p0+p2)*u+(2*p0-5*p1+4*p2-p3)*u*u+(-p0+3*p1-3*p2+p3)*u*u*u)

def lock(name,s,bvh,material,path,width,depth):
    # Angular paths follow the actual skull. Elliptical sections give broad,
    # rounded locks with buried ends, rather than pointed spikes or tubes.
    rings=40;sides=20;vs=[];fs=[]
    centers=[];normals=[]
    for j in range(rings+1):
        t=j/rings;a,z=catmull(path,t);p,n=on_head(bvh,s,a,z,.002+.005*math.sin(math.pi*t));centers.append(p);normals.append(n)
    for j,p in enumerate(centers):
        t=j/rings;tangent=(centers[min(rings,j+1)]-centers[max(0,j-1)]).normalized()
        normal=normals[j];across=normal.cross(tangent).normalized();normal=tangent.cross(across).normalized()
        taper=math.sin(math.pi*t)**.38
        w=(.003+width*taper)*s['scale'];d=(.002+depth*taper)*s['scale']
        for i in range(sides):
            a=math.tau*i/sides;vs.append(p+across*(w*math.cos(a))+normal*(d*math.sin(a)))
    for j in range(rings):
        for i in range(sides):fs.append((j*sides+i,j*sides+(i+1)%sides,(j+1)*sides+(i+1)%sides,(j+1)*sides+i))
    fs.extend([tuple(reversed(range(sides))),tuple(rings*sides+i for i in range(sides))])
    return mesh(name,vs,fs,material)

def lower_hair_from_body(name,s,material):
    if name!='Anne':return None
    body=bpy.data.objects[name+'_GarmentsBody']
    image=next(n.image for m in body.data.materials for n in m.node_tree.nodes if n.type=='TEX_IMAGE' and n.image)
    pixels=np.array(image.pixels[:],dtype=np.float32).reshape(image.size[1],image.size[0],4)
    uv=body.data.uv_layers.active;selected=set()
    for p in body.data.polygons:
        center=sum((body.data.vertices[i].co for i in p.vertices),Vector())/len(p.vertices)
        x=(center.x-s['cx'])/s['scale'];y=(center.y-s['cy'])/s['scale'];z=(center.z-s['ez'])/s['scale']
        if z<-.38 or (abs(x)<.105 and y<.065):continue
        colors=[]
        for i in p.loop_indices:
            u,v=uv.data[i].uv;colors.append(pixels[max(0,min(image.size[1]-1,int(v*(image.size[1]-1)))),max(0,min(image.size[0]-1,int(u*(image.size[0]-1)))),:3])
        c=np.mean(colors,axis=0)
        brown=c[2]<c[1]*.88 and c[1]<c[0]*.95
        old_highlight=z>-.22 and y>.02 and abs(x)>.14 and c[2]<c[1]*1.05
        if c.mean()<.43 and (brown or old_highlight):selected.add(p.index)
    bm=bmesh.new();bm.from_mesh(body.data);bm.faces.ensure_lookup_table();faces={bm.faces[i] for i in selected}
    for _ in range(2):
        adjacent={other for f in faces for e in f.edges for other in e.link_faces}
        faces|={f for f in adjacent if f.calc_center_median().z>s['ez']-.37*s['scale'] and (abs(f.calc_center_median().x-s['cx'])>.11*s['scale'] or f.calc_center_median().y>s['cy']+.065*s['scale'])}
    selected={f.index for f in faces};bm.free()
    assert 20<len(selected)<len(body.data.polygons)*.30,'Unexpected nape-hair selection'
    # Keep the connected collar topology. The small border is tucked under
    # the new hem along with the old hair, instead of deleting clothing faces
    # or leaving the original border as a ring of protruding triangles.
    body.data.materials.append(material);slot=len(body.data.materials)-1
    mask=body.data.attributes.new(name='V2_NapeHair',type='INT',domain='FACE')
    for p in body.data.polygons:
        mask.data[p.index].value=int(p.index in selected)
        if p.index in selected:p.material_index=slot
    print('NAPE_HAIR_FACES',len(selected),flush=True)
    return None

def nape_lock(name,s,material,path,width=.05,depth=.04):
    rings=44;sides=24;vs=[];fs=[];centers=[catmull(path,j/rings) for j in range(rings+1)]
    for j,p in enumerate(centers):
        t=j/rings;tangent=(centers[min(rings,j+1)]-centers[max(0,j-1)]).normalized();normal=Vector((0,-1,0));across=normal.cross(tangent).normalized();normal=tangent.cross(across).normalized()
        taper=math.sin(math.pi*t)**.5;w=.015+width*taper;d=.012+depth*taper
        for i in range(sides):
            a=math.tau*i/sides;q=p+across*w*math.cos(a)+normal*d*math.sin(a);vs.append((s['cx']+q.x*s['scale'],s['cy']+q.y*s['scale'],s['ez']+q.z*s['scale']))
    for j in range(rings):
        for i in range(sides):fs.append((j*sides+i,j*sides+(i+1)%sides,(j+1)*sides+(i+1)%sides,(j+1)*sides+i))
    fs.extend([tuple(reversed(range(sides))),tuple(rings*sides+i for i in range(sides))])
    return mesh(name,vs,fs,material)

def bob_volume(name,s,material):
    # A broad connected hem joins the waves into a bob, rather than letting
    # two tube-like pieces hang independently beside the face.
    profile=[(-.231,.004,.004),(-.223,.115,.035),(-.202,.187,.071),(-.158,.222,.102),(-.080,.230,.115),(.020,.214,.119),(.100,.170,.099),(.160,.095,.050),(.178,.010,.008)]
    rings=64;sides=96;vs=[];fs=[]
    for j in range(rings+1):
        z,rx,ry=catmull(profile,j/rings);rx=max(.003,rx);ry=max(.003,ry)
        for i in range(sides):
            a=math.tau*i/sides;x=rx*math.sin(a);y=.085-ry*math.cos(a)
            vs.append((s['cx']+x*s['scale'],s['cy']+y*s['scale'],s['ez']+z*s['scale']))
    for j in range(rings):
        for i in range(sides):fs.append((j*sides+i,j*sides+(i+1)%sides,(j+1)*sides+(i+1)%sides,(j+1)*sides+i))
    fs.extend([tuple(reversed(range(sides))),tuple(rings*sides+i for i in range(sides))])
    return mesh(name+'_BobVolume',vs,fs,material)

def build(name):
    source=BASE/name/(name+'.blend');source_hash=hashlib.sha256(source.read_bytes()).hexdigest()
    bpy.ops.wm.open_mainfile(filepath=str(source));bpy.context.preferences.filepaths.save_version=0
    s=SPECS[name];rig=bpy.data.objects[name+'_Rig'];head=bpy.data.objects[name+'_Face_Quad'];hair=bpy.data.objects[name+'_SculptedHair'];old_scalp=bpy.data.objects[name+'_Scalp'];material=hair.data.materials[0]
    bvh=head_surface(head)
    for modifier in list(hair.modifiers):hair.modifiers.remove(modifier)
    if name=='Anne':
        # Replace the fragile lower shell with broad, solid S-shaped locks.
        bm=bmesh.new();bm.from_mesh(hair.data);bmesh.ops.bisect_plane(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),plane_co=(0,0,s['ez']+.018*s['scale']),plane_no=(0,0,1),clear_inner=True,clear_outer=False,dist=.000001)
        bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=0);bm.to_mesh(hair.data);bm.free();recalc(hair.data)
    # The old sculpt is a very thin closed shell. Give it real hidden volume
    # before relaxation so rounding cannot perforate the locks.
    activate(hair);inflate=hair.modifiers.new('Solid sculpt thickness','DISPLACE');inflate.strength=.006*s['scale'];inflate.mid_level=0.;inflate.direction='NORMAL';bpy.ops.object.modifier_apply(modifier=inflate.name)
    nape=lower_hair_from_body(name,s,material)
    if nape:
        activate(hair);nape.select_set(True);bpy.ops.object.join()
    # Smooth the source's coarse cut corners before resampling the surface.
    activate(hair);m=hair.modifiers.new('Round original clumps','SMOOTH');m.factor=.62;m.iterations=12 if name=='Anne' else 7;bpy.ops.object.modifier_apply(modifier=m.name)
    sub=hair.modifiers.new('Soft clump curvature','SUBSURF');sub.levels=1;sub.render_levels=1;bpy.ops.object.modifier_apply(modifier=sub.name)
    parts=[hair,new_scalp(name,s,bvh,material)]
    if name=='Anne':
        parts.append(bob_volume(name,s,material))
        for sign in (-1,1):
            path=[(sign*.142,.055,.137),(sign*.180,.060,.065),(sign*.204,.045,-.025),(sign*.224,.000,-.113),(sign*.224,-.025,-.165),(sign*.190,-.010,-.205)]
            parts.append(nape_lock(name+'_SoftWave'+str(sign),s,material,path,.045,.028))
            path=[(sign*.100,.155,.105),(sign*.158,.145,-.015),(sign*.180,.125,-.120),(sign*.135,.100,-.200)]
            parts.append(nape_lock(name+'_BackWave'+str(sign),s,material,path,.043,.032))
        parts.append(lock(name+'_SweptFringe',s,bvh,material,[(-1.,.228),(-.45,.214),(.0,.190),(.38,.158),(.78,.108),(1.12,.035)],.042,.014))
        parts.append(lock(name+'_LeftFringe',s,bvh,material,[(-1.,.228),(-.85,.190),(-.94,.141),(-1.12,.080),(-1.32,.018)],.030,.012))
    elif name=='Baba':
        parts.append(lock(name+'_SweptFringe',s,bvh,material,[(-.9,.230),(-.42,.209),(.0,.177),(.40,.144),(.88,.092)],.034,.013))
    bpy.data.objects.remove(old_scalp,do_unlink=True)
    activate(hair)
    for p in parts:p.select_set(True)
    bpy.ops.object.join();hair.name=name+'_RoundedHair'
    # Merge the rim and locks into a continuous rounded surface; keep shadow
    # casting and the scene's original lighting untouched.
    remesh=hair.modifiers.new('Continuous hair volume','REMESH');remesh.mode='VOXEL';remesh.voxel_size=.0017*s['scale'];remesh.use_smooth_shade=True;bpy.ops.object.modifier_apply(modifier=remesh.name)
    m=hair.modifiers.new('Soften sculpt transitions','SMOOTH');m.factor=.62;m.iterations=12;bpy.ops.object.modifier_apply(modifier=m.name)
    # Small detached flakes from the old scalp should not become stray hair.
    bm=bmesh.new();bm.from_mesh(hair.data);unseen=set(bm.verts);components=[]
    while unseen:
        start=unseen.pop();component={start};todo=[start]
        while todo:
            v=todo.pop()
            for edge in v.link_edges:
                other=edge.other_vert(v)
                if other in unseen:unseen.remove(other);component.add(other);todo.append(other)
        components.append(component)
    largest=max(len(c) for c in components)
    bmesh.ops.delete(bm,geom=[v for c in components if len(c)<max(80,largest*.01) for v in c],context='VERTS');bm.to_mesh(hair.data);bm.free()
    before=sum(len(p.vertices)-2 for p in hair.data.polygons);target=10500 if name=='Anne' else 8500
    d=hair.modifiers.new('Review mesh budget','DECIMATE');d.ratio=min(1,target/before);d.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=d.name)
    recalc(hair.data)
    for p in hair.data.polygons:p.use_smooth=True;p.material_index=0
    hair.data.materials.clear();hair.data.materials.append(material)
    if name=='Anne':
        body=bpy.data.objects[name+'_GarmentsBody'];mask=body.data.attributes['V2_NapeHair'];adjacent=[[] for v in body.data.vertices]
        for p in body.data.polygons:
            for i in p.vertices:adjacent[i].append(mask.data[p.index].value)
        volume=head_surface(hair);moved=body.data.attributes.new(name='V2_HairVertexAdjusted',type='INT',domain='POINT')
        for v in body.data.vertices:
            if not adjacent[v.index] or not any(adjacent[v.index]):continue
            hit,n,_,_=volume.find_nearest(v.co)
            if (v.co-hit).dot(n)>.0001:
                v.co=hit-n*.003*s['scale'];moved.data[v.index].value=1
        body.data.update()
    hair.vertex_groups.clear();hair.vertex_groups.new(name='Head').add(list(range(len(hair.data.vertices))),1.,'REPLACE');hair.parent=rig
    mod=hair.modifiers.new('Head skin','ARMATURE');mod.object=rig
    # Retain v1 texture and shader properties on everything except the groom.
    shader=material.node_tree.nodes.get('Principled BSDF');shader.inputs['Roughness'].default_value=.66
    if 'Specular IOR Level' in shader.inputs:shader.inputs['Specular IOR Level'].default_value=.22
    folder=OUT/name;folder.mkdir(parents=True,exist_ok=True)
    report=dict(character=name,revision='rounded hair v2',base_file=str(source),base_sha256=source_hash,hair_triangles=sum(len(p.vertices)-2 for p in hair.data.polygons),head_bone_weight=1.,unity_integrated=False,build_produced=False)
    report['objects']=[o.name for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig]
    (folder/'Revision.json').write_text(json.dumps(report,indent=2),encoding='utf8')
    hair['revision']='RoundedHair_v2';bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(folder/(name+'_RoundedHair_v2.blend')))
    assert hashlib.sha256(source.read_bytes()).hexdigest()==source_hash
    print('ROUNDED_HAIR_READY',json.dumps({k:v for k,v in report.items() if k!='objects'}),flush=True)
    return s

def render_views(name):
    s=SPECS[name];sc=bpy.context.scene;cam=sc.camera;target=Vector((s['cx'],s['cy'],s['ez']+.06*s['scale']))
    folder=OUT/'Review'/name;folder.mkdir(parents=True,exist_ok=True)
    if name=='Anne':
        sc.render.filepath=str(folder/'FullBody.png');bpy.ops.render.render(write_still=True)
        target.z=s['ez']-.005*s['scale']
    sc.render.resolution_x=900;sc.render.resolution_y=900;sc.render.resolution_percentage=100;sc.cycles.samples=32;cam.data.ortho_scale=.64*s['scale'];folder=OUT/'Review'/name;folder.mkdir(parents=True,exist_ok=True)
    if name=='Anne':cam.data.ortho_scale=.78*s['scale']
    angles=[('Front',0),('ThreeQuarter',math.pi/4),('Profile',math.pi/2)]
    if name=='Anne':angles.append(('Back',math.pi))
    for label,angle in angles:
        cam.location=target+Vector((4*math.sin(angle),-4*math.cos(angle),.025));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();sc.render.filepath=str(folder/(label+'.png'));bpy.ops.render.render(write_still=True)

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--name',required=True,choices=SPECS);p.add_argument('--no-render',action='store_true');p.add_argument('--views-only',action='store_true');a=p.parse_args(sys.argv[sys.argv.index('--')+1:])
    if a.views_only:bpy.ops.wm.open_mainfile(filepath=str(OUT/a.name/(a.name+'_RoundedHair_v2.blend')))
    else:build(a.name)
    if not a.no_render:render_views(a.name)
