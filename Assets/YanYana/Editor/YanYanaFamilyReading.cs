using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using Unity.VisualScripting;
using Deprem.Story;
using Deprem.Minigames;
using Object=UnityEngine.Object;

namespace YanYana.Editor
{
    internal static class YanYanaFamilyReading
    {
        internal const string RigName="Salonda iki okur";
        internal const string Routine="Kitaplıktan kanepeye";
        const string Layer="Salonda okuma";
        const string Step="SalonHareketi";
        const string Dir=YanYanaApartmentArt.Root+"/Animation/";
        const string MotionRoot=YanYanaGaitReview.MotionRoot;
        internal const float Walk=2.02f, Sit=5.42f, Read=6.72f, End=10.4f;
        static readonly Vector3 Shelf=new Vector3(3.04f,0,2.49f);
        static readonly Vector3 SeatApproach=new Vector3(2.46f,0,.32f);
        static readonly Vector3 FatherSeat=new Vector3(.38f,.245f,1.27f);
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);

        public static void ApplyAndSave()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying || scene.path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException(scene.path);
            var flow=scene.GetRootGameObjects().Single(r=>r.name.StartsWith("01 Akış"));
            YanYanaApartmentArt.Dress(flow);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(scene.path);
            AssetDatabase.SaveAssets();
        }

        static Transform Child(Transform parent,string name)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);return t;
        }
        static AnimationClip LibraryClip(string take)
        {
            return AssetDatabase.LoadAllAssetsAtPath("Assets/Story/Animations/ThirdParty/Quaternius/UAL1_Standard.fbx")
                .OfType<AnimationClip>().Single(c=>c.name=="Armature|"+take);
        }
        static AnimationClip ReadClip(string name,bool plan)
        {
            var original=LibraryClip("Sitting_Idle_Loop");string path=Dir+name+".anim";
            var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if(!clip){clip=Object.Instantiate(original);AssetDatabase.CreateAsset(clip,path);}
            else EditorUtility.CopySerialized(original,clip);
            clip.name=name;
            void Muscle(string key,float middle,float variation)
            {
                float length=original.length;
                var curve=new AnimationCurve(new Keyframe(0,middle,0,0),new Keyframe(length*.5f,middle+variation,0,0),new Keyframe(length,middle,0,0));
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("",typeof(Animator),key),curve);
            }
            Muscle("Spine Front-Back",plan?-.24f:-.06f,.024f);
            Muscle("Chest Front-Back",plan?-.22f:-.11f,.022f);
            Muscle("Neck Nod Down-Up",plan?-.34f:-.25f,.024f);
            Muscle("Head Nod Down-Up",plan?-.38f:-.31f,.027f);
            Muscle("Head Turn Left-Right",plan?-.05f:-.035f,.062f);
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.loopTime=true;AnimationUtility.SetAnimationClipSettings(clip,settings);EditorUtility.SetDirty(clip);
            return clip;
        }
        static AnimatorController SeatingController()
        {
            string path=Dir+"Salonda okuma.controller";
            var ctrl=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if(!ctrl)
            {
                if(!AssetDatabase.CopyAsset(MotionRoot+"/AdventureMotion.controller",path))throw new IOException(path);
                ctrl=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            }
            if(!ctrl.parameters.Any(p=>p.name==Step))ctrl.AddParameter(Step,AnimatorControllerParameterType.Int);
            if(!ctrl.layers.Any(l=>l.name==Layer))ctrl.AddLayer(Layer);
            var layers=ctrl.layers;var layer=layers.Single(l=>l.name==Layer);layer.defaultWeight=0;ctrl.layers=layers;
            var machine=layer.stateMachine;
            var states=new[]{
                ("Serbest",(Motion)null,1f),("Raftan kitabı al",(Motion)LibraryClip("PickUp_Table"),.86f),
                ("Kitapla yürü",(Motion)AssetDatabase.LoadAssetAtPath<AnimationClip>(MotionRoot+"/Adult_Walk.anim"),1.07f),
                ("Kanepeye dön",(Motion)AssetDatabase.LoadAssetAtPath<AnimationClip>(MotionRoot+"/Adult_RelaxedIdle.anim"),1f),
                ("Mindere otur",(Motion)LibraryClip("Sitting_Enter"),1f),
                ("Masada rotayı izle",(Motion)ReadClip("Emre masada kroki okur",true),.53f),
                ("Kanepede kitabı oku",(Motion)ReadClip("Derya kanepede okur",false),.53f)};
            for(int i=0;i<states.Length;i++)
            {
                var item=states[i];var state=machine.states.Select(s=>s.state).FirstOrDefault(s=>s.name==item.Item1);
                if(!state)
                {
                    state=machine.AddState(item.Item1);state.writeDefaultValues=false;
                    var edge=machine.AddAnyStateTransition(state);edge.hasExitTime=false;edge.hasFixedDuration=true;edge.duration=i==2?.16f:.13f;edge.canTransitionToSelf=false;
                    edge.AddCondition(AnimatorConditionMode.Equals,i,Step);
                }
                state.motion=item.Item2;state.speed=item.Item3;if(i==0)machine.defaultState=state;
            }
            EditorUtility.SetDirty(ctrl);return ctrl;
        }
        static Animator BindController(GameObject actor,AnimatorController controller,string originalPath)
        {
            var animator=YanYanaGaitReview.AnimatorFor(actor);
            var original=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(originalPath);
            string path=Dir+actor.name+" okuma.overrideController";
            var variant=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if(!variant){variant=new AnimatorOverrideController(controller);AssetDatabase.CreateAsset(variant,path);}
            if(variant.runtimeAnimatorController!=controller)variant.runtimeAnimatorController=controller;
            var overrides=new List<KeyValuePair<AnimationClip,AnimationClip>>();original.GetOverrides(overrides);variant.ApplyOverrides(overrides);
            animator.runtimeAnimatorController=variant;EditorUtility.SetDirty(variant);EditorUtility.SetDirty(animator);PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            return animator;
        }

        static void Track(AnimationClip clip,string path,string property,(float time,float value)[] keys)
        {
            var curve=new AnimationCurve(keys.Select(k=>new Keyframe(k.time,k.value)).ToArray());
            for(int i=0;i<keys.Length;i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.ClampedAuto);
                AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.ClampedAuto);
            }
            AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,typeof(Transform),property),curve);
        }
        static void Triple(AnimationClip clip,string path,string property,params (float t,Vector3 value)[] key)
        {
            for(int a=0;a<3;a++){int axis=a;Track(clip,path,property+"."+"xyz"[a],key.Select(k=>(k.t,k.value[axis])).ToArray());}
        }
        static PlayableDirector Blocking(Transform rig,Transform path,Transform book,Transform left,Transform right,Transform reach)
        {
            var anim=rig.gameObject.AddComponent<Animator>();anim.applyRootMotion=false;anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            const string file=Dir+"Derya kitabı alıp oturur.anim";var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(file);
            if(!clip){clip=new AnimationClip();AssetDatabase.CreateAsset(clip,file);}
            clip.frameRate=30;string body=path.name;string b=body+"/"+book.name;
            Triple(clip,body,"m_LocalPosition",(0,Shelf),(1.96f,Shelf),(2.37f,V(2.94f,0,2.31f)),(3.14f,V(2.67f,0,1.78f)),(4.02f,V(2.52f,0,1.11f)),(4.88f,V(2.44f,0,.45f)),(5.18f,SeatApproach),(Sit,V(2.52f,0,.32f)),(5.78f,V(2.55f,.045f,.32f)),(6.12f,V(2.61f,.141f,.32f)),(6.54f,V(2.686f,.242f,.32f)),(6.78f,V(2.70f,.247f,.32f)),(End,V(2.70f,.247f,.32f)));
            Track(clip,body,"localEulerAnglesRaw.y",new[]{(0f,0f),(1.42f,0f),(1.83f,-63f),(2.32f,-151f),(3.20f,-162f),(4.46f,-174f),(4.90f,-164f),(5.26f,-104f),(5.48f,-90f),(End,-90f)});
            Triple(clip,b,"m_LocalPosition",(0,V(.135f,1.012f,.424f)),(.82f,V(.135f,1.012f,.424f)),(1.13f,V(.13f,.994f,.345f)),(1.53f,V(.055f,.83f,.319f)),(1.9f,V(.002f,.746f,.33f)),(4.90f,V(.002f,.746f,.33f)),(Sit,V(.002f,.740f,.33f)),(6.05f,V(0,.662f,.36f)),(6.40f,V(0,.601f,.363f)),(6.88f,V(0,.603f,.318f)),(7.65f,V(0,.619f,.268f)),(End,V(0,.619f,.268f)));
            Triple(clip,b,"localEulerAnglesRaw",(0,V(-90,180,0)),(.82f,V(-90,180,0)),(1.34f,V(-60,138,0)),(1.84f,V(-7,90,0)),(5.38f,V(-7,90,0)),(6.40f,V(-9,85,0)),(6.88f,V(-29,58,0)),(7.66f,V(-36,0,0)),(End,V(-36,0,0)));
            foreach(var half in new[]{left,right})
            {
                float sign=half==left?-1:1;
                Track(clip,b+"/"+half.name,"localEulerAnglesRaw.z",new[]{(0f,sign*85f),(6.57f,sign*85f),(7.02f,sign*64f),(7.52f,sign*17f),(7.86f,sign*9f),(End,sign*9f)});
            }
            // Hold the ends of the closed cover while travelling, then support the open pages.
            Track(clip,b+"/"+left.name+"/Sol elin tuttuğu kenar","m_LocalPosition.z",
                new[]{(0f,-.052f),(.90f,-.052f),(1.82f,-.124f),(6.54f,-.124f),(7.56f,-.052f),(End,-.052f)});
            Track(clip,b+"/"+right.name+"/Sağ elin tuttuğu kenar","m_LocalPosition.z",
                new[]{(0f,.006f),(.90f,.006f),(1.82f,.127f),(6.54f,.127f),(7.56f,.006f),(End,.006f)});
            Track(clip,"Kayar ayaklık","m_LocalPosition.x",new[]{(0f,.49f),(5.44f,.49f),(6.16f,.16f),(6.69f,0f),(End,0f)});
            Track(clip,reach.name,"m_LocalPosition.x",new[]{(0f,0f),(.16f,.1f),(.78f,1f),(End,1f)});
            AnimationUtility.SetAnimationClipSettings(clip,new AnimationClipSettings{startTime=0,stopTime=End,loopTime=false});
            EditorUtility.SetDirty(clip);
            string timelinePath=Dir+"Kitaplıktan kanepeye.playable";var time=AssetDatabase.LoadAssetAtPath<TimelineAsset>(timelinePath);
            if(!time){time=ScriptableObject.CreateInstance<TimelineAsset>();AssetDatabase.CreateAsset(time,timelinePath);}
            var track=time.GetOutputTracks().OfType<AnimationTrack>().FirstOrDefault()??time.CreateTrack<AnimationTrack>(null,"Kitap, eller ve oturma yeri");
            var segment=track.GetClips().FirstOrDefault()??track.CreateClip(clip);((AnimationPlayableAsset)segment.asset).clip=clip;
            segment.start=0;segment.duration=End;segment.displayName="Raftan al, taşı, otur ve aç";
            var director=rig.gameObject.AddComponent<PlayableDirector>();director.playOnAwake=false;director.extrapolationMode=DirectorWrapMode.Hold;director.playableAsset=time;
            director.SetGenericBinding(track,anim);EditorUtility.SetDirty(time);EditorUtility.SetDirty(director);
            return director;
        }

        internal static void Author(GameObject flow)
        {
            var roots=flow.scene.GetRootGameObjects();
            var world=roots.Single(r=>r.name.StartsWith("02 Dünya")).transform;
            var people=roots.Single(r=>r.name.StartsWith("03 Karakterler")).transform;
            var emre=people.Find("Emre").gameObject;var derya=people.Find("Derya").gameObject;
            var old=emre.GetComponents<ScriptMachine>().FirstOrDefault(m=>m.graph?.title=="Emre buluşma planını inceler");
            if(old)Object.DestroyImmediate(old);
            var oldMap=emre.transform.Find("Emre’nin buluşma planı");if(oldMap)Object.DestroyImmediate(oldMap.gameObject);
            var oldRig=world.Find(RigName);if(oldRig)Object.DestroyImmediate(oldRig.gameObject);
            var rig=Child(world,RigName);
            var support=new YanYanaSalonLayout.Furniture("OkumaAyakliklari.fbx");
            support.Place(rig,"Sandalyenin ahşap ayak basamağı","ChairStep",V(.38f,.245f,1.248f),V(.51f,.158f,.30f));
            var sliding=Child(rig,"Kayar ayaklık");
            support.Place(sliding,"Kanepeye ait döşemeli ayaklık","SofaStep",V(2.55f,.112f,.325f),V(.67f,.203f,.38f),90);
            var obstacle=sliding.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();obstacle.shape=UnityEngine.AI.NavMeshObstacleShape.Box;
            obstacle.center=V(2.55f,.112f,.325f);obstacle.size=V(.35f,.205f,.65f);obstacle.carving=true;
            sliding.localPosition=Vector3.right*.49f;
            var guide=Child(rig,"Derya yolu");guide.localPosition=Shelf;
            var weight=Child(rig,"Kavrama");
            var book=Child(guide,"Adanın Ağaçları");book.localPosition=V(.135f,1.012f,.424f);book.localEulerAngles=V(-90,180,0);
            YanYanaReadingBook.Bind(book,out var left,out var right);left.localRotation=Quaternion.Euler(0,0,-85);right.localRotation=Quaternion.Euler(0,0,85);
            var leftGrip=Child(left,"Sol elin tuttuğu kenar");leftGrip.localPosition=V(-.119f,-.018f,-.052f);
            var rightGrip=Child(right,"Sağ elin tuttuğu kenar");rightGrip.localPosition=V(.134f,-.018f,.006f);
            var director=Blocking(rig,guide,book,left,right,weight);
            var controller=SeatingController();
            var dad=BindController(emre,controller,MotionRoot+"/WalkVariants/Emre.overrideController");
            var mum=BindController(derya,controller,MotionRoot+"/AdultMotion.overrideController");
            emre.transform.SetPositionAndRotation(FatherSeat,Quaternion.Euler(0,180,0));PrefabUtility.RecordPrefabInstancePropertyModifications(emre.transform);
            derya.transform.SetPositionAndRotation(Shelf,Quaternion.identity);PrefabUtility.RecordPrefabInstancePropertyModifications(derya.transform);
            var hit=emre.GetComponent<CapsuleCollider>();hit.center=V(0,1.07f,-.06f);hit.height=.73f;hit.radius=.21f;hit.isTrigger=true;hit.enabled=false;
            var startScreen=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).First(t=>t.name=="Yan Yana · başlangıç").gameObject;
            var table=world.Find("Ailecek denenen resimli mahalle planı");
            var g=new YanYanaGraphAuthor(rig.gameObject,Routine);
            g.Initial("Salon durumu",0);g.Initial("Beklemede",false);g.Initial("Kitap raftan alındı",false);g.Initial("Emre oturuyordu",false);
            var run=g.Var("Salon durumu");var phase=g.Binary<Equal>(g.Var("Phase",flow),0);var paused=g.Var("Paused",flow);
            var exploring=g.Binary<And>(g.Binary<Equal>(g.Var("Workspace",flow),""),g.Binary<Equal>(g.Var("IntroDone",flow),1));
            var title=g.Get(typeof(GameObject),"activeInHierarchy",startScreen);
            var home=g.Binary<And>(phase,g.Negate(title));
            var available=g.Binary<And>(home,g.Binary<And>(g.Binary<Equal>(g.Var("IntroDone",flow),1),g.Negate(g.Var("AdultWorking",flow))));
            var time=g.Call(typeof(Convert),"ToSingle",null,new[]{typeof(double)},g.Get(typeof(PlayableDirector),"time",director)).result;
            var mover=derya.GetComponent<StoryPlayerMovement>();
            ValueOutput IsRun(int n)=>g.Binary<Equal>(run,n);
            ControlOutput Method(ControlOutput p,object target,Type type,string name,Type[] args,params object[] values)=>g.Do(p,type,name,target,args,values);
            ControlOutput Body(ControlOutput p,Animator a,object state,object blend){
                p=Method(p,a,typeof(Animator),"SetInteger",new[]{typeof(string),typeof(int)},Step,state);
                return Method(p,a,typeof(Animator),"SetLayerWeight",new[]{typeof(int),typeof(float)},controller.layers.Length-1,blend);
            }
            ControlOutput Director(ControlOutput p,string name)=>Method(p,director,typeof(PlayableDirector),name,Type.EmptyTypes);
            var frame=g.Add(new Unity.VisualScripting.Update());
            var allowed=g.Branch(frame.trigger,available);
            var stop=g.Branch(allowed.ifFalse,g.Binary<Greater>(run,0)).ifTrue;
            stop=Director(stop,"Pause");stop=Body(stop,mum,0,0f);
            var wasSeated=g.Binary<GreaterOrEqual>(time,Sit);
            var release=g.Choose(phase,g.Choose(wasSeated,SeatApproach,g.Get(typeof(Transform),"position",derya.transform)),world.Find("HomeRoom/Anchor_Derya").position);
            stop=Method(stop,mover,typeof(StoryPlayerMovement),"ReleaseAuthoredPose",new[]{typeof(Vector3)},release);
            stop=g.Active(stop,sliding.gameObject,false);stop=g.Active(stop,book.gameObject,false);stop=g.SetVar(stop,"Beklemede",false);g.SetVar(stop,"Salon durumu",-1);
            var freeze=g.Branch(allowed.ifTrue,paused);
            var pauseNow=g.Branch(freeze.ifTrue,g.Binary<And>(IsRun(1),g.Negate(g.Var("Beklemede")))).ifTrue;
            g.SetVar(Director(pauseNow,"Pause"),"Beklemede",true);
            var unpause=g.Branch(freeze.ifFalse,g.Var("Beklemede"));
            var resumed=Director(unpause.ifTrue,"Resume");g.SetVar(resumed,"Beklemede",false);
            var active=unpause.ifFalse;
            var returning=g.Branch(active,IsRun(-1));
            var goBack=g.Choose(g.Var("Kitap raftan alındı"),SeatApproach,Shelf);
            var nav=Method(returning.ifTrue,mover,typeof(StoryPlayerMovement),"SetStoryInputLocked",new[]{typeof(bool)},false);
            nav=Method(nav,mover,typeof(StoryPlayerMovement),"TrySetDestination",new[]{typeof(Vector3)},goBack);
            g.SetVar(nav,"Salon durumu",2);
            var arrivals=g.Branch(returning.ifFalse,IsRun(2));
            var dist=g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},g.Get(typeof(Transform),"position",derya.transform),goBack).result;
            var arrived=g.Branch(arrivals.ifTrue,g.Binary<Less>(dist,.30f)).ifTrue;g.SetVar(arrived,"Salon durumu",0);
            var start=g.Branch(arrivals.ifFalse,IsRun(0));
            var from=g.Choose(g.Var("Kitap raftan alındı"),(double)Sit,0d);
            var begin=g.Set(start.ifTrue,typeof(PlayableDirector),"time",director,from);begin=Director(begin,"Play");begin=Director(begin,"Evaluate");
            begin=g.Active(begin,sliding.gameObject,true);begin=g.Active(begin,book.gameObject,true);g.SetVar(begin,"Salon durumu",1);
            object stage=g.Choose(g.Binary<Less>(time,Walk),1,g.Choose(g.Binary<Less>(time,4.99f),2,g.Choose(g.Binary<Less>(time,Sit),3,g.Choose(g.Binary<Less>(time,Read),4,6))));
            var animate=Body(start.ifFalse,mum,stage,1f);
            g.SetVar(g.Branch(animate,g.Binary<Greater>(time,1.48f)).ifTrue,"Kitap raftan alındı",true);

            var father=g.Add(new Unity.VisualScripting.Update());
            var fatherPhase=g.Branch(father.trigger,phase);
            var f=Body(fatherPhase.ifTrue,dad,5,1f);
            f=g.SetVar(f,"Emre oturuyordu",true);
            g.Set(f,typeof(Collider),"enabled",hit,g.Binary<And>(exploring,g.Negate(title)));
            var leave=g.Branch(fatherPhase.ifFalse,g.Var("Emre oturuyordu")).ifTrue;
            leave=Body(leave,dad,0,0f);leave=g.Set(leave,typeof(Collider),"enabled",hit,false);
            leave=Method(leave,emre.transform,typeof(Transform),"SetPositionAndRotation",new[]{typeof(Vector3),typeof(Quaternion)},V(.73f,0,1.96f),Quaternion.Euler(0,196,0));g.SetVar(leave,"Emre oturuyordu",false);

            var late=g.Add(new Unity.VisualScripting.LateUpdate());
            var follow=g.Branch(late.trigger,g.Binary<And>(available,IsRun(1))).ifTrue;
            follow=Method(follow,mover,typeof(StoryPlayerMovement),"SetAuthoredPose",new[]{typeof(Vector3),typeof(Quaternion)},g.Get(typeof(Transform),"position",guide),g.Get(typeof(Transform),"rotation",guide));
            var influence=g.Get(typeof(Vector3),"x",g.Get(typeof(Transform),"localPosition",weight));
            follow=Hand(g,follow,mum,derya.transform,false,g.Get(typeof(Transform),"position",leftGrip),influence);
            Hand(g,follow,mum,derya.transform,true,g.Get(typeof(Transform),"position",rightGrip),influence);

            var finger=g.Add(new Unity.VisualScripting.LateUpdate());
            var point=g.Branch(finger.trigger,phase).ifTrue;
            var t=g.Call(typeof(Mathf),"PingPong",null,new[]{typeof(float),typeof(float)},g.Binary<ScalarMultiply>(g.Get(typeof(Time),"time"),.30f),1f).result;
            var where=g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},V(.140f,.037f,.718f),V(.272f,.037f,.716f),t).result;
            var rightAt=g.Call(typeof(Transform),"TransformPoint",table,new[]{typeof(Vector3)},where).result;
            var leftAt=g.Call(typeof(Transform),"TransformPoint",table,new[]{typeof(Vector3)},V(.441f,.034f,.732f)).result;
            point=PaperHand(g,point,dad,emre.transform,false,leftAt);
            PaperHand(g,point,dad,emre.transform,true,rightAt);
            g.Dirty();
        }
        // The approved character has rigid palms. Align the hand axes measured on its bind mesh to the paper.
        static ControlOutput PaperHand(YanYanaGraphAuthor g,ControlOutput p,Animator animator,Transform actor,bool right,object at)
        {
            var along=right?V(-.5356f,.8439f,.0324f):V(.5192f,.8542f,-.0273f);
            var back=right?V(.7981f,.4933f,.346f):V(-.769f,.4808f,.4213f);
            var direction=right?V(.12f,-.30f,-1):V(-.18f,-.13f,-1);
            var rotation=Quaternion.LookRotation(direction,Vector3.up)*Quaternion.Inverse(Quaternion.LookRotation(along,back));
            var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
            p=Hand(g,p,animator,actor,right,at,1f,V(right?.68f:-.85f,.85f,-.10f));
            return g.Set(p,typeof(Transform),"rotation",hand,rotation);
        }
        static ControlOutput Hand(YanYanaGraphAuthor g,ControlOutput p,Animator a,Transform actor,bool right,object target,object weight,Vector3? elbow=null)
        {
            var upper=a.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);
            var lower=a.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);
            var hand=a.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
            var dest=g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},g.Get(typeof(Transform),"position",hand),target,weight).result;
            var hint=g.Call(typeof(Transform),"TransformDirection",actor,new[]{typeof(Vector3)},elbow??V(right?.7f:-.7f,-1,-.16f)).result;
            return g.Do(p,typeof(FirefighterExtinguishManager),"SolveArm",null,new[]{typeof(Transform),typeof(Transform),typeof(Transform),typeof(Vector3),typeof(Vector3)},upper,lower,hand,dest,hint);
        }
    }
}

