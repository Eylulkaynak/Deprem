// Editor-only inspection and gameplay review of chapter 5. Never included in a player build.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using Unity.VisualScripting;
using Unity.Cinemachine;
using Deprem.Story;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        const string EvacEvidence = "ClientExports/YanYana/EvacuationReview";
        [MenuItem("Tools/Yan Yana/QA/Inspect Evacuation Layout")]
        static void InspectEvacuationLayout()
        {
            Directory.CreateDirectory(EvacEvidence);
            var lines = new List<string>{"Play="+EditorApplication.isPlaying};
            foreach(var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(t.name.StartsWith("Street_") || new[]{"Ada","Efe","Yusuf"}.Contains(t.name) || t.name.Contains("kutu") || t.name.Contains("görevlisi") || t.name.Contains("COLLIDER_"))
                {
                    lines.Add(t.name+" position="+t.position+" rotation="+t.eulerAngles+" scale="+t.lossyScale+" active="+t.gameObject.activeInHierarchy);
                    foreach(var c in t.GetComponents<Collider>())lines.Add(" collider "+c.GetType().Name+" "+c.bounds);
                    foreach(var r in t.GetComponentsInChildren<Renderer>())if(!t.name.StartsWith("COLLIDER_"))lines.Add(" renderer "+r.name+" "+r.bounds);
                }
            }
            foreach(var c in UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include,FindObjectsSortMode.None))lines.Add("CAMERA "+c.name+" position="+c.transform.position+" euler="+c.transform.eulerAngles+" fov="+c.Lens.FieldOfView+" ortho="+c.Lens.OrthographicSize+" priority="+c.Priority+" active="+c.gameObject.activeSelf);
            foreach(var m in Flow.GetComponents<ScriptMachine>())
            {
                lines.Add("GRAPH "+m.graph.title);
                foreach(var ev in m.graph.units.OfType<CustomEvent>())if(ev.defaultValues.TryGetValue("name",out var n))lines.Add(" EVENT "+n);
            }
            File.WriteAllLines(EvacEvidence+"/layout.txt",lines);
        }

        [MenuItem("Tools/Yan Yana/QA/Stage Evacuation Entry")]
        static void StageEvacuationEntry()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play mode first.");
            Fixture(3,new Vector3(-3.1f,0,-4.4f));
            var v=Variables.Object(Flow);
            foreach(var key in new[]{"IntroDone","ExitOpened","Protected","SiblingChecked","LightFound","ExitBoxMoved","ExitCleared"})v.Set(key,1);
            v.Set("IntroStage",4);
            foreach(var key in new[]{"AftershockDone","NeighborAsked","NeighborBoxClear","NeighborTogether","FacadeReported","WallRouteChosen"})v.Set(key,0);
            v.Set("AftershockGathering",false);v.Set("NavigationReady",true);v.Set("Quake",false);
            CustomEvent.Trigger(Flow,"RestorePhysicalObjects");
            Find("Kapalı kapı").SetActive(false);
            Directory.CreateDirectory(EvacEvidence);
            File.AppendAllText(EvacEvidence+"/baseline.txt","ISOLATED chapter-entry fixture: earlier chapter prerequisites supplied, evacuation outcomes remain unset.\n");
        }

        [MenuItem("Tools/Yan Yana/QA/Capture Evacuation Frame")]
        static void CaptureEvacuationFrame()
        {
            Directory.CreateDirectory(EvacEvidence);
            ScreenCapture.CaptureScreenshot(EvacEvidence+"/frame-"+DateTime.Now.ToString("HHmmss")+".png");
            InspectEvacuationLayout();Inspect();
        }
    }
}
