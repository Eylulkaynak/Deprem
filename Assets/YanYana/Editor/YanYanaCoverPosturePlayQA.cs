using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        struct BodySample
        {
            public Vector3 head,hip,leftFoot,rightFoot;
            public float leftKnee,rightKnee;
            public float HipHeight => hip.y-Mathf.Min(leftFoot.y,rightFoot.y);
        }

        static BodySample MeasureBody(Animator rig)
        {
            Vector3 Position(HumanBodyBones bone) => rig.GetBoneTransform(bone).position;
            var leftKnee=Position(HumanBodyBones.LeftLowerLeg);
            var rightKnee=Position(HumanBodyBones.RightLowerLeg);
            var leftFoot=Position(HumanBodyBones.LeftFoot);
            var rightFoot=Position(HumanBodyBones.RightFoot);
            return new BodySample {
                head=Position(HumanBodyBones.Head),hip=Position(HumanBodyBones.Hips),
                leftFoot=leftFoot,rightFoot=rightFoot,
                leftKnee=180-Vector3.Angle(Position(HumanBodyBones.LeftUpperLeg)-leftKnee,leftFoot-leftKnee),
                rightKnee=180-Vector3.Angle(Position(HumanBodyBones.RightUpperLeg)-rightKnee,rightFoot-rightKnee)
            };
        }

        public static IEnumerable<object> ReviewFamilyShelterPosture()
        {
            Directory.CreateDirectory(ReviewFolder);
            physicalCheckReport=Path.Combine(ReviewFolder,"cover.txt");
            File.WriteAllText(physicalCheckReport,"");
            ReviewSize(540,960);
            foreach(var f in FramesFor(1))yield return f;
            if(Find("Yan Yana · başlangıç").activeInHierarchy)Find("Continue").GetComponent<Button>().onClick.Invoke();
            foreach(var f in WaitPhysical(()=>ReadyIn("")&&State("IntroDone")==1,"Load family room preparation checkpoint"))yield return f;
            foreach(var f in FramesFor(.8f))yield return f;
            var people=new[]{"Ada","Efe","Derya","Emre"};
            var rigs=people.ToDictionary(w=>w,w=>YanYanaGaitReview.AnimatorFor(Find(w)));
            var standing=rigs.ToDictionary(p=>p.Key,p=>MeasureBody(p.Value));
            var table=Find("SafeTable_Top").GetComponent<MeshRenderer>().bounds;
            var csv=Path.Combine(ReviewFolder,"posture.csv");
            File.WriteAllText(csv,"phase,actor,rig,hipHeight,neutralHipHeight,headY,hipY,leftFootY,rightFootY,leftKneeBend,rightKneeBend,headOverTable,tableUnderside,clip,crouch\n");
            var problems=new List<string>();var seen=new HashSet<int>();
            void Sample(string phase,bool verify)
            {
                foreach(string who in people)
                {
                    var rig=rigs[who]; var p=MeasureBody(rig);
                    bool over=p.head.x>=table.min.x-.04f && p.head.x<=table.max.x+.04f && p.head.z>=table.min.z-.04f && p.head.z<=table.max.z+.04f;
                    var clips=rig.GetCurrentAnimatorClipInfo(0);
                    var clip=clips.OrderByDescending(c=>c.weight).FirstOrDefault().clip;
                    string row=FormattableString.Invariant($"{phase},{who},{rig.name},{p.HipHeight:F3},{standing[who].HipHeight:F3},{p.head.y:F3},{p.hip.y:F3},{p.leftFoot.y:F3},{p.rightFoot.y:F3},{p.leftKnee:F1},{p.rightKnee:F1},{over},{table.min.y:F3},{(clip ? clip.name : "none")},{rig.GetFloat("QuakeCrouch"):F2}");
                    File.AppendAllText(csv,row+"\n");
                    if(!verify)continue;
                    if(p.HipHeight > standing[who].HipHeight*.85f || Mathf.Max(p.leftKnee,p.rightKnee)<45f || Mathf.Min(p.leftKnee,p.rightKnee)<20f)
                        problems.Add(who+" does not bend its legs under cover: "+row);
                    if((who=="Ada" || who=="Efe") && (!over || p.head.y > table.min.y-.015f))
                        problems.Add(who+" head does not clear the real tabletop: "+row);
                }
            }
            Sample("standing",false);
            FinishPreparation();
            foreach(var frame in WaitPhysical(()=>State("CoverStage")==1&&ReadyIn(""),"Start indoor earthquake"))yield return frame;
            var old=quakeCaptureFolder;quakeCaptureFolder=ReviewFolder;
            bool tapWhileRising = Environment.GetCommandLineArgs().Contains("-tapWhileRising");
            var hints = new StandUpHints();
            try {
                foreach(var frame in InteractiveCoverSequence(quickSwipe:true, tapWhileRising:tapWhileRising))
                {
                    hints.CheckFrame();
                    int stage=State("CoverStage");
                    if((stage==1||stage==2||stage==3||stage==4) && !seen.Contains(stage))
                    {
                        // On the first protected frame the full crouch has already settled.
                        if(stage==4 && QuakeNumber("QHeldTime")<.2f){yield return frame;continue;}
                        seen.Add(stage);Sample("cover-"+stage,stage==4);
                    }
                    yield return frame;
                }
            }finally{quakeCaptureFolder=old;}
            foreach (var frame in CheckSiblingAfterStanding(hints, tapWhileRising)) yield return frame;
            if(!seen.Contains(4))problems.Add("No protected hold sample");
            if(problems.Count>0)throw new InvalidOperationException(string.Join("\n",problems));
        }
    }
}
