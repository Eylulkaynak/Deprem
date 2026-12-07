// Editor-only comparison of native skinning and a CPU bake in the same frozen pose.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaEyelidNativeProbe
    {
        const string Output=".codex_tmp/face_palette_20261012/native-probe";
        static readonly string[] Labels={"native-open","native-closed","cpu-closed","fresh-closed","fresh-position-only","native-two-sided"};
        static SkinnedMeshRenderer skin;static Mesh original,fresh,baked;static GameObject bakeObject;
        static Material[] originalMaterials,temporaryMaterials;static Camera camera;static RenderTexture rt;static Texture2D pixels;
        static int stage,ticks;static bool running;
        [MenuItem("Tools/Yan Yana/QA/Probe Native Eyelids")]
        public static void Start()
        {
            if(!EditorApplication.isPlaying||SceneManager.GetActiveScene().path!="Assets/YanYana/Editor/CastMotionReviewScene.unity")throw new InvalidOperationException("Play the saved cast studio first.");
            if(running)throw new InvalidOperationException("Probe already active.");
            var cast=GameObject.Find("Review cast").transform;foreach(Transform a in cast)a.gameObject.SetActive(false);
            var actor=cast.Cast<Transform>().Single(a=>YanYanaResidentWorkshop.Identity(a.name)=="Deniz");actor.gameObject.SetActive(true);actor.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));animator.enabled=true;animator.Rebind();animator.Update(0);animator.enabled=false;
            skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(s=>s.enabled&&s.sharedMesh&&s.sharedMesh.GetBlendShapeIndex("Blink")>=0&&YanYanaCastAssets.VisibleBranch(s.transform,actor));
            original=skin.sharedMesh;originalMaterials=skin.sharedMaterials;skin.vertexBufferTarget|=GraphicsBuffer.Target.Raw;skin.updateWhenOffscreen=true;
            Directory.CreateDirectory(Output);File.WriteAllText(Output+"/state.txt",AssetDatabase.GetAssetPath(original)+" vertices="+original.vertexCount+" quality="+skin.quality+" global="+QualitySettings.skinWeights+" deformation="+PlayerSettings.meshDeformation+"\n"+string.Join("\n",Enumerable.Range(0,original.blendShapeCount).Select(i=>original.GetBlendShapeName(i)+" frames="+original.GetBlendShapeFrameCount(i)))+"\n");
            var bounds=YanYanaFaceSeamRepair.HeadBounds(actor);var focus=actor.TransformPoint(bounds.center);
            rt=new RenderTexture(900,900,24,RenderTextureFormat.ARGB32);rt.Create();pixels=new Texture2D(900,900,TextureFormat.RGB24,false);
            camera=new GameObject("Temporary eyelid native probe camera").AddComponent<Camera>();camera.targetTexture=rt;camera.orthographic=true;camera.orthographicSize=bounds.size.y*.55f;camera.nearClipPlane=.01f;camera.farClipPlane=10;camera.allowHDR=false;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.5f,.65f,.66f);camera.transform.position=focus+Quaternion.AngleAxis(-40,Vector3.up)*Vector3.forward*2;camera.transform.LookAt(focus);
            camera.GetUniversalAdditionalCameraData().antialiasing=AntialiasingMode.None;
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.4f,.43f,.47f);
            foreach(var spec in new[]{(new Vector3(25,-25,0),1.7f),(new Vector3(10,150,0),.8f)}){var l=new GameObject("Temporary eyelid probe light").AddComponent<Light>();l.type=LightType.Directional;l.intensity=spec.Item2;l.shadows=LightShadows.None;l.transform.rotation=Quaternion.Euler(spec.Item1);}
            stage=0;ticks=0;running=true;Configure();RenderPipelineManager.endCameraRendering+=Capture;EditorApplication.playModeStateChanged+=OnPlayMode;
        }
        static Mesh Fresh(bool normals)
        {
            var m=new Mesh{name="Temporary fresh eyelid mesh",indexFormat=original.indexFormat};m.vertices=original.vertices;m.normals=original.normals;m.tangents=original.tangents;m.uv=original.uv;m.boneWeights=original.boneWeights;m.bindposes=original.bindposes;m.subMeshCount=original.subMeshCount;
            for(int sub=0;sub<m.subMeshCount;sub++)m.SetTriangles(original.GetTriangles(sub),sub);
            for(int s=0;s<original.blendShapeCount;s++)for(int f=0;f<original.GetBlendShapeFrameCount(s);f++)
            {var d=new Vector3[m.vertexCount];var n=new Vector3[m.vertexCount];var t=new Vector3[m.vertexCount];original.GetBlendShapeFrameVertices(s,f,d,n,t);m.AddBlendShapeFrame(original.GetBlendShapeName(s),original.GetBlendShapeFrameWeight(s,f),d,normals?n:null,normals?t:null);}
            m.RecalculateBounds();return m;
        }
        static void Configure()
        {
            if(bakeObject)bakeObject.SetActive(false);skin.forceRenderingOff=false;skin.sharedMesh=original;skin.sharedMaterials=originalMaterials;
            if(stage==3||stage==4){if(fresh)UnityEngine.Object.DestroyImmediate(fresh);fresh=Fresh(stage==3);skin.sharedMesh=fresh;}
            for(int s=0;s<skin.sharedMesh.blendShapeCount;s++)skin.SetBlendShapeWeight(s,skin.sharedMesh.GetBlendShapeName(s)=="Blink"&&stage>0?100:0);
            if(stage==2){baked=new Mesh();skin.BakeMesh(baked);bakeObject=new GameObject("Temporary CPU eyelid bake");bakeObject.transform.SetParent(skin.transform,false);bakeObject.AddComponent<MeshFilter>().sharedMesh=baked;bakeObject.AddComponent<MeshRenderer>().sharedMaterials=originalMaterials;skin.forceRenderingOff=true;}
            if(stage==5){temporaryMaterials=originalMaterials.Select(m=>new Material(m)).ToArray();foreach(var m in temporaryMaterials)if(m.HasProperty("_Cull"))m.SetFloat("_Cull",0);skin.sharedMaterials=temporaryMaterials;}
        }
        static void WriteVertices(string path,Vector3[] vertices){using(var w=new BinaryWriter(File.Create(path)))foreach(var p in vertices){w.Write(p.x);w.Write(p.y);w.Write(p.z);}}
        static void Capture(ScriptableRenderContext context,Camera rendered)
        {
            if(!running||rendered!=camera||++ticks<20)return;
            try
            {
                var previous=RenderTexture.active;try{RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,900,900),0,0,false);pixels.Apply(false);File.WriteAllBytes(Output+"/"+Labels[stage]+".png",pixels.EncodeToPNG());}finally{RenderTexture.active=previous;}
                File.AppendAllText(Output+"/state.txt",Labels[stage]+" actual Blink="+skin.GetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex("Blink"))+"\n");
                if(stage!=2)
                {
                    File.WriteAllText(Output+"/"+Labels[stage]+"-submeshes.txt",string.Join("\n",Enumerable.Range(0,skin.sharedMesh.subMeshCount).Select(i=>skin.sharedMesh.GetSubMesh(i).ToString())));
                    using(var indices=skin.sharedMesh.GetIndexBuffer()){var bytes=new byte[indices.count*indices.stride];indices.GetData(bytes);File.WriteAllBytes(Output+"/"+Labels[stage]+"-indices.bin",bytes);}
                    var cpu=new Mesh();try{skin.BakeMesh(cpu);WriteVertices(Output+"/"+Labels[stage]+"-cpu.bin",cpu.vertices);}finally{UnityEngine.Object.DestroyImmediate(cpu);}
                    using(var buffer=skin.GetVertexBuffer()){var values=new float[buffer.count*buffer.stride/4];buffer.GetData(values);using(var w=new BinaryWriter(File.Create(Output+"/"+Labels[stage]+"-gpu.bin"))){w.Write(buffer.stride);w.Write(buffer.count);foreach(float v in values)w.Write(v);}File.AppendAllText(Output+"/state.txt","gpu stride="+buffer.stride+" count="+buffer.count+"\n");}
                }
                stage++;ticks=0;if(stage==Labels.Length){File.AppendAllText(Output+"/state.txt","COMPLETE "+DateTime.UtcNow.ToString("O"));Stop();}else Configure();
            }
            catch(Exception e){File.AppendAllText(Output+"/state.txt",e.ToString());Stop();Debug.LogException(e);}
        }
        static void Stop()
        {
            running=false;RenderPipelineManager.endCameraRendering-=Capture;EditorApplication.playModeStateChanged-=OnPlayMode;
            if(camera)camera.enabled=false;if(skin){skin.sharedMesh=original;skin.sharedMaterials=originalMaterials;skin.forceRenderingOff=false;}
            if(bakeObject)UnityEngine.Object.DestroyImmediate(bakeObject);if(baked)UnityEngine.Object.DestroyImmediate(baked);if(fresh)UnityEngine.Object.DestroyImmediate(fresh);if(temporaryMaterials!=null)foreach(var m in temporaryMaterials)if(m)UnityEngine.Object.DestroyImmediate(m);
        }
        static void OnPlayMode(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode)Stop();}
    }
}
