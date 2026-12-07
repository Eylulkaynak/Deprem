// Editor-only observation of the production intro. No player behaviour is added.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        const string IntroEvidence="ClientExports/YanYana/IntroHandsReview";
        static int introReviewFrame=-1,introReviewSamples;
        static string introReviewFolder;
        static readonly List<string> introSurfaceRows=new List<string>();
        static Camera introCloseCamera;
        static Mesh introBaked;
        static bool introCaptureBusy;
        static int introLastStage=-1;
        static readonly HashSet<int> introSampledStages=new HashSet<int>();
        static (int a,int b)[] introWristAliases;
        static float introMaxSeamGap,introMaxGripGap,introMaxVisibleContactGap;
        static Camera introMotionCamera;
        static RenderTexture introMotionTexture;

        static void RenderIntroCloseMotion(GameObject actor,GameObject kit)
        {
            if(!introMotionCamera)return;float angle=.4f+introReviewSamples*.009f;var offset=new Vector3(Mathf.Sin(angle)*1.7f,1.08f,Mathf.Cos(angle)*1.7f);introMotionCamera.transform.position=actor.transform.TransformPoint(offset);introMotionCamera.transform.LookAt(actor.transform.TransformPoint(new Vector3(0,.85f,.1f)));
            introCaptureBusy=true;
            try{introMotionCamera.Render();}
            finally{introCaptureBusy=false;}
        }

        [MenuItem("Tools/Yan Yana/QA/Intro Surface Inspect")]
        public static void InspectIntroSurface()
        {
            Directory.CreateDirectory(IntroEvidence);
            var actor=Find("Ada");var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();var animator=actor.GetComponentInChildren<Animator>();
            var rows=new List<string>{"Playing="+EditorApplication.isPlaying,"mesh="+AssetDatabase.GetAssetPath(skin.sharedMesh),"quality="+skin.quality+" project="+QualitySettings.skinWeights,"scale="+skin.transform.lossyScale};
            foreach(var b in new[]{HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand})
            {var t=animator.GetBoneTransform(b);rows.Add(b+" local="+t.localPosition.ToString("F5")+" world="+t.position.ToString("F5"));}
            for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)rows.Add(skin.sharedMesh.GetBlendShapeName(i)+"="+skin.GetBlendShapeWeight(i));
            foreach(var v in Variables.Object(Flow))if(v.name.StartsWith("Intro")||v.name=="SafetyPose"||v.name=="Workspace"||v.name=="Phase")rows.Add(v.name+"="+v.value);
            foreach(var m in Flow.GetComponents<ScriptMachine>())rows.Add("graph "+m.graph.title+" enabled="+m.enabled);
            var kit=Find("Efe’nin taşınabilir oyun kutusu");foreach(var r in kit.GetComponentsInChildren<Renderer>())rows.Add("kit "+r.name+" center="+kit.transform.InverseTransformPoint(r.bounds.center)+" size="+r.bounds.size);
            File.WriteAllLines(IntroEvidence+"/inspect.txt",rows);
            introReviewFolder=IntroEvidence+"/inspect";Directory.CreateDirectory(introReviewFolder);IntroSurfaceCapture("current");
        }

        static void IntroSurfaceCapture(string name)
        {
            if(!introCloseCamera){var go=new GameObject("Temporary intro hand inspection");go.hideFlags=HideFlags.HideAndDontSave;introCloseCamera=go.AddComponent<Camera>();introCloseCamera.enabled=false;introCloseCamera.orthographic=true;introCloseCamera.nearClipPlane=.01f;introCloseCamera.farClipPlane=60;introCloseCamera.clearFlags=CameraClearFlags.SolidColor;introCloseCamera.backgroundColor=new Color(.28f,.35f,.35f);}
            var actor=Find("Ada").transform;introCaptureBusy=true;
            try
            {
                foreach(var shot in new[]{("front",new Vector3(.8f,1.2f,1.8f)),("rear",new Vector3(-1.1f,1.15f,-1.8f)),("hand",new Vector3(-.7f,1.15f,.02f)),("right-hand",new Vector3(.7f,1.15f,.02f))})
                {
                    bool close=shot.Item1.Contains("hand");introCloseCamera.orthographicSize=close?.20f:.68f;
                    var target=close?actor.GetComponentInChildren<Animator>().GetBoneTransform(shot.Item1=="hand"?HumanBodyBones.LeftHand:HumanBodyBones.RightHand).position:actor.TransformPoint(new Vector3(0,.68f,.13f));
                    introCloseCamera.transform.position=actor.TransformPoint(shot.Item2);introCloseCamera.transform.LookAt(target);
                    var rt=RenderTexture.GetTemporary(720,900,24);var previous=RenderTexture.active;var png=new Texture2D(720,900,TextureFormat.RGB24,false);
                    try{introCloseCamera.targetTexture=rt;introCloseCamera.Render();RenderTexture.active=rt;png.ReadPixels(new Rect(0,0,720,900),0,0);png.Apply();File.WriteAllBytes(introReviewFolder+"/"+name+"-"+shot.Item1+".png",png.EncodeToPNG());}
                    finally{introCloseCamera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(png);}
                }
            }
            finally{introCaptureBusy=false;}
        }

        static void SampleIntroSurface(ScriptableRenderContext context,Camera camera)
        {
            if(introCaptureBusy||camera!=Camera.main||Time.frameCount==introReviewFrame||!physicalCheckRunning)return;
            introReviewFrame=Time.frameCount;
            var actor=Find("Ada");var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();var kit=Find("Efe’nin taşınabilir oyun kutusu");var animator=actor.GetComponentInChildren<Animator>();
            if(!introBaked)introBaked=new Mesh();skin.BakeMesh(introBaked,true);var world=introBaked.vertices.Select(skin.transform.TransformPoint).ToArray();
            var settings=YanYanaIntroArmPoseAuthoring.Read();int stage=State("IntroStage");introSampledStages.Add(stage);
            var data=skin.sharedMesh.name.Contains("IntroCarry")?settings.hands:YanYanaInteractionHands.Read("Ada");
            float seamGap=introWristAliases.Max(pair=>Vector3.Distance(world[pair.a],world[pair.b]));introMaxSeamGap=Mathf.Max(introMaxSeamGap,seamGap);
            foreach(var hand in data.hands)
            {
                var bone=animator.GetBoneTransform(hand.right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);var grip=hand.poses.Single(p=>p.name.EndsWith("_Loop"));var center=bone.TransformPoint(grip.center);
                float nearest=hand.indices.Min(i=>Vector3.Distance(world[i],center));
                var local=stage==2?YanYanaIntroHandSeams.GripLocal(hand.right,Convert.ToSingle(Variables.Object(Flow).Get("IntroTurn"))):YanYanaIntroHandSeams.GripLocal(hand.right,0);var target=kit.transform.TransformPoint(local);
                float gripGap=Vector3.Distance(center,target),visibleGap=hand.indices.Min(i=>Vector3.Distance(world[i],target));
                if(stage==2||stage==3){introMaxGripGap=Mathf.Max(introMaxGripGap,gripGap);introMaxVisibleContactGap=Mathf.Max(introMaxVisibleContactGap,visibleGap);}
                introSurfaceRows.Add($"{Time.frameCount},{stage},{Variables.Object(Flow).Get("Workspace")},{hand.right},{skin.sharedMesh.name},{actor.transform.position.x:F5},{actor.transform.position.z:F5},{kit.transform.position.x:F5},{kit.transform.position.y:F5},{kit.transform.position.z:F5},{center.x:F5},{center.y:F5},{center.z:F5},{nearest:F6},{seamGap:F7},{gripGap:F6},{visibleGap:F6}");
            }
            if(stage!=introLastStage||introReviewSamples%45==0)
            {
                string id=introReviewSamples.ToString("D5")+"-stage"+stage;introLastStage=stage;
                // Capture after the production camera completes and save native posed vertices.
                var path=introReviewFolder+"/"+id+".bin";using(var stream=new BinaryWriter(File.Create(path))){stream.Write(world.Length);foreach(var p in world){stream.Write(p.x);stream.Write(p.y);stream.Write(p.z);}}
                EditorApplication.delayCall+=()=>{if(EditorApplication.isPlaying)IntroSurfaceCapture(id);};
            }
            introReviewSamples++;
            EditorApplication.delayCall+=()=>{if(EditorApplication.isPlaying&&actor&&kit)RenderIntroCloseMotion(actor,kit);};
        }

        [MenuItem("Tools/Yan Yana/QA/Review Intro Hands From Edit Mode")]
        static void BeginIntroHandsFromEdit()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Start in Edit Mode");
            BackupSafetyPreferences();SessionState.SetBool("IntroHands.Save",false);SessionState.SetBool("IntroHands.Auto",true);EditorApplication.isPlaying=true;
        }
        [MenuItem("Tools/Yan Yana/QA/Review Intro Hands Save Resume From Edit Mode")]
        static void BeginIntroSaveFromEdit()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Start in Edit Mode");
            BackupSafetyPreferences();SessionState.SetBool("IntroHands.Save",true);SessionState.SetBool("IntroHands.Auto",true);EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]static void IntroReviewRegistration()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool("IntroHands.Auto",false))EditorApplication.delayCall+=BeginIntroHandsReview;
                if(state==PlayModeStateChange.ExitingPlayMode)RenderPipelineManager.endCameraRendering-=SampleIntroSurface;
                if(state==PlayModeStateChange.EnteredEditMode){SessionState.SetBool("IntroHands.Auto",false);RenderPipelineManager.endCameraRendering-=SampleIntroSurface;}
            };
        }
        static void BeginIntroHandsReview()
        {
            introReviewFolder=IntroEvidence+"/run-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(introReviewFolder);
            introReviewFrame=-1;introReviewSamples=0;introSampledStages.Clear();introLastStage=-1;introMaxSeamGap=introMaxGripGap=introMaxVisibleContactGap=0;
            var raw=AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaCharacterStyle.Root+"/Ada_Surface.asset").vertices;var selected=new HashSet<int>(YanYanaInteractionHands.Read("Ada").hands.SelectMany(h=>h.indices));
            introWristAliases=Enumerable.Range(0,raw.Length).GroupBy(i=>raw[i]).Where(g=>g.Count()>1&&g.Any(selected.Contains)).SelectMany(g=>g.Skip(1).Select(i=>(g.First(),i))).ToArray();
            introSurfaceRows.Clear();introSurfaceRows.Add("frame,stage,workspace,right,mesh,actorX,actorZ,kitX,kitY,kitZ,gripX,gripY,gripZ,nearestRenderedHandToGrip,nativeSeamGap,gripToHandleGap,nativeHandToHandleGap");
            introMotionTexture=new RenderTexture(720,900,24);introMotionTexture.Create();var motionObject=new GameObject("Temporary native pose video");motionObject.hideFlags=HideFlags.HideAndDontSave;introMotionCamera=motionObject.AddComponent<Camera>();introMotionCamera.enabled=false;introMotionCamera.orthographic=true;introMotionCamera.orthographicSize=.57f;introMotionCamera.nearClipPlane=.01f;introMotionCamera.farClipPlane=8;introMotionCamera.clearFlags=CameraClearFlags.SolidColor;introMotionCamera.backgroundColor=new Color(.32f,.39f,.38f);introMotionCamera.cullingMask=Camera.main.cullingMask;introMotionCamera.targetTexture=introMotionTexture;
            RenderPipelineManager.endCameraRendering+=SampleIntroSurface;YanYanaDeliveryTools.StartRecording(720,1280,introMotionTexture,introReviewFolder+"/close-motion");StartPhysicalCheck(IntroSurfaceJourney(),"intro-hands-review");
        }
        static IEnumerable<object> IntroSurfaceJourney()
        {
            try
            {
                if(SessionState.GetBool("IntroHands.Save",false))
                {
                    foreach(var frame in IntroSaveSequence())yield return frame;
                    File.AppendAllText(physicalCheckReport,"PASS saved toy activity resumed in family preparation.\n");
                    yield break;
                }
                foreach(var frame in IntroPickupSequence(true))yield return frame;
                foreach(var frame in FramesFor(1))yield return frame;
                foreach(var frame in IntroCarrySequence(false,false,false))yield return frame;
                IntroWalk(new Vector3(.8f,0,-1.3f));foreach(var frame in FramesFor(3))yield return frame;
                File.AppendAllText(physicalCheckReport,$"Rendered frames={introReviewSamples}; native wrist seam max={introMaxSeamGap:F7}m; grip target max={introMaxGripGap:F6}m; native visible hand to handle max={introMaxVisibleContactGap:F6}m\n");
                if(introReviewSamples<100||!introSampledStages.Contains(2)||!introSampledStages.Contains(4))throw new InvalidOperationException("Native camera evidence incomplete: samples="+introReviewSamples+" stages="+string.Join(",",introSampledStages));
                if(introMaxSeamGap>.0001f||introMaxGripGap>.018f||introMaxVisibleContactGap>.02f)throw new InvalidOperationException("Rendered hand/contact regression failed");
            }
            finally
            {
                RenderPipelineManager.endCameraRendering-=SampleIntroSurface;File.WriteAllLines(introReviewFolder+"/rendered-hands.csv",introSurfaceRows);YanYanaDeliveryTools.StopRecording();
                if(introCloseCamera)UnityEngine.Object.DestroyImmediate(introCloseCamera.gameObject);if(introBaked)UnityEngine.Object.DestroyImmediate(introBaked);
                if(introMotionCamera)UnityEngine.Object.DestroyImmediate(introMotionCamera.gameObject);if(introMotionTexture){introMotionTexture.Release();UnityEngine.Object.DestroyImmediate(introMotionTexture);}
                string folder=introReviewFolder;EditorApplication.delayCall+=()=>{File.Copy(physicalCheckReport,folder+"/test-log.txt",true);if(SessionState.GetBool("IntroHands.Auto",false))EditorApplication.isPlaying=false;};
            }
        }
    }
}
