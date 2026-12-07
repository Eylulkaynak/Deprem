// Editor-only checks of zipper, straps, carrying and fully supported supply drags.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        static string strictFrames;
        static int boundaryDefects;
        [MenuItem("Tools/Yan Yana/QA/Validate Remaining Preparation")]
        static void ValidateRemainingPreparation() => StartPhysicalCheck(StrictGuard(), "preparation-strict-remaining");
        static IEnumerable<object> StrictGuard()
        {
            strictFrames = ".codex_tmp/strict-preparation/frames-" + DateTime.Now.ToString("HHmmss");
            Directory.CreateDirectory(strictFrames);
            YanYanaDeliveryTools.StartRecording(1080, 1920);
            boundaryDefects = 0;
            try { foreach (var f in StrictRemaining()) yield return f; }
            finally { YanYanaDeliveryTools.StopRecording(); }
        }
        static void StrictFrame(string label)
        {
            File.AppendAllText(physicalCheckReport, "FRAME " + label + "\n");
            ScreenCapture.CaptureScreenshot(strictFrames + "/" + label + ".png");
        }
        static void StrictAssert(bool ok, string label)
        {
            File.AppendAllText(physicalCheckReport, (ok ? "PASS " : "FAIL ") + label + "\n");
            if (!ok) throw new InvalidOperationException(label);
        }
        static Bounds StrictBounds(GameObject go)
        {
            var rr = go.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();
            var bounds = rr[0].bounds;
            foreach(var r in rr.Skip(1)) bounds.Encapsulate(r.bounds);
            return bounds;
        }
        static IEnumerable<object> StrictRemaining(bool includeEdgeCases = true)
        {
            StrictAssert(ReadyIn("bag") && new[]{"Water","Radio","Flashlight","FirstAid","Blanket","Food","FamilyCard","Whistle","ComfortFox"}.All(k=>State("Pack."+k+".X")>=0&&State("Pack."+k+".Y")>=0), "Continue with every collected item placed in the bag");
            foreach(var f in FramesFor(.8f)) yield return f;
            StrictFrame("01-packed");
            BackpackReviewHit(Find("Çantayı kapatma tokası")); Click(Find("Çantayı kapatma tokası"));
            foreach(var f in WaitPhysical(()=>ReadyIn("bagfit"), "Zipper workspace")) yield return f;
            foreach(var f in FramesFor(.6f)) yield return f;
            StrictFrame("02-zipper");
            BackpackReviewHit(Find("Çantanın sürüklenen fermuarı"));
            foreach(var f in TimedDrag(Find("Çantanın sürüklenen fermuarı"), Find("BagZipWaypoint6").transform.position)) yield return f;
            StrictAssert(State("BagZipStep") == 0 && State("BagClosed") == 0, "Zipper shortcut does not skip the track");
            for(int i=1;i<=2;i++) foreach(var f in TimedDrag(Find("Çantanın sürüklenen fermuarı"),Find("BagZipWaypoint"+i).transform.position)) yield return f;
            StrictAssert(State("BagZipStep") == 2, "Two actual zipper segments complete");
            StrictFrame("03-zipper-partial");
            var previous = Flow; ReloadPhysical(); yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=previous && ReadyIn("bagfit"),"Restore zipper progress")) yield return f;
            StrictAssert(State("BagZipStep")==2, "Reload retains completed zipper segments");
            for(int i=3;i<=6;i++) foreach(var f in TimedDrag(Find("Çantanın sürüklenen fermuarı"),Find("BagZipWaypoint"+i).transform.position)) yield return f;
            foreach(var f in WaitPhysical(()=>State("BagClosed")==1 && Find("Askı ayarı").activeInHierarchy,"Straps appear")) yield return f;
            foreach(var f in FramesFor(.5f)) yield return f;
            StrictFrame("04-straps");
            var left=Find("Ayarlanabilir askı · Left");
            BackpackReviewHit(left);
            foreach(var f in TimedDrag(left, Find("BagStrapTargetLeft").transform.position+Vector3.back*.18f)) yield return f;
            StrictAssert(State("BagStrapLeft")==0 && State("BagReady")==0,"Loose strap is rejected");
            foreach(var f in TimedDrag(left,Find("BagStrapTargetLeft").transform.position)) yield return f;
            previous=Flow; ReloadPhysical(); yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=previous && ReadyIn("bagfit"),"Restore one strap")) yield return f;
            StrictAssert(State("BagStrapLeft")==1 && State("BagStrapRight")==0,"Separate strap progress survives reload");
            StrictFrame("05-one-strap");
            BackpackReviewHit(Find("Ayarlanabilir askı · Right"));
            foreach(var f in TimedDrag(Find("Ayarlanabilir askı · Right"),Find("BagStrapTargetRight").transform.position)) yield return f;
            foreach(var f in CheckFittedBackpack()) yield return f;
            StrictAssert(State("BagCarried")==1 && State("BagReady")==1,"A packed, closed and fitted backpack is ready to take");
            StrictFrame("07-carried"); foreach(var f in FramesFor(2)) yield return f;
            previous=Flow; ReloadPhysical(); yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=previous && ReadyIn(""),"Restore finished carrying")) yield return f;
            StrictAssert(State("BagReady")==1 && State("BagCarried")==1,"Carried bag state survives reload");
            if (!includeEdgeCases) yield break;
            previous=Flow; New(); yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=previous && ReadyIn(""),"Fresh boundary test")) yield return f;
            foreach(var f in EnterFamilyPreparation()) yield return f;
            foreach(string key in new[]{"Water","Food"})
            {
                Click(Find("Odada bulunacak · "+key));
                foreach(var f in WaitPhysical(()=>ReadyIn("supply"+key),"Open boundary "+key)) yield return f;
                foreach(var f in FramesFor(.8f)) yield return f;
                foreach(var f in ProbeHeldAtScreenEdges(Find("İncelenen "+key+" 1"),key)) yield return f;
                Back(); foreach(var f in WaitPhysical(()=>ReadyIn(""),"Leave boundary "+key)) yield return f;
            }
            File.AppendAllText(physicalCheckReport,"CONFIRMED unsupported held-drag samples="+boundaryDefects+"\n");
            StrictAssert(boundaryDefects==0,"The entire held supply stays within the comparison mat and touches its surface");
        }
        [MenuItem("Tools/Yan Yana/QA/Validate Supply Boundaries")]
        static void ValidateSupplyBoundaries() => StartPhysicalCheck(BoundaryGuard(), "preparation-supply-boundaries");
        static IEnumerable<object> BoundaryGuard()
        {
            strictFrames = ".codex_tmp/supply-boundaries/frames-" + DateTime.Now.ToString("HHmmss");
            Directory.CreateDirectory(strictFrames); boundaryDefects=0;
            var previous=Flow; New(); yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=previous && ReadyIn(""),"Fresh boundary test")) yield return f;
            foreach(var f in EnterFamilyPreparation()) yield return f;
            YanYanaDeliveryTools.StartRecording(1080,1920);
            try
            {
                foreach(string key in new[]{"Water","Food"})
                {
                    Click(Find("Odada bulunacak · "+key));
                    foreach(var f in WaitPhysical(()=>ReadyIn("supply"+key),"Open boundary "+key)) yield return f;
                    foreach(var f in FramesFor(.8f)) yield return f;
                    foreach(var f in ProbeHeldAtScreenEdges(Find("İncelenen "+key+" 1"),key)) yield return f;
                    Back(); foreach(var f in WaitPhysical(()=>ReadyIn(""),"Leave boundary "+key)) yield return f;
                }
                File.AppendAllText(physicalCheckReport,"CONFIRMED unsupported held-drag samples="+boundaryDefects+"\n");
                StrictAssert(boundaryDefects==0,"Supplies retain some table or comparison-mat support at visible screen edges while held");
            }
            finally { YanYanaDeliveryTools.StopRecording(); }
        }
        static IEnumerable<object> ProbeHeldAtScreenEdges(GameObject target,string key)
        {
            var support=StrictBounds(Find("Workbench_Top"));
            var mat=StrictBounds(target.transform.parent.Find("Temiz karşılaştırma yüzeyi").gameObject);
            var rest=target.transform.position;
            int index=0;
            foreach(var viewport in new[]{new Vector2(.035f,.5f),new Vector2(.965f,.5f),new Vector2(.5f,.83f),new Vector2(.5f,.23f)})
            {
                BackpackReviewHit(target);
                var start=(Vector2)Camera.main.WorldToScreenPoint(target.GetComponent<Collider>().bounds.center);
                var end=(Vector2)Camera.main.ViewportToScreenPoint(new Vector3(viewport.x,viewport.y,1));
                var data=new PointerEventData(EventSystem.current){position=start,pressPosition=start,pointerId=-1,button=PointerEventData.InputButton.Left,pointerDrag=target,pointerPress=target};
                ExecuteEvents.Execute(target,data,ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(target,data,ExecuteEvents.initializePotentialDrag);
                ExecuteEvents.Execute(target,data,ExecuteEvents.beginDragHandler); data.dragging=true;
                double began=EditorApplication.timeSinceStartup;
                while(EditorApplication.timeSinceStartup-began<.8f)
                {
                    var next=Vector2.Lerp(start,end,Mathf.Clamp01((float)(EditorApplication.timeSinceStartup-began)/.8f));
                    data.delta=next-data.position;data.position=next;ExecuteEvents.Execute(target,data,ExecuteEvents.dragHandler);yield return null;
                }
                data.delta=end-data.position;data.position=end;ExecuteEvents.Execute(target,data,ExecuteEvents.dragHandler);
                foreach(var f in FramesFor(.25f)) yield return f;
                var visible=StrictBounds(target);
                bool OverlapsFootprint(Bounds surface) => visible.max.x>surface.min.x && visible.min.x<surface.max.x && visible.max.z>surface.min.z && visible.min.z<surface.max.z;
                bool supported=visible.min.x >= mat.min.x-.002f && visible.max.x <= mat.max.x+.002f && visible.min.z >= mat.min.z-.002f && visible.max.z <= mat.max.z+.002f && Mathf.Abs(visible.min.y-mat.max.y)<.004f;
                File.AppendAllText(physicalCheckReport,(supported?"HAS SURFACE BELOW ":"DEFECT no table or mat below ")+key+" edge="+index+" pointerViewport="+viewport+" propBounds="+visible+" tableBounds="+support+" matBounds="+mat+"\n");
                if(!supported)boundaryDefects++;
                StrictFrame("boundary-"+key+"-"+index+"-held");foreach(var f in FramesFor(.8f))yield return f;
                ExecuteEvents.Execute(target,data,ExecuteEvents.pointerUpHandler);ExecuteEvents.Execute(target,data,ExecuteEvents.endDragHandler);data.dragging=false;
                foreach(var f in FramesFor(.35f))yield return f;
                StrictAssert(Vector3.Distance(rest,target.transform.position)<.015f,"Invalid release returns "+key+" from edge "+index);
                index++;
            }
        }
    }
}
