"""Verify the separate review preserves the base files, face/morphs and rig."""
import bpy,sys,pathlib,json,hashlib,bmesh,numpy as np
from mathutils.kdtree import KDTree
ROOT=pathlib.Path(__file__).resolve().parents[2];BASE=ROOT/'ArtDirection/ChibiFamily';PACK=ROOT/'ArtDirection/ChibiFamily_RoundedHair_v2'

def coords(vertices):
    result=np.zeros(len(vertices)*3,dtype=np.float32);vertices.foreach_get('co',result);return result

manifest=json.loads((PACK/'PreviousVersion.json').read_text(encoding='utf-8-sig'))
for item in manifest['files']:
    path=BASE/item['path'];assert path.exists() and hashlib.sha256(path.read_bytes()).hexdigest()==item['sha256'],'Changed v1 file: '+str(path)
reports=[]
for name in ('Can','Ece','Anne','Baba'):
    bpy.ops.wm.open_mainfile(filepath=str(PACK/name/(name+'_RoundedHair_v2.blend')))
    hair=bpy.data.objects[name+'_RoundedHair'];face=bpy.data.objects[name+'_Face_Quad'];rig=bpy.data.objects[name+'_Rig'];body=bpy.data.objects[name+'_GarmentsBody']
    head_index=hair.vertex_groups.find('Head');assert head_index>=0
    assert all(len(v.groups)==1 and v.groups[0].group==head_index and abs(v.groups[0].weight-1)<.000001 for v in hair.data.vertices)
    assert np.isfinite(coords(hair.data.vertices)).all()
    with bpy.data.libraries.load(str(BASE/name/(name+'.blend')),link=False) as (src,dst):dst.objects=[name+'_Face_Quad',name+'_Rig',name+'_GarmentsBody']
    old_face,old_rig,old_body=dst.objects
    assert np.array_equal(coords(face.data.vertices),coords(old_face.data.vertices))
    for key in old_face.data.shape_keys.key_blocks:assert np.array_equal(coords(key.data),coords(face.data.shape_keys.key_blocks[key.name].data))
    assert len(rig.data.bones)==len(old_rig.data.bones)==39
    for bone in old_rig.data.bones:assert np.allclose(np.array(bone.matrix_local),np.array(rig.data.bones[bone.name].matrix_local),atol=1e-7)
    if name=='Anne':
        assert len(body.data.vertices)==len(old_body.data.vertices) and len(body.data.polygons)==len(old_body.data.polygons)
        adjusted=body.data.attributes['V2_HairVertexAdjusted']
        assert all((v.co-old_body.data.vertices[v.index].co).length<.000001 for v in body.data.vertices if not adjusted.data[v.index].value)
    else:assert np.array_equal(coords(body.data.vertices),coords(old_body.data.vertices))
    bm=bmesh.new();bm.from_mesh(hair.data);boundaries=sum(e.is_boundary for e in bm.edges);bm.free();assert boundaries==0,'Open hair surface'
    report=dict(character=name,hair_triangles=sum(len(p.vertices)-2 for p in hair.data.polygons),closed_hair_surface=True,face_and_morph_geometry_unchanged=True,body_bone_rest_pose_unchanged=True,head_weight=1.,old_version_files_unchanged=True)
    reports.append(report);print('VERIFIED_V2',json.dumps(report),flush=True)
(PACK/'Validation.json').write_text(json.dumps(dict(base_files_verified=len(manifest['files']),review_only=True,unity_integrated=False,build_produced=False,characters=reports),indent=2),encoding='utf8')
