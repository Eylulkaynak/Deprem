"""Repair exported surface winding without rebaking UVs or changing approved source art."""
import bpy,bmesh,pathlib,json,sys
ROOT=pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0,str(pathlib.Path(__file__).parent))
from package_approved_cast import CAST,OUT
from author_family import activate
for name in CAST:
    folder=OUT/name
    bpy.ops.wm.open_mainfile(filepath=str(folder/(name+'_GameReady.blend')));bpy.context.preferences.filepaths.save_version=0
    meshes=[bpy.data.objects[n] for n in ('Body','Body_LOD1')];rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    repairs={}
    for mesh in meshes:
        bm=bmesh.new();bm.from_mesh(mesh.data);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.normal_update()
        # The inherited open garments have no closed-volume inside/outside.
        # Orient their surface away from the body/limb axes, without moving vertices.
        layer=bm.verts.layers.deform.active;inv=mesh.matrix_world.inverted()@rig.matrix_world
        axes={g.index:(inv@rig.data.bones[g.name].head_local,inv@rig.data.bones[g.name].tail_local) for g in mesh.vertex_groups if g.name in rig.data.bones and (g.name in ('Hips','Spine','Chest','Neck') or g.name.startswith(('Left','Right')))}
        changes=[]
        for f in bm.faces:
            center=f.calc_center_median();axis_center=center*0;total=0.
            for vertex in f.verts:
                for group,weight in vertex[layer].items():
                    if group not in axes:continue
                    a,b=axes[group];d=b-a;t=max(0.,min(1.,(vertex.co-a).dot(d)/max(d.length_squared,1e-12)))
                    axis_center+=(a+t*d)*weight;total+=weight
            if total>len(f.verts)*.55 and f.normal.dot(center-axis_center/total)<-1e-7:changes.append(f)
        bmesh.ops.reverse_faces(bm,faces=changes);repairs[mesh.name]=len(changes)
        bm.to_mesh(mesh.data);bm.free();mesh.data.update()
        for key in mesh.data.shape_keys.key_blocks:key.value=0
    activate(meshes[0]);meshes[1].select_set(True);rig.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(folder/(name+'.fbx')),use_selection=True,object_types={'MESH','ARMATURE'},add_leaf_bones=False,apply_unit_scale=True,use_mesh_modifiers=False,mesh_smooth_type='FACE',bake_anim=False,path_mode='STRIP',axis_forward='-Z',axis_up='Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(folder/(name+'_GameReady.blend')))
    report=json.loads((folder/'Validation.json').read_text(encoding='utf8'));report['surface_winding']='Closed surfaces recalculated; open garments oriented away from their weighted body axes; source models untouched';report['open_surface_repairs']=repairs
    (folder/'Validation.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf8')
    print('SURFACES_REPAIRED',name,repairs,flush=True)
