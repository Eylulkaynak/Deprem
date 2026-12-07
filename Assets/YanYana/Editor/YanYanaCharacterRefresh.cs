// Editor-only character asset authoring and visual review. Never runs in a player.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaCharacterRefresh
    {
        const string Output = "ClientExports/YanYana/CharacterRefresh";
        static Transform CastRoot() => SceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name.StartsWith("03 Karakterler")).transform;
        static string Safe(string value) => string.Concat(value.Select(c => char.IsLetterOrDigit(c) ? c : '_'));

        // Shrinking sharedMaterials does not remove out-of-range prefab overrides.
        // Remove only obsolete array elements; preserve every other prefab change.
        internal static int StaleMaterialOverrides(bool repair)
        {
            int removed=0;
            var renderers=CastRoot().GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var roots=renderers.Select(r=>PrefabUtility.GetOutermostPrefabInstanceRoot(r)).Where(r=>r).Distinct();
            foreach(var root in roots)
            {
                var sizes=new Dictionary<UnityEngine.Object,int>();
                foreach(var renderer in renderers.Where(r=>PrefabUtility.GetOutermostPrefabInstanceRoot(r)==root))
                {
                    var source=PrefabUtility.GetCorrespondingObjectFromSource(renderer);
                    if(source)sizes[source]=renderer.sharedMaterials.Length;
                    var original=PrefabUtility.GetCorrespondingObjectFromOriginalSource(renderer);
                    if(original)sizes[original]=renderer.sharedMaterials.Length;
                }
                var modifications=PrefabUtility.GetPropertyModifications(root);
                if(modifications==null)continue;
                var keep=new List<PropertyModification>();
                foreach(var modification in modifications)
                {
                    const string prefix="m_Materials.Array.data[";
                    bool obsolete=false;
                    if(modification.target&&sizes.TryGetValue(modification.target,out int count)&&modification.propertyPath.StartsWith(prefix,StringComparison.Ordinal))
                    {
                        string value=modification.propertyPath.Substring(prefix.Length).TrimEnd(']');
                        obsolete=int.TryParse(value,out int index)&&index>=count;
                    }
                    if(obsolete)removed++;else keep.Add(modification);
                }
                if(repair&&keep.Count!=modifications.Length)
                {
                    Undo.RecordObject(root,"Remove obsolete character material overrides");
                    PrefabUtility.SetPropertyModifications(root,keep.ToArray());EditorUtility.SetDirty(root);
                }
            }
            return removed;
        }

        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Audit")]
        public static void Audit()
        {
            Directory.CreateDirectory(Output);
            var lines = new List<string>();
            foreach (Transform actor in CastRoot())
            {
                lines.Add("ACTOR " + actor.name + " active=" + actor.gameObject.activeSelf);
                foreach(var animator in actor.GetComponentsInChildren<Animator>(true))
                    lines.Add("  ANIM " + AnimationUtility.CalculateTransformPath(animator.transform,actor) + " enabled=" + animator.enabled);
                foreach (var renderer in actor.GetComponentsInChildren<Renderer>(true))
                {
                    var skin = renderer as SkinnedMeshRenderer;
                    var mesh = skin ? skin.sharedMesh : renderer.GetComponent<MeshFilter>()?.sharedMesh;
                    lines.Add("  R " + AnimationUtility.CalculateTransformPath(renderer.transform, actor) + " enabled=" + renderer.enabled + " active=" + renderer.gameObject.activeInHierarchy + " mesh=" + AssetDatabase.GetAssetPath(mesh) + " :: " + (mesh ? mesh.name + " vertices=" + mesh.vertexCount + " shapes=" + mesh.blendShapeCount + " bounds=" + mesh.bounds : "none"));
                    foreach (var mat in renderer.sharedMaterials.Where(m => m))
                        lines.Add("    M " + AssetDatabase.GetAssetPath(mat) + " shader=" + mat.shader.name + " base=" + (mat.HasProperty("_BaseMap") ? AssetDatabase.GetAssetPath(mat.GetTexture("_BaseMap")) : "") + " normal=" + (mat.HasProperty("_BumpMap") ? AssetDatabase.GetAssetPath(mat.GetTexture("_BumpMap")) : "") + " bump=" + (mat.HasProperty("_BumpScale") ? mat.GetFloat("_BumpScale") : 0) + " smooth=" + (mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : 0));
                }
            }
            foreach (var volume in UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                lines.Add("VOLUME " + volume.name + " " + AssetDatabase.GetAssetPath(volume.sharedProfile) + " " + (volume.sharedProfile ? string.Join(",",volume.sharedProfile.components.Select(c=>c.name+"="+c.active)) : ""));
            File.WriteAllLines(Output + "/audit.txt", lines);
            Debug.Log("CHARACTER_REFRESH_AUDIT " + lines.Count + " rows");
        }

        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Review Before")]
        public static void ReviewBefore() => WithOriginal(()=>Review("before"));
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Review After")]
        public static void ReviewAfter() => Review("after");

        static void Review(string stage)
        {
            Directory.CreateDirectory(Output + "/" + stage);
            var actors = CastRoot().Cast<Transform>().Where(t => t.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0).ToArray();
            var scene = EditorSceneManager.NewPreviewScene();
            var meshes = new List<Mesh>();
            try
            {
                var cg = new GameObject("Character audit camera"); SceneManager.MoveGameObjectToScene(cg,scene);
                var camera = cg.AddComponent<Camera>(); camera.cameraType=CameraType.Preview;camera.scene=scene;
                camera.orthographic=true; camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.77f,.82f,.84f);camera.nearClipPlane=.05f;camera.farClipPlane=50;
                foreach(var spec in new[]{(new Vector3(35,-30,0),1.1f,new Color(1,.95f,.89f)),(new Vector3(15,145,0),.7f,new Color(.8f,.9f,1))})
                {
                    var lg=new GameObject("Character audit light");SceneManager.MoveGameObjectToScene(lg,scene);var light=lg.AddComponent<Light>();light.type=LightType.Directional;light.intensity=spec.Item2;light.color=spec.Item3;light.shadows=LightShadows.None;lg.transform.rotation=Quaternion.Euler(spec.Item1);
                }
                var snapshots = new List<GameObject>();
                for(int i=0;i<actors.Length;i++)
                {
                    var actor=actors[i];var root=new GameObject(actor.name);SceneManager.MoveGameObjectToScene(root,scene);root.transform.rotation=Quaternion.Euler(0,180,0);
                    foreach(var r in actor.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled))
                    {
                        bool active=true;for(var p=r.transform;p!=actor && p!=null;p=p.parent)if(!p.gameObject.activeSelf)active=false;
                        if(!active)continue;
                        Mesh source;var sk=r as SkinnedMeshRenderer;
                        if(sk){source=UnityEngine.Object.Instantiate(sk.sharedMesh);source.ClearBlendShapes();source.vertices=YanYanaEditableCharacterExport.EvaluateSurface(sk).Select(actor.InverseTransformPoint).ToArray();source.RecalculateNormals();YanYanaCastAssets.SmoothSeams(source);}
                        else{var mf=r.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh)continue;source=UnityEngine.Object.Instantiate(mf.sharedMesh);var matrix=actor.worldToLocalMatrix*r.transform.localToWorldMatrix;source.vertices=source.vertices.Select(matrix.MultiplyPoint3x4).ToArray();source.normals=source.normals.Select(v=>matrix.inverse.transpose.MultiplyVector(v).normalized).ToArray();}
                        source.RecalculateBounds();meshes.Add(source);
                        var part=new GameObject(r.name);part.transform.SetParent(root.transform,false);part.AddComponent<MeshFilter>().sharedMesh=source;part.AddComponent<MeshRenderer>().sharedMaterials=r.sharedMaterials;
                    }
                    var bounds=new Bounds();bool first=true;foreach(var r in root.GetComponentsInChildren<Renderer>()){if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);}
                    root.transform.position+=new Vector3((i%7-3)*1.16f,-bounds.min.y,0);root.SetActive(false);snapshots.Add(root);
                }
                for(int group=0;group<(actors.Length+6)/7;group++)
                {
                    for(int i=0;i<snapshots.Count;i++)snapshots[i].SetActive(i/7==group);
                    camera.transform.position=new Vector3(0,1.12f,-7);camera.transform.LookAt(new Vector3(0,1.03f,0));camera.orthographicSize=1.30f;
                    YanYanaResidentWorkshopQA.Capture(camera,2520,820,Output+"/"+stage+"/lineup_"+group+".png");
                }
                for(int i=0;i<snapshots.Count;i++)
                {
                    for(int j=0;j<snapshots.Count;j++)snapshots[j].SetActive(i==j);
                    var center=snapshots[i].transform.position+Vector3.up*.98f;camera.transform.position=center+new Vector3(.08f,.05f,-4);camera.transform.LookAt(center);camera.orthographicSize=1.06f;
                    YanYanaResidentWorkshopQA.Capture(camera,640,900,Output+"/"+stage+"/"+Safe(actors[i].name)+".png");
                }
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);foreach(var mesh in meshes)UnityEngine.Object.DestroyImmediate(mesh);}
            Debug.Log("CHARACTER_REFRESH_REVIEW " + stage + " actors="+actors.Length);
        }

        static YanYanaCastAssets.Manifest Sources()=>JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));
        static T Resolve<T>(YanYanaCastAssets.AssetRef r) where T:UnityEngine.Object=>AssetDatabase.LoadAllAssetsAtPath(r.path).OfType<T>().First(o=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string g,out long id);return id==r.id;});
        static void WithOriginal(Action action)
        {
            var originals=Sources();var saved=new List<(SkinnedMeshRenderer skin,Mesh mesh,Material[] materials,bool enabled)>();var branches=new List<(GameObject branch,bool active)>();
            try
            {
                foreach(Transform actor in CastRoot())
                {
                    if(actor.Find("Cast visual"))foreach(string name in new[]{"Visual","Cast visual"}){var branch=actor.Find(name).gameObject;branches.Add((branch,branch.activeSelf));branch.SetActive(name=="Visual");}
                    foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var record=originals.sources.FirstOrDefault(s=>s.actor==actor.name&&s.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));if(record==null)continue;
                        saved.Add((skin,skin.sharedMesh,skin.sharedMaterials,skin.enabled));skin.sharedMesh=Resolve<Mesh>(record.mesh);skin.sharedMaterials=record.materials.Select(Resolve<Material>).ToArray();skin.enabled=record.enabled;
                    }
                }
                action();
            }
            finally{foreach(var s in saved){s.skin.sharedMesh=s.mesh;s.skin.sharedMaterials=s.materials;s.skin.enabled=s.enabled;}foreach(var b in branches)b.branch.SetActive(b.active);}
        }

        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Scene Closeups")]
        public static void SceneCloseups()
        {
            string output=Output+"/scene";Directory.CreateDirectory(output);var scene=SceneManager.GetActiveScene();var cameraObject=new GameObject("Temporary character review camera"){hideFlags=HideFlags.HideAndDontSave};SceneManager.MoveGameObjectToScene(cameraObject,scene);
            var camera=cameraObject.AddComponent<Camera>();if(Camera.main)camera.CopyFrom(Camera.main);camera.enabled=false;camera.cameraType=CameraType.Game;camera.scene=scene;camera.orthographic=false;camera.fieldOfView=42;camera.nearClipPlane=.03f;camera.ResetProjectionMatrix();
            var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;
            var renderer=AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Settings/PC_Renderer.asset");var ao=renderer.rendererFeatures.First(f=>f&&f.GetType().Name=="ScreenSpaceAmbientOcclusion");var savedAo=EditorJsonUtility.ToJson(ao);
            try
            {
                foreach(string name in new[]{"Eren","Aylin","Efe"})
                {
                    var actor=CastRoot().Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));
                    var target=animator.GetBoneTransform(HumanBodyBones.Head).position+actor.up*.10f;camera.transform.position=target+actor.TransformDirection(new Vector3(.13f,.025f,1.18f));camera.transform.LookAt(target);
                    YanYanaResidentWorkshopQA.Capture(camera,900,1100,output+"/"+name+"_after.png");
                    if(name=="Eren")
                    {
                        var so=new SerializedObject(ao);so.FindProperty("m_Settings.AOMethod").intValue=0;so.FindProperty("m_Settings.Samples").intValue=1;so.FindProperty("m_Settings.Intensity").floatValue=.4f;so.FindProperty("m_Settings.Radius").floatValue=.3f;so.ApplyModifiedPropertiesWithoutUndo();
                        WithOriginal(()=>YanYanaResidentWorkshopQA.Capture(camera,900,1100,output+"/"+name+"_before.png"));EditorJsonUtility.FromJsonOverwrite(savedAo,ao);
                        target=actor.TransformPoint(new Vector3(0,.86f,0));camera.transform.position=actor.TransformPoint(new Vector3(.18f,1.02f,2.7f));camera.transform.LookAt(target);
                        YanYanaResidentWorkshopQA.Capture(camera,900,1100,output+"/Eren_outfit_after.png");
                        WithOriginal(()=>YanYanaResidentWorkshopQA.Capture(camera,900,1100,output+"/Eren_outfit_before.png"));
                    }
                }
            }
            finally{EditorJsonUtility.FromJsonOverwrite(savedAo,ao);UnityEngine.Object.DestroyImmediate(cameraObject);}
            File.WriteAllLines(output+"/lights.txt",UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include,FindObjectsSortMode.None).Select(l=>l.name+" / "+l.type+" bias="+l.shadowBias+" normalBias="+l.shadowNormalBias+" shadows="+l.shadows));
            Debug.Log("CHARACTER_SCENE_CLOSEUPS_COMPLETE");
        }

        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Finish And Save")]
        public static void FinishAndSave()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play Mode before authoring.");
            var scene=SceneManager.GetActiveScene();var remap=new Dictionary<UnityEngine.Object,UnityEngine.Object>();
            foreach(Transform actor in CastRoot())if(actor.Find("Cast visual"))
            {
                var previous=actor.Find("Visual");var current=actor.Find("Cast visual");
                remap[previous.GetComponent<Animator>()]=current.GetComponent<Animator>();
                remap[previous.GetComponentInChildren<SkinnedMeshRenderer>(true)]=current.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.sharedMesh.blendShapeCount>0);
            }
            int changed=0;
            foreach(var component in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MonoBehaviour>(true)).Where(c=>c))
            {
                var serialized=new SerializedObject(component);var p=serialized.GetIterator();bool dirty=false;
                while(p.Next(true))if(p.propertyType==SerializedPropertyType.ObjectReference&&p.objectReferenceValue&&remap.TryGetValue(p.objectReferenceValue,out var value)){p.objectReferenceValue=value;dirty=true;changed++;}
                if(dirty){serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(component);PrefabUtility.RecordPrefabInstancePropertyModifications(component);}
            }
            int staleOverrides=StaleMaterialOverrides(true);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            var used=new HashSet<string>(AssetDatabase.GetDependencies(scene.path,true));int removed=0;
            // Only discard unused first-pass colour swatches made by this authoring tool.
            foreach(string path in AssetDatabase.FindAssets("t:Material",new[]{YanYanaCastAssets.Root}).Select(AssetDatabase.GUIDToAssetPath))
                if(!used.Contains(path)&&new[]{"Outerwear","Trousers","Hair","Shirt","Trim"}.Contains(Path.GetFileNameWithoutExtension(path))){AssetDatabase.DeleteAsset(path);removed++;}
            AssetDatabase.SaveAssets();File.WriteAllText(Output+"/saved.txt","Scene saved. Background animation references rebound="+changed+". Obsolete prefab material overrides removed="+staleOverrides+". Unused authoring swatches removed="+removed+". No runtime scripts added.");
            Debug.Log("CHARACTER_REFRESH_SAVED");
        }

        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Validate")]
        public static void Validate()
        {
            var sources=Sources();var errors=new List<string>();var rows=new List<string>();int actors=0,skins=0,shapes=0;float contactDelta=0;
            foreach(Transform actor in CastRoot())
            {
                var renderers=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor)).ToArray();if(renderers.Length==0)continue;actors++;
                var animator=actor.GetComponentsInChildren<Animator>(true).FirstOrDefault(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));
                if(!animator||!animator.avatar||!animator.avatar.isHuman||!animator.avatar.isValid)errors.Add(actor.name+": invalid avatar");
                var points=new List<Vector3>();
                foreach(var skin in renderers)
                {
                    skins++;var mesh=skin.sharedMesh;if(!mesh){errors.Add(actor.name+": missing mesh");continue;}
                    if(skin.bones.Any(b=>!b)||mesh.bindposes.Length!=skin.bones.Length)errors.Add(actor.name+": incomplete skeleton");
                    if(skin.sharedMaterials.Length!=mesh.subMeshCount||skin.sharedMaterials.Any(m=>!m||!m.shader||!m.shader.isSupported))errors.Add(actor.name+": invalid materials");
                    var record=sources.sources.First(s=>s.actor==actor.name&&s.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));var original=Resolve<Mesh>(record.mesh);
                    var extras=skin.sharedMaterials.Skip(record.materials.Length).Select(m=>m?m.name:"").ToArray();
                    bool repairedHands=extras.Length>0&&extras[0]=="CleanHands";
                    int shoeStart=record.materials.Length+(repairedHands?1:0);
                    bool repairedFootwear=extras.Skip(repairedHands?1:0).SequenceEqual(new[]{"CleanFootwear_Upper","CleanFootwear_Sole","CleanFootwear_Laces"});
                    bool handsOnly=repairedHands&&extras.Length==1;
                    bool polishedNeck=skin.name=="Ece_SculptedBody"&&new[]{"Ece","Mina"}.Contains(YanYanaResidentWorkshop.Identity(actor.name))&&extras.SequenceEqual(new[]{"NeckSkin"});
                    if(mesh.subMeshCount!=record.materials.Length&&!repairedFootwear&&!polishedNeck&&!handsOnly)errors.Add(actor.name+": unexpected garment segmentation");
                    if(polishedNeck&&mesh.GetTriangles(mesh.subMeshCount-1).Any(i=>i>=original.vertexCount))errors.Add(actor.name+": neck shading unexpectedly changes vertex binding");
                    if(skin.sharedMaterials.Any(m=>m&&new[]{"Outerwear","Trousers","Hair","Shirt","Trim"}.Contains(m.name)))errors.Add(actor.name+": obsolete triangle colour material remains assigned");
                    if(((repairedFootwear||handsOnly)?mesh.vertexCount<=original.vertexCount:mesh.vertexCount!=original.vertexCount)||mesh.blendShapeCount!=original.blendShapeCount)errors.Add(actor.name+": vertex or shape binding changed");
                    if(handsOnly&&mesh.GetTriangles(record.materials.Length).Any(i=>i<original.vertexCount))errors.Add(actor.name+": repaired hands unexpectedly reuse original body vertices");
                    if(repairedFootwear)
                    {
                        var weights=mesh.boneWeights;var sourceWeights=original.boneWeights;
                        foreach(var w in weights)if(Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1)>.0001f||new[]{w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3}.Any(b=>b<0||b>=skin.bones.Length)){errors.Add(actor.name+": invalid skin weights");break;}
                        foreach(int slot in Enumerable.Range(shoeStart,3))
                            if(mesh.GetTriangles(slot).Any(v=>v<original.vertexCount))errors.Add(actor.name+": footwear includes original face/body vertices");
                        var posed=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();
                        float ankle=Mathf.Max(actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position).y,actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightFoot).position).y);
                        var shoeVertices=Enumerable.Range(shoeStart,3).SelectMany(mesh.GetTriangles).Distinct();
                        if(shoeVertices.Any(v=>posed[v].y>ankle+.18f))errors.Add(actor.name+": repaired footwear is above the ankle region");
                    }
                    var vertices=mesh.vertices;var before=original.vertices;
                    if(vertices.Any(v=>!float.IsFinite(v.x)||!float.IsFinite(v.y)||!float.IsFinite(v.z)))errors.Add(actor.name+": nonfinite geometry");
                    bool protectedContact=actor.name=="Ada"||actor.name=="Efe";
                    var contactIndices=protectedContact?YanYanaInteractionHands.Read(actor.name).hands.SelectMany(h=>h.indices).Distinct().ToArray():Array.Empty<int>();
                    // Preserve the actual grip vertices and curl deltas. Adjacent cloth
                    // seam copies are intentionally rebound to those same contact vertices.
                    var contactWeights=mesh.boneWeights;var originalContactWeights=original.boneWeights;
                    foreach(int i in contactIndices){contactDelta=Mathf.Max(contactDelta,Vector3.Distance(vertices[i],before[i]));if(!contactWeights[i].Equals(originalContactWeights[i]))errors.Add(actor.name+": contact bone binding changed at "+i);}
                    if((actor.name=="Idil"||actor.name=="Bora")&&mesh!=original)errors.Add(actor.name+": protected mesh changed");
                    for(int shape=0;shape<mesh.blendShapeCount;shape++)
                    {
                        shapes++;if(mesh.GetBlendShapeName(shape)!=original.GetBlendShapeName(shape))errors.Add(actor.name+": renamed shape");
                        var dv=new Vector3[mesh.vertexCount];var db=new Vector3[original.vertexCount];mesh.GetBlendShapeFrameVertices(shape,0,dv,null,null);original.GetBlendShapeFrameVertices(shape,0,db,null,null);
                        if(dv.Any(v=>!float.IsFinite(v.x)||!float.IsFinite(v.y)||!float.IsFinite(v.z)))errors.Add(actor.name+": nonfinite expression");
                        foreach(int i in contactIndices)contactDelta=Mathf.Max(contactDelta,Vector3.Distance(dv[i],db[i]));
                    }
                    points.AddRange(YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint));
                }
                var bounds=new Bounds(points[0],Vector3.zero);foreach(var p in points)bounds.Encapsulate(p);
                if(bounds.size.y<.8f||bounds.size.y>2.2f||bounds.size.x>1.5f)errors.Add(actor.name+": unexpected posed bounds "+bounds);
                rows.Add(actor.name+": valid avatar, "+renderers.Length+" visible skins, height="+bounds.size.y.ToString("F3")+" m");
            }
            int staleOverrides=StaleMaterialOverrides(false);if(staleOverrides!=0)errors.Add("Obsolete prefab material overrides: "+staleOverrides);
            if(actors!=32)errors.Add("Expected 32 actors, found "+actors);if(contactDelta>.0001f)errors.Add("Protected interaction vertices changed: "+contactDelta);
            rows.Insert(0,"actors="+actors+" visibleSkins="+skins+" retainedShapes="+shapes+" protectedContactMaxRawDelta="+contactDelta+" errors="+errors.Count);rows.AddRange(errors);
            File.WriteAllLines(Output+"/validation.txt",rows);if(errors.Count>0)throw new InvalidOperationException(string.Join("; ",errors));Debug.Log("CHARACTER_REFRESH_VALIDATION_PASS "+rows[0]);
        }
    }
}
