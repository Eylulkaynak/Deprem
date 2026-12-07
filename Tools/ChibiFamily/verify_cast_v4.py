"""Check the native character rigs, expressions, skinning and preserved sources."""
import bpy,bmesh,pathlib,sys,json,hashlib,math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
ROOT=pathlib.Path(__file__).resolve().parents[2];PACK=ROOT/'ArtDirection/ChibiFamily_Cyprus_v4'
SHAPES=['Blink_L','Blink_R','Smile','Mouth_A','Mouth_E','Mouth_O','Worried','Surprised']

def coords(vertices):
    result=np.zeros(len(vertices)*3,dtype=np.float32);vertices.foreach_get('co',result);return result.reshape(-1,3)

def evaluated(obj):
    bpy.context.view_layer.update();ev=obj.evaluated_get(bpy.context.evaluated_depsgraph_get());me=ev.to_mesh();result=coords(me.vertices);ev.to_mesh_clear();return result

manifest=json.loads((PACK/'PreservedVersions.json').read_text(encoding='utf-8-sig'))
for item in manifest['files']:
    path=pathlib.Path(item['path']);assert path.is_file() and hashlib.sha256(path.read_bytes()).hexdigest()==item['sha256'],'Preserved file changed: '+str(path)
reports=[]
for name in ('Doga','Ege','Lara','Bora','Selin','Ozan','Aylin','Cem','Meral','Rauf'):
    bpy.ops.wm.open_mainfile(filepath=str(PACK/name/(name+'.blend')))
    rig=bpy.data.objects[name+'_Rig'];face=bpy.data.objects[name+'_Face_Quad'];hair=bpy.data.objects[name+'_RoundedHair']
    objects=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig]
    assert len(rig.data.bones)==39 and all(b.length>1e-6 for b in rig.data.bones)
    assert [k.name for k in face.data.shape_keys.key_blocks[1:]]==SHAPES
    triangles=0;max_influences=0
    for obj in objects:
        assert np.isfinite(coords(obj.data.vertices)).all(),obj.name+' nonfinite mesh'
        triangles+=sum(len(p.vertices)-2 for p in obj.data.polygons)
        mods=[m for m in obj.modifiers if m.type=='ARMATURE'];assert len(mods)==1 and mods[0].object==rig,obj.name+' invalid armature'
        for v in obj.data.vertices:
            groups=[g for g in v.groups if g.weight>1e-6];assert groups,obj.name+' unweighted vertex'
            max_influences=max(max_influences,len(groups));assert len(groups)<=4
            assert abs(sum(g.weight for g in groups)-1)<2e-4,obj.name+' weights not normalized'
            assert all(obj.vertex_groups[g.group].name in rig.data.bones for g in groups)
    bm=bmesh.new();bm.from_mesh(hair.data)
    boundary=sum(e.is_boundary for e in bm.edges);nonmanifold=sum(not e.is_manifold for e in bm.edges)
    unvisited=set(bm.verts);components=[]
    while unvisited:
        stack=[unvisited.pop()];count=0
        while stack:
            v=stack.pop();count+=1
            for e in v.link_edges:
                neighbor=e.other_vert(v)
                if neighbor in unvisited:unvisited.remove(neighbor);stack.append(neighbor)
        components.append(count)
    bm.free();assert boundary==0 and nonmanifold==0,name+' open/nonmanifold groom'
    assert len(components)==1,name+' disconnected groom '+str(components)
    morphs={};basis=coords(face.data.shape_keys.key_blocks['Basis'].data)
    for key in face.data.shape_keys.key_blocks[1:]:
        delta=np.linalg.norm(coords(key.data)-basis,axis=1);assert np.isfinite(delta).all() and delta.max()>.0001
        key.value=1;ev=evaluated(face);assert np.isfinite(ev).all();key.value=0
        morphs[key.name]=dict(changed_vertices=int((delta>1e-6).sum()),max_delta_m=round(float(delta.max()),6))
    neutral=evaluated(hair);pb=rig.pose.bones['Head'];pb.rotation_mode='XYZ';pb.rotation_euler.z=math.radians(12)
    posed=evaluated(hair);head_move=float(np.linalg.norm(posed-neutral,axis=1).max());assert head_move>.01
    pb.rotation_euler=(0,0,0)
    neutral=evaluated(face);pb=rig.pose.bones['Jaw'];pb.rotation_mode='XYZ';pb.rotation_euler.x=math.radians(7)
    posed=evaluated(face);jaw_move=float(np.linalg.norm(posed-neutral,axis=1).max());assert jaw_move>.0001
    pb.rotation_euler=(0,0,0)
    images=[i for i in bpy.data.images if i.source=='FILE' and i.users>0];assert all(i.packed_file or len(i.packed_files)>0 for i in images),'Unpacked source texture'
    facial_hair_clearance=None
    if name=='Cem':
        beard=bpy.data.objects[name+'_ChinBeard'];facial_hair=[o for o in objects if '_ChinBeard' in o.name or '_ShortMoustache' in o.name]
        assert all(o.data.shape_keys and [k.name for k in o.data.shape_keys.key_blocks[1:]]==SHAPES for o in facial_hair)
        clearances=[]
        for expression in SHAPES:
            for obj in [face]+facial_hair:obj.data.shape_keys.key_blocks[expression].value=1
            posed_face=evaluated(face);surface=BVHTree.FromPolygons([Vector(p) for p in posed_face],[tuple(p.vertices) for p in face.data.polygons])
            for point in evaluated(beard):
                p,normal,index,distance=surface.find_nearest(Vector(point));clearances.append((Vector(point)-p).dot(normal))
            for obj in [face]+facial_hair:obj.data.shape_keys.key_blocks[expression].value=0
        facial_hair_clearance=min(clearances);assert facial_hair_clearance>-.00015,'Facial skin penetrates beard during expression'
    report=dict(character=name,triangles=triangles,bones=len(rig.data.bones),max_influences=max_influences,hair_connected_components=len(components),closed_manifold_hair=True,morphs=morphs,head_pose_moves_hair=True,jaw_pose_moves_face=True,images_packed=True)
    if facial_hair_clearance is not None:report['facial_hair_morphs_verified']=True;report['minimum_beard_clearance_m']=facial_hair_clearance
    reports.append(report);print('VERIFIED',name,triangles,'tris, 39 bones, 8 expressions',flush=True)
(PACK/'Validation.json').write_text(json.dumps(dict(preserved_files_verified=len(manifest['files']),characters=reports,review_only=True,unity_integrated=False,build_produced=False),ensure_ascii=False,indent=2),encoding='utf8')

