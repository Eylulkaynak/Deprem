// Editor-only real navigation recording, including a temporary close review camera.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using Unity.Cinemachine;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        [MenuItem("Tools/Yan Yana/QA/Record Corrected Gait")]
        static void RecordCorrectedGait()=>StartPhysicalCheck(GaitSequence(),"physical-gait-review-20261012");
        [MenuItem("Tools/Yan Yana/QA/Record Close Gait")]
        static void RecordCloseGait()=>StartPhysicalCheck(GaitSequence(true),"physical-gait-close-20261012");
        static IEnumerable<object> GaitSequence(bool closeOnly=false)
        {
            var prior=Flow;New();yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=prior&&ReadyIn(""),"New gait review"))yield return f;
            foreach(var f in EnterFamilyPreparation())yield return f;
            var ada=YanYanaGaitReview.Actor("Ada");var efe=YanYanaGaitReview.Actor("Efe");
            var folder=YanYanaGaitReview.ReviewRoot+"/play-"+DateTime.Now.ToString("HHmmss");Directory.CreateDirectory(folder);
            var csv=new List<string>{"time,actor,speed,parameter,rootX,rootZ,leftX,leftY,leftZ,rightX,rightY,rightZ"};
            var cam=Camera.main;var brain=cam.GetComponent<CinemachineBrain>();
            var canvases=UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None);var active=new bool[canvases.Length];
            for(int i=0;i<canvases.Length;i++)active[i]=canvases[i].gameObject.activeSelf;
            var ui=System.Array.Find(UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects(),r=>r.name.StartsWith("06 "));
            bool originalUI=ui.activeSelf,originalBrain=brain.enabled;var originalPos=cam.transform.position;var originalRot=cam.transform.rotation;float originalFov=cam.fieldOfView;double began=EditorApplication.timeSinceStartup,nextSample=0;
            YanYanaDeliveryTools.StartRecording(1080,1920);
            try
            {
                for(int pass=closeOnly?1:0;pass<2;pass++)
                {
                    if(pass==1){brain.enabled=false;ui.SetActive(false);foreach(var c in canvases)c.gameObject.SetActive(false);cam.fieldOfView=44;File.AppendAllText(physicalCheckReport,"Temporary diagnostic camera; production meshes, animation and movement unchanged.\n");}
                    foreach(string anchor in new[]{"Approach_Bag","Approach_Flashlight","Approach_FamilyMap","Approach_Collect_Blanket","Approach_Bag"})
                    {
                        var requested=Find(anchor).transform.position;
                        if(!ada.GetComponent<Deprem.Story.StoryPlayerMovement>().TryResolveReachableDestination(requested,out var destination))throw new InvalidOperationException("Cannot resolve gait waypoint "+anchor);
                        if(!ada.GetComponent<Deprem.Story.StoryPlayerMovement>().TrySetDestination(destination))throw new InvalidOperationException("Unreachable gait waypoint: "+anchor);
                        double start=EditorApplication.timeSinceStartup;var nav=ada.GetComponent<NavMeshAgent>();
                        while(EditorApplication.timeSinceStartup-start<.3||nav.pathPending||nav.velocity.magnitude>.04f||Vector3.Distance(ada.transform.position,destination)>.30f)
                        {
                            if(EditorApplication.timeSinceStartup-start>30)throw new InvalidOperationException("Gait walk timed out at "+anchor);
                            if(pass==1)
                            {
                                foreach(var c in canvases)if(c)c.gameObject.SetActive(false);
                                var center=(ada.transform.position+efe.transform.position)*.5f;
                                var position=center+new Vector3(-1.65f,1.15f,-2.65f);position.x=Mathf.Clamp(position.x,-3.2f,3.2f);position.z=Mathf.Clamp(position.z,-5.25f,2.8f);
                                cam.transform.position=position;cam.transform.LookAt(center+Vector3.up*.6f);
                            }
                            if(EditorApplication.timeSinceStartup>=nextSample)
                            {
                                nextSample=EditorApplication.timeSinceStartup+.04;
                                foreach(var actor in new[]{ada,efe})
                                {
                                    var a=actor.GetComponentInChildren<Animator>();var n=actor.GetComponent<NavMeshAgent>();var l=a.GetBoneTransform(HumanBodyBones.LeftFoot).position;var r=a.GetBoneTransform(HumanBodyBones.RightFoot).position;
                                    csv.Add(FormattableString.Invariant($"{EditorApplication.timeSinceStartup-began:F4},{actor.name},{n.velocity.magnitude:F4},{a.GetFloat("Speed"):F4},{actor.transform.position.x:F4},{actor.transform.position.z:F4},{l.x:F4},{l.y:F4},{l.z:F4},{r.x:F4},{r.y:F4},{r.z:F4}"));
                                }
                            }
                            yield return null;
                        }
                        File.AppendAllText(physicalCheckReport,"Reached "+anchor+" pass="+pass+"\n");
                        ScreenCapture.CaptureScreenshot(folder+"/"+pass+"-"+anchor+".png");foreach(var f in FramesFor(.6f))yield return f;
                    }
                }
            }
            finally
            {
                YanYanaDeliveryTools.StopRecording();ui.SetActive(originalUI);for(int i=0;i<canvases.Length;i++)if(canvases[i])canvases[i].gameObject.SetActive(active[i]);brain.enabled=originalBrain;cam.fieldOfView=originalFov;cam.transform.SetPositionAndRotation(originalPos,originalRot);
                File.WriteAllLines(folder+"/feet.csv",csv);
            }
        }
    }
}
