// Editor-only production-input walkthrough. No game outcome flags or actor warps.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.VisualScripting;
using UnityEngine.AI;
using UnityEngine.UI;
using Unity.Cinemachine;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        static RenderTexture safetyTarget;
        static int safetyMotionSamples,safetyMotionFrame;
        static float safetyMotionGrip,safetyMotionPenetration;
        static string safetyMotionObstacle;
        static string safetyMotionWorst;
        static BoxCollider safetyMotionBox;
        static Collider[] safetyMotionObstacles;
        static Animator safetyMotionActor;
        static YanYanaIntroArmPoseAuthoring.Settings safetyMotionHands;
        const string SafetyBackupKey="YanYana.HomeSafetyReview.Preferences";
        [Serializable] sealed class SafetyPreference { public string key,value; public int kind; }
        [Serializable] sealed class SafetyPreferences { public SafetyPreference[] entries; }
        static void RestoreSafetyPreferences(string json)
        {
            foreach(var key in QuakePreferenceKeys())PlayerPrefs.DeleteKey(key);
            foreach(var p in JsonUtility.FromJson<SafetyPreferences>(json).entries)
                if(p.kind==0)PlayerPrefs.SetString(p.key,p.value);
                else if(p.kind==1)PlayerPrefs.SetFloat(p.key,float.Parse(p.value,System.Globalization.CultureInfo.InvariantCulture));
                else PlayerPrefs.SetInt(p.key,int.Parse(p.value,System.Globalization.CultureInfo.InvariantCulture));
            PlayerPrefs.Save();
        }
        [InitializeOnLoadMethod] static void RegisterSafetyPreferenceRestore()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state!=PlayModeStateChange.EnteredEditMode)return;
                var json=SessionState.GetString(SafetyBackupKey,"");if(json.Length==0)return;
                RestoreSafetyPreferences(json);SessionState.SetString(SafetyBackupKey,"");
                File.AppendAllText(YanYanaHomeSafetyReview.Evidence+"/preferences.txt","RESTORED original game preferences after Play teardown.\n");
            };
        }
        [MenuItem("Tools/Yan Yana/QA/Backup Home Safety Preferences")]
        static void BackupSafetyPreferences()
        {
            if(SessionState.GetString(SafetyBackupKey,"").Length==0)
            {
                var snapshot=new SafetyPreferences{entries=QuakePreferenceKeys().Select(key=>
                {
                    string value=PlayerPrefs.GetString(key,"__NOT_STRING__");
                    return new SafetyPreference{key=key,kind=value!="__NOT_STRING__"?0:key.EndsWith("playSeconds")?1:2,
                        value=value!="__NOT_STRING__"?value:key.EndsWith("playSeconds")?PlayerPrefs.GetFloat(key).ToString("R",System.Globalization.CultureInfo.InvariantCulture):PlayerPrefs.GetInt(key).ToString()};
                }).ToArray()};
                SessionState.SetString(SafetyBackupKey,JsonUtility.ToJson(snapshot));
                Directory.CreateDirectory(YanYanaHomeSafetyReview.Evidence);File.WriteAllText(YanYanaHomeSafetyReview.Evidence+"/preferences-before.json",JsonUtility.ToJson(snapshot));
            }
        }
        [MenuItem("Tools/Yan Yana/QA/Home Safety Fixture Review")]
        static void ReviewSafetyFixture()
        {
            if(!EditorApplication.isPlaying||physicalCheckRunning)throw new InvalidOperationException("Enter Play with no other review running.");
            BackupSafetyPreferences();
            // This checkpoint was captured after playing the opening, before any safety action.
            // The test then earns every safety outcome through the production input handlers.
            RestoreSafetyPreferences(File.ReadAllText(YanYanaHomeSafetyReview.Evidence+"/intro-checkpoint.json"));
            StartPhysicalCheck(SafetyFixtureSequence(),"home-safety-gameplay");
        }
        static IEnumerable<object> SafetyFixtureSequence()
        {
            var old=Flow;UnityEngine.SceneManagement.SceneManager.LoadScene(YanYanaHomeSafetyReview.ScenePath);yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=old&&Variables.Object(Flow).IsDefined("NavigationReady")&&(bool)Variables.Object(Flow).Get("NavigationReady"),"Load the captured opening checkpoint"))yield return f;
            foreach(var f in HomeSafetySequence(false))yield return f;
        }
        static void SafetyCheck(bool condition,string message)
        { File.AppendAllText(physicalCheckReport,(condition?"PASS ":"FAIL ")+message+"\n");if(!condition)throw new InvalidOperationException(message); }
        static GameObject SafetyActor(string name)=>UnityEngine.Object.FindObjectsByType<Animator>(FindObjectsSortMode.None).Select(a=>a.GetComponentInParent<NavMeshAgent>()).Where(a=>a&&a.name==name).First().gameObject;
        static void StartSafetyMotionObservation(GameObject box)
        {
            safetyMotionSamples=0;safetyMotionFrame=-1;safetyMotionGrip=safetyMotionPenetration=0;safetyMotionObstacle="none";safetyMotionWorst="none";
            safetyMotionBox=box.GetComponent<BoxCollider>();safetyMotionActor=SafetyActor("Ada").GetComponentInChildren<Animator>();safetyMotionHands=YanYanaIntroArmPoseAuthoring.Read();
            safetyMotionObstacles=UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c=>c!=safetyMotionBox&&!c.isTrigger&&!c.GetComponentInParent<NavMeshAgent>()).ToArray();
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=ObserveSafetyCamera;UnityEngine.Rendering.RenderPipelineManager.endCameraRendering+=ObserveSafetyCamera;
        }
        static void ObserveSafetyCamera(UnityEngine.Rendering.ScriptableRenderContext context,Camera camera)
        {if(camera==Camera.main)ObserveSafetyMotion();}
        static void ObserveSafetyMotion()
        {
            if(!EditorApplication.isPlaying||!physicalCheckRunning||!safetyMotionBox){UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=ObserveSafetyCamera;return;}
            if(safetyMotionFrame==Time.frameCount)return;safetyMotionFrame=Time.frameCount;
            var state=Variables.Object(Flow);if((bool)state.Get("Paused")||!(bool)state.Get("SafetyPose")||(string)state.Get("Workspace")!="homesafetybox")return;
            safetyMotionSamples++;
            foreach(bool right in new[]{false,true})
            {
                var grip=safetyMotionHands.hands.hands.Single(h=>h.right==right).poses.Single(p=>p.name.EndsWith("_Loop"));
                var actual=safetyMotionActor.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand).TransformPoint(grip.center);
                var expected=safetyMotionBox.transform.TransformPoint(new Vector3(right?.14f:-.14f,.13f,-.14f));
                float error=Vector3.Distance(actual,expected);if(error>safetyMotionGrip){safetyMotionGrip=error;safetyMotionWorst="frame="+Time.frameCount+" stage="+state.Get("SafetyStage")+" lift="+state.Get("SafetyLift")+" right="+right+" actual="+actual.ToString("F3")+" expected="+expected.ToString("F3")+" actor="+safetyMotionActor.transform.position.ToString("F3")+" box="+safetyMotionBox.transform.position.ToString("F3");}
            }
            foreach(var obstacle in safetyMotionObstacles)
                if(obstacle&&obstacle.enabled&&obstacle.gameObject.activeInHierarchy&&safetyMotionBox.bounds.Intersects(obstacle.bounds)&&Physics.ComputePenetration(safetyMotionBox,safetyMotionBox.transform.position,safetyMotionBox.transform.rotation,obstacle,obstacle.transform.position,obstacle.transform.rotation,out var direction,out float depth)&&depth>safetyMotionPenetration)
                {safetyMotionPenetration=depth;safetyMotionObstacle=obstacle.name;}
        }
        static void SafetyFrame(string name)
        {
            YanYanaHomeSafetyReview.Render(name);File.AppendAllText(physicalCheckReport,"FRAME "+name+"\n");
            var workspace=(string)Variables.Object(Flow).Get("Workspace");
            if(workspace=="homesafetyshelf"||workspace=="homesafetywardrobe")
            {
                bool shelf=workspace=="homesafetyshelf";var control=Find(shelf?"Safety_shelf_fastener":"Safety_wardrobe_fastener");
                var animator=SafetyActor("Derya").GetComponentInChildren<Animator>();float sign=shelf?1:-1;
                foreach(bool right in new[]{true,false})
                {
                    var anchor=Find("Safety_"+(shelf?"shelf":"wardrobe")+"_hand_"+(right?"right":"left"));var target=anchor.transform.position;
                    var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
                    var upper=animator.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);
                    var palm=hand.TransformPoint((Vector3)Variables.Object(anchor).Get("PalmCenter"));
                    File.AppendAllText(physicalCheckReport,"CONTACT "+name+" Derya "+(right?"right":"left")+" palm="+Vector3.Distance(palm,target).ToString("F4")+"m wrist="+hand.position.ToString("F3")+" shoulder="+upper.position.ToString("F3")+" reach="+(Vector3.Distance(upper.position,lower.position)+Vector3.Distance(lower.position,hand.position)).ToString("F3")+"m target="+target.ToString("F3")+"\n");
                    SafetyCheck(Vector3.Distance(palm,target)<.025f,"Derya reaches the furniture surface with "+(right?"right":"left")+" palm");
                }
            }
            if(workspace=="homesafetybox")
            {
                var box=Find("Çıkış önündeki hafif oyuncak kutusu");var animator=SafetyActor("Ada").GetComponentInChildren<Animator>();
                foreach(bool right in new[]{true,false})
                {
                    var target=box.transform.TransformPoint(new Vector3(right?.14f:-.14f,.13f,-.14f));
                    var grip=YanYanaIntroArmPoseAuthoring.Read().hands.hands.Single(h=>h.right==right).poses.Single(p=>p.name.EndsWith("_Loop"));
                    float error=Vector3.Distance(target,animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand).TransformPoint(grip.center));
                    File.AppendAllText(physicalCheckReport,"CONTACT "+name+" "+(right?"right":"left")+" grip="+error.ToString("F4")+"m\n");
                    SafetyCheck(error<.025f,"Both-hand contact stays within 2.5 cm at "+name+" "+(right?"right":"left"));
                }
                var collider=box.GetComponent<BoxCollider>();
                foreach(var other in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c=>c!=collider&&c.enabled&&!c.isTrigger&&!c.GetComponentInParent<NavMeshAgent>()))
                    if(Physics.ComputePenetration(collider,box.transform.position,box.transform.rotation,other,other.transform.position,other.transform.rotation,out var direction,out float depth)&&depth>.006f)
                        SafetyCheck(false,"Box intersects "+other.name+" by "+depth.ToString("F4")+"m at "+name);
            }
        }
        static void SafetyHit(GameObject target)
        {
            var point=Camera.main.WorldToScreenPoint(target.GetComponent<Collider>()?.bounds.center??target.transform.position);
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
            var first=hits.FirstOrDefault().gameObject;
            SafetyCheck(point.z>0&&point.x>0&&point.x<Camera.main.pixelWidth&&point.y>0&&point.y<Camera.main.pixelHeight&&first&&
                (ExecuteEvents.GetEventHandler<IPointerDownHandler>(first)==target||ExecuteEvents.GetEventHandler<IPointerClickHandler>(first)==target),
                "Visible input reaches "+target.name+" at "+point+" first="+(first?first.name:"none"));
            if(target.name.EndsWith("_fastener"))
            {
                var ray=Camera.main.ScreenPointToRay(point);float maximum=Vector3.Distance(ray.origin,target.transform.position)-.045f;
                foreach(var skin in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None).Where(s=>s.enabled&&s.bounds.IntersectRay(ray,out float d)&&d<maximum))
                {
                    var mesh=new Mesh();var probe=new GameObject("Editor optical visibility probe"){hideFlags=HideFlags.HideAndDontSave};
                    bool blocked;try{skin.BakeMesh(mesh);probe.transform.SetPositionAndRotation(skin.transform.position,skin.transform.rotation);probe.transform.localScale=skin.transform.lossyScale;var collider=probe.AddComponent<MeshCollider>();collider.sharedMesh=mesh;blocked=collider.Raycast(ray,out var hit,maximum);}
                    finally{UnityEngine.Object.DestroyImmediate(probe);UnityEngine.Object.DestroyImmediate(mesh);}
                    SafetyCheck(!blocked,"Visible fastener is not hidden behind "+skin.transform.root.name+" / "+skin.name);
                }
            }
        }
        static void SafetyRequestHelp(GameObject furniture,GameObject help)
        {
            var point=Camera.main.WorldToScreenPoint(help.GetComponent<Collider>().bounds.center);
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
            var first=hits.FirstOrDefault().gameObject;var handler=first?ExecuteEvents.GetEventHandler<IPointerClickHandler>(first):null;
            SafetyCheck(point.z>0&&point.x>0&&point.x<Camera.main.pixelWidth&&point.y>0&&point.y<Camera.main.pixelHeight&&(handler==furniture||handler==help),"Visible furniture help reaches "+(handler?handler.name:"none"));
            var data=new PointerEventData(EventSystem.current){position=point,pressPosition=point,pointerId=-1,button=PointerEventData.InputButton.Left};
            ExecuteEvents.Execute(handler,data,ExecuteEvents.pointerClickHandler);
        }
        static IEnumerable<object> SafetyHold(GameObject target,float seconds)
        {
            SafetyHit(target);var point=Camera.main.WorldToScreenPoint(target.transform.position);
            var data=new PointerEventData(EventSystem.current){position=point,pressPosition=point,pointerId=-1,button=PointerEventData.InputButton.Left,pointerPress=target};
            ExecuteEvents.Execute(target,data,ExecuteEvents.pointerDownHandler);
            foreach(var f in FramesFor(seconds))yield return f;
            ExecuteEvents.Execute(target,data,ExecuteEvents.pointerUpHandler);
        }
        [MenuItem("Tools/Yan Yana/QA/Home Safety Gameplay Review")]
        public static void ReviewHomeSafety()
        {
            Directory.CreateDirectory("ClientExports/YanYana/Reports");
            StartPhysicalCheck(HomeSafetySequence(),"home-safety-gameplay");
        }
        [MenuItem("Tools/Yan Yana/QA/Home Safety Resume Review")]
        public static void ResumeHomeSafety()
        { Directory.CreateDirectory("ClientExports/YanYana/Reports");StartPhysicalCheck(HomeSafetySequence(false),"home-safety-gameplay"); }
        static IEnumerable<object> HomeSafetySequence(bool fresh=true)
        {
            var old=Flow;
            if(fresh){New();yield return null;foreach(var f in WaitPhysical(()=>Flow!=old&&ReadyIn(""),"Fresh home"))yield return f;}
            else { Find("Continue").GetComponent<Button>().onClick.Invoke();foreach(var f in FramesFor(1.5f))yield return f; }
            safetyTarget=new RenderTexture(540,960,24);safetyTarget.Create();Camera.main.targetTexture=safetyTarget;
            foreach(var canvas in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(c=>c.isRootCanvas&&c.renderMode==RenderMode.ScreenSpaceOverlay))
            {canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=Camera.main;canvas.planeDistance=.06f;}
            foreach(var f in EnterFamilyPreparation())yield return f;
            foreach(var f in WaitPhysical(()=>State("IntroDone")==1&&ReadyIn(""),"Normal opening finished"))yield return f;
            SafetyCheck(State("ShelfSecured")==0&&State("WardrobeSecured")==0&&State("ExitBoxMoved")==0,"All safety actions start incomplete");
            foreach(var test in new[]{("shelf","Hazırlanabilir raf","ShelfSecured",new Vector3(2.55f,0,2.65f)),("wardrobe","Hazırlanabilir dolap","WardrobeSecured",new Vector3(-2.80f,0,1.8f))})
            {
                SafetyActor("Ada").GetComponent<Deprem.Story.StoryPlayerMovement>().TrySetDestination(test.Item4);foreach(var f in WaitPhysical(()=>Vector3.Distance(SafetyActor("Ada").transform.position,test.Item4)<.4f,"Walk to furniture"))yield return f;
                foreach(var f in FramesFor(.6f))yield return f;
                SafetyFrame(test.Item1+"-before");var help=Find("Safety_"+test.Item1+"_help");SafetyRequestHelp(Find(test.Item2),help);
                foreach(var f in WaitPhysical(()=>ReadyIn("homesafety"+test.Item1),"Derya arrives at "+test.Item1,40))yield return f;
                foreach(var f in FramesFor(.5f))yield return f;
                SafetyFrame(test.Item1+"-working");var fastener=Find("Safety_"+test.Item1+"_fastener");
                Click(fastener);foreach(var f in FramesFor(.3f))yield return f;
                SafetyCheck(State(test.Item3)==0,"A tap cannot complete "+test.Item1);
                foreach(var f in SafetyHold(fastener,.55f))yield return f;
                SafetyCheck(State(test.Item3)==0,"A partial hold cannot complete "+test.Item1);
                SafetyFrame(test.Item1+"-partial");
                foreach(var f in SafetyHold(fastener,2f))yield return f;
                foreach(var f in WaitPhysical(()=>State(test.Item3)==1&&ReadyIn(""),"Furniture secured"))yield return f;
                SafetyCheck(Find(test.Item2).transform.Find("SafetyStrap").gameObject.activeInHierarchy,"Physical wall strap visible for "+test.Item1);
            }
            var box=Find("Çıkış önündeki hafif oyuncak kutusu");
            StartSafetyMotionObservation(box);
            SafetyActor("Ada").GetComponent<Deprem.Story.StoryPlayerMovement>().TrySetDestination(new Vector3(-2.8f,0,-1.15f));foreach(var f in WaitPhysical(()=>Vector3.Distance(SafetyActor("Ada").transform.position,new Vector3(-2.8f,0,-1.15f))<.35f,"Reach box view"))yield return f;
            foreach(var f in FramesFor(.5f))yield return f;SafetyFrame("box-before");SafetyHit(box);Click(box);
            foreach(var f in WaitPhysical(()=>ReadyIn("homesafetybox"),"Approach light box"))yield return f;
            foreach(var f in FramesFor(.6f))yield return f;SafetyFrame("box-lift-start");SafetyHit(box);
            foreach(var f in ScreenDrag(box,new Vector2(200,-100)))yield return f;
            SafetyCheck(State("ExitBoxMoved")==0&&Vector3.Distance(box.transform.position,YanYanaHomeSafetyGameplay.BoxStart)<.03f,"Wrong-direction drag neither floats the box nor opens the exit");
            foreach(var f in ScreenDrag(box,new Vector2(0,75)))yield return f;
            SafetyCheck(State("ExitBoxMoved")==0,"Partial lift cannot complete the exit");SafetyFrame("box-partial");
            Find("ActivityBack").GetComponent<Button>().onClick.Invoke();foreach(var f in WaitPhysical(()=>ReadyIn(""),"Cancel unfinished pickup"))yield return f;
            SafetyCheck(State("ExitBoxMoved")==0&&Vector3.Distance(box.transform.position,YanYanaHomeSafetyGameplay.BoxStart)<.003f,"Cancel restores the unsolved box on the floor");
            SafetyHit(box);Click(box);foreach(var f in WaitPhysical(()=>ReadyIn("homesafetybox"),"Retry cancelled pickup"))yield return f;
            var pointer=new PointerEventData(EventSystem.current){pointerId=81,position=Camera.main.WorldToScreenPoint(box.transform.position),button=PointerEventData.InputButton.Left,dragging=true};pointer.pressPosition=pointer.position;
            ExecuteEvents.Execute(box,pointer,ExecuteEvents.pointerDownHandler);pointer.position+=Vector2.up*60;ExecuteEvents.Execute(box,pointer,ExecuteEvents.dragHandler);foreach(var f in FramesFor(.15f))yield return f;
            var other=new PointerEventData(EventSystem.current){pointerId=82,position=pointer.position+Vector2.up*300,dragging=true};ExecuteEvents.Execute(box,other,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(box,other,ExecuteEvents.dragHandler);ExecuteEvents.Execute(box,other,ExecuteEvents.endDragHandler);
            SafetyCheck(State("SafetyPointer")==81&&State("SafetyStage")==0,"A second finger cannot take over the box");
            PausePhysical();foreach(var f in FramesFor(.2f))yield return f;SafetyCheck(!(bool)Variables.Object(Flow).Get("SafetyPressed")&&State("ExitBoxMoved")==0,"Pause releases the unfinished gesture without completing it");
            ResumePhysical();foreach(var f in WaitPhysical(()=>ReadyIn("homesafetybox"),"Resume interrupted pickup"))yield return f;foreach(var f in FramesFor(.4f))yield return f;
            ExecuteEvents.Execute(box,pointer,ExecuteEvents.endDragHandler);SafetyCheck(State("SafetyStage")==0,"Stale pointer release after pause cannot lift the box");
            foreach(var f in ScreenDrag(box,new Vector2(0,180),1.4f))yield return f;
            foreach(var f in WaitPhysical(()=>State("SafetyStage")==1,"Box held for carrying"))yield return f;
            foreach(var f in FramesFor(.15f))yield return f;
            SafetyFrame("box-carry");
            foreach(var f in WaitPhysical(()=>State("SafetyStage")==2&&ReadyIn("homesafetybox"),"Carry to the empty corner"))yield return f;
            SafetyCheck(!Find("ActivityBack").activeInHierarchy,"A held box must be put down before leaving the action");
            SafetyCheck(State("ExitBoxMoved")==0&&State("ExitCleared")==0,"Carrying alone does not mark the task complete");SafetyFrame("box-place-start");SafetyHit(box);
            foreach(var f in ScreenDrag(box,new Vector2(0,-70)))yield return f;
            SafetyCheck(State("ExitBoxMoved")==0,"Partial placement leaves the box held");
            foreach(var f in ScreenDrag(box,new Vector2(0,-180),1.4f))yield return f;
            foreach(var f in WaitPhysical(()=>State("ExitBoxMoved")==1&&ReadyIn(""),"Placed box opens exit"))yield return f;
            foreach(var f in FramesFor(.8f))yield return f;
            SafetyFrame("box-complete");SafetyCheck(Vector3.Distance(box.transform.position,YanYanaHomeSafetyGameplay.BoxPark)<.003f,"Box rests in its authored corner");
            UnityEngine.Rendering.RenderPipelineManager.endCameraRendering-=ObserveSafetyCamera;
            File.AppendAllText(physicalCheckReport,"RENDERED MOTION samples="+safetyMotionSamples+" maximum grip error="+safetyMotionGrip.ToString("F4")+"m maximum penetration="+safetyMotionPenetration.ToString("F4")+"m obstacle="+safetyMotionObstacle+"\nWorst contact: "+safetyMotionWorst+"\n");
            SafetyCheck(safetyMotionSamples>60&&safetyMotionGrip<.025f,"Both hands stay attached throughout the observed pickup, carry and placement");
            SafetyCheck(safetyMotionPenetration<.006f,"Box stays clear of solid scene geometry throughout the observed movement");
            var nav=new NavMeshPath();SafetyCheck(NavMesh.CalculatePath(new Vector3(-3.1f,0,-1.5f),new Vector3(-3.1f,0,-3.35f),NavMesh.AllAreas,nav)&&nav.status==NavMeshPathStatus.PathComplete,"The cleared doorway has a complete walkable path");
            old=Flow;ReloadPhysical();yield return null;foreach(var f in WaitPhysical(()=>Flow!=old&&ReadyIn(""),"Reload completed home safety"))yield return f;
            SafetyCheck(State("ShelfSecured")==1&&State("WardrobeSecured")==1&&State("ExitBoxMoved")==1&&State("ExitCleared")==1,"Reload preserves all three completed actions");
            SafetyCheck(Vector3.Distance(Find("Çıkış önündeki hafif oyuncak kutusu").transform.position,YanYanaHomeSafetyGameplay.BoxPark)<.003f,"Reload restores the physical box position");
            foreach(var f in FramesFor(.8f))yield return f;YanYanaHomeSafetyReview.Inspect();
        }
    }
}
