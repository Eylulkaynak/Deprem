using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        public static IEnumerable<object> ReviewContinuousWalking()
        {
            Directory.CreateDirectory(ReviewFolder);
            physicalCheckReport=Path.Combine(ReviewFolder,"walk.txt");
            File.WriteAllText(physicalCheckReport,"");
            ReviewSize(540,960);
            foreach(var frame in FramesFor(.8f)) yield return frame;
            if (Find("Yan Yana · başlangıç").activeInHierarchy)
                Find("Continue").GetComponent<Button>().onClick.Invoke();
            foreach(var frame in WaitPhysical(()=>!Find("Yan Yana · başlangıç").activeInHierarchy && ReadyIn(""),"Start normal room play")) yield return frame;
            foreach(var frame in FramesFor(.8f))yield return frame;
            bool carrying=Environment.GetCommandLineArgs().Contains("-walkCarry");
            if(carrying)
            {
                LoadToyPoseFixture();
                IntroWalk(Find("Efe").transform.position+Vector3.back*.5f);
                foreach(var frame in WaitPhysical(()=>State("IntroStage")==1,"Efe gives the carry task"))yield return frame;
                Click(Find("Çanta hedef işareti"));
                foreach(var frame in WaitPhysical(()=>ReadyIn("intro"),"Go to the shelf"))yield return frame;
                Click(Find("Efe’nin taşınabilir oyun kutusu"));
                foreach(var frame in WaitPhysical(()=>ReadyIn("")&&State("IntroStage")==2,"Lift the bag"))yield return frame;
                foreach(var frame in FramesFor(.65f))yield return frame;
            }
            var ada=Find("Ada");
            var rig=YanYanaGaitReview.AnimatorFor(ada);
            var sibling=Find("Efe");
            var follower=YanYanaGaitReview.AnimatorFor(sibling);
            var siblingAgent=sibling.GetComponent<NavMeshAgent>();
            var siblingFeet=new[]{follower.GetBoneTransform(HumanBodyBones.LeftFoot),follower.GetBoneTransform(HumanBodyBones.RightFoot)};
            var feet=new[]{rig.GetBoneTransform(HumanBodyBones.LeftFoot),rig.GetBoneTransform(HumanBodyBones.RightFoot)};
            var knees=new[]{rig.GetBoneTransform(HumanBodyBones.LeftLowerLeg),rig.GetBoneTransform(HumanBodyBones.RightLowerLeg)};
            var agent=ada.GetComponent<NavMeshAgent>();
            var cam=Camera.main;
            var source=ada.transform.position;
            var nav=new NavMeshPath();
            Vector3 goal=source;
            PointerEventData tap=null;
            float best=0;
            var hits=new List<RaycastResult>();
            for(int y=5;y<27;y++)
            for(int x=1;x<23;x++)
            {
                var p=new Vector2(cam.pixelWidth*x/24f,cam.pixelHeight*y/32f);
                var input=new PointerEventData(EventSystem.current){position=p,pressPosition=p,pointerId=-1,button=PointerEventData.InputButton.Left};
                hits.Clear();EventSystem.current.RaycastAll(input,hits);
                if(hits.Count==0 || hits[0].gameObject.name!="COLLIDER_Floor")continue;
                var point=hits[0].worldPosition;
                if(!NavMesh.SamplePosition(point,out var walkable,.15f,agent.areaMask) ||
                    !agent.CalculatePath(walkable.position,nav)||nav.status!=NavMeshPathStatus.PathComplete)continue;
                float distance=Vector3.Distance(source,walkable.position);
                if(distance<=best)continue;
                best=distance;goal=walkable.position;
                input.pointerCurrentRaycast=input.pointerPressRaycast=hits[0];tap=input;
            }
            if(tap==null||best<2.0f)throw new InvalidOperationException("No sufficiently long visible floor tap: "+best);
            File.AppendAllText(physicalCheckReport,$"Ground click {tap.position:F0} from {source:F2} to {goal:F2}, distance {best:F2}. Animator={rig.name}, controller={rig.runtimeAnimatorController.name}\n");
            ExecuteEvents.Execute(tap.pointerCurrentRaycast.gameObject,tap,ExecuteEvents.pointerDownHandler);
            foreach(var frame in WaitPhysical(()=>agent.velocity.magnitude>.17f,"Walk begins after ground input",6))yield return frame;
            var csv=new List<string>{"time,distance,speed,param,state,cycle,loop,clip,clipweight,footLZ,footRZ,footLY,footRY,kneeL,kneeR,efeSpeed,efeLZ,efeRZ"};
            int lastDirection=0,reversals=0;float previousReversal=-1f,longestStep=0f;
            float lastShot=-1,now=0,begin=Time.time,next=0;
            float low=float.PositiveInfinity,high=float.NegativeInfinity,lateDuration=0;
            while(now<5.8f && (now<.6f||agent.velocity.magnitude>.07f))
            {
                now=Time.time-begin;
                if(now>=next)
                {
                    next=now+.024f;
                    var state=rig.GetCurrentAnimatorStateInfo(0);
                    var clips=rig.GetCurrentAnimatorClipInfo(0);
                    var clip=clips.OrderByDescending(c=>c.weight).FirstOrDefault();
                    var left=ada.transform.InverseTransformPoint(feet[0].position);
                    var right=ada.transform.InverseTransformPoint(feet[1].position);
                    float stride=left.z-right.z;
                    if(now>1.1f&&agent.velocity.magnitude>.17f){
                        lateDuration=now-1.1f;low=Mathf.Min(low,stride);high=Mathf.Max(high,stride);
                        if(Mathf.Abs(stride)>.024f){
                            int sign=Math.Sign(stride);
                            if(lastDirection!=0 && sign!=lastDirection)
                            {
                                reversals++;
                                if(previousReversal>=0)longestStep=Mathf.Max(longestStep,now-previousReversal);
                                previousReversal=now;
                            }
                            lastDirection=sign;
                        }
                    }
                    csv.Add(FormattableString.Invariant($"{now:F3},{Vector3.Distance(source,ada.transform.position):F3},{agent.velocity.magnitude:F3},{rig.GetFloat("Speed"):F3},{state.shortNameHash},{state.normalizedTime:F3},{state.loop},{(clip.clip?clip.clip.name:"none")},{clip.weight:F3},{left.z:F3},{right.z:F3},{left.y:F3},{right.y:F3},{knees[0].localEulerAngles.x:F2},{knees[1].localEulerAngles.x:F2},{siblingAgent.velocity.magnitude:F3},{sibling.transform.InverseTransformPoint(siblingFeet[0].position).z:F3},{sibling.transform.InverseTransformPoint(siblingFeet[1].position).z:F3}"));
                    if(now-lastShot>=.08f&&now<4.9f){
                        lastShot=now;ScreenCapture.CaptureScreenshot(Path.Combine(ReviewFolder,$"walk-{Mathf.RoundToInt(now*1000):D5}.png"));
                    }
                }
                yield return null;
            }
            File.WriteAllLines(Path.Combine(ReviewFolder,"walk.csv"),csv);
            string report=FormattableString.Invariant($"movement={Vector3.Distance(source,ada.transform.position):F2}m duration={now:F2}s after-first-cycle={lateDuration:F2}s L/R-stride={high-low:F3}m reversals={reversals}, longest-step={longestStep:F2}s, samples={csv.Count-1}");
            File.AppendAllText(physicalCheckReport,report+"\n");
            if(lateDuration<1.5f||high-low<.10f||reversals<2||longestStep>1.05f)throw new InvalidOperationException("Walk froze or did not alternate its feet during floor navigation: "+report);
        }
    }
}
