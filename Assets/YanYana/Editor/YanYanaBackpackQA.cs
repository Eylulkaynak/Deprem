// Editor integration checks dispatch normal production pointer handlers.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        [MenuItem("Tools/Yan Yana/QA/Record Backpack Preparation Review")]
        static void RecordBackpackPreparation()=>StartPhysicalCheck(BackpackRecordingSequence(),"physical-backpack-recording");
        static double backpackRecordingStart;
        static string backpackRecordingFrames;
        static void BackpackReviewFrame(string step)
        {
            File.AppendAllText(physicalCheckReport,$"{EditorApplication.timeSinceStartup-backpackRecordingStart:F2}s {step}; workspace={Variables.Object(Flow).Get("Workspace")}\n");
            ScreenCapture.CaptureScreenshot(backpackRecordingFrames+"/"+step+".png");
        }
        static void BackpackReviewHit(GameObject target)
        {
            var collider=target.GetComponent<Collider>();var point=collider?collider.bounds.center:target.transform.position;
            var screen=Camera.main.WorldToScreenPoint(point);var viewport=Camera.main.WorldToViewportPoint(point);
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=screen},hits);
            var first=hits.Count>0?hits[0].gameObject:null;
            bool reachable=first&&(ExecuteEvents.GetEventHandler<IPointerDownHandler>(first)==target||ExecuteEvents.GetEventHandler<IPointerClickHandler>(first)==target||ExecuteEvents.GetEventHandler<IDragHandler>(first)==target);
            File.AppendAllText(physicalCheckReport,$"HIT {target.name}: screen={screen}, viewport={viewport}, first={(first?first.name:"none")}, reachable={reachable}, screenSize={Screen.width}x{Screen.height}, cameraSize={Camera.main.pixelWidth}x{Camera.main.pixelHeight}\n");
            if(viewport.z<=0||viewport.x<0||viewport.x>1||viewport.y<0||viewport.y>1||!reachable)throw new InvalidOperationException("Backpack review target is obscured: "+target.name);
        }
        static IEnumerable<object> BackpackRecordingSequence()
        {
            var previous=Flow;New();yield return null;foreach(var f in WaitPhysical(()=>Flow!=previous&&ReadyIn(""),"Fresh backpack journey"))yield return f;
            foreach(var f in EnterFamilyPreparation())yield return f;
            backpackRecordingFrames=".codex_tmp/backpack_review_20261011/frames-"+DateTime.Now.ToString("HHmmss");Directory.CreateDirectory(backpackRecordingFrames);
            YanYanaDeliveryTools.StartRecording(1080,1920);backpackRecordingStart=EditorApplication.timeSinceStartup;
            try
            {
                foreach(var f in FramesFor(1))yield return f;
                Bag();foreach(var f in WaitPhysical(()=>ReadyIn("bag"),"Inspect the empty backpack"))yield return f;
                BackpackReviewFrame("01-empty-bag");foreach(var f in FramesFor(1.2f))yield return f;
                Back();foreach(var f in WaitPhysical(()=>ReadyIn(""),"Leave empty backpack"))yield return f;
                foreach(string key in new[]{"Water","Food","FirstAid","Blanket","FamilyCard","Whistle","ComfortFox"})
                {
                    Click(Find("Odada bulunacak · "+key));
                    if(key=="Water"||key=="Food")
                    {
                        foreach(var f in WaitPhysical(()=>ReadyIn("supply"+key),"Inspect "+key))yield return f;
                        foreach(var f in FramesFor(.5f))yield return f;
                        var root=Find("Ambalaj incelemesi · "+key).transform;var good=Find("İncelenen "+key+" 1");
                        BackpackReviewHit(Package(key,1));
                        Click(Package(key,1));
                        BackpackReviewFrame("02-inspected-"+key);foreach(var f in FramesFor(.6f))yield return f;BackpackReviewHit(good);
                        foreach(var f in TimedDrag(good,root.position+new Vector3(0,good.transform.position.y-root.position.y,-.34f)))yield return f;
                    }
                    if(key=="Blanket")foreach(var f in CompleteBlanketFolding())yield return f;
                    foreach(var f in WaitPhysical(()=>State("Found."+key)==1&&ReadyIn(""),"Collect "+key))yield return f;
                    BackpackReviewFrame("03-collected-"+key);
                }
                Fener();foreach(var f in WaitPhysical(()=>ReadyIn("flashlight"),"Prepare flashlight"))yield return f;
                foreach(var f in FramesFor(.5f))yield return f;
                var c=Find("Anchor_FlashlightWork").transform.position+Vector3.up*.04f;
                foreach(string name in new[]{"Kaydırılabilir pil kapağı","AA pil 1","AA pil 2","Gerçek açma anahtarı"})BackpackReviewHit(Find(name));
                foreach(var f in TimedDrag(Find("Kaydırılabilir pil kapağı"),c+new Vector3(.21f,.068f,-.04f)))yield return f;
                foreach(var f in TimedDrag(Find("AA pil 1"),c+new Vector3(-.031f,.035f,-.028f)))yield return f;
                foreach(var f in TimedDrag(Find("AA pil 2"),c+new Vector3(.031f,.035f,-.028f)))yield return f;
                foreach(var f in TimedDrag(Find("Kaydırılabilir pil kapağı"),c+new Vector3(0,.068f,-.018f)))yield return f;Click(Find("Gerçek açma anahtarı"));
                foreach(var f in WaitPhysical(()=>State("FlashlightReady")==1,"Working flashlight"))yield return f;
                BackpackReviewFrame("04-flashlight");foreach(var f in FramesFor(.8f))yield return f;
                Back();foreach(var f in WaitPhysical(()=>ReadyIn(""),"Collect flashlight"))yield return f;
                Radio();foreach(var f in WaitPhysical(()=>ReadyIn("radio"),"Prepare radio"))yield return f;foreach(var f in FramesFor(.5f))yield return f;
                var dial=Find("Frekans düğmesi");BackpackReviewHit(dial);foreach(var f in TimedDrag(dial,RadioDragDestination(dial)))yield return f;
                foreach(var f in WaitPhysical(()=>State("RadioReady")==1,"Tuned radio"))yield return f;
                BackpackReviewFrame("05-radio");foreach(var f in FramesFor(.8f))yield return f;
                Back();foreach(var f in WaitPhysical(()=>ReadyIn(""),"Collect radio"))yield return f;
                Bag();foreach(var f in WaitPhysical(()=>ReadyIn("bag"),"Pack the collected supplies"))yield return f;foreach(var f in FramesFor(.6f))yield return f;
                BackpackReviewFrame("06-unpacked-supplies");
                var origin=Find("Anchor_BagWork").transform.position+new Vector3(-.2375f,.083f,-.13f);
                foreach(var item in new[]{("Radio",0,0,3,2),("FirstAid",3,0,2,2),("Blanket",0,2,2,2),("Water",2,2,1,3),("Flashlight",3,2,1,2),("Food",0,4,2,1),("ComfortFox",4,2,1,2),("FamilyCard",0,5,1,1),("Whistle",1,5,1,1)})
                {
                    var prop=Find("Yerleşim · "+item.Item1);BackpackReviewHit(prop);
                    foreach(var f in TimedDrag(prop,origin+new Vector3((item.Item2+item.Item4*.5f)*.095f,0,(item.Item3+item.Item5*.5f)*.095f),.85f))yield return f;
                    foreach(var f in WaitPhysical(()=>State("Pack."+item.Item1+".X")==item.Item2&&State("Pack."+item.Item1+".Y")==item.Item3,"Pack "+item.Item1))yield return f;
                    foreach(var f in FramesFor(.2f))yield return f;
                }
                BackpackReviewFrame("07-packed");foreach(var f in FramesFor(1))yield return f;BackpackReviewHit(Find("Çantayı kapatma tokası"));Click(Find("Çantayı kapatma tokası"));
                foreach(var f in WaitPhysical(()=>ReadyIn("bagfit"),"Close and fit the bag"))yield return f;foreach(var f in FramesFor(.5f))yield return f;
                BackpackReviewFrame("08-zipper");BackpackReviewHit(Find("Çantanın sürüklenen fermuarı"));
                for(int i=1;i<=6;i++){foreach(var f in TimedDrag(Find("Çantanın sürüklenen fermuarı"),Find("BagZipWaypoint"+i).transform.position,.6f))yield return f;foreach(var f in FramesFor(.15f))yield return f;}
                foreach(var f in WaitPhysical(()=>State("BagClosed")==1&&Find("Askı ayarı").activeInHierarchy,"Adjust both straps"))yield return f;
                BackpackReviewFrame("09-straps");foreach(var f in FramesFor(.5f))yield return f;
                foreach(string side in new[]{"Left","Right"}){BackpackReviewHit(Find("Ayarlanabilir askı · "+side));foreach(var f in TimedDrag(Find("Ayarlanabilir askı · "+side),Find("BagStrapTarget"+side).transform.position,.85f))yield return f;}
                foreach(var f in CheckFittedBackpack())yield return f;
                BackpackReviewFrame("10-wearing");foreach(var f in FramesFor(1))yield return f;
                if(State("BagReady")!=1||State("BagCarried")!=1)throw new InvalidOperationException("Backpack preparation did not finish.");
                BackpackReviewFrame("11-complete");foreach(var f in FramesFor(3))yield return f;
                File.AppendAllText(physicalCheckReport,"PASS collected and inspected supplies, packed nine objects, closed zipper, adjusted both straps and wore the backpack.\n");
            }
            finally{YanYanaDeliveryTools.StopRecording();}
        }

        [MenuItem("Tools/Yan Yana/QA/Physical Backpack Trial")]
        static void BackpackTrial()=>StartPhysicalCheck(BackpackTrialSequence(),"physical-backpack-trial");
        static IEnumerable<object> BackpackTrialSequence()
        {
            var previous=Flow;New();yield return null;foreach(var f in WaitPhysical(()=>Flow!=previous&&ReadyIn(""),"Fresh backpack test"))yield return f;
            foreach(var f in EnterFamilyPreparation())yield return f;
            Bag();foreach(var f in WaitPhysical(()=>ReadyIn("bag"),"Walk to packing bench"))yield return f;
            Click(Find("Çantayı kapatma tokası"));foreach(var f in WaitPhysical(()=>ReadyIn("bagfit"),"Open zipper inspection"))yield return f;Capture();
            foreach(var renderer in Find("Ada").GetComponentsInChildren<Renderer>())if(renderer.enabled)throw new InvalidOperationException("Ada occludes the packing close-up.");
            var slider=Find("Çantanın sürüklenen fermuarı");
            foreach(var f in TimedDrag(slider,Find("BagZipWaypoint6").transform.position))yield return f;
            if(State("BagZipStep")!=0||State("BagClosed")!=0)throw new InvalidOperationException("Zipper shortcut skipped the track.");
            for(int i=1;i<=2;i++)foreach(var f in TimedDrag(slider,Find("BagZipWaypoint"+i).transform.position))yield return f;
            if(State("BagZipStep")!=2)throw new InvalidOperationException("Actual zipper track did not advance.");
            var rest=slider.transform.position;var screen=(Vector2)Camera.main.WorldToScreenPoint(rest);
            var data=new PointerEventData(EventSystem.current){position=screen,pressPosition=screen,pointerId=-1,pointerDrag=slider,pointerPress=slider,button=PointerEventData.InputButton.Left};
            ExecuteEvents.Execute(slider,data,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(slider,data,ExecuteEvents.beginDragHandler);
            PausePhysical();PausePhysical();yield return null;ResumePhysical();foreach(var f in WaitPhysical(()=>ReadyIn("bagfit"),"Release interrupted zipper"))yield return f;
            if((bool)Variables.Object(Flow).Get("Dragging")||State("BagZipStep")!=2)throw new InvalidOperationException("Pause committed or held the zipper.");
            previous=Flow;ReloadPhysical();yield return null;foreach(var f in WaitPhysical(()=>Flow!=previous&&ReadyIn("bagfit"),"Restore zipper segments"))yield return f;
            if(State("BagZipStep")!=2||Vector3.Distance(Find("Çantanın sürüklenen fermuarı").transform.position,Find("BagZipWaypoint2").transform.position)>.01f)throw new InvalidOperationException("Zipper restore lost completed segments.");
            for(int i=3;i<=6;i++)foreach(var f in TimedDrag(Find("Çantanın sürüklenen fermuarı"),Find("BagZipWaypoint"+i).transform.position))yield return f;
            foreach(var f in WaitPhysical(()=>State("BagClosed")==1&&Find("Askı ayarı").activeInHierarchy,"Closed bag reveals straps"))yield return f;Capture();
            var left=Find("Ayarlanabilir askı · Left");var target=Find("BagStrapTargetLeft").transform.position;
            foreach(var f in TimedDrag(left,target+Vector3.back*.18f))yield return f;
            if(State("BagStrapLeft")!=0||State("BagReady")!=0)throw new InvalidOperationException("Loose strap passed carrying readiness.");
            foreach(var f in TimedDrag(left,target))yield return f;
            previous=Flow;ReloadPhysical();yield return null;foreach(var f in WaitPhysical(()=>Flow!=previous&&ReadyIn("bagfit"),"Restore one adjusted strap"))yield return f;
            if(State("BagStrapLeft")!=1||State("BagStrapRight")!=0)throw new InvalidOperationException("Independent strap state was lost.");
            foreach(var f in TimedDrag(Find("Ayarlanabilir askı · Right"),Find("BagStrapTargetRight").transform.position))yield return f;
            foreach(var f in CheckFittedBackpack())yield return f;
            previous=Flow;ReloadPhysical();yield return null;foreach(var f in WaitPhysical(()=>Flow!=previous&&ReadyIn(""),"Restore actual carried bag"))yield return f;
            if(State("BagCarried")!=1||State("BagReady")!=1||State("BagCarryActive")!=0)throw new InvalidOperationException("Completed carrying was lost.");Capture();
            File.AppendAllText(physicalCheckReport,"PASS physical zipper track and shortcut rejection; interrupted pointer/double pause; completed segment reload; incorrect and correct straps; separate strap reload; direct handoff to the worn bag; persistent readiness. No runtime C# or QA state assignments.\n");
        }
        static IEnumerable<object> CompleteBackpackFitting()
        {
            foreach(var f in WaitPhysical(()=>ReadyIn("bagfit"),"Bag fitting opens"))yield return f;
            for(int i=State("BagZipStep")+1;i<=6;i++)foreach(var f in TimedDrag(Find("Çantanın sürüklenen fermuarı"),Find("BagZipWaypoint"+i).transform.position,.40f))yield return f;
            yield return null;
            foreach(string side in new[]{"Left","Right"})foreach(var f in TimedDrag(Find("Ayarlanabilir askı · "+side),Find("BagStrapTarget"+side).transform.position))yield return f;
            foreach(var f in CheckFittedBackpack())yield return f;
        }
        static IEnumerable<object> CheckFittedBackpack()
        {
            foreach (var f in WaitPhysical(() => ReadyIn("") && State("BagCarried") == 1 && State("BagReady") == 1,
                "Wear the fitted backpack immediately")) yield return f;
            if (State("BagCarryActive") != 0 || Find("Çanta taşıma adımı 0").activeInHierarchy ||
                Find("Çanta taşıma adımı 1").activeInHierarchy)
                throw new InvalidOperationException("A footprint detour is still active after fitting the bag.");
        }
    }
}
