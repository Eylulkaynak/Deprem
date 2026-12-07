// Temporary Editor-only recording harness. Nothing here is attached to a runtime object.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaNativeCastReview
    {
        const string ScenePath="Assets/YanYana/Editor/CastMotionReviewScene.unity";
        const string Output="ClientExports/YanYana/CharacterRefresh/MotionReview";
        const string Temp=".codex_tmp/cast_motion_review_20261012";
        const string Ffmpeg=".codex_tmp/kktc_visual_20260908/video_deps/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe";
        const int Frames=240,Fps=30;
        [Serializable] public class ActorInfo {public string actor,controller;public float height,speed,savedNavigationSpeed;public bool recordedInPlayMode=true;public int frames;public string[] meshes;}
        [Serializable] public class Inventory {public ActorInfo[] actors;}
        static Inventory inventory;static Transform[] actors;static Camera body,detail,feet;static RenderTexture bodyRT,detailRT,feetRT;static Texture2D composite;
        static Animator animator;static Transform actor;static int index,frame,warmup;static float travel;static string folder;static string[] filter;
        static Process encoder;static StreamWriter encoderLog;static bool running;static readonly List<string> rows=new List<string>();
        static int priorCapture;static bool priorBackground;

        [MenuItem("Tools/Yan Yana/QA/Prepare Native Cast Studio")]
        public static void Prepare()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Prepare in Edit Mode.");
            YanYanaCastMotionReview.Cancel();
            var original=EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath,OpenSceneMode.Single);
            var root=original.GetRootGameObjects().Single(g=>g.name.StartsWith("03 Karakterler")).transform;
            var sources=root.Cast<Transform>().Where(t=>t.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,t))).ToArray();
            if(sources.Length!=32)throw new InvalidOperationException("Expected 32 characters.");
            if(!sources.Select(t=>t.name).SequenceEqual(File.ReadAllLines(Temp+"/label-actors.txt")))throw new InvalidOperationException("Labels differ from scene order.");
            var studio=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            var cast=new GameObject("Review cast");SceneManager.MoveGameObjectToScene(cast,studio);var info=new List<ActorInfo>();
            foreach(var source in sources)
            {
                var a=source.GetComponentsInChildren<Animator>(true).First(x=>YanYanaCastAssets.VisibleBranch(x.transform,source));
                var skin=source.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,source)).ToArray();
                var points=skin.SelectMany(s=>{var v=YanYanaEditableCharacterExport.EvaluateSurface(s);return s.sharedMesh.triangles.Distinct().Select(i=>source.InverseTransformPoint(v[i])).ToArray();}).ToArray();
                float nav=source.GetComponent<NavMeshAgent>()?source.GetComponent<NavMeshAgent>().speed:0;
                info.Add(new ActorInfo{actor=source.name,controller=AssetDatabase.GetAssetPath(a.runtimeAnimatorController),height=points.Max(p=>p.y)-points.Min(p=>p.y),savedNavigationSpeed=nav,speed=nav>.01f?nav:.65f,meshes=skin.Select(s=>AssetDatabase.GetAssetPath(s.sharedMesh)).ToArray()});
                var copy=UnityEngine.Object.Instantiate(source.gameObject);SceneManager.MoveGameObjectToScene(copy,studio);copy.name=source.name;copy.transform.SetParent(cast.transform,false);copy.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                // Remove gameplay behaviours from temporary clones before entering Play Mode, including Awake callbacks.
                foreach(var component in copy.GetComponentsInChildren<MonoBehaviour>(true).Reverse())if(component)UnityEngine.Object.DestroyImmediate(component);
                foreach(var component in copy.GetComponentsInChildren<NavMeshAgent>(true))UnityEngine.Object.DestroyImmediate(component);
                foreach(var component in copy.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(component);
                foreach(var component in copy.GetComponentsInChildren<Rigidbody>(true))UnityEngine.Object.DestroyImmediate(component);
                foreach(var sk in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true)){sk.updateWhenOffscreen=true;sk.forceRenderingOff=false;}
                copy.SetActive(false);
            }
            Directory.CreateDirectory(Output);File.WriteAllText(Temp+"/native-inventory.json",JsonUtility.ToJson(new Inventory{actors=info.ToArray()},true));
            SceneManager.SetActiveScene(studio);EditorSceneManager.SaveScene(studio,ScenePath);EditorSceneManager.CloseScene(original,true);
            AssetDatabase.Refresh();UnityEngine.Debug.Log("NATIVE_CAST_STUDIO_READY");
        }
        [MenuItem("Tools/Yan Yana/QA/Probe Native Play Cast")]
        public static void Probe()=>Start(new[]{"Ada","Asli","Elif","Ece","Mina","Idil","Can","Eren"});
        [MenuItem("Tools/Yan Yana/QA/Record Native Play Cast")]
        public static void Record()=>Start(null);
        static void Start(string[] names)
        {
            if(!EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=ScenePath)throw new InvalidOperationException("Play the temporary cast studio first.");
            if(running)throw new InvalidOperationException("Recording already active.");
            inventory=JsonUtility.FromJson<Inventory>(File.ReadAllText(Temp+"/native-inventory.json"));
            actors=GameObject.Find("Review cast").transform.Cast<Transform>().ToArray();filter=names;index=-1;rows.Clear();
            rows.Add("Real Unity Play Mode. Original saved SkinnedMeshRenderers, materials, avatars and native Animator controllers. No manual pose sampling, geometry replacement, normal recalculation or new runtime component. Stationary NPCs receive a temporary Speed=0.65 walk probe.");
            File.WriteAllLines(Output+"/review.txt",rows);
            priorCapture=Time.captureFramerate;priorBackground=Application.runInBackground;Time.captureFramerate=Fps;Application.runInBackground=true;
            bodyRT=new RenderTexture(800,1080,24,RenderTextureFormat.ARGB32);detailRT=new RenderTexture(1120,540,24,RenderTextureFormat.ARGB32);feetRT=new RenderTexture(1120,540,24,RenderTextureFormat.ARGB32);
            bodyRT.Create();detailRT.Create();feetRT.Create();composite=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            body=CameraFor("Native body view",bodyRT,0);detail=CameraFor("Native detail view",detailRT,1);feet=CameraFor("Native feet view",feetRT,2);
            foreach(var spec in new[]{(new Vector3(35,-25,0),1.3f,new Color(1,.95f,.89f),true),(new Vector3(20,150,0),.65f,new Color(.82f,.9f,1),false)})
            {
                var l=new GameObject("Cast studio light").AddComponent<Light>();l.type=LightType.Directional;l.intensity=spec.Item2;l.color=spec.Item3;l.shadows=spec.Item4?LightShadows.Soft:LightShadows.None;l.shadowBias=.001f;l.shadowNormalBias=.005f;l.transform.rotation=Quaternion.Euler(spec.Item1);
            }
            var tile=new Texture2D(64,64,TextureFormat.RGB24,true);var colors=new Color[64*64];
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)colors[y*64+x]=(x==0||y==0)?new Color(.45f,.53f,.50f):new Color(.64f,.70f,.65f);
            tile.SetPixels(colors);tile.Apply();tile.wrapMode=TextureWrapMode.Repeat;tile.filterMode=FilterMode.Trilinear;tile.anisoLevel=4;
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));mat.SetTexture("_BaseMap",tile);mat.SetTextureScale("_BaseMap",new Vector2(80,80));mat.SetFloat("_Smoothness",0);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="Cast studio contact grid";floor.transform.position=new Vector3(0,-.035f,10);floor.transform.localScale=new Vector3(60,.07f,60);floor.GetComponent<Renderer>().sharedMaterial=mat;
            running=true;RenderPipelineManager.endCameraRendering+=OnCamera;EditorApplication.playModeStateChanged+=OnPlayMode;Next();
        }
        static Camera CameraFor(string name,RenderTexture rt,float depth)
        {
            var c=new GameObject(name).AddComponent<Camera>();c.targetTexture=rt;c.depth=depth;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=new Color(.60f,.66f,.64f);c.nearClipPlane=.02f;c.farClipPlane=80;c.orthographic=true;c.allowHDR=false;c.aspect=rt.width/(float)rt.height;
            var data=c.GetUniversalAdditionalCameraData();data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;data.renderPostProcessing=true;
            return c;
        }
        static void Next()
        {
            if(actor)actor.gameObject.SetActive(false);
            do{index++;}while(index<actors.Length&&filter!=null&&!filter.Contains(YanYanaResidentWorkshop.Identity(actors[index].name)));
            if(index>=actors.Length){File.AppendAllText(Output+"/review.txt","COMPLETE "+DateTime.UtcNow.ToString("O")+"\n");Stop();return;}
            actor=actors[index];actor.SetPositionAndRotation(Vector3.zero,Quaternion.identity);actor.gameObject.SetActive(true);
            animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));animator.enabled=true;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.applyRootMotion=false;animator.Rebind();animator.SetFloat("Speed",0);animator.Update(0);
            frame=0;warmup=4;travel=0;folder=Output+"/"+index.ToString("D2")+"_"+YanYanaResidentWorkshop.Identity(actor.name);Directory.CreateDirectory(folder);
            File.WriteAllText(folder+"/native-feet.csv","frame,leftX,leftY,leftZ,rightX,rightY,rightZ\n");
            string video=Path.GetFullPath(folder+"/motion.mp4"),label=Path.GetFullPath(Temp+"/labels/"+index.ToString("D2")+".png");
            encoderLog=new StreamWriter(folder+"/encoder.log");encoder=new Process{StartInfo=new ProcessStartInfo{FileName=Path.GetFullPath(Ffmpeg),UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true,
                Arguments="-hide_banner -loglevel warning -y -f rawvideo -pixel_format rgb24 -video_size 1920x1080 -framerate 30 -i pipe:0 -i \""+label+"\" -filter_complex \"[0:v]vflip[v];[v][1:v]overlay=0:0:format=auto,format=yuv420p[out]\" -map \"[out]\" -an -c:v libx264 -preset fast -crf 18 -movflags +faststart \""+video+"\""}};
            encoder.ErrorDataReceived+=(s,e)=>{if(e.Data!=null){lock(encoderLog){encoderLog.WriteLine(e.Data);encoderLog.Flush();}}};encoder.Start();encoder.BeginErrorReadLine();ApplyFrame();
        }
        static void ApplyFrame()
        {
            float t=frame/(float)Fps,h=inventory.actors[index].height,speed=inventory.actors[index].speed*Mathf.SmoothStep(0,1,Mathf.Clamp01((t-.3f)/.7f));
            animator.SetFloat("Speed",speed);if(warmup==0)travel+=speed/Fps;actor.position=new Vector3(0,0,travel);
            float angle=t<3?0:Mathf.Lerp(0,210,Mathf.SmoothStep(0,1,(t-3)/4));
            Aim(body,actor.position+Vector3.up*h*.51f,angle,h*.61f,.1f);
            if(t<4)Aim(detail,actor.position+Vector3.up*h*.83f,180,h*.28f,.04f);
            else Aim(detail,actor.position+new Vector3((t<6?1:-1)*h*.205f,h*.455f,0),t<6?48:-48,h*.135f,.08f);
            Aim(feet,actor.position+Vector3.up*h*.15f,90,h*.20f,.15f);
        }
        static void Aim(Camera c,Vector3 focus,float angle,float size,float elevation){c.transform.position=focus+Quaternion.Euler(0,angle,0)*new Vector3(0,elevation,4);c.transform.LookAt(focus);c.orthographicSize=size;}
        static void OnCamera(ScriptableRenderContext context,Camera c)
        {
            if(!running||c!=feet)return;
            try
            {
                if(warmup>0){warmup--;ApplyFrame();return;}
                Read(bodyRT,0,0);Read(detailRT,800,540);Read(feetRT,800,0);composite.Apply(false);
                var bytes=composite.GetRawTextureData<byte>().ToArray();encoder.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                if(frame%30==0||frame==Frames-1)
                {
                    File.WriteAllBytes(folder+"/frame-"+frame.ToString("D3")+".jpg",composite.EncodeToJPG(94));
                    var l=actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position);var r=actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightFoot).position);
                    File.AppendAllText(folder+"/native-feet.csv",FormattableString.Invariant($"{frame},{l.x:F5},{l.y:F5},{l.z:F5},{r.x:F5},{r.y:F5},{r.z:F5}\n"));
                    File.WriteAllText(Output+"/progress.txt",$"PLAY {index+1}/32 {actor.name} frame={frame}/{Frames}");
                }
                frame++;
                if(frame==Frames)
                {
                    CloseEncoder();inventory.actors[index].frames=frame;File.WriteAllText(folder+"/actor.json",JsonUtility.ToJson(inventory.actors[index],true));
                    rows.Add(actor.name+" | real Play frames="+frame+" controller="+inventory.actors[index].controller);File.WriteAllLines(Output+"/review.txt",rows);Next();
                }
                else ApplyFrame();
            }
            catch(Exception e){File.AppendAllText(Output+"/review.txt","FAILED "+e);Stop();UnityEngine.Debug.LogException(e);}
        }
        static void Read(RenderTexture rt,int x,int y){var prior=RenderTexture.active;try{RenderTexture.active=rt;composite.ReadPixels(new Rect(0,0,rt.width,rt.height),x,y,false);}finally{RenderTexture.active=prior;}}
        static void CloseEncoder(){if(encoder==null)return;encoder.StandardInput.Close();if(!encoder.WaitForExit(15000)){encoder.Kill();throw new TimeoutException("Encoder did not finish.");}encoder.WaitForExit();int code=encoder.ExitCode;encoder.Dispose();encoder=null;encoderLog.Dispose();encoderLog=null;if(code!=0)throw new InvalidOperationException("Encoder exit "+code);}
        [MenuItem("Tools/Yan Yana/QA/Stop Native Cast Recording")]
        public static void Stop()
        {
            if(!running)return;running=false;RenderPipelineManager.endCameraRendering-=OnCamera;EditorApplication.playModeStateChanged-=OnPlayMode;
            try{CloseEncoder();}finally{Time.captureFramerate=priorCapture;Application.runInBackground=priorBackground;if(body)body.enabled=false;if(detail)detail.enabled=false;if(feet)feet.enabled=false;}
        }
        static void OnPlayMode(PlayModeStateChange s){if(s==PlayModeStateChange.ExitingPlayMode)Stop();}
    }
}
