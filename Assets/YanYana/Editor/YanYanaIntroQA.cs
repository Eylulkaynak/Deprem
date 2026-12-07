// Editor-only checks using production movement and EventSystem gestures, without decision assignment.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.VisualScripting;
using Deprem.Story;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        static readonly string IntroReport="ClientExports/YanYana/Reports/intro-geometry.txt";
        [MenuItem("Tools/Yan Yana/QA/Inspect Intro")]
        static void InspectIntro()
        {
            var lines=new List<string>{"PLAY="+EditorApplication.isPlaying};
            foreach(var value in Variables.Object(Flow))if(value.name.StartsWith("Intro")||value.name=="Workspace"||value.name=="Busy"||value.name=="Paused")lines.Add(value.name+"="+value.value);
            foreach(string name in new[]{"Ada","Efe","Efe’nin taşınabilir oyun kutusu","Oyun kutusunun alçak sehpası","Oyun kutusunun masadaki yeri"})
            {
                var obj=Find(name);lines.Add(name+" pos="+obj.transform.position+" yaw="+obj.transform.eulerAngles.y);
                foreach(var col in obj.GetComponents<Collider>())lines.Add(" collider="+col.bounds);
                var nav=obj.GetComponent<UnityEngine.AI.NavMeshAgent>();if(nav&&nav.isOnNavMesh)lines.Add(" nav: path="+nav.hasPath+" pending="+nav.pathPending+" remaining="+nav.remainingDistance+" velocity="+nav.velocity+" destination="+nav.destination);
            }
            File.WriteAllLines(IntroReport,lines);Capture();
        }
        static IEnumerable<object> ScreenDrag(GameObject obj,Vector2 offset,float seconds=.65f,Vector2? pressPixel=null)
        {
            Vector2 a=pressPixel??(Vector2)Camera.main.WorldToScreenPoint(obj.transform.position),b=a+offset;
            var data=new PointerEventData(EventSystem.current){position=a,pressPosition=a,pointerId=-1,button=PointerEventData.InputButton.Left,pointerDrag=obj,pointerPress=obj,pointerCurrentRaycast=new RaycastResult{gameObject=obj,worldPosition=obj.transform.position}};
            ExecuteEvents.Execute(obj,data,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(obj,data,ExecuteEvents.initializePotentialDrag);ExecuteEvents.Execute(obj,data,ExecuteEvents.beginDragHandler);data.dragging=true;
            double start=EditorApplication.timeSinceStartup;while(EditorApplication.timeSinceStartup-start<seconds){var next=Vector2.Lerp(a,b,Mathf.Clamp01((float)(EditorApplication.timeSinceStartup-start)/seconds));data.delta=next-data.position;data.position=next;ExecuteEvents.Execute(obj,data,ExecuteEvents.dragHandler);yield return null;}
            data.delta=b-data.position;data.position=b;ExecuteEvents.Execute(obj,data,ExecuteEvents.dragHandler);ExecuteEvents.Execute(obj,data,ExecuteEvents.pointerUpHandler);ExecuteEvents.Execute(obj,data,ExecuteEvents.endDragHandler);data.dragging=false;
        }
        static void IntroWalk(Vector3 point)=>Find("Ada").GetComponent<StoryPlayerMovement>().TrySetDestination(point);
        static IEnumerable<object> EnterFamilyPreparation(bool fresh = false)
        {
            if (fresh)
            {
                var before = Flow;
                New();
                yield return null;
                foreach (var f in WaitPhysical(() => Flow != before, "Load new adventure")) yield return f;
            }
            foreach (var f in WaitPhysical(() => !Find("Yan Yana · başlangıç").activeInHierarchy &&
                State("Phase") == 0 && State("IntroDone") == 1 && ReadyIn(""), "Enter family preparation")) yield return f;
            var course = Find("Efe’nin minder geçidi");
            var toy = Find("Efe’nin taşınabilir oyun kutusu");
            var waypoint = Find("Çanta hedef işareti");
            var done = Find("PreparationDone");
            foreach (var f in WaitPhysical(() => !course.activeInHierarchy && !toy.activeInHierarchy &&
                !waypoint.activeInHierarchy && done.activeInHierarchy, "Show preparation controls and clear retired props", 4)) yield return f;
        }
        // Keep the archived hand/mesh review available as an explicit editor-only fixture.
        static void LoadToyPoseFixture()
        {
            var state = Variables.Object(Flow);
            state.Set("IntroDone", 0);
            state.Set("IntroStage", 0);
            state.Set("IntroCourseCleared", 0);
            CustomEvent.Trigger(Flow, "ResumeIntro");
        }
        [MenuItem("Tools/Yan Yana/QA/Archived Toy Pose/Pickup")]
        static void IntroPickupQA()=>StartPhysicalCheck(IntroPickupSequence(true),"physical-intro-pickup");
        static IEnumerable<object> IntroPickupSequence(bool fresh)
        {
            if(fresh){var old=Flow;New();yield return null;foreach(var f in WaitPhysical(()=>Flow!=old&&ReadyIn(""),"Fresh intro"))yield return f;}
            LoadToyPoseFixture();
            IntroWalk(Find("Efe").transform.position+Vector3.back*.5f);foreach(var f in WaitPhysical(()=>State("IntroStage")==1,"Walk to and greet Efe"))yield return f;
            Click(Find("Efe’nin taşınabilir oyun kutusu"));foreach(var f in WaitPhysical(()=>ReadyIn("intro"),"Walk to low stand"))yield return f;
            foreach(var f in FramesFor(.3f))yield return f;YanYanaHandContactQA.CaptureIntroHands("source-grasp");Capture();foreach(var f in FramesFor(.25f))yield return f;
            foreach(var f in TimedDrag(Find("Efe’nin taşınabilir oyun kutusu"),YanYanaPlayBag.PickupTarget))yield return f;
            foreach(var f in WaitPhysical(()=>ReadyIn("")&&State("IntroStage")==2,"Grip toy kit"))yield return f;InspectIntro();
        }
        [MenuItem("Tools/Yan Yana/QA/Archived Toy Pose/Narrow Route")]
        static void IntroNarrowQA()=>StartPhysicalCheck(IntroCarrySequence(false,true),"physical-intro-narrow");
        [MenuItem("Tools/Yan Yana/QA/Archived Toy Pose/Wide Route")]
        static void IntroWideQA()=>StartPhysicalCheck(IntroCarrySequence(true,true,true),"physical-intro-wide");
        [MenuItem("Tools/Yan Yana/QA/Family Preparation Save Resume")]
        static void IntroSaveQA()=>StartPhysicalCheck(IntroSaveSequence(),"physical-intro-save");
        [MenuItem("Tools/Yan Yana/QA/Archived Toy Pose/Framing")]
        static void IntroFramingQA()=>StartPhysicalCheck(IntroFramingSequence(),"physical-intro-framing");
        [MenuItem("Tools/Yan Yana/QA/Archived Toy Pose/Hand Pose")]
        static void IntroHandPoseQA()=>StartPhysicalCheck(IntroHandPoseSequence(),"physical-intro-hand-pose");
        static IEnumerable<object> IntroHandPoseSequence()
        {
            foreach(var f in IntroPickupSequence(true))yield return f;
            int index=0;foreach(var direction in new[]{Vector3.forward,Vector3.right,Vector3.back,Vector3.left})
            {
                var ada=Find("Ada");ada.GetComponent<StoryPlayerMovement>().FaceTowards(ada.transform.position+direction);
                foreach(var f in FramesFor(.7f))yield return f;YanYanaHandContactQA.CaptureIntroHands("carry-facing-"+index++);
            }
            PausePhysical();foreach(var f in FramesFor(.5f))yield return f;YanYanaHandContactQA.CaptureIntroHands("carry-paused");
            ResumePhysical();foreach(var f in WaitPhysical(()=>ReadyIn(""),"Resume carry hand pose"))yield return f;
            foreach(var f in IntroCarrySequence(false,false,true))yield return f;
        }
        static IEnumerable<object> IntroFramingSequence()
        {
            var old=Flow;New();yield return null;foreach(var f in WaitPhysical(()=>Flow!=old&&ReadyIn(""),"Fresh framing journey"))yield return f;
            LoadToyPoseFixture();
            IntroWalk(Find("Efe").transform.position+Vector3.back*.5f);foreach(var f in WaitPhysical(()=>State("IntroStage")==1,"Walk to Efe for framing"))yield return f;
            Click(Find("Efe’nin taşınabilir oyun kutusu"));foreach(var f in WaitPhysical(()=>ReadyIn("intro"),"Source close-up"))yield return f;
            var problems=new List<string>();foreach(var f in AuditIntroFraming("source",problems))yield return f;
            foreach(var f in TimedDrag(Find("Efe’nin taşınabilir oyun kutusu"),YanYanaPlayBag.PickupTarget))yield return f;
            foreach(var f in WaitPhysical(()=>ReadyIn("")&&State("IntroStage")==2,"Carry view"))yield return f;
            foreach(var f in AuditIntroFraming("carry",problems))yield return f;
            YanYanaQA.SetGameView(540,960);foreach(var f in FramesFor(.8f))yield return f;
            foreach(var direction in new[]{Vector3.forward,Vector3.right,Vector3.back,Vector3.left})
            {
                // Camera geometry probe using the existing facing API; no campaign decisions are assigned.
                var ada=Find("Ada");ada.GetComponent<StoryPlayerMovement>().FaceTowards(ada.transform.position+direction);foreach(var f in FramesFor(.8f))yield return f;
                var heldKit=Find("Efe’nin taşınabilir oyun kutusu");var results=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=Camera.main.WorldToScreenPoint(heldKit.transform.position)},results);
                string firstHit=results.Count>0?results[0].gameObject.name:"NONE";File.AppendAllText(physicalCheckReport,"carry facing="+direction+" firstRaycast="+firstHit+"\n");
                if(results.Count==0||ExecuteEvents.GetEventHandler<IPointerDownHandler>(results[0].gameObject)!=heldKit)problems.Add("Carry facing "+direction+" occluded by "+firstHit);
            }
            IntroWalk(new Vector3(-.8f,0,-1.3f));foreach(var f in WaitPhysical(()=>Vector3.Distance(Find("Ada").transform.position,new Vector3(-.8f,0,-1.3f))<.23f,"Wide-route framing waypoint"))yield return f;
            IntroWalk(new Vector3(.8f,0,-1.3f));foreach(var f in WaitPhysical(()=>State("IntroRoute")==2,"Pass around cushions"))yield return f;
            IntroWalk(new Vector3(1.4f,0,-3.2f));foreach(var f in WaitPhysical(()=>ReadyIn("introDrop"),"Drop close-up"))yield return f;
            foreach(var f in AuditIntroFraming("drop",problems))yield return f;
            YanYanaQA.SetGameView(540,960);foreach(var f in FramesFor(1f))yield return f;
            File.AppendAllText(physicalCheckReport,string.Join("\n",problems)+"\n");
            if(problems.Count>0)throw new InvalidOperationException("Intro framing/production raycast has "+problems.Count+" issue(s).");
            foreach(var f in ScreenDrag(Find("Efe’nin taşınabilir oyun kutusu"),new Vector2(0,-Camera.main.pixelWidth*.17f)))yield return f;
            foreach(var f in WaitPhysical(()=>State("IntroDone")==1&&ReadyIn(""),"Drop after portrait-ratio checks"))yield return f;
        }
        static IEnumerable<object> AuditIntroFraming(string view,List<string> problems)
        {
            foreach(int height in new[]{960,1170,1200})
            {
                YanYanaQA.SetGameView(540,height);foreach(var f in FramesFor(1.1f))yield return f;
                foreach(var f in WaitPhysical(()=>Camera.main.pixelWidth==540&&Camera.main.pixelHeight==height,"Portrait camera size"))yield return f;
                // Screen dimensions in an Editor update can belong to the last repainted editor panel.
                int viewportWidth=Camera.main.pixelWidth,viewportHeight=Camera.main.pixelHeight;
                var kit=Find("Efe’nin taşınabilir oyun kutusu");Vector2 screen=Camera.main.WorldToScreenPoint(kit.transform.position);var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=screen},hits);
                string hit=hits.Count==0?"NONE":hits[0].gameObject.name;File.AppendAllText(physicalCheckReport,view+" "+viewportWidth+"x"+viewportHeight+" kit="+screen+" firstRaycast="+hit+"\n");
                if(hits.Count==0||ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)!=kit)problems.Add(view+" "+height+" kit center occluded by "+hit);
                if(view=="drop")foreach(string actor in new[]{"Ada","Efe"})
                {
                    var head=Find(actor).GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Head);
                    var crown=Camera.main.WorldToViewportPoint(head.position+Vector3.up*.15f);
                    File.AppendAllText(physicalCheckReport,actor+" upper head viewport="+crown.ToString("F3")+"\n");
                    if(crown.x<.04f||crown.x>.96f||crown.y<.28f||crown.y>.84f)problems.Add(actor+" head meets UI/screen edge at "+height);
                }
                foreach(var label in UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(FindObjectsSortMode.None))
                {
                    if(!label.isActiveAndEnabled)continue;
                    var canvas=label.canvas?label.canvas.rootCanvas:null;
                    // World-space picture signs may be outside this shot; these bounds are for the HUD.
                    if(!canvas||canvas.renderMode==RenderMode.WorldSpace)continue;
                    label.ForceMeshUpdate();var corners=new Vector3[4];label.rectTransform.GetWorldCorners(corners);
                    foreach(var corner in corners)
                    {
                        Vector2 pixel=canvas.renderMode==RenderMode.ScreenSpaceOverlay?(Vector2)corner:RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,corner);
                        if(pixel.x<-.5f||pixel.x>viewportWidth+.5f||pixel.y<-.5f||pixel.y>viewportHeight+.5f){problems.Add(view+" "+height+" label outside viewport: "+label.name);break;}
                    }
                    if(label.preferredHeight>label.rectTransform.rect.height+3)problems.Add(view+" "+height+" text height: "+label.name);
                }
                ScreenCapture.CaptureScreenshot("ClientExports/YanYana/Screenshots/intro-"+view+"-"+height+".png");foreach(var f in FramesFor(.2f))yield return f;
            }
        }
        static IEnumerable<object> IntroSaveSequence()
        {
            foreach (var f in EnterFamilyPreparation(true)) yield return f;
            if (State("FamilyPlan") != 0 || State("FlashlightReady") != 0)
                throw new InvalidOperationException("Starting in preparation completed an unplayed activity.");
            const string prefix = YanYanaAdventureBuilder.SavePrefix;
            foreach (var old in new[]{("intro", 1), ("introDrop", 2)})
            {
                PlayerPrefs.SetInt(prefix + "physical.IntroDone", 0);
                PlayerPrefs.SetInt(prefix + "physical.IntroStage", old.Item2);
                PlayerPrefs.SetInt(prefix + "physical.IntroCourseCleared", 0);
                PlayerPrefs.SetString(prefix + "workspace", old.Item1);
                PlayerPrefs.SetInt(prefix + "physical.FamilyPlan", 1);
                PlayerPrefs.SetInt(prefix + "autoContinue", 1);
                PlayerPrefs.Save();
                var before = Flow;
                UnityEngine.SceneManagement.SceneManager.LoadScene(YanYanaAdventureBuilder.ScenePath);
                yield return null;
                foreach (var f in WaitPhysical(() => Flow != before, "Load saved toy activity")) yield return f;
                foreach (var f in EnterFamilyPreparation()) yield return f;
                if (State("FamilyPlan") != 1 || State("FlashlightReady") != 0 ||
                    PlayerPrefs.GetString(prefix + "workspace") != "")
                    throw new InvalidOperationException("Opening conversion changed a preparation choice or kept a retired workspace.");
            }
        }
        static IEnumerable<object> IntroCarrySequence(bool wide,bool fresh,bool reviewHands=false)
        {
            if(fresh||State("IntroStage")==0||State("IntroDone")==1)foreach(var f in IntroPickupSequence(fresh))yield return f;
            var kit=Find("Efe’nin taşınabilir oyun kutusu");
            if(wide)
            {
                IntroWalk(new Vector3(-.8f,0,-1.3f));
                if(reviewHands){foreach(var f in WaitPhysical(()=>Find("Ada").GetComponent<UnityEngine.AI.NavMeshAgent>().velocity.magnitude>.25f,"Actual walking arm review"))yield return f;foreach(var f in FramesFor(.18f))yield return f;YanYanaHandContactQA.CaptureIntroHands("carry-moving");}
                foreach(var f in WaitPhysical(()=>Vector3.Distance(Find("Ada").transform.position,new Vector3(-.8f,0,-1.3f))<.23f,"Walk around cushion gate"))yield return f;
                IntroWalk(new Vector3(.8f,0,-1.3f));foreach(var f in WaitPhysical(()=>State("IntroRoute")==2,"Wide route remains usable"))yield return f;
            }
            else
            {
                IntroWalk(new Vector3(-1.2f,0,-2.72f));foreach(var f in WaitPhysical(()=>Vector3.Distance(Find("Ada").transform.position,new Vector3(-1.2f,0,-2.72f))<.23f,"Line up at narrow passage"))yield return f;
                IntroWalk(new Vector3(.8f,0,-2.72f));foreach(var f in WaitPhysical(()=>(bool)Variables.Object(Flow).Get("IntroBlocked"),"Wide kit stops before cushions"))yield return f;
                if(Find("Ada").transform.position.x>-.4f)throw new InvalidOperationException("The wide kit entered the narrow gate before stopping.");InspectIntro();
                foreach(var f in ScreenDrag(kit,new Vector2(Camera.main.pixelWidth*.25f,0)))yield return f;
                foreach(var f in WaitPhysical(()=>State("IntroOrientation")==1,"Turn kit lengthwise"))yield return f;
                if(reviewHands){foreach(var f in FramesFor(.2f))yield return f;YanYanaHandContactQA.CaptureIntroHands("carry-turned");}
                IntroWalk(new Vector3(.8f,0,-2.72f));foreach(var f in WaitPhysical(()=>State("IntroRoute")==1,"Narrow route passes with turned kit"))yield return f;
            }
            IntroWalk(new Vector3(1.4f,0,-3.2f));foreach(var f in WaitPhysical(()=>ReadyIn("introDrop"),"Approach actual tabletop"))yield return f;
            InspectIntro();foreach(var f in FramesFor(.2f))yield return f;
            if(reviewHands)YanYanaHandContactQA.CaptureIntroHands("table-aligned");
            // Coming out of the narrow passage, an upward diagonal places even an end-first bag.
            var stroke=wide?Vector2.down*.13f:new Vector2(.04f,.10f);
            foreach(var f in ScreenDrag(kit,stroke*Camera.main.pixelWidth,reviewHands?.2f:.65f))yield return f;
            if(reviewHands){foreach(var f in FramesFor(.12f))yield return f;YanYanaHandContactQA.CaptureIntroHands("table-placing");}
            foreach(var f in WaitPhysical(()=>State("IntroDone")==1&&ReadyIn(""),"Place kit and enter preparation"))yield return f;
            if(State("FamilyPlan")!=0||State("FlashlightReady")!=0)throw new InvalidOperationException("Intro completed unrelated preparation decisions.");
            if(AssetDatabase.GetAssetPath(Find("Ada").GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh)!=YanYanaIntroHandSeams.NormalMesh)throw new InvalidOperationException("The repaired normal character mesh was not restored after placing the box.");InspectIntro();
        }
    }
}
