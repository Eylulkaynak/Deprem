// Editor-only diagnosis of authored versus native rendered protection geometry.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        const string EvacPoseProbeKey="YanYana.EvacuationReview.PoseProbe";
        [MenuItem("Tools/Yan Yana/QA/Probe Together Outside Half Pose From Edit Mode")]
        static void ProbeEvacuationHalfPose()
        {
            ReviewTogetherOutsideFromEditMode();SessionState.SetBool(EvacPoseProbeKey,true);
        }
        static void EvacPoseGpuSnapshot(string label)
        {
            var lines=new List<string>{label+" frame="+Time.frameCount+" amount="+EvacNumber("EvacAfterAmount")+" screen="+Screen.width+"x"+Screen.height+" camera="+Camera.main.pixelWidth+"x"+Camera.main.pixelHeight};
            foreach(string who in new[]{"Ada","Efe"})
            foreach(var skin in Find(who).GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                lines.Add(who+" skin="+skin.name+" active="+skin.gameObject.activeInHierarchy+" enabled="+skin.enabled+" mesh="+skin.sharedMesh.name+" quality="+skin.quality+" animator="+Find(who).GetComponentInChildren<Animator>().enabled);
                if(!skin.enabled||!skin.gameObject.activeInHierarchy)continue;
                lines.Add("weights="+string.Join(",",Enumerable.Range(0,skin.sharedMesh.blendShapeCount).Where(i=>Mathf.Abs(skin.GetBlendShapeWeight(i))>.001f).Select(i=>skin.sharedMesh.GetBlendShapeName(i)+":"+skin.GetBlendShapeWeight(i))));
                var expected=YanYanaEditableCharacterExport.EvaluateSurface(skin,includeBlendShapes:true);
                try
                {
                    using(var buffer=skin.GetVertexBuffer())
                    {
                        var raw=new float[buffer.count*buffer.stride/4];buffer.GetData(raw);int stride=buffer.stride/4;
                        var root=skin.rootBone?skin.rootBone:skin.transform;var matrix=Matrix4x4.TRS(root.position,root.rotation,Vector3.one);
                        var actual=Enumerable.Range(0,expected.Length).Select(i=>matrix.MultiplyPoint3x4(new Vector3(raw[i*stride],raw[i*stride+1],raw[i*stride+2]))).ToArray();
                        lines.Add("GPU stride="+buffer.stride+" count="+buffer.count+" maxError="+expected.Select((p,i)=>Vector3.Distance(p,actual[i])).Max());
                        var hands=YanYanaEvacuationVisualRepairs.ReadBake(who).hands.hands;
                        foreach(var hand in hands){var cpu=hand.indices.Aggregate(Vector3.zero,(sum,i)=>sum+expected[i])/hand.indices.Length;var gpu=hand.indices.Aggregate(Vector3.zero,(sum,i)=>sum+actual[i])/hand.indices.Length;lines.Add((hand.right?"right":"left")+" CPU="+cpu.ToString("F4")+" GPU="+gpu.ToString("F4")+" screen="+Camera.main.WorldToScreenPoint(gpu).ToString("F2"));}
                    }
                }
                catch(Exception error){lines.Add("GPU read: "+error.Message);}
            }
            File.WriteAllLines(evacRun+"/"+label+".txt",lines);EvacFrame(label);
        }
        static IEnumerable<object> EvacPoseProbeSequence()
        {
            foreach(var f in FramesFor(.4f))yield return f;EvacPoseGpuSnapshot("probe-original");
            foreach(string who in new[]{"Ada","Efe"})Find(who).GetComponentInChildren<Animator>().enabled=false;
            foreach(var f in FramesFor(.5f))yield return f;EvacPoseGpuSnapshot("probe-animator-disabled");
            foreach(string who in new[]{"Ada","Efe"})foreach(var skin in Find(who).GetComponentsInChildren<SkinnedMeshRenderer>())skin.forceMatrixRecalculationPerRender=true;
            foreach(var f in FramesFor(.5f))yield return f;EvacPoseGpuSnapshot("probe-recalculated");
            foreach(var f in FramesFor(.3f))yield return f;File.AppendAllText(physicalCheckReport,"DIAGNOSTIC ONLY: temporary Play Mode component probes; not chapter acceptance.\n");
        }
    }
}
