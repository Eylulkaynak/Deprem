// Bakes existing motion into animation assets in the Editor. No runtime solver.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaGaitAuthoring
    {
        const string Root = YanYanaGaitReview.MotionRoot;
        static readonly MethodInfo Solve = typeof(StoryAdultWalkBuilder).GetMethod("SolveAnkle", BindingFlags.Static | BindingFlags.NonPublic);
        static EditorCurveBinding Binding(string property) => EditorCurveBinding.FloatCurve("", typeof(Animator), property);

        [MenuItem("Tools/Yan Yana/Art/Prepare Calm Gait Assets")]
        public static void Prepare()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Leave Play before authoring gait.");
            var source = AssetDatabase.LoadAllAssetsAtPath("Assets/Story/Animations/ThirdParty/Quaternius/UAL1_Standard.fbx").OfType<AnimationClip>().Single(c => c.name == "Armature|Walk_Loop");
            var arms = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/Ada_GroundedWalk.anim");
            Directory.CreateDirectory(Root+"/WalkVariants");
            foreach (string actorName in YanYanaGaitReview.Actors().Select(a=>a.name))
            {
                string name = actorName == "Derya" ? "Adult_Walk" : YanYanaGaitReview.Identity(actorName) + "_Walk";
                var clip = UnityEngine.Object.Instantiate(source); clip.name = name;
                foreach (var b in AnimationUtility.GetCurveBindings(arms))
                {
                    string p = b.propertyName;
                    bool upper = p.Contains("Arm ") || p.Contains("Forearm") || p.Contains("Shoulder") || p.Contains("Hand") || p.StartsWith("Head") || p.StartsWith("Neck");
                    if (!upper || p.StartsWith("LeftHandT") || p.StartsWith("RightHandT") || p.StartsWith("LeftHandQ") || p.StartsWith("RightHandQ")) continue;
                    var original = AnimationUtility.GetEditorCurve(arms, b); var curve = new AnimationCurve();
                    for (int i = 0; i <= 80; i++) curve.AddKey(source.length * i / 80, original.Evaluate(arms.length * i / 80));
                    Smooth(curve); AnimationUtility.SetEditorCurve(clip, b, curve);
                }
                foreach (var b in AnimationUtility.GetCurveBindings(clip))
                {
                    string p = b.propertyName;
                    if (p.StartsWith("LeftFoot") || p.StartsWith("RightFoot") || p.StartsWith("LeftHandT") || p.StartsWith("RightHandT") || p.StartsWith("LeftHandQ") || p.StartsWith("RightHandQ"))
                        AnimationUtility.SetEditorCurve(clip, b, null);
                    if (p.EndsWith("Upper Leg Front-Back"))
                    {
                        var original = AnimationUtility.GetEditorCurve(clip, b); float mean = Enumerable.Range(0,80).Average(i => original.Evaluate(source.length*i/80));
                        var curve = new AnimationCurve(); for(int i=0;i<=80;i++) curve.AddKey(source.length*i/80, mean+(original.Evaluate(source.length*i/80)-mean)*1.28f);
                        Smooth(curve); AnimationUtility.SetEditorCurve(clip,b,curve);
                    }
                }
                // Forward is the authored +Z direction. Foot travel is not a facing test.
                BakeAnkles(clip, actorName);
                GroundSoles(clip, actorName);
                // At playback rate 1 every rig now covers the same measured distance.
                float stanceSpeed=MeasureStanceSpeed(clip,actorName);
                Retime(clip,stanceSpeed/.56f);
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime=true; settings.loopBlend=true; settings.keepOriginalOrientation=true; settings.keepOriginalPositionY=true; settings.keepOriginalPositionXZ=true; settings.heightFromFeet=false;
                AnimationUtility.SetAnimationClipSettings(clip,settings); clip.wrapMode=WrapMode.Loop;
                string path=ClipPath(actorName); var saved=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if(saved) { Undo.RecordObject(saved,"Correct walking soles"); EditorUtility.CopySerialized(clip,saved); UnityEngine.Object.DestroyImmediate(clip); }
                else { AssetDatabase.CreateAsset(clip,path); saved=clip; }
                EditorUtility.SetDirty(saved); AssetDatabase.SaveAssetIfDirty(saved);
                File.WriteAllText(YanYanaGaitReview.ReviewRoot+"/orientation-"+YanYanaGaitReview.Identity(actorName)+".txt","0");
                if(new[]{"Ada","Efe","Derya","Bora","Idil"}.Contains(actorName))YanYanaGaitReview.Preview(saved,"after-"+actorName,actorName);
                File.AppendAllText(YanYanaGaitReview.ReviewRoot+"/bake-progress.txt",actorName+" speed="+stanceSpeed+" duration="+saved.length+"\n");
            }
            File.WriteAllText(YanYanaGaitReview.ReviewRoot+"/prepared.txt",DateTime.Now.ToString("O"));
        }

        static string ClipPath(string name) => name=="Ada"?Root+"/Ada_Walk.anim":name=="Efe"?Root+"/Efe_Walk.anim":name=="Derya"?Root+"/Adult_Walk.anim":Root+"/WalkVariants/"+YanYanaGaitReview.Identity(name)+"_Walk.anim";

        static float MeasureStanceSpeed(AnimationClip clip,string actorName)
            => YanYanaGaitContactCalibration.Measure(clip,actorName);

        // Operates on a caller-owned temporary clip; it does not save or assign it.
        public static void CalibrateCopy(AnimationClip clip,string actorName)
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play before calibrating a copy.");
            if(EditorUtility.IsPersistent(clip))throw new InvalidOperationException("Calibrate a temporary clip copy; save only after review.");
            BakeAnkles(clip,actorName);
            GroundSoles(clip,actorName);
            Retime(clip,MeasureStanceSpeed(clip,actorName)/.56f);
        }

        static void Retime(AnimationClip clip,float scale)
        {
            float duration=clip.length*scale;
            foreach(var b in AnimationUtility.GetCurveBindings(clip))
            {
                var curve=AnimationUtility.GetEditorCurve(clip,b);var keys=curve.keys;
                for(int i=0;i<keys.Length;i++){keys[i].time*=scale;keys[i].inTangent/=scale;keys[i].outTangent/=scale;}
                AnimationUtility.SetEditorCurve(clip,b,new AnimationCurve(keys));
            }
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.startTime=0;settings.stopTime=duration;AnimationUtility.SetAnimationClipSettings(clip,settings);
        }

        [MenuItem("Tools/Yan Yana/Art/Match Walk Cadence To Navigation")]
        public static void SetWalkCadence()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(Root + "/AdventureMotion.controller");
            var state = controller.layers[0].stateMachine.states.Single(s => s.state.name == "Duruş ve yürüyüş").state;
            var tree = (BlendTree)state.motion;
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/Ada_AttentiveIdle.anim");
            var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(Root + "/Ada_Walk.anim");
            const float recordedWalkSpeed = .56f;
            // Mecanim blends cycle durations. Space samples closely through acceleration
            // and author a sample at each normal walking pace so feet track travelled distance.
            float[] speeds = { .08f, .12f, .18f, .27f, .4f, .53f, .55f, .74f, .90f, 1.12f, 1.4f };
            var motions = new List<ChildMotion> { new ChildMotion { motion = idle, threshold = 0, timeScale = 1 } };
            foreach (float speed in speeds)
                motions.Add(new ChildMotion { motion = walk, threshold = speed, timeScale = speed / recordedWalkSpeed });
            Undo.RecordObjects(new UnityEngine.Object[] { tree, state }, "Match steps to travelled distance");
            tree.useAutomaticThresholds = false;
            tree.children = motions.ToArray();
            state.iKOnFeet = false;
            EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(state);
            AssetDatabase.SaveAssetIfDirty(controller);
        }

        [MenuItem("Tools/Yan Yana/Art/Apply Calm Gait")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play before assigning gait.");
            var scene=SceneManager.GetActiveScene();if(scene.path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Open Adventure first.");
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(Root+"/AdventureMotion.controller");
            var walk=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Ada_Walk.anim");var idle=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/Ada_AttentiveIdle.anim");
            SetWalkCadence();
            var efe=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(Root+"/EfeMotion.overrideController");
            var adults=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(Root+"/AdultMotion.overrideController");
            foreach(var item in new[]{(efe,"Efe_Walk","Efe_CuriousIdle"),(adults,"Adult_Walk","Adult_RelaxedIdle")})
            {
                Undo.RecordObject(item.Item1,"Keep rig-specific steps and idle");item.Item1.runtimeAnimatorController=controller;
                item.Item1[walk]=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/"+item.Item2+".anim");item.Item1[idle]=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/"+item.Item3+".anim");EditorUtility.SetDirty(item.Item1);
            }
            var report=new List<string>{"Clip contact speed at rate 1 = 0.56 m/s; movement parameter is m/s; Foot IK remains disabled."};
            foreach(var actor in YanYanaGaitReview.Actors())
            {
                var a=YanYanaGaitReview.AnimatorFor(actor);var nav=actor.GetComponent<NavMeshAgent>();string name=actor.name;
                RuntimeAnimatorController assigned=controller;
                if(name!="Ada")
                {
                    string overridePath=name=="Efe"?Root+"/EfeMotion.overrideController":name=="Derya"?Root+"/AdultMotion.overrideController":Root+"/WalkVariants/"+YanYanaGaitReview.Identity(name)+".overrideController";
                    var variant=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
                    if(!variant){variant=new AnimatorOverrideController(controller);AssetDatabase.CreateAsset(variant,overridePath);}
                    Undo.RecordObject(variant,"Use a walk calibrated for this character");variant.runtimeAnimatorController=controller;
                    var ownWalk=AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath(name));if(!ownWalk)throw new InvalidOperationException("Missing gait for "+name);
                    variant[walk]=ownWalk;
                    bool child=a.humanScale*a.transform.lossyScale.y<.59f;
                    var ownIdle=AssetDatabase.LoadAssetAtPath<AnimationClip>(Root+"/"+(child?(a.avatar.name.Contains("Can")?"Efe_CuriousIdle":"Ada_AttentiveIdle"):"Adult_RelaxedIdle")+".anim");
                    // Idle keeps its authored facing; no orientation-file driven half turn.
                    variant[idle]=ownIdle;
                    EditorUtility.SetDirty(variant);assigned=variant;
                }
                Undo.RecordObject(a,"Use corrected existing locomotion states");a.runtimeAnimatorController=assigned;EditorUtility.SetDirty(a);PrefabUtility.RecordPrefabInstancePropertyModifications(a);
                if(nav)
                {
                    Undo.RecordObject(nav,"Use a comfortable walking pace");nav.speed=name=="Ada"?.78f:name=="Efe"?.86f:Mathf.Min(nav.speed,.90f);nav.acceleration=Mathf.Min(nav.acceleration,2.8f);EditorUtility.SetDirty(nav);PrefabUtility.RecordPrefabInstancePropertyModifications(nav);
                    var movement=nav.GetComponent<Deprem.Story.StoryPlayerMovement>();
                    if(movement){var so=new SerializedObject(movement);so.FindProperty("turnSpeed").floatValue=14;so.ApplyModifiedProperties();}
                }
                report.Add(name+" avatar="+(a.avatar?a.avatar.name:"none")+" scale="+a.humanScale*a.transform.lossyScale.y+" speed="+(nav?nav.speed:0)+" controller="+AssetDatabase.GetAssetPath(a.runtimeAnimatorController));
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            File.WriteAllLines(YanYanaGaitReview.ReviewRoot+"/applied.txt",report);
        }

        static void BakeAnkles(AnimationClip clip,string actorName)
        {
            var scene=EditorSceneManager.NewPreviewScene(); var graph=PlayableGraph.Create("Bake calm ankle alignment"); HumanPoseHandler handler=null;AnimationClip restClip=null;
            try
            {
                var actor=YanYanaGaitContactCalibration.CloneActor(actorName,scene,out var a);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); var mixer=AnimationMixerPlayable.Create(graph,2);
                restClip=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<AnimationClip>(StoryAnimationLibraryBuilder.ChildNeutralIdlePath));
                var idle=AnimationClipPlayable.Create(graph,restClip);
                var walk=AnimationClipPlayable.Create(graph,clip); idle.SetApplyFootIK(false); walk.SetApplyFootIK(false);
                graph.Connect(idle,0,mixer,0); graph.Connect(walk,0,mixer,1); AnimationPlayableOutput.Create(graph,"Ankles",a).SetSourcePlayable(mixer);
                graph.Play(); mixer.SetInputWeight(0,1); graph.Evaluate(0);
                var feet=new[]{a.GetBoneTransform(HumanBodyBones.LeftFoot),a.GetBoneTransform(HumanBodyBones.RightFoot)};
                var toes=new[]{a.GetBoneTransform(HumanBodyBones.LeftToes),a.GetBoneTransform(HumanBodyBones.RightToes)};
                var forward=Vector3.ProjectOnPlane((toes[0].position-feet[0].position).normalized+(toes[1].position-feet[1].position).normalized,Vector3.up).normalized;
                var facing=Quaternion.LookRotation(forward,Vector3.up); var frames=new Quaternion[2]; var indices=new int[2][]; var curves=new Dictionary<int,AnimationCurve>();
                for(int s=0;s<2;s++)
                {
                    var dir=Vector3.ProjectOnPlane(toes[s].position-feet[s].position,Vector3.up).normalized;
                    frames[s]=Quaternion.Inverse(feet[s].rotation)*Quaternion.LookRotation(dir,Vector3.up);
                    string prefix=s==0?"Left ":"Right "; indices[s]=new[]{"Lower Leg Twist In-Out","Foot Up-Down","Foot Twist In-Out"}.Select(n=>Array.IndexOf(HumanTrait.MuscleName,prefix+n)).ToArray();
                    foreach(int i in indices[s])curves.Add(i,new AnimationCurve());
                }
                handler=new HumanPoseHandler(a.avatar,a.transform); mixer.SetInputWeight(0,0); mixer.SetInputWeight(1,1);
                var pose=new HumanPose(); float worst=0;
                for(int i=0;i<=80;i++)
                {
                    float t=clip.length*i/80; walk.SetTime(t); graph.Evaluate(0); handler.GetHumanPose(ref pose);
                    YanYanaGaitContactCalibration.ToRootLocal(ref pose,a);
                    for(int s=0;s<2;s++)
                    {
                        var sole=feet[s].rotation*frames[s]; var f=sole*Vector3.forward;
                        float pitch=Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(f.y,-1,1))*Mathf.Rad2Deg,-12,26);
                        var target=facing*Quaternion.Euler(pitch,s==0?-5:5,0)*Quaternion.Inverse(frames[s]);
                        object[] args={handler,pose,feet[s],indices[s],target}; Solve.Invoke(null,args); pose=(HumanPose)args[1];
                        worst=Mathf.Max(worst,Quaternion.Angle(feet[s].rotation,target));
                    }
                    foreach(var pair in curves)pair.Value.AddKey(t,pose.muscles[pair.Key]);
                }
                // Humanoid joint limits can leave a few degrees of residual roll on custom rigs.
                // Keep that visible in the report and reject any larger alignment error.
                if(worst>5)throw new InvalidOperationException(actorName+" ankle solution error "+worst);
                foreach(var pair in curves){Smooth(pair.Value);AnimationUtility.SetEditorCurve(clip,Binding(HumanTrait.MuscleName[pair.Key]),pair.Value);}
                File.WriteAllText(YanYanaGaitReview.ReviewRoot+"/ankles-"+actorName+".txt","Maximum target error degrees="+worst);
            }
            finally {handler?.Dispose();graph.Destroy();if(restClip)UnityEngine.Object.DestroyImmediate(restClip);EditorSceneManager.ClosePreviewScene(scene);}
        }

        static void GroundSoles(AnimationClip clip,string actorName)
        {
            var scene=EditorSceneManager.NewPreviewScene();var graph=PlayableGraph.Create("Sample actual soles");
            try
            {
                var actor=YanYanaGaitContactCalibration.CloneActor(actorName,scene,out var a);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var motion=AnimationClipPlayable.Create(graph,clip);motion.SetApplyFootIK(false);AnimationPlayableOutput.Create(graph,"Soles",a).SetSourcePlayable(motion);graph.Play();
                var original=AnimationUtility.GetEditorCurve(clip,Binding("RootT.y"));var curve=new AnimationCurve();
                for(int i=0;i<=80;i++)
                {
                    float t=clip.length*i/80;motion.SetTime(t);graph.Evaluate(0);
                    float floor=actor.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor.transform)).SelectMany(s=>YanYanaGaitReview.VisibleSurface(s)).Min(p=>p.y);
                    curve.AddKey(t,original.Evaluate(t)+(.003f-floor)/(a.humanScale*a.transform.lossyScale.y));
                }
                Smooth(curve);AnimationUtility.SetEditorCurve(clip,Binding("RootT.y"),curve);
            }
            finally{graph.Destroy();EditorSceneManager.ClosePreviewScene(scene);}
        }
        static void Smooth(AnimationCurve curve)
        {for(int i=0;i<curve.length;i++){AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.ClampedAuto);AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.ClampedAuto);}}
    }
}
