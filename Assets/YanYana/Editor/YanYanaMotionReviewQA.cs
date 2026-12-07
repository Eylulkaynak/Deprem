// Editor-only recorded visual check, using the existing movement and pointer interactions.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        [MenuItem("Tools/Yan Yana/QA/Archived Toy Pose/Record Motion And Camera Review")]
        static void RecordMotionReview()=>StartPhysicalCheck(MotionReview(),"physical-motion-review");
        [MenuItem("Tools/Yan Yana/QA/Archived Toy Pose/Record Wide Route Motion Review")]
        static void RecordWideMotionReview()=>StartPhysicalCheck(MotionReview(true),"physical-wide-motion-review");
        static IEnumerable<object> MotionReview(bool wide=false)
        {
            var old=Flow;New();yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=old&&ReadyIn(""),"New motion review"))yield return f;
            foreach(var f in FramesFor(1))yield return f;
            YanYanaDeliveryTools.StartRecording(1080,1920);
            var efe=Find("Efe");var kit=Find("Efe’nin taşınabilir oyun kutusu").GetComponent<BoxCollider>();
            var skins=efe.GetComponentsInChildren<SkinnedMeshRenderer>();var colliders=efe.GetComponents<Collider>();
            var skinMesh=new Mesh();double nextSample=0;float minimumClearance=float.PositiveInfinity,penetration=0;int samples=0;
            try
            {
                foreach(var f in FramesFor(7))yield return f;
                foreach(var f in IntroCarrySequence(wide,false))
                {
                    yield return f;
                    if(EditorApplication.timeSinceStartup<nextSample||(State("IntroStage")!=2&&State("IntroStage")!=3))continue;
                    nextSample=EditorApplication.timeSinceStartup+.1;samples++;
                    foreach(var collider in colliders)
                        if(Physics.ComputePenetration(kit,kit.transform.position,kit.transform.rotation,collider,collider.transform.position,collider.transform.rotation,out _,out float depth))penetration=Mathf.Max(penetration,depth);
                    foreach(var skin in skins)
                    {
                        skin.BakeMesh(skinMesh);
                        foreach(var vertex in skinMesh.vertices)
                        {
                            var p=kit.transform.InverseTransformPoint(skin.transform.TransformPoint(vertex))-kit.center;
                            var q=new Vector3(Mathf.Abs(p.x),Mathf.Abs(p.y),Mathf.Abs(p.z))-kit.size*.5f;
                            float distance=Vector3.Max(q,Vector3.zero).magnitude+Mathf.Min(Mathf.Max(q.x,Mathf.Max(q.y,q.z)),0f);
                            minimumClearance=Mathf.Min(minimumClearance,distance);
                        }
                    }
                }
                File.AppendAllText(physicalCheckReport,$"Efe/box carry and placement samples={samples}; minimum skinned-vertex clearance={minimumClearance:F4} m; maximum collider penetration={penetration:F4} m.\n");
                if(samples==0||minimumClearance<0f||penetration>.002f)throw new InvalidOperationException("Efe still intersects the carried box.");
                if(State("IntroEfeWaiting")!=1)throw new InvalidOperationException("Efe did not settle at the authored waiting anchor.");
                foreach(var f in FramesFor(5))yield return f;
                File.AppendAllText(physicalCheckReport,wide
                    ? "PASS idle, walking, pickup, wide route and placement in actual Game View.\n"
                    : "PASS idle, walking, pickup, narrow route, rotation and placement in actual Game View.\n");
            }
            finally { UnityEngine.Object.DestroyImmediate(skinMesh);YanYanaDeliveryTools.StopRecording(); }
        }
    }
}
