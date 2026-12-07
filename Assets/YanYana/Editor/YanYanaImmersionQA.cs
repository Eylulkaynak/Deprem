// Editor-only screen input and rendered-pose integration checks.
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
        [MenuItem("Tools/Yan Yana/QA/Immersion Fire And Grip")]
        static void ImmersionFireQA()=>StartPhysicalCheck(ImmersionFireSequence(),"immersion-fire-grip-"+DateTime.Now.ToString("yyyyMMdd-HHmmss"));

        static (Vector2,RaycastResult) ImmersionHit(GameObject handler,Vector3 point)
        {
            var screen=Camera.main.WorldToScreenPoint(point);var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=screen},hits);
            var first=hits.Count>0?ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject):null;
            var drag=hits.Count>0?ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject):null;
            if(screen.z<=0||screen.x<0||screen.x>Screen.width||screen.y<0||screen.y>Screen.height||(first!=handler&&drag!=handler))
                throw new InvalidOperationException("Unreachable "+handler.name+" screen="+screen+" hit="+(hits.Count>0?hits[0].gameObject.name:"NONE"));
            File.AppendAllText(physicalCheckReport,"PASS screen "+Screen.width+"x"+Screen.height+" "+handler.name+" at "+screen+"\n");
            return(screen,hits[0]);
        }

        static IEnumerable<object> FireOffTargetInput(GameObject surface,Deprem.Minigames.FirefighterExtinguishManager manager)
        {
            var data=new SerializedObject(manager);var bindings=data.FindProperty("fires");
            var colliders=Enumerable.Range(0,bindings.arraySize).Select(i=>(Collider)bindings.GetArrayElementAtIndex(i).FindPropertyRelative("hitCollider").objectReferenceValue).ToArray();
            var progress=Enumerable.Range(0,bindings.arraySize).Select(i=>(Transform)bindings.GetArrayElementAtIndex(i).FindPropertyRelative("visualRoot").objectReferenceValue).ToArray();
            var initial=progress.Select(t=>t.localScale).ToArray();PointerEventData pointer=null;
            Vector2 center=Camera.main.WorldToScreenPoint(colliders[0].bounds.center);
            foreach(var offset in new[]{new Vector2(-75,0),new Vector2(75,0),new Vector2(0,75),new Vector2(-75,50),new Vector2(75,50)})
            {
                Vector2 screen=center+offset;var ray=Camera.main.ScreenPointToRay(screen);
                if(colliders.Any(c=>c.Raycast(ray,out _,100)))continue;
                var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=screen},hits);
                if(hits.Count==0||ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)!=surface)continue;
                pointer=ReunionPointer(screen,hits[0],surface);pointer.pointerId=17;break;
            }
            if(pointer==null)throw new InvalidOperationException("No reachable off-target water test point.");
            ExecuteEvents.Execute(surface,pointer,ExecuteEvents.pointerDownHandler);
            foreach(var f in FramesFor(.25f))yield return f;
            if(Convert.ToInt32(Variables.Object(surface).Get("Target"))!=-1||progress.Where((t,i)=>t.localScale!=initial[i]).Any())
                throw new InvalidOperationException("Water aimed outside visible fire advanced suppression.");
            var stream=(LineRenderer)data.FindProperty("waterStream").objectReferenceValue;
            if(!stream.enabled)throw new InvalidOperationException("Off-target held input did not keep water flowing.");
            if(Mathf.Abs(stream.GetPosition(stream.positionCount-1).y-colliders[0].transform.position.y)>.05f)
                throw new InvalidOperationException("Off-target water stopped in midair instead of reaching the ground.");
            ExecuteEvents.Execute(surface,pointer,ExecuteEvents.pointerUpHandler);
            int released=Time.frameCount;foreach(var f in WaitPhysical(()=>Time.frameCount>=released+2,"Missed spray release",5))yield return f;
            File.AppendAllText(physicalCheckReport,"PASS off-target screen input keeps water flowing without extinguishing any fire\n");
        }
        static IEnumerable<object> ImmersionFireSequence()
        {
            string folder="ClientExports/YanYana/Screenshots/immersion-fire-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(folder);
            var old=Flow;New();yield return null;foreach(var f in WaitPhysical(()=>Flow!=old&&ReadyIn(""),"Fresh fire test"))yield return f;
            FireFixture();foreach(var f in WaitPhysical(()=>ReadyIn("hose"),"Hose ready"))yield return f;
            foreach(int height in new[]{960,1170,1200})
            {
                YanYanaQA.SetGameView(540,height);foreach(var f in FramesFor(.7f))yield return f;
                var plug=Find("Hortumun kavrama ucu");ImmersionHit(plug,plug.transform.position);
                ScreenCapture.CaptureScreenshot(folder+"/coupling-"+height+".png");foreach(var f in FramesFor(.2f))yield return f;
            }
            YanYanaQA.SetGameView(540,960);foreach(var f in FramesFor(.7f))yield return f;
            var root=Find("İdil’in hortum bağlantısı");foreach(var f in TimedDrag(Find("Hortumun kavrama ucu"),root.transform.position+new Vector3(0,.02f,.026f)))yield return f;
            if(State("HoseConnected")!=1)throw new InvalidOperationException("Coupling failed");
            var valve=Find("Su vanası");ImmersionHit(valve,valve.transform.position);foreach(var f in TimedDrag(valve,valve.transform.position+Vector3.forward*.25f))yield return f;
            var left=new List<float>();var right=new List<float>();float maxWaterGap=0,maxContactGap=0,minContactDepth=float.PositiveInfinity,maxFootError=0,maxPlantedDrift=0,maxPlantedRotation=0,maxSteps=0;int footSamples=0;
            var animator=Find("Idil").GetComponentInChildren<Animator>();
            for(int stage=1;stage<=3;stage++)
            {
                foreach(var f in WaitPhysical(()=>ReadyIn("fire"+stage)&&Find("Hortumu yönlendir "+stage).activeInHierarchy,"Fire "+stage))yield return f;
                var surface=Find("Hortumu yönlendir "+stage);
                var stageManager=Find("Gerçek müdahale alanı "+stage).GetComponent<Deprem.Minigames.FirefighterExtinguishManager>();
                float duration=new SerializedObject(stageManager).FindProperty("extinguishSeconds").floatValue;
                if(duration<1.2f||duration>1.6f)throw new InvalidOperationException("Fire suppression duration is outside the responsive 1.2–1.6 second range.");
                var previousFeet=new Vector3[2];var previousRotation=new Quaternion[2];var previousPlanted=new bool[2];int previousFootFrame=-1;
                if(stage==1){YanYanaFirePresentation.ReviewConnectedSleeves();YanYanaFirePresentation.ReviewPose();}
                foreach(int height in new[]{960,1170,1200})
                {
                    YanYanaQA.SetGameView(540,height);foreach(var f in FramesFor(.7f))yield return f;
                    for(int target=0;target<3;target++)ImmersionHit(surface,Find("Alev odağı "+stage+" "+target).GetComponent<Collider>().bounds.center);
                    ScreenCapture.CaptureScreenshot(folder+"/fire"+stage+"-"+height+".png");foreach(var f in FramesFor(.15f))yield return f;
                }
                YanYanaQA.SetGameView(540,960);foreach(var f in FramesFor(.7f))yield return f;
                if(stage==1)
                {
                    PausePhysical();foreach(var f in FramesFor(.15f))yield return f;float frozen=Shader.GetGlobalFloat("_DepremFxTime");
                    foreach(var f in FramesFor(.65f))yield return f;
                    if(Shader.GetGlobalFloat("_DepremFxTime")!=frozen)throw new InvalidOperationException("Fire shader continued while paused");
                    ResumePhysical();foreach(var f in FramesFor(.4f))yield return f;
                    if(Shader.GetGlobalFloat("_DepremFxTime")<=frozen)throw new InvalidOperationException("Fire shader did not resume");
                    File.AppendAllText(physicalCheckReport,"PASS fire shader freezes and resumes\n");
                    foreach(var f in FireOffTargetInput(surface,stageManager))yield return f;
                }
                if(stage==1)YanYanaDeliveryTools.StartRecording();
                for(int target=0;target<3;target++)
                {
                    var collider=Find("Alev odağı "+stage+" "+target).GetComponent<Collider>();var hit=ImmersionHit(surface,collider.bounds.center);
                    var contact=collider.transform.Find("Yangın sunumu/"+YanYanaFirePresentation.FireContactName);
                    var progress=collider.transform.Find("Söndürme ilerlemesi");
                    var fuel=YanYanaFirePresentation.FireFuelBounds(collider.transform);float diameter=Mathf.Max(fuel.size.x,fuel.size.z);
                    float contactRadius=YanYanaFirePresentation.FireContactRadius(collider.transform);
                    if(!contact||Mathf.Abs(contact.localPosition.y-fuel.max.y-diameter*.08f)>.002f)
                        throw new InvalidOperationException("Water contact is not authored immediately above visible fuel.");
                    var outer=collider.transform.Find("Yangın sunumu/Alev dilleri/Dış alev").GetComponent<ParticleSystem>();
                    if(Mathf.Abs(outer.main.startSizeX.constantMax/diameter-1.15f)>.01f)
                        throw new InvalidOperationException("Flame width does not follow the fuel diameter.");
                    var pointer=ReunionPointer(hit.Item1,hit.Item2,surface);pointer.pointerId=17;ExecuteEvents.Execute(surface,pointer,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(surface,pointer,ExecuteEvents.beginDragHandler);
                    double start=EditorApplication.timeSinceStartup;float playStart=Time.time;bool captured=false,turnChecked=false;
                    while(collider.enabled&&State("FireStage")==stage)
                    {
                        if(EditorApplication.timeSinceStartup-start>14)throw new InvalidOperationException("Fire did not respond to screen input");
                        var aimPoint=collider.bounds.center+(Time.time-playStart<.20f?Camera.main.transform.right*(diameter*.25f):Vector3.zero);
                        pointer.position=Camera.main.WorldToScreenPoint(aimPoint);ExecuteEvents.Execute(surface,pointer,ExecuteEvents.dragHandler);
                        if(Time.frameCount!=previousFootFrame)
                        {
                            var vars=Variables.Object(Flow);maxSteps=Mathf.Max(maxSteps,Convert.ToSingle(vars.Get("IdilFootSteps")));
                            for(int index=0;index<2;index++)
                            {
                                string side=index==0?"Left":"Right";var foot=animator.GetBoneTransform(index==0?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);
                                bool planted=Convert.ToBoolean(vars.Get("Idil"+side+"FootPlanted"));
                                maxFootError=Mathf.Max(maxFootError,Convert.ToSingle(vars.Get("Idil"+side+"FootError")));
                                if(Time.frameCount==previousFootFrame+1&&planted&&previousPlanted[index])
                                {maxPlantedDrift=Mathf.Max(maxPlantedDrift,Vector3.Distance(foot.position,previousFeet[index]));maxPlantedRotation=Mathf.Max(maxPlantedRotation,Quaternion.Angle(foot.rotation,previousRotation[index]));footSamples++;}
                                previousFeet[index]=foot.position;previousRotation[index]=foot.rotation;previousPlanted[index]=planted;
                            }
                            previousFootFrame=Time.frameCount;
                        }
                        if(!turnChecked&&Time.time-playStart>.18f)
                        {
                            var turning=YanYanaFirePresentation.CheckHoseBodyClearance();turnChecked=true;
                            File.AppendAllText(physicalCheckReport,"TURN BODY AND ARM CLEARANCE "+stage+"/"+target+" nozzle="+turning.nozzle+" hose="+turning.hose+" armNozzle="+turning.armNozzle+" armHose="+turning.armHose+"\n");
                            if(turning.nozzle<.005f||turning.hose<.005f||turning.armNozzle<.005f||turning.armHose<.005f)
                            {YanYanaFirePresentation.ReviewPose();throw new InvalidOperationException("Hose or nozzle intersects body or arm while turning.");}
                        }
                        if(Time.time-playStart>.35f)
                        {
                            left.Add(Convert.ToSingle(Variables.Object(Flow).Get("IdilLeftGripError")));right.Add(Convert.ToSingle(Variables.Object(Flow).Get("IdilRightGripError")));
                            var stream=UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).First(l=>l.name=="Kesintisiz su akışı"&&l.enabled);maxWaterGap=Mathf.Max(maxWaterGap,Vector3.Distance(stream.GetPosition(0),Find("Hortum su çıkışı").transform.position));
                        }
                        if(Time.time-playStart>.08f)
                        {
                            var stream=(LineRenderer)new SerializedObject(stageManager).FindProperty("waterStream").objectReferenceValue;
                            var endpoint=stream.GetPosition(stream.positionCount-1);
                            var impact=(ParticleSystem)new SerializedObject(stageManager).FindProperty("waterImpact").objectReferenceValue;
                            maxContactGap=Mathf.Max(maxContactGap,Vector3.Distance(endpoint,impact.transform.position),Vector3.Distance(endpoint,stageManager.CurrentAimPoint));
                            var ray=Camera.main.ScreenPointToRay(pointer.position);
                            if(collider.Raycast(ray,out var front,100))minContactDepth=Mathf.Min(minContactDepth,Vector3.Dot(endpoint-front.point,ray.direction));
                            if(Vector3.Distance(endpoint,contact.position)>contactRadius+.003f||endpoint.y>contact.position.y+contactRadius*.25f+.003f||Vector3.Distance(collider.ClosestPoint(endpoint),endpoint)>.002f)
                                throw new InvalidOperationException("Water endpoint is outside the visible fire contact volume.");
                        }
                        if(!captured&&progress.localScale.y<.34f+.66f*.65f)
                        {
                            var presentation=collider.transform.Find("Yangın sunumu");
                            var tongues=presentation.Find("Alev dilleri");
                            var smoke=presentation.Find("Duman yukarıda dağılır");
                            if(tongues.localScale.y>=.9f||smoke.localScale!=Vector3.one||!presentation.Find("Hedefte kalan ıslak iz").gameObject.activeSelf)
                                throw new InvalidOperationException("Partial suppression did not reduce flame independently or leave a wet contact mark.");
                            var impact=(ParticleSystem)new SerializedObject(Find("Gerçek müdahale alanı "+stage).GetComponent<Deprem.Minigames.FirefighterExtinguishManager>()).FindProperty("waterImpact").objectReferenceValue;
                            var jet=impact.transform.Find("Basınçlı su damlaları").GetComponent<ParticleSystem>();
                            if(!jet.isEmitting||jet.particleCount==0||impact.particleCount==0)
                                throw new InvalidOperationException("Pressure jet or impact splash did not emit during held screen input.");
                            if(jet.main.simulationSpace!=ParticleSystemSimulationSpace.World||jet.main.startSpeed.constant<18||jet.shape.angle>2)
                                throw new InvalidOperationException("Pressure droplets must travel through world space as a narrow high-speed jet.");
                            var clearance=YanYanaFirePresentation.CheckHoseBodyClearance();
                            File.AppendAllText(physicalCheckReport,"BODY AND ARM CLEARANCE "+stage+"/"+target+" nozzle="+clearance.nozzle+" hose="+clearance.hose+" armNozzle="+clearance.armNozzle+" armHose="+clearance.armHose+"\n");
                            YanYanaFirePresentation.ReviewConnectedSleeves();YanYanaFirePresentation.ReviewPose();
                            foreach(var file in Directory.GetFiles(YanYanaFirePresentation.LastPoseReviewFolder,"grip-*.png"))
                                File.Copy(file,folder+"/"+stage+"-"+target+"-"+Path.GetFileName(file),true);
                            if(clearance.nozzle<.005f||clearance.hose<.005f||clearance.armNozzle<.005f||clearance.armHose<.005f)
                                throw new InvalidOperationException("Nozzle or supply hose intersects the visible body or arm cloth surface.");
                            ScreenCapture.CaptureScreenshot(folder+"/spray"+stage+"-"+target+".png");captured=true;
                        }
                        yield return null;
                    }
                    if(!captured)throw new InvalidOperationException("Fire extinguished before its partial response was verified.");
                    ExecuteEvents.Execute(surface,pointer,ExecuteEvents.pointerUpHandler);
                    int releasedFrame=Time.frameCount;
                    foreach(var f in WaitPhysical(()=>Time.frameCount>=releasedFrame+2,"Pointer release reaches player frames",5))yield return f;
                    foreach(var f in FramesFor(.12f))yield return f;
                    if(target<2)
                    {
                        var presentation=collider.transform.Find("Yangın sunumu");
                        if(!presentation.gameObject.activeInHierarchy||!presentation.Find("Hedefte kalan ıslak iz").gameObject.activeSelf||presentation.GetComponentsInChildren<ParticleSystem>().Any(ps=>ps.isEmitting))
                            throw new InvalidOperationException("Extinguished target lost its scenery or continued emitting fire/smoke.");
                        var manager=Find("Gerçek müdahale alanı "+stage).GetComponent<Deprem.Minigames.FirefighterExtinguishManager>();
                        var stream=(LineRenderer)new SerializedObject(manager).FindProperty("waterStream").objectReferenceValue;
                        var impact=(ParticleSystem)new SerializedObject(manager).FindProperty("waterImpact").objectReferenceValue;
                        if(stream.enabled||impact.GetComponentsInChildren<ParticleSystem>().Any(ps=>ps.isEmitting))
                            throw new InvalidOperationException("Water did not stop: Holding="+Variables.Object(surface).Get("Holding")+" Finger="+Variables.Object(surface).Get("Finger")+" stream="+stream.enabled+" emitting="+string.Join(",",impact.GetComponentsInChildren<ParticleSystem>().Where(ps=>ps.isEmitting).Select(ps=>ps.name)));
                        ScreenCapture.CaptureScreenshot(folder+"/cooled"+stage+"-"+target+".png");
                    }
                    File.AppendAllText(physicalCheckReport,"PASS extinguished "+stage+"/"+target+" through validated screen input; configuredSeconds="+duration+" fuelDiameter="+diameter+" contactRadius="+contactRadius+"; flame shrinks separately, wet fuel remains, emission stops\n");
                }
                if(stage==1)YanYanaDeliveryTools.StopRecording();
            }
            foreach(var f in WaitPhysical(()=>State("FireCompleted")==1,"All three groups complete"))yield return f;
            left.Sort();right.Sort();File.AppendAllText(physicalCheckReport,"samples="+left.Count+" leftMax="+left.Max()+" leftP95="+left[(int)(left.Count*.95f)]+" rightMax="+right.Max()+" rightP95="+right[(int)(right.Count*.95f)]+" waterStartGap="+maxWaterGap+"\nScreenshots="+folder+"\n");
            File.AppendAllText(physicalCheckReport,"FOOT IK plantedSamples="+footSamples+" ankleError="+maxFootError+" plantedDrift="+maxPlantedDrift+" plantedRotation="+maxPlantedRotation+" steps="+maxSteps+"\n");
            File.AppendAllText(physicalCheckReport,"WATER CONTACT endpointAndSplashGap="+maxContactGap+" minimumDepthPastColliderFront="+minContactDepth+"\n");
            if(maxContactGap>.001f||float.IsPositiveInfinity(minContactDepth)||minContactDepth<.04f)
                throw new InvalidOperationException("Jet stopped at the outside of the collider or separated from its splash.");
            if(footSamples<30||maxFootError>.008f||maxPlantedDrift>.003f||maxPlantedRotation>.5f||maxSteps<2)
                throw new InvalidOperationException("Foot IK lost planted contact or failed to replant while turning.");
            if(left.Max()>.012f||right.Max()>.012f||maxWaterGap>.001f)throw new InvalidOperationException("Visible hand or nozzle-stream separation exceeded tolerance");
        }
    }
}
