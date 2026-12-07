// Editor-only visual review: production pointer handlers and actual Game View recording.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Unity.VisualScripting;
using UnityEngine.EventSystems;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        [MenuItem("Tools/Yan Yana/QA/Record Family Map Review")]
        static void RecordFamilyMapReview() => StartPhysicalCheck(FamilyMapReviewSequence(), "physical-map-recording");

        static IEnumerable<object> PlayFamilyGuides()
        {
            foreach (var frame in VisitFamilyGuide("Efe", "flashlight")) yield return frame;
            foreach (var frame in HomeLeave()) yield return frame;
            foreach (var frame in VisitFamilyGuide("Emre", "map")) yield return frame;
            var board = Find("Ailecek denenen resimli mahalle planı").transform.position;
            var token = Find("Haritadaki aile taşı");
            foreach (var cell in new[] { 3, 6, 7, 10, 11 })
            {
                foreach (var frame in HomeDrag(token, board + new Vector3(cell % 3 * .22f, .065f, cell / 3 * .22f))) yield return frame;
                if (State("MapCell") != cell) throw new InvalidOperationException("The family's route did not reach cell " + cell);
            }
            if (State("FamilyPlan") != 1) throw new InvalidOperationException("Emre's map did not save the meeting point.");
            foreach (var frame in ReviewFrame("family-map-complete")) yield return frame;
            foreach (var frame in HomeDrag(token, board + new Vector3(.22f, .065f, .66f))) yield return frame;
            if (State("MapCell") != 11) throw new InvalidOperationException("A release gesture moved the family off the completed meeting point.");
            foreach (var frame in HomeLeave()) yield return frame;
            foreach (var frame in HomeWalkTo(Find("Anchor_Start").transform.position)) yield return frame;
        }

        static IEnumerable<object> VisitFamilyGuide(string name, string workspace)
        {
            var person = Find(name);
            var hit = person.GetComponent<CapsuleCollider>();
            bool Visible()
            {
                var screen = Camera.main.WorldToViewportPoint(hit.bounds.center);
                if (screen.z <= 0 || screen.x < .02f || screen.x > .98f || screen.y < .16f || screen.y > .86f) return false;
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = Camera.main.ViewportToScreenPoint(screen) }, hits);
                return hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == person;
            }
            if (!Visible())
                foreach (var frame in HomeWalkTo(person.transform.position, Visible)) yield return frame;
            foreach (var frame in ReviewFrame("family-guide-" + name)) yield return frame;
            HomeClick(name);
            foreach (var frame in WaitPhysical(() => ReadyIn(workspace), "Walk from " + name + " to " + workspace)) yield return frame;
            foreach (var frame in ReviewFrame("family-guide-" + workspace)) yield return frame;
        }

        static IEnumerable<object> FamilyMapReviewSequence()
        {
            var previous = Flow;
            New(); yield return null;
            foreach (var f in WaitPhysical(() => Flow != previous && ReadyIn(""), "Fresh family map review")) yield return f;
            foreach (var f in EnterFamilyPreparation()) yield return f;
            var folder = ".codex_tmp/map_review_20261011/frames-" + DateTime.Now.ToString("HHmmss");
            Directory.CreateDirectory(folder);
            YanYanaDeliveryTools.StartRecording(1080, 1920);
            double started = EditorApplication.timeSinceStartup;
            void Frame(string step)
            {
                File.AppendAllText(physicalCheckReport, $"{EditorApplication.timeSinceStartup - started:F2}s {step}; workspace={Variables.Object(Flow).Get("Workspace")}; cell={State("MapCell")}; learned={State("FamilyPlan")}\n");
                ScreenCapture.CaptureScreenshot(folder + "/" + step + ".png");
            }
            try
            {
                foreach (var f in FramesFor(1.2f)) yield return f;
                Frame("01-room-before");
                BackpackReviewHit(Find("Ailecek denenen resimli mahalle planı"));
                Map();
                foreach (var f in FramesFor(1.3f)) yield return f;
                Frame("02-approach");
                foreach (var f in WaitPhysical(() => ReadyIn("map"), "Approach the family map")) yield return f;
                foreach (var f in FramesFor(1)) yield return f;
                Frame("03-map-start");
                var board = Find("Ailecek denenen resimli mahalle planı").transform.position;
                var token = Find("Haritadaki aile taşı");
                BackpackReviewHit(token);
                foreach (var f in TimedDrag(token, board + new Vector3(.22f, .065f, 0), 1.1f)) yield return f;
                if (State("MapCell") != 0 || State("FamilyPlan") != 0) throw new InvalidOperationException("Blocked building accepted as a family route.");
                Frame("04-blocked-building");
                foreach (var f in FramesFor(1.5f)) yield return f;
                foreach (int cell in new[] { 3, 6, 7, 10, 11 })
                {
                    BackpackReviewHit(token);
                    foreach (var f in TimedDrag(token, board + new Vector3(cell % 3 * .22f, .065f, cell / 3 * .22f), 1.2f)) yield return f;
                    if (State("MapCell") != cell) throw new InvalidOperationException("Family map drag did not reach cell " + cell);
                    Frame("05-route-" + cell);
                    foreach (var f in FramesFor(.7f)) yield return f;
                }
                if (State("FamilyPlan") != 1) throw new InvalidOperationException("Meeting point did not complete the family plan.");
                BackpackReviewHit(token);
                Frame("06-meeting-point");
                foreach (var f in FramesFor(3)) yield return f;
                Back();
                foreach (var f in WaitPhysical(() => ReadyIn(""), "Return to the room")) yield return f;
                Frame("07-room-return");
                foreach (var f in FramesFor(4)) yield return f;
                Frame("08-idle");
            }
            finally { YanYanaDeliveryTools.StopRecording(); }

            previous = Flow; ReloadPhysical(); yield return null;
            foreach (var f in WaitPhysical(() => Flow != previous && ReadyIn(""), "Restore completed family plan")) yield return f;
            if (State("FamilyPlan") != 1 || State("MapCell") != 11) throw new InvalidOperationException("Completed family plan was lost after reload.");
            foreach (var f in FramesFor(.5f)) yield return f;
            var familyShot = Find("Aile haritasının yanında");
            if (!familyShot.activeInHierarchy) throw new InvalidOperationException("Map corner lost its clear camera after reload.");
            IntroWalk(new Vector3(.6f, 0, 1.7f));
            foreach (var f in WaitPhysical(() => !familyShot.activeInHierarchy && Vector3.Distance(Find("Ada").transform.position, new Vector3(.6f, 0, 1.7f)) < .25f, "Leave the family-camera region by walking")) yield return f;
            File.AppendAllText(physicalCheckReport, "PASS blocked building rejected; five connected reachable drags; completed token still reachable; meeting point completed; room return; completion persisted after reload; walking out of the corner restores the follow camera. No outcome assignments.\nFrames=" + folder + "\n");
        }
    }
}
