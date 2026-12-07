// Editor-only animation and camera authoring. No player component is introduced.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static class YanYanaMotionPresentationAuthoring
    {
        const string Review = ".codex_tmp/motion_review_20261011";
        const string MotionRoot = "Assets/YanYana/Animation/CharacterMotion";
        static GameObject Actor(string name) => SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<Animator>(true)).Single(a => a.transform.root.name.StartsWith("03") && a.GetComponentInParent<NavMeshAgent>()?.name == name).GetComponentInParent<NavMeshAgent>().gameObject;

        [MenuItem("Tools/Yan Yana/Art/Inspect Motion And Framing")]
        public static void Inspect()
        {
            Directory.CreateDirectory(Review);
            var report = new StringBuilder();
            foreach (var name in new[] { "Ada", "Efe", "Bora", "Derya" })
            {
                var actor = Actor(name); var a = actor.GetComponentInChildren<Animator>(); var nav = actor.GetComponent<NavMeshAgent>();
                report.AppendLine($"{name} position={actor.transform.position:F4} visual position={a.transform.localPosition:F4} scale={a.transform.lossyScale:F4} rotation={a.transform.localEulerAngles:F2} humanScale={a.humanScale:F4} nav speed={nav.speed} acceleration={nav.acceleration} controller={AssetDatabase.GetAssetPath(a.runtimeAnimatorController)}");
            }
            foreach (var v in UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!(v.name.Contains("intro") || v.name.Contains("odada"))) continue;
                var follow = v.GetComponent<CinemachineFollow>(); var aim = v.GetComponent<CinemachineRotationComposer>();
                report.AppendLine($"CAM {v.name}: position={v.transform.position:F3}, rotation={v.transform.eulerAngles:F3}, FOV={v.Lens.FieldOfView}, follow={(v.Follow ? v.Follow.name : "none")}, followPos={(v.Follow ? v.Follow.position : Vector3.zero)}, offset={(follow ? follow.FollowOffset : Vector3.zero)}, lookAt={(v.LookAt ? v.LookAt.name : "none")}, targetOffset={(aim ? aim.TargetOffset : Vector3.zero)}, composition={JsonUtility.ToJson(aim ? aim.Composition : default)}");
            }
            foreach (var path in new[] { "Assets/Story/Animations/Generated/ChildNaturalWalk.anim", "Assets/Story/Animations/Generated/ChildNeutralIdle.anim", "Assets/Story/Animations/ThirdParty/Quaternius/UAL1_Standard.fbx", "Assets/Story/Animations/ThirdParty/KayKit/Rig_Medium_MovementBasic.fbx" })
                foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")))
                    report.AppendLine($"CLIP {path} | {clip.name} length={clip.length:F4} human={clip.isHumanMotion} speed={clip.averageSpeed:F3}");
            File.WriteAllText(Review + "/inspect.txt", report.ToString());
            PreviewClip(AssetDatabase.LoadAssetAtPath<AnimationClip>(StoryAnimationLibraryBuilder.ChildNaturalWalkPath), "before-walk");
        }

        static void PreviewClip(AnimationClip clip, string label, string actorName="Ada")
        {
            var source = Actor(actorName); var scene = EditorSceneManager.NewPreviewScene(); var graph = PlayableGraph.Create("Yan Yana motion review");
            try
            {
                var actor = UnityEngine.Object.Instantiate(source); SceneManager.MoveGameObjectToScene(actor, scene); actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var animator = actor.GetComponentInChildren<Animator>(); animator.runtimeAnimatorController = null; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); var motion = AnimationClipPlayable.Create(graph, clip); motion.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(graph, "Motion", animator).SetSourcePlayable(motion); graph.Play();
                var cam = new GameObject("Review camera").AddComponent<Camera>(); SceneManager.MoveGameObjectToScene(cam.gameObject, scene); cam.scene = scene; cam.cameraType = CameraType.Preview; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.65f,.68f,.63f); cam.nearClipPlane = .05f; cam.farClipPlane = 20;
                cam.transform.position = new Vector3(2.8f, 1.25f, 3.8f); cam.transform.LookAt(new Vector3(0,.74f,0)); cam.fieldOfView = 25;
                var key = new GameObject("Review light").AddComponent<Light>(); SceneManager.MoveGameObjectToScene(key.gameObject, scene); key.type = LightType.Directional; key.intensity = 1.2f; key.transform.rotation = Quaternion.Euler(30,-35,0);
                var rows = new StringBuilder("time,leftX,leftY,leftZ,rightX,rightY,rightZ,leftToeY,rightToeY\n");
                var left = animator.GetBoneTransform(HumanBodyBones.LeftFoot); var right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                var lt = animator.GetBoneTransform(HumanBodyBones.LeftToes); var rt = animator.GetBoneTransform(HumanBodyBones.RightToes);
                for (int i=0;i<=60;i++)
                {
                    float time = clip.length*i/60; motion.SetTime(time); graph.Evaluate(0);
                    var l=actor.transform.InverseTransformPoint(left.position); var r=actor.transform.InverseTransformPoint(right.position);
                    rows.AppendLine(FormattableString.Invariant($"{time:F5},{l.x:F5},{l.y:F5},{l.z:F5},{r.x:F5},{r.y:F5},{r.z:F5},{lt.position.y:F5},{rt.position.y:F5}"));
                    if (i%10==0 && i<60) Render(cam, Review+"/"+label+"-"+(i/10)+".png", 420, 600);
                }
                File.WriteAllText(Review+"/"+label+"-feet.csv",rows.ToString());
            }
            finally { graph.Destroy(); EditorSceneManager.ClosePreviewScene(scene); }
        }

        [MenuItem("Tools/Yan Yana/Art/Compare Walking Sources")]
        public static void CompareWalkingSources()
        {
            var paths = new[] { "Assets/Story/Animations/ThirdParty/Quaternius/UAL1_Standard.fbx", "Assets/Story/Animations/ThirdParty/KayKit/Rig_Medium_MovementBasic.fbx" };
            var clips = paths.SelectMany(AssetDatabase.LoadAllAssetsAtPath).OfType<AnimationClip>()
                .Where(c => c.name == "Armature|Walk_Loop" || c.name == "Walking_A" || c.name == "Walking_B").ToArray();
            foreach(var clip in clips) PreviewClip(clip,clip.name.Replace('|','-'));
        }

        [MenuItem("Tools/Yan Yana/Art/Author Living Character Motion")]
        public static void AuthorMotion()
        {
            if(EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before authoring.");
            Directory.CreateDirectory(MotionRoot); AssetDatabase.Refresh();
            var idle=LivingIdle("Ada_AttentiveIdle",8.4f,0f,1f);
            var efeIdle=LivingIdle("Efe_CuriousIdle",9.6f,1.8f,1.15f);
            var adultIdle=LivingIdle("Adult_RelaxedIdle",11.2f,3.3f,.7f);
            var source=AssetDatabase.LoadAllAssetsAtPath("Assets/Story/Animations/ThirdParty/KayKit/Rig_Medium_MovementBasic.fbx").OfType<AnimationClip>().Single(c=>c.name=="Walking_B");
            var walk=CopyClip(source,"Ada_GroundedWalk");
            var rotationProperties=new[]{"RootQ.x","RootQ.y","RootQ.z","RootQ.w"};
            var curves=rotationProperties.Select(p=>AnimationUtility.GetEditorCurve(walk,EditorCurveBinding.FloatCurve("",typeof(Animator),p))).ToArray();
            var rotated=rotationProperties.Select(_=>new AnimationCurve()).ToArray();
            Quaternion prior=Quaternion.identity;
            for(int i=0;i<=64;i++)
            {
                float t=walk.length*i/64; var q=Quaternion.Euler(0,180,0)*new Quaternion(curves[0].Evaluate(t),curves[1].Evaluate(t),curves[2].Evaluate(t),curves[3].Evaluate(t));
                if(i>0&&Quaternion.Dot(prior,q)<0)q=new Quaternion(-q.x,-q.y,-q.z,-q.w); prior=q;
                for(int k=0;k<4;k++)rotated[k].AddKey(t,q[k]);
            }
            for(int k=0;k<4;k++)AnimationUtility.SetEditorCurve(walk,EditorCurveBinding.FloatCurve("",typeof(Animator),rotationProperties[k]),rotated[k]);
            SetLoop(walk); PlantWalk(walk,Actor("Ada")); EditorUtility.SetDirty(walk);
            string controllerPath=MotionRoot+"/AdventureMotion.controller";
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if(!controller){AssetDatabase.CopyAsset(YanYanaAdultLocomotion.BaseControllerPath,controllerPath);controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);}
            var state=controller.layers[0].stateMachine.states.Single(s=>s.state.name=="Duruş ve yürüyüş").state;
            var tree=(BlendTree)state.motion; tree.useAutomaticThresholds=false;
            tree.children=new[]{new ChildMotion{motion=idle,threshold=0,timeScale=1},new ChildMotion{motion=walk,threshold=.35f,timeScale=.38f},new ChildMotion{motion=walk,threshold=1.02f,timeScale=1.1f},new ChildMotion{motion=walk,threshold=1.55f,timeScale=1.67f}};
            state.iKOnFeet=false; EditorUtility.SetDirty(tree);EditorUtility.SetDirty(state);EditorUtility.SetDirty(controller);
            var efe=Override(controller,"EfeMotion",idle,efeIdle,walk,walk);
            var adults=Override(controller,"AdultMotion",idle,adultIdle,walk,AssetDatabase.LoadAssetAtPath<AnimationClip>(StoryAdultWalkBuilder.ClipPath));
            foreach(var a in SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Animator>(true)))
            {
                if(!a.avatar || !a.avatar.isHuman)continue;
                var actor=a.GetComponentInParent<NavMeshAgent>(); string name=actor?actor.name:a.transform.parent.name;
                var path=AssetDatabase.GetAssetPath(a.runtimeAnimatorController);
                if(!path.StartsWith("Assets/YanYana/Animation/Adventure")&&!path.StartsWith(MotionRoot))continue;
                Undo.RecordObject(a,"Living character motion");a.runtimeAnimatorController=name=="Ada"?controller:name=="Efe"?efe:adults;EditorUtility.SetDirty(a);PrefabUtility.RecordPrefabInstancePropertyModifications(a);
                if(actor&&(name=="Ada"||name=="Efe"))
                {
                    Undo.RecordObject(actor,"Match travel to authored strides");actor.speed=name=="Ada"?1.02f:1.10f;actor.acceleration=3.5f;EditorUtility.SetDirty(actor);
                    var movement=actor.GetComponent<Deprem.Story.StoryPlayerMovement>();
                    if(movement){var so=new SerializedObject(movement);so.FindProperty("turnSpeed").floatValue=20;so.ApplyModifiedProperties();}
                }
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            PreviewClip(walk,"after-walk");PreviewClip(idle,"after-idle");
            File.WriteAllText(Review+"/motion-authored.txt","Native animation assets and scene assignments. Idle upper-body breathing and independent head glances; planted rest feet. Walking_B source, corrected forward axis, grounded soles, speed-matched blend samples. No new player C#.\n");
        }

        static AnimationClip CopyClip(AnimationClip source,string name)
        {
            string path=MotionRoot+"/"+name+".anim";var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if(!clip){clip=UnityEngine.Object.Instantiate(source);AssetDatabase.CreateAsset(clip,path);}else EditorUtility.CopySerialized(source,clip);
            clip.name=name;EditorUtility.SetDirty(clip);return clip;
        }
        static void SetLoop(AnimationClip clip)
        {
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=true;settings.loopBlend=true;settings.keepOriginalOrientation=true;settings.keepOriginalPositionXZ=true;settings.keepOriginalPositionY=true;settings.heightFromFeet=false;settings.loopBlendOrientation=true;settings.loopBlendPositionXZ=true;settings.loopBlendPositionY=true;AnimationUtility.SetAnimationClipSettings(clip,settings);clip.wrapMode=WrapMode.Loop;
        }
        static AnimationClip LivingIdle(string name,float duration,float phase,float amount)
        {
            var rest=AssetDatabase.LoadAssetAtPath<AnimationClip>(StoryAnimationLibraryBuilder.ChildNeutralIdlePath);
            var source=AssetDatabase.LoadAllAssetsAtPath("Assets/Story/Animations/ThirdParty/Quaternius/UAL1_Standard.fbx").OfType<AnimationClip>().Single(c=>c.name=="Armature|Idle_Loop");
            var clip=CopyClip(rest,name);
            foreach(var binding in AnimationUtility.GetCurveBindings(clip))
            {
                float baseline=AnimationUtility.GetEditorCurve(rest,binding).Evaluate(0);
                var from=AnimationUtility.GetEditorCurve(source,binding);string p=binding.propertyName;
                bool living=p.StartsWith("Spine")||p.StartsWith("Chest")||p.StartsWith("UpperChest")||p.StartsWith("Neck")||p.StartsWith("Head")||p.Contains("Shoulder")||p.Contains("Arm ")||p.Contains("Forearm");
                var curve=new AnimationCurve();
                for(int i=0;i<=120;i++)
                {
                    float t=duration*i/120;float value=baseline;
                    if(living&&from!=null)value+=(from.Evaluate((t/duration*source.length+phase)%source.length)-from.Evaluate(phase%source.length))*.48f*amount;
                    float cycle=t/duration*Mathf.PI*2;
                    if(p=="Chest Front-Back")value+=.022f*amount*Mathf.Sin(cycle*2);
                    if(p=="Head Turn Left-Right")value+=.075f*amount*(Mathf.Sin(cycle+phase)-Mathf.Sin(phase));
                    if(p=="Head Nod Down-Up")value+=.035f*amount*Mathf.Sin(cycle*2);
                    curve.AddKey(t,value);
                }
                AnimationUtility.SetEditorCurve(clip,binding,curve);
            }
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.stopTime=duration;AnimationUtility.SetAnimationClipSettings(clip,settings);SetLoop(clip);EditorUtility.SetDirty(clip);return clip;
        }

        [MenuItem("Tools/Yan Yana/Art/Review Relaxed Arm Samples")]
        public static void ReviewRelaxedArms()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Review animation assets outside Play Mode.");
            var source=AssetDatabase.LoadAssetAtPath<AnimationClip>(MotionRoot+"/Ada_GroundedWalk.anim");
            for(int i=0;i<3;i++)
            {
                var clip=UnityEngine.Object.Instantiate(source);
                try{RelaxArmCurves(clip,source,true,-.55f-i*.15f);PreviewClip(clip,"relaxed-arm-candidate-"+i);}
                finally{UnityEngine.Object.DestroyImmediate(clip);}
            }
        }

        static void RelaxArmCurves(AnimationClip clip,AnimationClip source,bool walking,float lowered)
        {
            var rest=AssetDatabase.LoadAssetAtPath<AnimationClip>(StoryAnimationLibraryBuilder.ChildNeutralIdlePath);
            foreach(var binding in AnimationUtility.GetCurveBindings(clip))
            {
                string p=binding.propertyName;
                if(p.StartsWith("LeftHandT")||p.StartsWith("LeftHandQ")||p.StartsWith("RightHandT")||p.StartsWith("RightHandQ"))
                {AnimationUtility.SetEditorCurve(clip,binding,null);continue;}
                if(!(p.StartsWith("Left ")||p.StartsWith("Right ")))continue;
                string muscle=p.Substring(p.IndexOf(' ')+1);
                if(!(muscle.StartsWith("Shoulder")||muscle.StartsWith("Arm ")||muscle.StartsWith("Forearm")||muscle.StartsWith("Hand ")))continue;
                var original=AnimationUtility.GetEditorCurve(source,binding);var neutral=AnimationUtility.GetEditorCurve(rest,binding);
                float baseline=neutral?.Evaluate(0)??0;float mean=0;
                for(int i=0;i<64;i++)mean+=(original?.Evaluate(source.length*i/64)??0)/64;
                var curve=new AnimationCurve();
                for(int i=0;i<=64;i++)
                {
                    float t=clip.length*i/64;float variation=(original?.Evaluate(source.length*i/64)??mean)-mean;
                    float v=baseline;
                    if(muscle=="Arm Down-Up")v=lowered+variation*.12f;
                    else if(muscle=="Arm Front-Back")v=baseline+variation*(walking?.65f:.35f);
                    else if(muscle=="Forearm Stretch")v=.72f+variation*(walking?.22f:.15f);
                    else if(muscle.StartsWith("Hand "))v=0;
                    else v+=variation*.12f;
                    curve.AddKey(t,v);
                }
                for(int k=0;k<curve.length;k++)
                {AnimationUtility.SetKeyLeftTangentMode(curve,k,AnimationUtility.TangentMode.ClampedAuto);AnimationUtility.SetKeyRightTangentMode(curve,k,AnimationUtility.TangentMode.ClampedAuto);}
                AnimationUtility.SetEditorCurve(clip,binding,curve);
            }
        }

        [MenuItem("Tools/Yan Yana/Art/Relax Adventure Walking And Idle Arms")]
        public static void AuthorRelaxedArms()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Author the animation assets outside Play Mode.");
            var walkingSource=AssetDatabase.LoadAllAssetsAtPath("Assets/Story/Animations/ThirdParty/KayKit/Rig_Medium_MovementBasic.fbx").OfType<AnimationClip>().Single(c=>c.name=="Walking_B");
            var idleSource=AssetDatabase.LoadAllAssetsAtPath("Assets/Story/Animations/ThirdParty/Quaternius/UAL1_Standard.fbx").OfType<AnimationClip>().Single(c=>c.name=="Armature|Idle_Loop");
            var walk=AssetDatabase.LoadAssetAtPath<AnimationClip>(MotionRoot+"/Ada_GroundedWalk.anim");
            Undo.RecordObject(walk,"Lower walking arms and align wrists");RelaxArmCurves(walk,walkingSource,true,-.55f);PlantWalk(walk,Actor("Ada"));EditorUtility.SetDirty(walk);
            foreach(var item in new[]{("Ada_AttentiveIdle","Ada"),("Efe_CuriousIdle","Efe"),("Adult_RelaxedIdle","Derya")})
            {
                var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(MotionRoot+"/"+item.Item1+".anim");
                Undo.RecordObject(clip,"Relax resting arms while retaining breathing and glances");RelaxArmCurves(clip,idleSource,false,-.55f);PlantWalk(clip,Actor(item.Item2));EditorUtility.SetDirty(clip);
            }
            var adultSource=AssetDatabase.LoadAssetAtPath<AnimationClip>(StoryAdultWalkBuilder.ClipPath);
            var adult=CopyClip(adultSource,"Adult_GroundedWalk");RelaxArmCurves(adult,adultSource,true,-.55f);PlantWalk(adult,Actor("Derya"));EditorUtility.SetDirty(adult);
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(MotionRoot+"/AdultMotion.overrideController");
            Undo.RecordObject(controller,"Use the relaxed adult walking asset");controller[walk]=adult;EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            PreviewClip(walk,"relaxed-final-walk-ada");PreviewClip(walk,"relaxed-final-walk-efe","Efe");
            PreviewClip(AssetDatabase.LoadAssetAtPath<AnimationClip>(MotionRoot+"/Ada_AttentiveIdle.anim"),"relaxed-final-idle");
            File.WriteAllText(Review+"/relaxed-arms.txt","Native animation curves: upper arms lowered beside torso, reduced reciprocal swing, relaxed elbows and neutral wrists. Removed imported hand IK goals; re-baked sole height. Existing controllers and interaction poses retained.\n");
        }
        static AnimatorOverrideController Override(AnimatorController basis,string name,AnimationClip idle,AnimationClip replacementIdle,AnimationClip walk,AnimationClip replacementWalk)
        {
            string path=MotionRoot+"/"+name+".overrideController";var controller=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if(!controller){controller=new AnimatorOverrideController(basis);AssetDatabase.CreateAsset(controller,path);}controller.runtimeAnimatorController=basis;controller[idle]=replacementIdle;controller[walk]=replacementWalk;EditorUtility.SetDirty(controller);return controller;
        }
        static void PlantWalk(AnimationClip clip,GameObject source)
        {
            var scene=EditorSceneManager.NewPreviewScene();var graph=PlayableGraph.Create("Bake sole contact");var mesh=new Mesh();
            try
            {
                var actor=UnityEngine.Object.Instantiate(source);SceneManager.MoveGameObjectToScene(actor,scene);actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var a=actor.GetComponentInChildren<Animator>();a.runtimeAnimatorController=null;a.applyRootMotion=false;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var motion=AnimationClipPlayable.Create(graph,clip);motion.SetApplyFootIK(false);AnimationPlayableOutput.Create(graph,"Sole contact",a).SetSourcePlayable(motion);graph.Play();
                var binding=EditorCurveBinding.FloatCurve("",typeof(Animator),"RootT.y");var original=AnimationUtility.GetEditorCurve(clip,binding);var planted=new AnimationCurve();
                for(int i=0;i<=64;i++)
                {
                    float t=clip.length*i/64;motion.SetTime(t);graph.Evaluate(0);float lowest=float.PositiveInfinity;
                    foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>()){skin.BakeMesh(mesh);foreach(var v in mesh.vertices)lowest=Mathf.Min(lowest,skin.transform.TransformPoint(v).y);}
                    planted.AddKey(t,original.Evaluate(t)+(.002f-lowest)/(a.humanScale*a.transform.lossyScale.y));
                }
                AnimationUtility.SetEditorCurve(clip,binding,planted);
            }
            finally{graph.Destroy();EditorSceneManager.ClosePreviewScene(scene);UnityEngine.Object.DestroyImmediate(mesh);}
        }

        [MenuItem("Tools/Yan Yana/Art/Frame Intro Around The Play Space")]
        public static void AuthorCameras()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before authoring cameras.");
            var scene=SceneManager.GetActiveScene();
            FrameIntroCameras();
            AuthorIntroPicking(scene.GetRootGameObjects().Single(r=>r.name.StartsWith("01 Akış")));
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }

        internal static void FrameIntroCameras()
        {
            var scene=SceneManager.GetActiveScene();var owner=scene.GetRootGameObjects().Single(r=>r.name.StartsWith("01 Akış"));
            var views=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<CinemachineCamera>(true)).ToArray();
            foreach(var view in views.Where(v=>v.name=="Ada ile odada gezin"||v.name.EndsWith("introCarry")))
            {
                bool carry=view.name.EndsWith("introCarry");var follow=view.GetComponent<CinemachineFollow>();var aim=view.GetComponent<CinemachineRotationComposer>();
                if(!aim)aim=Undo.AddComponent<CinemachineRotationComposer>(view.gameObject);
                view.LookAt=view.Follow;
                Undo.RecordObjects(new UnityEngine.Object[]{view,follow,aim,view.transform,view.Follow},"Frame the playable area");
                view.Follow.localPosition=new Vector3(0,.82f,0);
                follow.FollowOffset=carry ? new Vector3(1.48f,1.07f,-3.35f) : new Vector3(-.72f,1.02f,-3.72f);
                follow.TrackerSettings.BindingMode=Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
                follow.TrackerSettings.PositionDamping=new Vector3(.22f,.28f,.22f);aim.Damping=new Vector2(.16f,.16f);aim.TargetOffset=new Vector3(0,.06f,0);
                view.transform.SetPositionAndRotation(view.Follow.position+follow.FollowOffset,Quaternion.LookRotation(-follow.FollowOffset,Vector3.up));
                var lens=view.Lens;lens.ModeOverride=LensSettings.OverrideModes.Perspective;lens.FieldOfView=carry ? 58 : 50;view.Lens=lens;PatchLens(owner,view,lens.FieldOfView);
                if(carry)
                {
                    var composition=aim.Composition;composition.ScreenPosition=new Vector2(-.06f,0);aim.Composition=composition;
                    var intro=owner.GetComponents<ScriptMachine>().Single(m=>m.graph?.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");
                    if(!intro.graph.variables.IsDefined("DiningTableShoulder"))
                    {
                        var g=new YanYanaGraphAuthor(intro);
                        var frame=g.Add(new Unity.VisualScripting.Update());
                        var active=g.Branch(frame.trigger,g.Get(typeof(GameObject),"activeInHierarchy",view.gameObject));
                        var depth=g.Get(typeof(Vector3),"z",g.Get(typeof(Transform),"position",view.Follow));
                        var fraction=g.Call(typeof(Mathf),"InverseLerp",null,new[]{typeof(float),typeof(float),typeof(float)},-.05f,1.40f,depth).result;
                        var offset=g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},follow.FollowOffset,new Vector3(2.82f,1.14f,-.30f),fraction).result;
                        g.Set(active.ifTrue,typeof(CinemachineFollow),"FollowOffset",follow,offset);
                        g.Graph.variables.Set("DiningTableShoulder",true);g.Dirty();
                    }
                    var bounds=GameObject.Find("Oyun alanı kamera sınırı");
                    if(!bounds){bounds=new GameObject("Oyun alanı kamera sınırı");bounds.transform.SetParent(view.transform.parent);Undo.RegisterCreatedObjectUndo(bounds,"Bound the intro camera");}
                    bounds.layer=2;bounds.transform.position=new Vector3(0,view.Follow.position.y+follow.FollowOffset.y,-2.10f);var box=bounds.GetComponent<BoxCollider>();if(!box)box=bounds.AddComponent<BoxCollider>();box.isTrigger=true;box.size=new Vector3(7.5f,1.1f,8.6f);
                    var confiner=view.GetComponent<CinemachineConfiner3D>();if(!confiner)confiner=view.gameObject.AddComponent<CinemachineConfiner3D>();confiner.BoundingVolume=box;confiner.SlowingDistance=.3f;
                }
                else
                {
                    foreach(var machine in owner.GetComponents<ScriptMachine>().Where(m=>m.graph.title=="İsteğe bağlı düşük genlikli kamera sarsıntısı"))
                    {
                        Undo.RecordObject(machine,"Keep camera shake on the framed baseline");
                        foreach(var unit in machine.graph.units)
                        {
                            foreach(var key in unit.defaultValues.Keys.ToArray())if(unit.defaultValues[key] is Vector3 v&&v.magnitude>3&&v.y>1&&v.z<-.5f)unit.defaultValues[key]=follow.FollowOffset;
                            if(unit is Literal literal&&literal.value is Vector3 offset&&offset.magnitude>3&&offset.y>1&&offset.z<-.5f)literal.value=follow.FollowOffset;
                        }
                        EditorUtility.SetDirty(machine);
                    }
                }
                EditorUtility.SetDirty(view);EditorUtility.SetDirty(follow);EditorUtility.SetDirty(aim);
            }
            foreach(var view in views.Where(v=>v.name.EndsWith("· intro")||v.name.EndsWith("· introDrop")))
            {
                Undo.RecordObjects(new UnityEngine.Object[]{view,view.transform},"Frame the hands and the real tabletop");bool source=view.name.EndsWith("· intro");
                view.transform.position=source?new Vector3(-1.5f,1.66f,-4.74f):new Vector3(-.04f,1.78f,-5.35f);
                view.transform.LookAt(source?new Vector3(-2.34f,.83f,-2.85f):new Vector3(1.40f,.80f,-3.05f));
                var lens=view.Lens;lens.FieldOfView=source?51:50;view.Lens=lens;PatchLens(owner,view,lens.FieldOfView);EditorUtility.SetDirty(view);
            }
        }
        internal static void PatchLens(GameObject owner,CinemachineCamera camera,float fov)
        {
            foreach(var machine in owner.GetComponents<ScriptMachine>().Where(m=>m.graph.title=="Çentik ve sistem çubuklarından uzak arayüz"))
            {
                var graph=machine.graph;
                object Input(ValueInput port){var link=graph.valueConnections.SingleOrDefault(c=>c.destination==port);return link!=null?(link.source.unit is Literal l?l.value:(object)link.source):port.unit.defaultValues.TryGetValue(port.key,out var value)?value:null;}
                var setter=graph.units.OfType<SetMember>().Single(u=>u.member.name=="Lens"&&Input(u.target) as UnityEngine.Object==camera);
                var dependency=new HashSet<IUnit>();void Visit(IUnit unit){foreach(var link in graph.valueConnections.Where(c=>c.destination.unit==unit))if(dependency.Add(link.source.unit))Visit(link.source.unit);}
                Visit(setter);Undo.RecordObject(machine,"Preserve camera framing on screen resize");
                foreach(var multiply in dependency.OfType<ScalarMultiply>())
                    foreach(var key in multiply.defaultValues.Keys.ToArray())if(multiply.defaultValues[key] is float v&&v>.25f&&v<.8f&&Mathf.Abs(v-9f/16f)>.001f)multiply.defaultValues[key]=Mathf.Tan(fov*.5f*Mathf.Deg2Rad);
                foreach(var literal in dependency.OfType<Literal>())if(literal.value is float v&&v>.25f&&v<.8f&&Mathf.Abs(v-9f/16f)>.001f)literal.value=Mathf.Tan(fov*.5f*Mathf.Deg2Rad);
                EditorUtility.SetDirty(machine);
            }
        }

        static void AuthorIntroPicking(GameObject owner)
        {
            var colliders=Actor("Ada").GetComponents<Collider>();
            var machine=owner.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");var graph=machine.graph;
            object Input(ValueInput port){var link=graph.valueConnections.SingleOrDefault(c=>c.destination==port);return link!=null?(link.source.unit is Literal l?l.value:(object)link.source):port.unit.defaultValues.TryGetValue(port.key,out var value)?value:null;}
            // Keep one owner of collider visibility: the existing presentation graph.
            // Remove the earlier local override so Update/LateUpdate cannot race.
            foreach(var local in graph.units.OfType<SetMember>().Where(u=>u.member.name=="enabled"&&colliders.Contains(Input(u.target) as Collider)).ToArray())
            {
                var dependencies=new HashSet<IUnit>();void Visit(IUnit u){foreach(var c in graph.valueConnections.Where(c=>c.destination.unit==u))if(dependencies.Add(c.source.unit))Visit(c.source.unit);}Visit(local);
                var incoming=graph.controlConnections.Single(c=>c.destination.unit==local);var outgoing=graph.controlConnections.Single(c=>c.source.unit==local);var before=incoming.source;var after=outgoing.destination;
                graph.controlConnections.Remove(incoming);graph.controlConnections.Remove(outgoing);new YanYanaGraphAuthor(machine).Link(before,after);
                foreach(var c in graph.valueConnections.Where(c=>c.source.unit==local||c.destination.unit==local).ToArray())graph.valueConnections.Remove(c);graph.units.Remove(local);
                bool changed;do{changed=false;foreach(var u in dependencies.ToArray())if(graph.units.Contains(u)&&!graph.valueConnections.Any(c=>c.source.unit==u)&&!graph.controlConnections.Any(c=>c.source.unit==u||c.destination.unit==u)){foreach(var c in graph.valueConnections.Where(c=>c.destination.unit==u).ToArray())graph.valueConnections.Remove(c);graph.units.Remove(u);dependencies.Remove(u);changed=true;}}while(changed);
                EditorUtility.SetDirty(machine);
            }
            foreach(var presenter in owner.GetComponents<ScriptMachine>().Where(m=>m!=machine))
            {
                var native=presenter.graph;
                object Value(ValueInput port){var link=native.valueConnections.SingleOrDefault(c=>c.destination==port);return link!=null?(link.source.unit is Literal l?l.value:(object)link.source):port.unit.defaultValues.TryGetValue(port.key,out var v)?v:null;}
                foreach(var setter in native.units.OfType<SetMember>().Where(u=>u.member.name=="enabled"&&colliders.Contains(Value(u.target) as Collider)).ToArray())
                {
                    var dependencies=new HashSet<IUnit>();void Visit(IUnit u){foreach(var c in native.valueConnections.Where(c=>c.destination.unit==u))if(dependencies.Add(c.source.unit))Visit(c.source.unit);}Visit(setter);
                    if(dependencies.OfType<GetVariable>().Any(v=>Value(v.name) as string=="IntroStage"))continue;
                    var previous=Value(setter.input);var g=new YanYanaGraphAuthor(presenter);Undo.RecordObject(presenter,"Give the carried box pointer priority");
                    foreach(var c in native.valueConnections.Where(c=>c.destination==setter.input).ToArray())native.valueConnections.Remove(c);
                    var available=g.Binary<Or>(g.Binary<NotEqual>(g.Var("IntroStage",owner),2),g.Binary<Or>(g.Binary<NotEqual>(g.Var("IntroDone",owner),0),g.Binary<NotEqual>(g.Var("Phase",owner),0)));
                    g.Bind(setter.input,g.Binary<And>(previous,available));g.Dirty();
                }
            }
        }

        [MenuItem("Tools/Yan Yana/Art/Keep Efe Clear Of The Intro Box")]
        public static void AuthorIntroEfeWaiting()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Author the saved scene outside Play Mode.");
            var wait=GameObject.Find("Efe’nin oyun kutusunu beklediği yer").transform;
            var owner=SceneManager.GetActiveScene().GetRootGameObjects().Single(o=>o.name.StartsWith("01 Akış"));
            var machine=owner.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");
            var graph=machine.graph;var efe=Actor("Efe").transform;
            object Input(ValueInput port){var link=graph.valueConnections.SingleOrDefault(c=>c.destination==port);return link!=null?(link.source.unit is Literal l?l.value:(object)link.source):port.unit.defaultValues.TryGetValue(port.key,out var value)?value:null;}
            var arrival=graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="Distance"&&Input(u.inputParameters[0]) is ValueOutput a&&a.unit is GetMember position&&position.member.name=="position"&&Input(position.target) as UnityEngine.Object==efe);
            Undo.RecordObjects(new UnityEngine.Object[]{wait,machine},"Keep Efe beside the carrying route");
            wait.position=new Vector3(.6f,0,-3.55f);
            var current=Input(arrival.inputParameters[1]);
            if(!(current is ValueOutput output&&output.unit is GetMember existing&&existing.member.name=="position"&&Input(existing.target) as UnityEngine.Object==wait))
            {
                foreach(var link in graph.valueConnections.Where(c=>c.destination==arrival.inputParameters[1]).ToArray())graph.valueConnections.Remove(link);
                var g=new YanYanaGraphAuthor(machine);g.Bind(arrival.inputParameters[1],g.Get(typeof(Transform),"position",wait));g.Dirty();
            }
            EditorUtility.SetDirty(wait);EditorUtility.SetDirty(machine);
            EditorSceneManager.MarkSceneDirty(wait.gameObject.scene);EditorSceneManager.SaveScene(wait.gameObject.scene);
            Debug.Log("Efe waits beside the table at "+wait.position+"; existing intro arrival follows the scene anchor.");
        }

        [MenuItem("Tools/Yan Yana/Art/Keep Preparation Camera Clear")]
        public static void AuthorPreparationFraming()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Author the saved scene outside Play Mode.");
            var camera=GameObject.Find("Ada ile odada gezin").GetComponent<CinemachineCamera>();
            var deoccluder=camera.GetComponent<CinemachineDeoccluder>();
            var confiner=camera.GetComponent<CinemachineConfiner3D>();if(!confiner)confiner=Undo.AddComponent<CinemachineConfiner3D>(camera.gameObject);
            var bounds=GameObject.Find("Hazırlık kamerasının açık görüş koridoru");
            if(!bounds){bounds=new GameObject("Hazırlık kamerasının açık görüş koridoru");bounds.transform.SetParent(camera.transform.parent);Undo.RegisterCreatedObjectUndo(bounds,"Keep preparation framing inside the open viewing corridor");}
            Undo.RecordObjects(new UnityEngine.Object[]{bounds.transform,confiner},"Keep the camera clear of the doorway and furniture");
            bounds.layer=2;bounds.transform.position=new Vector3(.1f,2.5f,-4.8f);
            var box=bounds.GetComponent<BoxCollider>();if(!box)box=Undo.AddComponent<BoxCollider>(bounds);Undo.RecordObject(box,"Author the preparation camera volume");
            box.isTrigger=true;box.center=Vector3.zero;box.size=new Vector3(1.2f,.4f,6.2f);
            // Follow already damps movement. A phase-enabled confiner must not ease from
            // its uninitialised previous position at the world origin.
            confiner.BoundingVolume=box;confiner.SlowingDistance=0;confiner.enabled=false;
            EditorUtility.SetDirty(confiner);EditorUtility.SetDirty(box);
            var owner=SceneManager.GetActiveScene().GetRootGameObjects().Single(o=>o.name.StartsWith("01 Akış"));
            var machine=owner.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Deprem etkileşimi · bedenler, kadraj ve sarsıntı");var graph=machine.graph;
            object Input(ValueInput port){var link=graph.valueConnections.SingleOrDefault(c=>c.destination==port);return link!=null?(link.source.unit is Literal l?l.value:(object)link.source):port.unit.defaultValues.TryGetValue(port.key,out var value)?value:null;}
            if(deoccluder)
            {
                Undo.RecordObject(machine,"Replace collision zooming with authored camera bounds");
                foreach(var unit in graph.units.ToArray())
                {
                    foreach(var key in unit.defaultValues.Keys.ToArray())if(unit.defaultValues[key] as UnityEngine.Object==deoccluder)unit.defaultValues[key]=confiner;
                    if(unit is Literal literal&&literal.value as UnityEngine.Object==deoccluder)
                    {
                        var replacement=new YanYanaGraphAuthor(machine).Add(new Literal(typeof(CinemachineConfiner3D),confiner));
                        foreach(var link in graph.valueConnections.Where(c=>c.source.unit==literal).ToArray())
                        {var destination=link.destination;graph.valueConnections.Remove(link);graph.valueConnections.Add(new ValueConnection(replacement.output,destination));}
                        graph.units.Remove(literal);
                    }
                }
                EditorUtility.SetDirty(machine);Undo.DestroyObjectImmediate(deoccluder);
            }
            if(!graph.units.OfType<SetMember>().Any(u=>u.member.name=="enabled"&&Input(u.target) as UnityEngine.Object==confiner))
            {
                Undo.RecordObject(machine,"Use native camera confinement during home preparation");var g=new YanYanaGraphAuthor(machine);
                var enabled=g.Binary<And>(g.Binary<Equal>(g.Var("Phase",owner),0),g.Binary<Equal>(g.Var("IntroDone",owner),1));
                g.Set(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,typeof(Behaviour),"enabled",confiner,enabled);g.Dirty();
            }
            var completed=owner.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Hazırladığın çantayla gerçekten yürü · 1");
            Undo.RecordObject(completed,"Keep the completed backpack objective readable");
            foreach(var unit in completed.graph.units)
            {
                foreach(var key in unit.defaultValues.Keys.ToArray())if(unit.defaultValues[key] as string=="Hazırlığını odada sürdürebilirsin")unit.defaultValues[key]="Çantan hazır";
                if(unit is Literal literal&&literal.value as string=="Hazırlığını odada sürdürebilirsin")literal.value="Çantan hazır";
            }
            EditorUtility.SetDirty(completed);
            // Table close-ups face the opposite way to the room camera. A travel blend
            // sweeps through furniture and walls; use the existing native shot-cut asset.
            var blends=AssetDatabase.LoadAssetAtPath<CinemachineBlenderSettings>("Assets/YanYana/Animation/ImmersionCameraBlends.asset");
            Undo.RecordObject(blends,"Cut cleanly between preparation detail shots and the room");
            var entries=blends.CustomBlends.ToList();
            foreach(string key in new[]{"bag","bagfit","supplyWater","supplyFood","flashlight","radio"})
            {
                string detail="Yakından incele · "+key;
                entries.RemoveAll(b=>(b.From==detail&&b.To==camera.name)||(b.From==camera.name&&b.To==detail));
                entries.Add(new CinemachineBlenderSettings.CustomBlend{From=detail,To=camera.name,Blend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0)});
                entries.Add(new CinemachineBlenderSettings.CustomBlend{From=camera.name,To=detail,Blend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0)});
            }
            blends.CustomBlends=entries.ToArray();EditorUtility.SetDirty(blends);AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);EditorSceneManager.SaveScene(camera.gameObject.scene);
        }

        [MenuItem("Tools/Yan Yana/Art/Review Room Camera Angles")]
        public static void ReviewRoomAngles()
        {
            var temp=new GameObject("Temporary room framing review");var camera=temp.AddComponent<Camera>();camera.CopyFrom(Camera.main);camera.enabled=false;camera.fieldOfView=40;
            try
            {
                var actor=Actor("Ada");var center=actor.transform.position+Vector3.up*.82f;
                var offsets=new[]{new Vector3(3.05f,1.5f,-4.3f),new Vector3(0,1.5f,-4.8f),new Vector3(-2.5f,1.5f,-4.3f),new Vector3(3.1f,1.6f,3.8f),new Vector3(-3.1f,1.6f,3.8f)};
                for(int i=0;i<offsets.Length;i++){camera.transform.position=center+offsets[i];camera.transform.LookAt(center);Render(camera,Review+"/room-angle-"+i+".png",540,960);}
                camera.transform.position=new Vector3(0,12,-1);camera.transform.rotation=Quaternion.Euler(90,0,0);camera.orthographic=true;camera.orthographicSize=5;Render(camera,Review+"/room-plan.png",1000,1000);
                var rows=new List<string>();foreach(var r in SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>(true)).Where(r=>r.bounds.center.z>-6&&r.bounds.center.z<5&&r.bounds.size.magnitude>.8f))rows.Add(r.name+" parent="+r.transform.parent.name+" pos="+r.transform.position+" bounds="+r.bounds+" material="+r.sharedMaterial.name);
                File.WriteAllLines(Review+"/room-renderers.txt",rows);
            }
            finally{UnityEngine.Object.DestroyImmediate(temp);}
        }

        static void Render(Camera camera, string path, int width, int height)
        {
            var target = RenderTexture.GetTemporary(width,height,24); var previous = RenderTexture.active;
            var texture = new Texture2D(width,height,TextureFormat.RGB24,false);
            try { camera.targetTexture=target; camera.aspect=(float)width/height; camera.ResetProjectionMatrix(); camera.Render(); RenderTexture.active=target; texture.ReadPixels(new Rect(0,0,width,height),0,0); texture.Apply(); File.WriteAllBytes(path,texture.EncodeToPNG()); }
            finally { camera.targetTexture=null; RenderTexture.active=previous; RenderTexture.ReleaseTemporary(target); UnityEngine.Object.DestroyImmediate(texture); }
        }
    }
}
