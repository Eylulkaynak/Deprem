// Editor-only surface inspection; never attached to a scene object.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaSurfaceDiagnostics
    {
        const string Output="ClientExports/YanYana/CharacterRefresh/SurfaceRepair";
        [Serializable] public class Group { public int[] triangles; }
        [Serializable] public class Surface { public Vector3[] positions, raw, normals; public Vector2[] uv; public Group[] groups; public BoneWeight[] weights; }
        static Transform Eren()=>SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)=="Eren");
        static Surface Data(SkinnedMeshRenderer skin,Mesh mesh,Transform actor)=>new Surface {positions=YanYanaEditableCharacterExport.EvaluateSurface(skin,mesh).Select(actor.InverseTransformPoint).ToArray(),raw=mesh.vertices,normals=mesh.normals,uv=mesh.uv,weights=mesh.boneWeights,groups=Enumerable.Range(0,mesh.subMeshCount).Select(i=>new Group{triangles=mesh.GetTriangles(i)}).ToArray()};
        [Serializable] public class Landmark {public string name;public Vector3 position;}
        [Serializable] public class HandLandmarks {public Landmark[] bones;}
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Export Motion Defects")]
        public static void ExportMotionDefects()
        {
            string directory=".codex_tmp/cast_motion_review_20261012/defects";Directory.CreateDirectory(directory);
            var manifest=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));
            foreach(var name in new[]{"Ada","Efe","Elif","Lale","Asli","Derya","Ece","Mina","Can","Cem","Idil","Arda"})
            {
                var actor=Eren().parent.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);var lines=new System.Collections.Generic.List<string>();
                foreach(var renderer in actor.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled&&YanYanaCastAssets.VisibleBranch(r.transform,actor)))
                {
                    string path=AnimationUtility.CalculateTransformPath(renderer.transform,actor);lines.Add(path+" | "+renderer.GetType().Name+" | position="+actor.InverseTransformPoint(renderer.bounds.center)+" | "+string.Join(",",renderer.sharedMaterials.Select(AssetDatabase.GetAssetPath)));
                    if(renderer is SkinnedMeshRenderer skin)
                    {
                        string key=name+"-"+skin.name;File.WriteAllText(directory+"/"+key+"-current.json",JsonUtility.ToJson(Data(skin,skin.sharedMesh,actor)));
                        File.WriteAllText(directory+"/"+key+"-bones.json",JsonUtility.ToJson(new HandLandmarks{bones=skin.bones.Select(b=>new Landmark{name=b.name,position=actor.InverseTransformPoint(b.position)}).ToArray()}));
                        var record=manifest.sources.FirstOrDefault(s=>s.actor==actor.name&&s.renderer==path);
                        if(record!=null){var source=AssetDatabase.LoadAllAssetsAtPath(record.mesh.path).OfType<Mesh>().First(m=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string g,out long id);return id==record.mesh.id;});File.WriteAllText(directory+"/"+key+"-source.json",JsonUtility.ToJson(Data(skin,source,actor)));}
                    }
                }
                File.WriteAllLines(directory+"/"+name+"-renderers.txt",lines);
            }
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Export Hand Landmarks")]
        public static void ExportHandLandmarks()
        {
            var manifest=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));
            foreach(var name in new[]{"Aylin","Ece","Mina"})
            {
                var actor=Eren().parent.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);
                var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor)&&(name=="Aylin"||s.name.EndsWith("_Wardrobe")));
                var record=manifest.sources.First(s=>s.actor==actor.name&&s.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));
                var source=AssetDatabase.LoadAllAssetsAtPath(record.mesh.path).OfType<Mesh>().First(m=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string g,out long id);return id==record.mesh.id;});
                File.WriteAllText(Output+"/hand-source-"+name+".json",JsonUtility.ToJson(Data(skin,source,actor)));
                File.WriteAllText(Output+"/hand-bones-"+name+".json",JsonUtility.ToJson(new HandLandmarks{bones=skin.bones.Select(b=>new Landmark{name=b.name,position=actor.InverseTransformPoint(b.position)}).ToArray()}));
            }
        }

        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Diagnose Surface")]
        public static void Diagnose()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Inspect in Edit Mode.");
            Directory.CreateDirectory(Output);
            var actor=Eren();var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);
            var manifest=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));
            var record=manifest.sources.First(s=>s.actor==actor.name&&s.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));
            var source=AssetDatabase.LoadAllAssetsAtPath(record.mesh.path).OfType<Mesh>().First(m=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string g,out long id);return id==record.mesh.id;});
            File.WriteAllText(Output+"/current.json",JsonUtility.ToJson(Data(skin,skin.sharedMesh,actor)));
            File.WriteAllText(Output+"/source.json",JsonUtility.ToJson(Data(skin,source,actor)));
            var saved=skin.sharedMesh;var materials=skin.sharedMaterials;
            var clay=new Material(Shader.Find("Universal Render Pipeline/Lit"));clay.SetColor("_BaseColor",new Color(.6f,.7f,.8f));clay.SetFloat("_Smoothness",.1f);
            try
            {
                Capture("current");
                skin.sharedMesh=source;Capture("source");
                skin.sharedMesh=saved;skin.sharedMaterials=Enumerable.Repeat(clay,saved.subMeshCount).ToArray();Capture("clay");
                clay.SetFloat("_Cull",0);Capture("double-sided-clay");
            }
            finally{skin.sharedMesh=saved;skin.sharedMaterials=materials;UnityEngine.Object.DestroyImmediate(clay);}
            Debug.Log("CHARACTER_SURFACE_DIAGNOSTICS_COMPLETE");
        }

        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Capture Surface Angles")]
        public static void CaptureCurrent()=>Capture("repaired");
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Capture Wardrobe Regions")]
        public static void CaptureRegions()
        {
            var skin=Eren().GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);var material=skin.sharedMaterial;float debug=material.GetFloat("_MaskDebug");
            try{material.SetFloat("_MaskDebug",1);Capture("wardrobe-regions");}finally{material.SetFloat("_MaskDebug",debug);}
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Inspect Thin Surfaces")]
        public static void ThinSurfaces()
        {
            foreach(var name in new[]{"Aylin","Ece","Mina","Ada","Efe"})
            {
                var actor=Eren().parent.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);
                var materials=actor.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).Where(m=>m&&m.HasProperty("_Cull")).Distinct().ToArray();var values=materials.Select(m=>m.GetFloat("_Cull")).ToArray();
                try{foreach(var m in materials)m.SetFloat("_Cull",0);Capture("two-sided/"+name,actor);}
                finally{for(int i=0;i<materials.Length;i++)materials[i].SetFloat("_Cull",values[i]);}
            }
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Capture All Surface Angles")]
        public static void CaptureAll()
        {
            var root=Eren().parent;var renderers=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var visibility=renderers.Select(r=>r.forceRenderingOff).ToArray();
            try
            {
                foreach(Transform actor in root)
                {
                    if(!actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor)))continue;
                    for(int i=0;i<renderers.Length;i++)renderers[i].forceRenderingOff=visibility[i]||!renderers[i].transform.IsChildOf(actor);
                    string key=string.Concat(actor.name.Select(c=>char.IsLetterOrDigit(c)?c:'_'));
                    Capture("cast/"+key,actor);
                }
            }
            finally{for(int i=0;i<renderers.Length;i++)if(renderers[i])renderers[i].forceRenderingOff=visibility[i];}
            Debug.Log("CHARACTER_ALL_SURFACES_CAPTURED");
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Frame Eren Back")]
        public static void FrameBack()
        {
            var actor=Eren();var view=SceneView.lastActiveSceneView??EditorWindow.GetWindow<SceneView>();
            var target=actor.TransformPoint(new Vector3(0,1.04f,0));var position=actor.TransformPoint(new Vector3(-.1f,1.10f,-.87f));
            view.LookAtDirect(target,Quaternion.LookRotation(target-position),.48f);view.Focus();view.Repaint();
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Isolate Skin Draw")]
        public static void IsolateSkinDraw()
        {
            var actor=Eren();var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);
            var original=skin.sharedMesh;var materials=skin.sharedMaterials;var block=new MaterialPropertyBlock();skin.GetPropertyBlock(block);
            var perSlot=materials.Select((m,i)=>{var b=new MaterialPropertyBlock();skin.GetPropertyBlock(b,i);return b;}).ToArray();
            File.WriteAllText(Output+"/draw-state.txt","PropertyBlock="+skin.HasPropertyBlock()+"\n"+string.Join("\n",actor.GetComponentsInChildren<Renderer>(true).Select(r=>r.name+" enabled="+r.enabled+" active="+r.gameObject.activeInHierarchy+" materials="+string.Join(",",r.sharedMaterials.Select(m=>m?m.name:"null")))));
            var clay=new Material(Shader.Find("Universal Render Pipeline/Lit"));clay.SetColor("_BaseColor",new Color(.55f,.72f,.84f));clay.SetFloat("_Smoothness",0);
            var fresh=new Mesh{name="Fresh surface buffer",indexFormat=original.indexFormat};
            fresh.vertices=original.vertices;fresh.normals=original.normals;fresh.tangents=original.tangents;fresh.uv=original.uv;fresh.boneWeights=original.boneWeights;fresh.bindposes=original.bindposes;
            fresh.subMeshCount=original.subMeshCount;for(int s=0;s<fresh.subMeshCount;s++)fresh.SetTriangles(original.GetTriangles(s),s);fresh.RecalculateBounds();
            try
            {
                skin.SetPropertyBlock(null);for(int i=0;i<materials.Length;i++)skin.SetPropertyBlock(null,i);Capture("no-property-block");
                skin.sharedMaterials=Enumerable.Repeat(clay,original.subMeshCount).ToArray();Capture("repaired-clay");
                clay.SetFloat("_Cull",0);Capture("repaired-two-sided-clay");clay.SetFloat("_Cull",2);
                skin.sharedMesh=fresh;Capture("new-native-mesh-clay");skin.sharedMaterials=materials;Capture("new-native-mesh");
            }
            finally{skin.sharedMesh=original;skin.sharedMaterials=materials;skin.SetPropertyBlock(block);for(int i=0;i<materials.Length;i++)skin.SetPropertyBlock(perSlot[i],i);UnityEngine.Object.DestroyImmediate(clay);UnityEngine.Object.DestroyImmediate(fresh);}
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Read GPU Surface")]
        public static void ReadGpu()
        {
            var actor=Eren();var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);
            var old=skin.vertexBufferTarget;skin.vertexBufferTarget|=GraphicsBuffer.Target.Raw;Capture("gpu-read");
            try
            {
                using(var buffer=skin.GetVertexBuffer())
                {
                    var raw=new float[buffer.count*buffer.stride/4];buffer.GetData(raw);
                    File.WriteAllText(Output+"/gpu-buffer.json",JsonUtility.ToJson(new GpuBuffer{stride=buffer.stride,count=buffer.count,raw=raw,transform=skin.transform.localToWorldMatrix,actor=actor.localToWorldMatrix}));
                    File.WriteAllText(Output+"/cpu-repaired.json",JsonUtility.ToJson(Data(skin,skin.sharedMesh,actor)));
                }
            }
            finally{skin.vertexBufferTarget=old;}
        }
        [Serializable] public class GpuBuffer {public int stride,count;public float[] raw;public Matrix4x4 transform,actor;}
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Probe CPU Skinning")]
        public static void CpuSkinning()
        {
            var mode=PlayerSettings.meshDeformation;File.WriteAllText(Output+"/skinning-mode-before.txt",mode.ToString());
            PlayerSettings.meshDeformation=MeshDeformation.CPU;
            double until=EditorApplication.timeSinceStartup+1;EditorApplication.CallbackFunction wait=null;
            wait=()=>{if(EditorApplication.timeSinceStartup<until){EditorApplication.QueuePlayerLoopUpdate();return;}EditorApplication.update-=wait;
                try{Capture("cpu-skinning");}finally{PlayerSettings.meshDeformation=mode;}};
            EditorApplication.update+=wait;EditorApplication.QueuePlayerLoopUpdate();SceneView.RepaintAll();
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Diagnose Skinning")]
        public static void Skinning()
        {
            var actor=Eren();var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);
            var quality=skin.quality;var values=Enumerable.Range(0,skin.sharedMesh.blendShapeCount).Select(s=>skin.GetBlendShapeWeight(s)).ToArray();
            var lines=new System.Collections.Generic.List<string>{"quality="+quality+" project="+QualitySettings.skinWeights};
            for(int s=0;s<values.Length;s++)lines.Add(s+" "+skin.sharedMesh.GetBlendShapeName(s)+"="+values[s]);
            void Delta(string stage)
            {
                var baked=new Mesh();skin.BakeMesh(baked);var actual=baked.vertices.Select(v=>actor.InverseTransformPoint(skin.transform.TransformPoint(v))).ToArray();
                var expected=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();
                lines.Add(stage+" maxCpuDelta="+actual.Select((v,i)=>Vector3.Distance(v,expected[i])).Max());UnityEngine.Object.DestroyImmediate(baked);
            }
            try
            {
                Delta("original");skin.quality=SkinQuality.Bone4;Delta("four-bones");Capture("four-bones");
                for(int s=0;s<values.Length;s++)skin.SetBlendShapeWeight(s,0);Delta("zero-shapes");Capture("zero-shapes");
            }
            finally{skin.quality=quality;for(int s=0;s<values.Length;s++)skin.SetBlendShapeWeight(s,values[s]);}
            File.WriteAllLines(Output+"/skinning.txt",lines);
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Diagnose Surface Normals")]
        public static void SurfaceNormals()
        {
            var actor=Eren();var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);var original=skin.sharedMesh;
            var cast=skin.shadowCastingMode;var update=skin.updateWhenOffscreen;var authored=UnityEngine.Object.Instantiate(original);var posed=UnityEngine.Object.Instantiate(original);bool deferred=false;
            try
            {
                skin.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;Capture("no-self-shadow");skin.shadowCastingMode=cast;
                posed.ClearBlendShapes();posed.vertices=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();posed.RecalculateNormals();
                var weights=authored.boneWeights;var normals=posed.normals;var matrices=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*original.bindposes[i]).ToArray();
                for(int i=0;i<normals.Length;i++)
                {
                    var w=weights[i];var m=new Matrix4x4();for(int j=0;j<16;j++)m[j]=matrices[w.boneIndex0][j]*w.weight0+matrices[w.boneIndex1][j]*w.weight1+matrices[w.boneIndex2][j]*w.weight2+matrices[w.boneIndex3][j]*w.weight3;
                    normals[i]=m.inverse.MultiplyVector(normals[i]).normalized;
                }
                authored.normals=normals;skin.sharedMesh=authored;skin.updateWhenOffscreen=true;
                double until=EditorApplication.timeSinceStartup+.5;EditorApplication.CallbackFunction wait=null;
                wait=()=>{if(EditorApplication.timeSinceStartup<until){EditorApplication.QueuePlayerLoopUpdate();return;}EditorApplication.update-=wait;
                    try{Capture("posed-normals");using(var buffer=skin.GetVertexBuffer()){var raw=new float[buffer.count*buffer.stride/4];buffer.GetData(raw);File.WriteAllText(Output+"/gpu-posed-normals.json",JsonUtility.ToJson(new GpuBuffer{stride=buffer.stride,count=buffer.count,raw=raw,transform=skin.transform.localToWorldMatrix,actor=actor.localToWorldMatrix}));}File.WriteAllText(Output+"/mesh-posed-normals.json",JsonUtility.ToJson(Data(skin,authored,actor)));}
                    finally{skin.sharedMesh=original;skin.shadowCastingMode=cast;skin.updateWhenOffscreen=update;UnityEngine.Object.DestroyImmediate(authored);UnityEngine.Object.DestroyImmediate(posed);}};
                EditorApplication.update+=wait;EditorApplication.QueuePlayerLoopUpdate();SceneView.RepaintAll();deferred=true;
            }
            finally{if(!deferred){skin.sharedMesh=original;skin.shadowCastingMode=cast;skin.updateWhenOffscreen=update;UnityEngine.Object.DestroyImmediate(authored);UnityEngine.Object.DestroyImmediate(posed);}}
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Diagnose Fresh Skin")]
        public static void FreshSkin()
        {
            var actor=Eren();var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);var original=skin.sharedMesh;
            var go=new GameObject("Temporary fresh skin"){hideFlags=HideFlags.HideAndDontSave};go.transform.SetParent(skin.transform.parent,false);
            go.transform.localPosition=skin.transform.localPosition;go.transform.localRotation=skin.transform.localRotation;go.transform.localScale=skin.transform.localScale;
            var fresh=go.AddComponent<SkinnedMeshRenderer>();fresh.sharedMesh=original;fresh.sharedMaterials=skin.sharedMaterials;fresh.bones=skin.bones;fresh.rootBone=skin.rootBone;fresh.localBounds=skin.localBounds;fresh.updateWhenOffscreen=true;
            var rebased=UnityEngine.Object.Instantiate(original);rebased.ClearBlendShapes();rebased.vertices=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();
            rebased.bindposes=skin.bones.Select(b=>b.worldToLocalMatrix*actor.localToWorldMatrix).ToArray();rebased.RecalculateNormals();rebased.RecalculateTangents();rebased.RecalculateBounds();
            skin.enabled=false;int stage=0;double until=EditorApplication.timeSinceStartup+.5;EditorApplication.CallbackFunction wait=null;
            wait=()=>{if(EditorApplication.timeSinceStartup<until){EditorApplication.QueuePlayerLoopUpdate();return;}
                try
                {
                    if(stage==0){Capture("fresh-skin");fresh.sharedMesh=rebased;until=EditorApplication.timeSinceStartup+.5;stage=1;return;}
                    Capture("rebased-skin");
                }
                catch(Exception e){Debug.LogException(e);}
                if(stage==1){EditorApplication.update-=wait;skin.enabled=true;UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(rebased);}
            };EditorApplication.update+=wait;EditorApplication.QueuePlayerLoopUpdate();SceneView.RepaintAll();
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Diagnose Draw Surface")]
        public static void DrawSurface()
        {
            var actor=Eren();var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);var original=skin.sharedMesh;
            var mesh=UnityEngine.Object.Instantiate(original);var go=new GameObject("Temporary CPU surface"){hideFlags=HideFlags.HideAndDontSave};go.transform.SetParent(actor,false);
            try
            {
                mesh.ClearBlendShapes();mesh.vertices=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();mesh.RecalculateNormals();mesh.RecalculateBounds();
                go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
                Capture("cpu");
                go.SetActive(false);skin.enabled=true;
                UnityEngine.Object.DestroyImmediate(mesh);mesh=UnityEngine.Object.Instantiate(original);
                for(int sub=0;sub<mesh.subMeshCount;sub++){var indices=mesh.GetTriangles(sub);for(int i=0;i<indices.Length;i+=3){int t=indices[i];indices[i]=indices[i+2];indices[i+2]=t;}mesh.SetTriangles(indices,sub);}
                mesh.RecalculateNormals();skin.sharedMesh=mesh;Capture("flipped");
            }
            finally{skin.enabled=true;skin.sharedMesh=original;UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(mesh);}
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Diagnose Bind Pose")]
        public static void BindPose()
        {
            var actor=Eren();var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);
            var transforms=skin.bones.Select(b=>(bone:b,position:b.localPosition,rotation:b.localRotation,scale:b.localScale)).ToArray();
            var matrices=skin.sharedMesh.bindposes.Select(m=>skin.transform.localToWorldMatrix*m.inverse).ToArray();
            int Depth(Transform t){int d=0;while(t.parent){d++;t=t.parent;}return d;}
            try
            {
                foreach(int i in Enumerable.Range(0,skin.bones.Length).OrderBy(i=>Depth(skin.bones[i])))skin.bones[i].SetPositionAndRotation(matrices[i].GetColumn(3),matrices[i].rotation);
                File.WriteAllText(Output+"/bind-pose.json",JsonUtility.ToJson(Data(skin,skin.sharedMesh,actor)));
                Capture("bind-pose");
            }
            finally{foreach(var saved in transforms){saved.bone.localPosition=saved.position;saved.bone.localRotation=saved.rotation;saved.bone.localScale=saved.scale;}}
            Debug.Log("CHARACTER_BIND_POSE_DIAGNOSTICS_COMPLETE");
        }
        static void Capture(string stage,Transform selectedActor=null)
        {
            Directory.CreateDirectory(Output+"/"+stage);var actor=selectedActor?selectedActor:Eren();
            float scale=selectedActor?actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor)).SelectMany(s=>YanYanaEditableCharacterExport.EvaluateSurface(s)).Select(actor.InverseTransformPoint).Max(p=>p.y)/1.71f:1;
            var go=new GameObject("Temporary surface camera"){hideFlags=HideFlags.HideAndDontSave};
            var camera=go.AddComponent<Camera>();if(Camera.main)camera.CopyFrom(Camera.main);
            camera.enabled=false;camera.cameraType=CameraType.Game;camera.scene=SceneManager.GetActiveScene();camera.orthographic=false;camera.fieldOfView=42;camera.nearClipPlane=.02f;camera.ResetProjectionMatrix();
            var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;
            try
            {
                foreach(var shot in new[]{
                    ("front",new Vector3(.18f,1.02f,2.7f),new Vector3(0,.86f,0)),
                    ("back",new Vector3(-.18f,1.02f,-2.7f),new Vector3(0,.86f,0)),
                    ("side",new Vector3(2.5f,1.0f,.25f),new Vector3(0,.86f,0)),
                    ("feet",new Vector3(.35f,.40f,.9f),new Vector3(0,.16f,0)),
                    ("back-detail",new Vector3(-.10f,1.10f,-.87f),new Vector3(0,1.04f,0)),
                    ("hand",new Vector3(.89f,.84f,.58f),new Vector3(.37f,.63f,.02f))})
                {
                    camera.transform.position=actor.TransformPoint(shot.Item2*scale);camera.transform.LookAt(actor.TransformPoint(shot.Item3*scale));
                    YanYanaResidentWorkshopQA.Capture(camera,800,900,Output+"/"+stage+"/"+shot.Item1+".png");
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(go);}
        }
    }
}
