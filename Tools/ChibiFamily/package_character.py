"""Bake portable assets and a lower-detail review copy; no Unity import/build."""
import bpy,bmesh,sys,math,json,pathlib,argparse,numpy as np
from mathutils import Vector,Quaternion
from mathutils.bvhtree import BVHTree
ROOT=pathlib.Path(__file__).resolve().parents[2];PACK=ROOT/'ArtDirection/ChibiFamily'
sys.path.insert(0,str(pathlib.Path(__file__).parent));from author_family import activate,keys

def limit_weights(obj):
    for v in obj.data.vertices:
        values=sorted([(g.group,g.weight) for g in v.groups if g.weight>1e-6],key=lambda g:g[1],reverse=True)[:4]
        total=sum(w for _,w in values)
        for g in list(v.groups):obj.vertex_groups[g.group].remove([v.index])
        if not values:values=[(obj.vertex_groups.find('Head'),1)];total=1
        for index,w in values:obj.vertex_groups[index].add([v.index],w/total,'REPLACE')

def bake_atlas(obj,folder):
    sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.samples=1
    activate(obj);obj.data.uv_layers.new(name='BakeUV');obj.data.uv_layers.active=obj.data.uv_layers['BakeUV']
    bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.smart_project(angle_limit=math.radians(66),island_margin=.01,area_weight=.4);bpy.ops.object.mode_set(mode='OBJECT')
    priority=obj.data.attributes.get('UVPriority')
    if priority:
        for loop in obj.data.loops:obj.data.uv_layers.active.data[loop.index].uv*=priority.data[loop.vertex_index].value
        bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.uv.pack_islands(rotate=True,margin=.006);bpy.ops.object.mode_set(mode='OBJECT')
    images={}
    for channel in ('BaseColor','Roughness'):
        im=bpy.data.images.new(obj.name+'_'+channel,width=2048,height=2048,alpha=False)
        if channel=='Roughness':im.colorspace_settings.name='Non-Color'
        restored=[]
        for m in obj.data.materials:
            if not m:continue
            n=m.node_tree.nodes;l=m.node_tree.links;p=n.get('Principled BSDF');out=next(q for q in n if q.type=='OUTPUT_MATERIAL')
            old=next((link.from_socket for link in l if link.to_socket==out.inputs['Surface']),None)
            emit=n.new('ShaderNodeEmission');socket=p.inputs['Base Color'] if channel=='BaseColor' else p.inputs['Roughness']
            source=next((link.from_socket for link in l if link.to_socket==socket),None)
            if source:l.new(source,emit.inputs['Color'])
            else:
                value=socket.default_value;emit.inputs['Color'].default_value=tuple(value) if channel=='BaseColor' else (value,value,value,1)
            if channel=='Roughness' and any(token in m.name for token in ('pupil','iris','catchlights')):
                for link in list(l):
                    if link.to_socket==emit.inputs['Color']:l.remove(link)
                emit.inputs['Color'].default_value=(.82,.82,.82,1)
            l.new(emit.outputs[0],out.inputs['Surface']);target=n.new('ShaderNodeTexImage');target.image=im;n.active=target
            restored.append((m,emit,target,old,out))
        sc.render.bake.margin=8;sc.render.bake.use_clear=True
        bpy.ops.object.bake(type='EMIT')
        im.filepath_raw=str(folder/(channel+'.png'));im.file_format='PNG';im.save();images[channel]=im
        for m,emit,target,old,out in restored:
            if old:m.node_tree.links.new(old,out.inputs['Surface'])
            m.node_tree.nodes.remove(emit);m.node_tree.nodes.remove(target)
        print('ATLAS',channel,flush=True)
    m=bpy.data.materials.new(obj.name+'_Atlas');m.use_nodes=True;p=m.node_tree.nodes['Principled BSDF'];p.inputs['Specular IOR Level'].default_value=.22
    for channel,socket in [('BaseColor','Base Color'),('Roughness','Roughness')]:
        n=m.node_tree.nodes.new('ShaderNodeTexImage');n.image=images[channel];m.node_tree.links.new(n.outputs['Color'],p.inputs[socket])
    obj.data.materials.clear();obj.data.materials.append(m)
    for p in obj.data.polygons:p.material_index=0
    for uv in list(obj.data.uv_layers):
        if uv.name!='BakeUV':obj.data.uv_layers.remove(uv)
    obj.data.uv_layers.active.name='UVMap'
    return images

def make_lod(obj,rig,target=24000):
    src=obj.data;src.calc_loop_triangles();points=[v.co.copy() for v in src.vertices];triangles=[tuple(t.vertices) for t in src.loop_triangles]
    bvh=BVHTree.FromPolygons(points,triangles,all_triangles=True)
    bases=np.array([tuple(v) for v in points],dtype=np.float32);deltas={k.name:np.array([tuple(v.co) for v in k.data],dtype=np.float32)-bases for k in src.shape_keys.key_blocks[1:]}
    lod=obj.copy();lod.data=obj.data.copy();bpy.context.scene.collection.objects.link(lod);lod.name=obj.name.replace('LOD0','LOD1');lod.shape_key_clear()
    for mod in list(lod.modifiers):lod.modifiers.remove(mod)
    keep=lod.copy();keep.data=lod.data.copy();bpy.context.scene.collection.objects.link(keep)
    def split_part(part,protected):
        bm=bmesh.new();bm.from_mesh(part.data);layer=bm.verts.layers.int.get('KeepFineFeatures')
        unwanted=[f for f in bm.faces if all(v[layer]>0 for v in f.verts)!=protected]
        bmesh.ops.delete(bm,geom=unwanted,context='FACES');bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS');bm.to_mesh(part.data);bm.free()
    split_part(keep,True);split_part(lod,False)
    protected_tri=sum(len(p.vertices)-2 for p in keep.data.polygons);remaining_tri=sum(len(p.vertices)-2 for p in lod.data.polygons)
    activate(lod);d=lod.modifiers.new('Offline mobile reduction','DECIMATE');d.ratio=min(1,max(.05,(target-protected_tri)/remaining_tri));d.use_collapse_triangulate=True;bpy.ops.object.modifier_apply(modifier=d.name)
    activate(lod);keep.select_set(True);bpy.ops.object.join()
    target_values={k:[] for k in deltas};errors=[]
    for vertex in lod.data.vertices:
        p=vertex.co;hit,normal,index,distance=bvh.find_nearest(p);ia,ib,ic=triangles[index];a=points[ia];v0=points[ib]-a;v1=points[ic]-a;v2=hit-a
        d00=v0.dot(v0);d01=v0.dot(v1);d11=v1.dot(v1);d20=v2.dot(v0);d21=v2.dot(v1);den=d00*d11-d01*d01
        if abs(den)<1e-15:weights=np.array([1.,0.,0.])
        else:
            v=(d11*d20-d01*d21)/den;w=(d00*d21-d01*d20)/den;weights=np.array([1-v-w,v,w])
        for key,delta in deltas.items():target_values[key].append(tuple(np.array(p)+weights@delta[[ia,ib,ic]]))
        errors.append(distance)
    keys(lod,target_values);mod=lod.modifiers.new('Family skin','ARMATURE');mod.object=rig;limit_weights(lod)
    return lod,dict(max_surface_distance_m=max(errors),p95_surface_distance_m=float(np.percentile(errors,95)))

def add_demo(obj,rig):
    sc=bpy.context.scene;sc.render.fps=24;sc.frame_start=1;sc.frame_end=180
    poses=[(1,{}),(20,{}),(40,{}),(60,{'Smile':.8}),(80,{'Mouth_A':.85}),(100,{'Mouth_O':.85}),(120,{'Blink_L':1,'Blink_R':1}),(140,{'Worried':.8}),(160,{'Surprised':.8}),(180,{})]
    jaw=rig.pose.bones['Jaw'];jaw.rotation_mode='QUATERNION';axis=jaw.bone.matrix_local.to_3x3().inverted()@Vector((1,0,0))
    for frame,values in poses:
        for k in obj.data.shape_keys.key_blocks[1:]:k.value=values.get(k.name,0);k.keyframe_insert('value',frame=frame)
        jaw.rotation_quaternion=Quaternion(axis,.18 if frame==20 else 0);jaw.keyframe_insert('rotation_quaternion',frame=frame)
    obj.data.shape_keys.animation_data.action.name=obj.name+'_FaceDemo';rig.animation_data.action.name=rig.name+'_JawDemo'
    sc.frame_set(1)

def audit(obj,rig):
    sums=[sum(g.weight for g in v.groups) for v in obj.data.vertices];max_weights=max(len([g for g in v.groups if g.weight>1e-5]) for v in obj.data.vertices)
    coords=np.array([tuple(v.co) for v in obj.data.vertices]);assert np.isfinite(coords).all();assert max_weights<=4;assert max(abs(x-1) for x in sums)<.0001
    assert len(obj.data.materials)==1;assert len(obj.data.uv_layers)==1
    shapes=[k.name for k in obj.data.shape_keys.key_blocks[1:]];assert len(shapes)==8
    return dict(vertices=len(obj.data.vertices),triangles=sum(len(p.vertices)-2 for p in obj.data.polygons),bones=len(rig.data.bones),max_weights=max_weights,weight_error=max(abs(x-1) for x in sums),materials=1,uv_layers=1,shape_keys=shapes)

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--name',required=True);args=parser.parse_args(sys.argv[sys.argv.index('--')+1:]);name=args.name;folder=PACK/name/'Portable';folder.mkdir(parents=True,exist_ok=True)
    bpy.ops.wm.open_mainfile(filepath=str(PACK/name/(name+'.blend')));bpy.context.preferences.filepaths.save_version=0
    rig=bpy.data.objects[name+'_Rig'];meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.parent==rig]
    for o in meshes:
        # Preserve connected fitted hair shells intact. Splitting a root band
        # off before decimation can create a seam at its boundary.
        protected=any(token in o.name for token in ('_Eye.','_Iris.','_Catchlight','_LidMargin','_MouthCavity','_Teeth','_Tongue','_Brow.','_Nose','_SculptedHair','_Scalp'))
        a=o.data.attributes.new(name='KeepFineFeatures',type='INT',domain='POINT')
        for d in a.data:d.value=int(protected)
        for label,token in [('HairSurface','_SculptedHair'),('HeadSurface','_Face_Quad')]:
            a=o.data.attributes.new(name=label,type='INT',domain='POINT')
            for d in a.data:d.value=int(token in o.name)
        priority=4.0 if any(t in o.name for t in ('_Eye.','_Iris.','_Catchlight')) else (1.3 if '_Face_Quad' in o.name else 1.0)
        a=o.data.attributes.new(name='UVPriority',type='FLOAT',domain='POINT')
        for d in a.data:d.value=priority
        if o.data.shape_keys:
            for key in o.data.shape_keys.key_blocks:key.value=0
        if o.data.uv_layers:
            o.data.uv_layers.active.name='SourceUV'
            for m in o.data.materials:
                if not m or not m.use_nodes:continue
                for node in list(m.node_tree.nodes):
                    if node.type=='TEX_IMAGE':
                        uv=m.node_tree.nodes.new('ShaderNodeUVMap');uv.uv_map='SourceUV';m.node_tree.links.new(uv.outputs['UV'],node.inputs['Vector'])
    face=bpy.data.objects[name+'_Face_Quad'];activate(face)
    for o in meshes:o.select_set(True)
    bpy.ops.object.join();face.name=name+'_LOD0'
    # Weld coincident sphere poles, preserving deformation layers and UV seams.
    bm=bmesh.new();bm.from_mesh(face.data);bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.0000005);bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.0000001);bm.to_mesh(face.data);bm.free();face.data.update()
    limit_weights(face);images=bake_atlas(face,folder);lod,approx=make_lod(face,rig)
    for image in images.values():image.pack()
    report=dict(name=name,LOD0=audit(face,rig),LOD1=audit(lod,rig),reduction=approx,atlas_size=2048,source_art=str(PACK/name/(name+'.blend')),status='art_review_not_integrated')
    add_demo(lod,rig);face.hide_render=True;face.hide_set(True);face['LOD']=0;lod['LOD']=1
    activate(lod);rig.select_set(True)
    opts=dict(filepath=str(folder/(name+'_Mobile.glb')),export_format='GLB',use_selection=True,export_animations=True,export_skins=True,export_morph=True)
    props=bpy.ops.export_scene.gltf.get_rna_type().properties
    if 'export_animation_mode' in props and 'SCENE' in [i.identifier for i in props['export_animation_mode'].enum_items]:opts['export_animation_mode']='SCENE'
    if 'export_anim_scene_split_object' in props:opts['export_anim_scene_split_object']=False
    bpy.ops.export_scene.gltf(**opts)
    bpy.ops.export_scene.fbx(filepath=str(folder/(name+'_Mobile.fbx')),use_selection=True,object_types={'MESH','ARMATURE'},add_leaf_bones=False,apply_unit_scale=True,use_mesh_modifiers=False,mesh_smooth_type='FACE',bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,path_mode='COPY',embed_textures=True,axis_forward='-Z',axis_up='Y')
    bpy.context.scene.frame_set(1);bpy.ops.file.pack_all();bpy.ops.wm.save_as_mainfile(filepath=str(folder/(name+'_Rigged.blend')))
    (folder/'Validation.json').write_text(json.dumps(report,indent=2),encoding='utf8')
    bpy.context.scene.cycles.samples=32;bpy.context.scene.render.filepath=str(folder/'MobilePreview.png');bpy.ops.render.render(write_still=True)
    print('PORTABLE_READY',name,json.dumps(report),flush=True)

if __name__=='__main__':main()
