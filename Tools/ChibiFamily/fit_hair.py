"""Offline hair-to-head fitting and fixed-lighting inspection; no Unity changes."""
from __future__ import annotations
import bpy, bmesh, math, json, pathlib, sys, argparse, hashlib
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
ROOT=pathlib.Path(__file__).resolve().parents[2]
PACK=ROOT/'ArtDirection/ChibiFamily';REVIEW=PACK/'Review/HairFit'
sys.path.insert(0,str(pathlib.Path(__file__).parent))
from author_family import SPECS, smooth
HAIRLINES={'Can':(.105,.120),'Ece':(.105,.120),'Anne':(.115,.135),'Baba':(.125,.140)}

def head_bvh(head):
    return BVHTree.FromPolygons([v.co.copy() for v in head.data.vertices],[tuple(p.vertices) for p in head.data.polygons])

def original_vectors(obj,name,values):
    a=obj.data.attributes.get(name)
    if not a:
        a=obj.data.attributes.new(name=name,type='FLOAT_VECTOR',domain='POINT')
        for d,v in zip(a.data,values):d.vector=v
    return [d.vector.copy() for d in a.data]

def radial_contact(bvh,p,s):
    origin=Vector((s['cx'],s['cy']+.012*s['scale'],p.z));direction=p-origin;direction.z=0
    if direction.length<1e-8:return None
    direction.normalize();hit,n,idx,dist=bvh.ray_cast(origin,direction,.6*s['scale'])
    if hit is None:return None
    return hit,n,direction

def fit_meshes(name,s=None):
    s=s or SPECS[name];hair=bpy.data.objects[name+'_SculptedHair'];scalp=bpy.data.objects[name+'_Scalp'];head=bpy.data.objects[name+'_Face_Quad'];bvh=head_bvh(head)
    front_root,front_cap=HAIRLINES[name]
    origins=original_vectors(hair,'HairFitOrigin',[v.co for v in hair.data.vertices]);normals=original_vectors(hair,'HairFitNormal',[v.normal for v in hair.data.vertices])
    root=hair.data.attributes.get('RootAttachmentWeight') or hair.data.attributes.new(name='RootAttachmentWeight',type='FLOAT',domain='POINT')
    measurements=[]
    for i,(vertex,p) in enumerate(zip(hair.data.vertices,origins)):
        original=p
        if not s['child']:
            # First fit the inherited adult groom's depth as a whole. Its
            # old forehead is much deeper; forcing only its edge onto the
            # new head would fold the quiff into itself.
            # Preserve the mother's lower locks at the garment/hair seam.
            # They must remain aligned with the untouched source shoulders.
            p=p.copy();lower=.11 if name=='Anne' else .20
            depth_blend=smooth(((p.z-s['ez'])/s['scale']+lower)/.08)
            fitted_y=s['cy']+.65*(p.y-s['cy'])+.050*s['scale']
            p.y=p.y*(1-depth_blend)+fitted_y*depth_blend
        x=(p.x-s['cx'])/s['scale'];y=(p.y-s['cy'])/s['scale'];z=(p.z-s['ez'])/s['scale']
        angle=abs(math.atan2(x,-y));side=smooth((angle-math.radians(35))/math.radians(55))
        line=front_root*(1-side)-.020*side
        above=z-line
        # Seat the actual lower surface of the fringe and temple roots. Blend
        # the correction up into the locks, preserving their upper volume.
        strength=smooth((above+.055)/.025)*(1-smooth((above-.010)/.100))
        if strength>.98:strength=1.
        root.data[i].value=strength
        contact=radial_contact(bvh,p,s)
        vertex.co=p
        if strength<1e-5 or contact is None:continue
        hit,n,direction=contact
        # Keep a thin outer strand surface while seating its inner surface
        # beneath the skull. Do not sink the entire fringe under the skin.
        ndot=max(-1.,min(1.,normals[i].dot(n)))
        offset=(.0005+.003*ndot)*s['scale']
        seated=hit+direction*offset
        q=p.lerp(seated,strength);q.z=p.z;vertex.co=q
        if strength>.98:
            before,n0,_,_=bvh.find_nearest(original);after,n1,_,_=bvh.find_nearest(q)
            measurements.append(dict(index=i,angle_deg=math.degrees(angle),strength=strength,normal_dot=ndot,before_mm=1000*(original-before).dot(n0),after_mm=1000*(q-after).dot(n1)))
    # The scalp also terminates inside the head at its lower rim; it is a
    # fitted underlayer, not a separate floating helmet shell.
    origins=original_vectors(scalp,'HairFitOrigin',[v.co for v in scalp.data.vertices])
    scalp_root=scalp.data.attributes.get('RootAttachmentWeight') or scalp.data.attributes.new(name='RootAttachmentWeight',type='FLOAT',domain='POINT')
    assert len(origins)==64*19,'Unexpected scalp topology'
    for i,(vertex,p) in enumerate(zip(scalp.data.vertices,origins)):
        # Lower the underlayer continuously through the temples. Keeping the
        # old forehead-height rim at the sides exposes triangular bald gaps.
        a=math.tau*(i%64)/64;angle=abs((a+math.pi)%math.tau-math.pi)
        line=-.035+(front_cap+.035)*(1-smooth((angle-.70)/1.25));t=(i//64)/18
        z=line+(.232-line)*t;blend=smooth((z-line)/.012)
        p=p.copy();p.z=s['ez']+z*s['scale']
        contact=radial_contact(bvh,p,s)
        if contact:
            hit,n,direction=contact;vertex.co=hit+direction*((-.001+.005*blend)*s['scale']);vertex.co.z=p.z
        else:vertex.co=p
        scalp_root.data[i].value=1-blend
    for obj in (hair,scalp):
        bm=bmesh.new();bm.from_mesh(obj.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(obj.data);bm.free();obj.data.update()
    front=[m for m in measurements if m['angle_deg']<65]
    def stats(items,key):
        values=[m[key] for m in items]
        return {str(p):round(float(np.percentile(values,p)),3) for p in (0,50,95,100)} if values else {}
    inner=[m for m in front if m['normal_dot']<-.35 and m['strength']>.999]
    report=dict(character=name,root_samples=len(measurements),front_root_samples=len(front),inner_contact_samples=len(inner),before_front_gap_mm=stats(front,'before_mm'),after_front_gap_mm=stats(front,'after_mm'),after_inner_gap_mm=stats(inner,'after_mm'),after_all_root_gap_mm=stats(measurements,'after_mm'),samples=measurements)
    print('FITTED_ROOTS',name,json.dumps({k:v for k,v in report.items() if k!='samples'}),flush=True)
    assert front and max(m['after_mm'] for m in front)<4.5*s['scale'],'Unseated frontal roots remain'
    assert inner and max(m['after_mm'] for m in inner)<.1,'Inner hair roots must contact the head'
    return report

def views(name,prefix):
    s=SPECS[name];sc=bpy.context.scene;cam=sc.camera;z=s['ez']+.065*s['scale'];target=Vector((s['cx'],s['cy'],z));cam.data.ortho_scale=.60*s['scale']
    sc.render.resolution_x=840;sc.render.resolution_y=840;sc.render.resolution_percentage=100;sc.cycles.samples=32
    folder=REVIEW/name;folder.mkdir(parents=True,exist_ok=True)
    for title,angle in [('Front',0),('ThreeQuarter',math.pi/4),('Profile',math.pi/2)]:
        path=folder/(prefix+'_'+title+'.png')
        if prefix=='Before' and path.exists():continue
        cam.location=(s['cx']+4*math.sin(angle),s['cy']-4*math.cos(angle),z+.025);cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();sc.render.filepath=str(path);bpy.ops.render.render(write_still=True)

def apply(name,render=False):
    bpy.ops.wm.open_mainfile(filepath=str(PACK/name/(name+'.blend')));bpy.context.preferences.filepaths.save_version=0
    folder=REVIEW/name;folder.mkdir(parents=True,exist_ok=True)
    hair=bpy.data.objects[name+'_SculptedHair'];scalp=bpy.data.objects[name+'_Scalp']
    backup=folder/'Hair_Before.blend'
    if not backup.exists():bpy.data.libraries.write(str(backup),{hair,scalp},fake_user=True)
    cam=bpy.context.scene.camera;cam_state=(cam.location.copy(),cam.rotation_euler.copy(),cam.data.ortho_scale);sc=bpy.context.scene;render_state=(sc.render.resolution_x,sc.render.resolution_y,sc.render.filepath)
    lights=[dict(name=o.name,location=list(o.location),energy=o.data.energy,size=o.data.size) for o in sc.objects if o.type=='LIGHT']
    if render:views(name,'Before')
    report=fit_meshes(name);report['unchanged_lights']=lights
    (folder/'HairFit.json').write_text(json.dumps(report,indent=2),encoding='utf8')
    cam.location,cam.rotation_euler,cam.data.ortho_scale=cam_state;sc.render.resolution_x,sc.render.resolution_y,sc.render.filepath=render_state
    bpy.ops.wm.save_as_mainfile(filepath=str(PACK/name/(name+'.blend')))
    if render:views(name,'After')

def inspect(name):
    bpy.ops.wm.open_mainfile(filepath=str(PACK/name/(name+'.blend')))
    s=SPECS[name];hair=bpy.data.objects[name+'_SculptedHair'];head=bpy.data.objects[name+'_Face_Quad'];bvh=head_bvh(head)
    rows=[]
    for v in hair.data.vertices:
        x=(v.co.x-s['cx'])/s['scale'];y=(v.co.y-s['cy'])/s['scale'];z=(v.co.z-s['ez'])/s['scale']
        if abs(x)<.145 and y<-.10 and .065<z<.14:
            hit,n,index,d=bvh.find_nearest(v.co);rows.append(dict(x=x,y=y,z=z,gap_mm=1000*(v.co-hit).dot(n),normal_dot=v.normal.dot(n)))
    results={}
    for lo,hi in [(.065,.095),(.095,.115),(.115,.14)]:
        selected=[r for r in rows if lo<=r['z']<hi];vals=[r['gap_mm'] for r in selected]
        results[str((lo,hi))]=dict(count=len(vals),gap_mm=[round(float(np.percentile(vals,p)),2) for p in (0,25,50,75,100)] if vals else [])
    print('ROOT_CLEARANCE',name,json.dumps(results),flush=True)
    REVIEW.mkdir(parents=True,exist_ok=True);(REVIEW/(name+'_BeforeMeasurements.json')).write_text(json.dumps(dict(bands=results,samples=rows),indent=2),encoding='utf8')
    return results

def verify_portable(name,render=False):
    folder=PACK/name/'Portable'
    bpy.ops.wm.open_mainfile(filepath=str(folder/(name+'_Rigged.blend')))
    obj=bpy.data.objects[name+'_LOD1'];me=obj.data
    head=me.attributes['HeadSurface'];hair=me.attributes['HairSurface'];root=me.attributes['RootAttachmentWeight'];original_normal=me.attributes['HairFitNormal']
    polygons=[tuple(p.vertices) for p in me.polygons if all(head.data[i].value for i in p.vertices)]
    assert polygons,'Mobile head surface is missing'
    bvh=BVHTree.FromPolygons([v.co for v in me.vertices],polygons)
    gaps=[];hair_indices=[]
    head_group=obj.vertex_groups.find('Head')
    for v in me.vertices:
        if not hair.data[v.index].value:continue
        hair_indices.append(v.index)
        weights={g.group:g.weight for g in v.groups}
        assert weights.get(head_group,0)>.999,'Hair no longer follows the Head bone'
        if root.data[v.index].value<.999:continue
        hit,n,_,_=bvh.find_nearest(v.co)
        if original_normal.data[v.index].vector.dot(n)<-.35:gaps.append(1000*(v.co-hit).dot(n))
    assert gaps and max(gaps)<1.,'Mobile reduction reopened an inner hair-root gap'
    morph_error=max((k.data[i].co-me.vertices[i].co).length for k in me.shape_keys.key_blocks[1:] for i in hair_indices)
    assert morph_error<.00001,'A facial morph moves the hair independently of the head'
    source=PACK/name/(name+'.blend')
    with bpy.data.libraries.load(str(source),link=False) as (src,dst):dst.objects=[name+'_SculptedHair']
    native=dst.objects[0];tree=KDTree(len(hair_indices))
    for i in hair_indices:tree.insert(me.vertices[i].co,i)
    tree.balance();source_error=max(tree.find(v.co)[2] for v in native.data.vertices)
    assert source_error<.000002,'Portable hair does not match the latest authored hair'
    report=dict(character=name,checked_inner_roots=len(gaps),inner_gap_mm=dict(min=round(min(gaps),4),median=round(float(np.median(gaps)),4),max=round(max(gaps),4)),hair_morph_error_m=morph_error,head_bone_weight=1.,mobile_triangles=sum(len(p.vertices)-2 for p in me.polygons),native_hair_error_m=source_error,source_sha256=hashlib.sha256(source.read_bytes()).hexdigest())
    (REVIEW/name/'MobileRootContact.json').write_text(json.dumps(report,indent=2),encoding='utf8')
    print('MOBILE_HAIR_CONTACT',json.dumps(report),flush=True)
    if render:views(name,'Mobile')

def main():
    p=argparse.ArgumentParser();p.add_argument('--name',default='Can');p.add_argument('--apply',action='store_true');p.add_argument('--mobile',action='store_true');p.add_argument('--views',action='store_true');a=p.parse_args(sys.argv[sys.argv.index('--')+1:])
    if a.mobile:verify_portable(a.name,a.views)
    elif a.apply:apply(a.name,a.views)
    else:inspect(a.name)

if __name__=='__main__':main()
