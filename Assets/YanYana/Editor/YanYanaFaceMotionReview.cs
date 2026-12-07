// Editor-only native Play Mode QA: saved meshes/controllers, temporary expression probes.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaFaceMotionReview
    {
        const string Output="ClientExports/YanYana/CharacterRefresh/FacePalette/Motion";
        const string Ffmpeg=".codex_tmp/kktc_visual_20260908/video_deps/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe";
        const int Frames=120,Fps=30;
        static readonly string[] Expressions={"","Blink","Mouth_A","Mouth_E","Mouth_O","Smile","Fear","Surprise"};
        static Transform[] actors;static Transform actor,head;static Animator animator;static SkinnedMeshRenderer[] faces;
        static Camera camera;static RenderTexture rt;static Texture2D pixels;static Vector3 center;static float size;
        static int index,frame,warmup,priorCapture;static bool running,priorBackground;static string folder;
        static Process encoder;static StreamWriter encoderLog;
        [MenuItem("Tools/Yan Yana/QA/Record Native Face Closeups")]
        public static void Record()
        {
            if(!EditorApplication.isPlaying||SceneManager.GetActiveScene().path!="Assets/YanYana/Editor/CastMotionReviewScene.unity")throw new InvalidOperationException("Play the prepared native cast studio first.");
            if(running)throw new InvalidOperationException("Face review is already running.");
            Directory.CreateDirectory(Output);File.WriteAllText(Output+"/review.txt","Real Play Mode; saved skinned meshes, avatars and native walk controllers. Temporary Editor-driven full-weight face expression probes. 120 frames / actor, 1080x1080, 30 FPS. No runtime component.\n");
            actors=GameObject.Find("Review cast").transform.Cast<Transform>().ToArray();if(actors.Length!=32)throw new InvalidOperationException("Expected 32 actors.");
            foreach(var item in actors)item.gameObject.SetActive(false);
            priorCapture=Time.captureFramerate;priorBackground=Application.runInBackground;Time.captureFramerate=Fps;Application.runInBackground=true;
            rt=new RenderTexture(1080,1080,24,RenderTextureFormat.ARGB32);rt.Create();pixels=new Texture2D(1080,1080,TextureFormat.RGB24,false);
            camera=new GameObject("Temporary native face review camera").AddComponent<Camera>();camera.targetTexture=rt;camera.orthographic=true;camera.nearClipPlane=.01f;camera.farClipPlane=20;camera.allowHDR=false;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.50f,.65f,.66f);
            var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.4f,.43f,.47f);
            foreach(var spec in new[]{(new Vector3(25,-25,0),1.7f,new Color(1,.94f,.86f)),(new Vector3(10,150,0),.8f,new Color(.8f,.9f,1))})
            {
                var light=new GameObject("Temporary face review light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=spec.Item2;light.color=spec.Item3;light.shadows=LightShadows.None;light.transform.rotation=Quaternion.Euler(spec.Item1);
            }
            index=-1;running=true;RenderPipelineManager.endCameraRendering+=OnCamera;EditorApplication.playModeStateChanged+=OnPlayMode;Next();
        }
        static void Next()
        {
            if(actor)actor.gameObject.SetActive(false);index++;
            if(index>=actors.Length){File.AppendAllText(Output+"/review.txt","COMPLETE "+DateTime.UtcNow.ToString("O")+"\n");Stop();return;}
            actor=actors[index];actor.SetPositionAndRotation(Vector3.zero,Quaternion.identity);actor.gameObject.SetActive(true);
            animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));animator.enabled=true;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;animator.applyRootMotion=false;animator.Rebind();animator.SetFloat("Speed",.65f);animator.Update(0);
            head=animator.GetBoneTransform(HumanBodyBones.Head);var bounds=YanYanaFaceSeamRepair.HeadBounds(actor);var focus=bounds.center;size=bounds.size.y*.60f;
            if(YanYanaResidentWorkshop.Identity(actor.name)=="Idil"){focus.y-=bounds.size.y*.18f;size=bounds.size.y*.72f;}
            center=head.InverseTransformPoint(actor.TransformPoint(focus));
            faces=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&s.sharedMesh&&YanYanaCastAssets.VisibleBranch(s.transform,actor)).ToArray();
            frame=0;warmup=5;folder=Output+"/"+index.ToString("D2")+"_"+YanYanaResidentWorkshop.Identity(actor.name);Directory.CreateDirectory(folder);
            encoderLog=new StreamWriter(folder+"/encoder.log");encoder=new Process{StartInfo=new ProcessStartInfo{FileName=Path.GetFullPath(Ffmpeg),UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardError=true,
                Arguments="-hide_banner -loglevel warning -y -f rawvideo -pixel_format rgb24 -video_size 1080x1080 -framerate 30 -i pipe:0 -vf vflip,format=yuv420p -an -c:v libx264 -preset fast -crf 18 -movflags +faststart \""+Path.GetFullPath(folder+"/motion.mp4")+"\""}};
            encoder.ErrorDataReceived+=(s,e)=>{if(e.Data!=null){lock(encoderLog){encoderLog.WriteLine(e.Data);encoderLog.Flush();}}};encoder.Start();encoder.BeginErrorReadLine();ApplyFrame();
        }
        static void ApplyFrame()
        {
            int phase=frame/15;float weight=100*Mathf.Clamp01(1-Mathf.Abs(frame%15-7)/7f);
            foreach(var skin in faces)foreach(string expression in Expressions.Skip(1))
            {
                int shape=skin.sharedMesh.GetBlendShapeIndex(expression);if(shape>=0)skin.SetBlendShapeWeight(shape,expression==Expressions[phase]?weight:0);
            }
            var focus=head.TransformPoint(center);float angle=Mathf.Lerp(-65,65,frame/(float)(Frames-1));
            camera.transform.position=focus+Quaternion.AngleAxis(angle,Vector3.up)*new Vector3(0,.01f,2);camera.transform.LookAt(focus);camera.orthographicSize=size;
        }
        static void OnCamera(ScriptableRenderContext context,Camera rendered)
        {
            if(!running||rendered!=camera)return;
            try
            {
                if(warmup>0){warmup--;ApplyFrame();return;}
                var previous=RenderTexture.active;try{RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,1080,1080),0,0,false);pixels.Apply(false);}finally{RenderTexture.active=previous;}
                var bytes=pixels.GetRawTextureData<byte>().ToArray();encoder.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                if(frame%15==7||frame==Frames-1)File.WriteAllBytes(folder+"/frame-"+frame.ToString("D3")+".png",pixels.EncodeToPNG());
                if(frame>=16&&frame<=28&&frame%2==0&&faces.Any(s=>s.sharedMesh.GetBlendShapeIndex("Blink")>=0))File.WriteAllBytes(folder+"/blink-"+frame.ToString("D3")+".png",pixels.EncodeToPNG());
                if(frame%30==0)File.WriteAllText(Output+"/progress.txt",$"{index+1}/32 {actor.name} frame={frame}/{Frames}");
                frame++;
                if(frame==Frames){CloseEncoder();File.AppendAllText(Output+"/review.txt",actor.name+" | frames="+frame+" | controller="+AssetDatabase.GetAssetPath(animator.runtimeAnimatorController)+"\n");Next();}
                else ApplyFrame();
            }
            catch(Exception e){File.AppendAllText(Output+"/review.txt","FAILED "+e+"\n");Stop();UnityEngine.Debug.LogException(e);}
        }
        static void CloseEncoder()
        {
            if(encoder==null)return;encoder.StandardInput.Close();if(!encoder.WaitForExit(15000)){encoder.Kill();throw new TimeoutException("Face video encoder did not finish.");}
            encoder.WaitForExit();int code=encoder.ExitCode;encoder.Dispose();encoder=null;encoderLog.Dispose();encoderLog=null;if(code!=0)throw new InvalidOperationException("Face encoder exit "+code);
        }
        [MenuItem("Tools/Yan Yana/QA/Stop Native Face Closeups")]
        public static void Stop()
        {
            if(!running)return;running=false;RenderPipelineManager.endCameraRendering-=OnCamera;EditorApplication.playModeStateChanged-=OnPlayMode;
            try{CloseEncoder();}finally{Time.captureFramerate=priorCapture;Application.runInBackground=priorBackground;if(camera)camera.enabled=false;}
        }
        static void OnPlayMode(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode)Stop();}
    }
}
