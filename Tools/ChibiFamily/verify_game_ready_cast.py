"""Round-trip verification of the exact final FBX files supplied to the game."""
import bpy,pathlib,sys,json,hashlib
ROOT=pathlib.Path(__file__).resolve().parents[2]
sys.path.insert(0,str(pathlib.Path(__file__).parent))
from package_approved_cast import CAST,OUT
from package_character import audit
GAME=ROOT.parent/'Esik-3D/Assets/Esik3D/Characters/ApprovedFamily'
results=[]
for name in CAST:
    folder=OUT/name;validation=json.loads((folder/'Validation.json').read_text(encoding='utf8'))
    assert hashlib.sha256(pathlib.Path(validation['source']).read_bytes()).hexdigest()==validation['source_sha256']
    fbx=folder/(name+'.fbx');fbx_hash=hashlib.sha256(fbx.read_bytes()).hexdigest()
    assert fbx_hash==hashlib.sha256((GAME/name/(name+'.fbx')).read_bytes()).hexdigest()
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(fbx),use_anim=False)
    rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert len(meshes)==2 and len(rig.data.bones)==39
    entries={o.name:audit(o,rig) for o in meshes};assert all(e['shape_keys']==validation['LOD0']['shape_keys'] for e in entries.values())
    results.append(dict(character=name,passed=True,source_preserved=True,unity_copy_identical=True,fbx_sha256=fbx_hash,lods=entries))
    print('FINAL_FBX_VERIFIED',name,flush=True)
(OUT/'FinalVerification.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf8')
