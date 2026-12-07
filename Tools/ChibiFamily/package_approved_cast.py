"""Offline mobile exports of the accepted v2/v3/v4 cast. Originals stay untouched."""
import bpy, bmesh, sys, pathlib, json, argparse, hashlib
ROOT=pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0,str(pathlib.Path(__file__).parent))
from author_family import activate
from package_character import bake_atlas, make_lod, limit_weights, audit

CAST={**{n:'ChibiFamily_RoundedHair_v2' for n in ('Can','Ece','Anne','Baba')},
      **{n:'ChibiFamily_Expansion_v3' for n in ('Mina','Ali','Deniz','Nermin','Kemal')},
      **{n:'ChibiFamily_Cyprus_v4' for n in ('Doga','Ege','Lara','Bora','Selin','Ozan','Aylin','Cem','Meral','Rauf')}}
OUT=ROOT/'ArtDirection/ChibiFamily_GameReady'

def package(name):
    folder=OUT/name;folder.mkdir(parents=True,exist_ok=True)
    source=ROOT/'ArtDirection'/CAST[name]/name/(name+('_RoundedHair_v2' if CAST[name].endswith('v2') else '')+'.blend')
    digest=hashlib.sha256(source.read_bytes()).hexdigest()
    bpy.ops.wm.open_mainfile(filepath=str(source));bpy.context.preferences.filepaths.save_version=0
    rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    rig.name='FamilyRig'
    rig.animation_data_clear()
    for bone in rig.pose.bones:bone.matrix_basis.identity()
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and not o.hide_render and any(m.type=='ARMATURE' and m.object==rig for m in o.modifiers)]
    assert len(meshes)>15
    for o in meshes:
        o.hide_set(False);o.hide_viewport=False
        protected=any(t in o.name for t in ('_RoundedHair','_Eye.','_Iris.','_Catchlight','_LidMargin','_MouthCavity','_Teeth','_Tongue','_Brow.','_Nose','Moustache','ChinBeard'))
        for key,kind,value in [('KeepFineFeatures','INT',int(protected)),('UVPriority','FLOAT',3.0 if any(t in o.name for t in ('_Eye.','_Iris.','_Catchlight')) else 1.3 if '_Face_Quad' in o.name else 1.)]:
            a=o.data.attributes.get(key) or o.data.attributes.new(name=key,type=kind,domain='POINT')
            for d in a.data:d.value=value
        if o.data.shape_keys:
            o.data.shape_keys.animation_data_clear()
            for key in o.data.shape_keys.key_blocks:key.value=0
            for v,p in zip(o.data.vertices,o.data.shape_keys.key_blocks[0].data):v.co=p.co
        bm=bmesh.new();bm.from_mesh(o.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free();o.data.update()
        if o.data.uv_layers:
            o.data.uv_layers.active.name='SourceUV'
            for m in o.data.materials:
                if not m or not m.use_nodes:continue
                for node in list(m.node_tree.nodes):
                    if node.type=='TEX_IMAGE':
                        uv=m.node_tree.nodes.new('ShaderNodeUVMap');uv.uv_map='SourceUV';m.node_tree.links.new(uv.outputs['UV'],node.inputs['Vector'])
    face=next(o for o in meshes if '_Face_Quad' in o.name);activate(face)
    for o in meshes:o.select_set(True)
    bpy.ops.object.join();face.name=name+'_LOD0';face.data.update()
    limit_weights(face);images=bake_atlas(face,folder)
    lod,error=make_lod(face,rig,target=42000);lod.name='Body_LOD1';face.name='Body'
    for key in lod.data.shape_keys.key_blocks:key.value=0
    lod.data.shape_keys.animation_data_clear();rig.animation_data_clear()
    for m in lod.modifiers:
        if m.type=='ARMATURE':m.object=rig
    report={'character':name,'source':str(source),'source_sha256':digest,'LOD0':audit(face,rig),'mobile':audit(lod,rig),'reduction':error,'atlas_size':2048}
    face.hide_render=False;face.hide_set(False)
    activate(face);lod.select_set(True);rig.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(folder/(name+'.fbx')),use_selection=True,object_types={'MESH','ARMATURE'},add_leaf_bones=False,apply_unit_scale=True,use_mesh_modifiers=False,mesh_smooth_type='FACE',bake_anim=False,path_mode='STRIP',axis_forward='-Z',axis_up='Y')
    for im in images.values():im.pack()
    bpy.ops.wm.save_as_mainfile(filepath=str(folder/(name+'_GameReady.blend')))
    # Independently read the actual exported mesh/rig, not just the authoring scene.
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(folder/(name+'.fbx')),use_anim=False)
    exported=[o for o in bpy.context.scene.objects if o.type=='MESH'];skeleton=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    assert len(exported)==2
    report['fbx_reimport']={o.name:audit(o,skeleton) for o in exported}
    report['bone_names']=[b.name for b in skeleton.data.bones]
    assert all(a['bones']==39 for a in report['fbx_reimport'].values())
    assert hashlib.sha256(source.read_bytes()).hexdigest()==digest
    (folder/'Validation.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
    print('GAME_READY',name,report['mobile']['triangles'],flush=True)

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('--names',nargs='+',default=list(CAST));a=p.parse_args(sys.argv[sys.argv.index('--')+1:])
    for name in a.names:package(name)
