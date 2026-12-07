// Editor-only chapter integration tests. Prerequisites are fixtures; outcomes use production input.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Unity.VisualScripting;
using Unity.Cinemachine;
using Deprem.Story;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        static string evacRun;
        const string EvacAftershockOnlyKey="YanYana.EvacuationReview.AftershockOnly";
        [MenuItem("Tools/Yan Yana/QA/Review Repaired Aftershock From Edit Mode")]
        static void ReviewRepairedAftershock()
        {
            ReviewTogetherOutsideFromEditMode();
            SessionState.SetBool(EvacAftershockOnlyKey,true);
        }
        static int evacRenderedBoxFrames;
        static float evacLegPenetration,evacRenderedPalmError;
        static SkinnedMeshRenderer evacBodySkin;
        static int[] evacLegVertices;
        static int[][] evacFootVertices;
        static float evacSoleGap,evacSoleBandGap,evacNativeDifference,evacNativeSoleGap;
        static readonly List<string> evacSoleRows=new List<string>();
        static Animator evacSampleAnimator;
        static YanYanaInteractionHands.Character evacSampleHands;
        static void SampleEvacuationBoxRendering(ScriptableRenderContext context,Camera view)
        {
            if(view!=Camera.main||!physicalCheckRunning||!EvacBool("EvacBoxReady")||EvacNumber("EvacBoxAmount")<.995f)return;
            var box=Find("Yusuf’un önündeki hafif boş kutu");var bounds=box.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="Parcel").bounds;
            var vertices=YanYanaEditableCharacterExport.EvaluateSurface(evacBodySkin,includeBlendShapes:true);
            var soles=evacFootVertices.Select(ids=>ids.Select(i=>vertices[i]).OrderBy(p=>p.y).First()).ToArray();
            var bands=evacFootVertices.Select(ids=>ids.Select(i=>vertices[i].y).OrderBy(y=>y).ElementAt(Math.Max(0,ids.Length/20))).ToArray();
            evacSoleGap=Mathf.Max(evacSoleGap,Mathf.Min(soles[0].y,soles[1].y)+.48f);
            evacSoleBandGap=Mathf.Max(evacSoleBandGap,Mathf.Min(bands[0],bands[1])+.48f);
            if(evacRenderedBoxFrames%20==0)evacSoleRows.Add($"frame={evacRenderedBoxFrames} left={soles[0]:F4} right={soles[1]:F4} fifthPercentileY=({bands[0]:F4},{bands[1]:F4}) leftScreen={view.WorldToScreenPoint(soles[0]):F1} rightScreen={view.WorldToScreenPoint(soles[1]):F1}");
            if(evacRenderedBoxFrames%20==0)
            {
                var drawn=YanYanaEvacuationVisualRepairs.NativeGpuSurface(evacBodySkin);
                float difference=vertices.Select((point,i)=>Vector3.Distance(point,drawn[i])).Max();
                float leftGap=evacFootVertices[0].Min(i=>drawn[i].y)+.48f,rightGap=evacFootVertices[1].Min(i=>drawn[i].y)+.48f;
                evacNativeDifference=Mathf.Max(evacNativeDifference,difference);evacNativeSoleGap=Mathf.Max(evacNativeSoleGap,Mathf.Min(leftGap,rightGap));
                evacSoleRows.Add("GPU frame="+evacRenderedBoxFrames+" bodyDifference="+difference+" leftSoleGap="+leftGap+" rightSoleGap="+rightGap);
                if(evacRenderedBoxFrames==0)foreach(var ids in evacFootVertices){var sole=ids.Select(i=>drawn[i]).OrderBy(p=>p.y).First();evacSoleRows.Add("GPU sole "+sole.ToString("F4")+" "+YanYanaEvacuationVisualRepairs.VisibleFloorAt(sole));}
            }
            if(evacRenderedBoxFrames==0)
            {
                EvacCheck(YanYanaEvacuationVisualRepairs.NativeSurfaceError(evacBodySkin,"rendered-push")<.002f,"CPU-baked body matches authored geometry; native rendering requires separate image review");
                var gpu=YanYanaEvacuationVisualRepairs.NativeGpuSurface(evacBodySkin);
                evacSoleRows.Add("GPU body difference="+vertices.Select((point,i)=>Vector3.Distance(point,gpu[i])).Max()+" left sole gap="+(evacFootVertices[0].Min(i=>gpu[i].y)+.48f)+" right sole gap="+(evacFootVertices[1].Min(i=>gpu[i].y)+.48f));
                var sample=new Mesh();var matrix=Matrix4x4.TRS(evacBodySkin.transform.position,evacBodySkin.transform.rotation,Vector3.one);
                foreach(bool scale in new[]{false,true}){evacBodySkin.BakeMesh(sample,scale);var baked=sample.vertices;evacSoleRows.Add($"Bake useScale={scale} transformError={evacLegVertices.Max(i=>Vector3.Distance(vertices[i],evacBodySkin.transform.TransformPoint(baked[i]))):F4} noScaleError={evacLegVertices.Max(i=>Vector3.Distance(vertices[i],matrix.MultiplyPoint3x4(baked[i]))):F4}");}
                UnityEngine.Object.DestroyImmediate(sample);evacSoleRows.Add("Skin quality="+evacBodySkin.quality+" project weights="+QualitySettings.skinWeights+" nonzero shapes="+string.Join(",",Enumerable.Range(0,evacBodySkin.sharedMesh.blendShapeCount).Where(i=>Mathf.Abs(evacBodySkin.GetBlendShapeWeight(i))>.01f).Select(i=>evacBodySkin.sharedMesh.GetBlendShapeName(i)+":"+evacBodySkin.GetBlendShapeWeight(i))));
            }
            foreach(int i in evacLegVertices)
            {
                var at=vertices[i];if(!bounds.Contains(at))continue;
                evacLegPenetration=Mathf.Max(evacLegPenetration,Mathf.Min(at.x-bounds.min.x,bounds.max.x-at.x,at.y-bounds.min.y,bounds.max.y-at.y,at.z-bounds.min.z,bounds.max.z-at.z));
            }
            foreach(var hand in evacSampleHands.hands)
            {
                var bone=evacSampleAnimator.GetBoneTransform(hand.right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
                evacRenderedPalmError=Mathf.Max(evacRenderedPalmError,Vector3.Distance(bone.TransformPoint(hand.palm),box.transform.position+new Vector3(-.295f,.84f,hand.right?-.13f:.13f)));
            }
            evacRenderedBoxFrames++;
        }
        static void StartEvacuationRenderChecks()
        {
            evacRenderedBoxFrames=0;evacLegPenetration=0;evacRenderedPalmError=0;evacSoleGap=0;evacSoleBandGap=0;evacNativeDifference=0;evacNativeSoleGap=0;evacSoleRows.Clear();
            var actor=Find("Ada");evacSampleAnimator=actor.GetComponentInChildren<Animator>();evacBodySkin=actor.GetComponentInChildren<SkinnedMeshRenderer>();
            var left=evacSampleAnimator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);var right=evacSampleAnimator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            var legs=new HashSet<int>(evacBodySkin.bones.Select((b,i)=>(b,i)).Where(p=>p.b==left||p.b==right||p.b.IsChildOf(left)||p.b.IsChildOf(right)).Select(p=>p.i));
            evacLegVertices=evacBodySkin.sharedMesh.boneWeights.Select((w,i)=>(w,i)).Where(p=>(legs.Contains(p.w.boneIndex0)?p.w.weight0:0)+(legs.Contains(p.w.boneIndex1)?p.w.weight1:0)+(legs.Contains(p.w.boneIndex2)?p.w.weight2:0)+(legs.Contains(p.w.boneIndex3)?p.w.weight3:0)>.6f).Select(p=>p.i).ToArray();
            var visible=new HashSet<int>(evacBodySkin.sharedMesh.triangles);evacLegVertices=evacLegVertices.Where(visible.Contains).ToArray();if(evacLegVertices.Length<100)throw new InvalidOperationException("Visible leg surface missing.");
            var feet=new[]{evacSampleAnimator.GetBoneTransform(HumanBodyBones.LeftFoot),evacSampleAnimator.GetBoneTransform(HumanBodyBones.RightFoot)};var weights=evacBodySkin.sharedMesh.boneWeights;
            evacFootVertices=feet.Select(foot=>{var bones=new HashSet<int>(evacBodySkin.bones.Select((b,i)=>(b,i)).Where(p=>p.b==foot||p.b.IsChildOf(foot)).Select(p=>p.i));return visible.Where(i=>{var w=weights[i];return (bones.Contains(w.boneIndex0)?w.weight0:0)+(bones.Contains(w.boneIndex1)?w.weight1:0)+(bones.Contains(w.boneIndex2)?w.weight2:0)+(bones.Contains(w.boneIndex3)?w.weight3:0)>.6f;}).ToArray();}).ToArray();
            evacSampleHands=Variables.Object(Flow).IsDefined("EvacPushSurfaceV1")?YanYanaEvacuationVisualRepairs.ReadPush().hands:YanYanaInteractionHands.Read("Ada");RenderPipelineManager.endCameraRendering+=SampleEvacuationBoxRendering;
        }
        static void StopEvacuationRenderChecks()
        {
            RenderPipelineManager.endCameraRendering-=SampleEvacuationBoxRendering;
            if(!string.IsNullOrEmpty(evacRun))File.WriteAllLines(evacRun+"/rendered-soles.txt",evacSoleRows);
        }
        static PointerEventData evacPointer;
        static GameObject evacPointerTarget;
        const string EvacPrefsKey="YanYana.EvacuationReview.PlayerPrefs";
        const string EvacAutoReturnKey="YanYana.EvacuationReview.AutoReturn";
        [InitializeOnLoadMethod]
        static void RegisterEvacPrefsRestore()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredPlayMode&&SessionState.GetBool(EvacAutoReturnKey,false))
                    EditorApplication.delayCall+=()=>BeginEvacReview(true);
                if(state!=PlayModeStateChange.EnteredEditMode)return;
                SessionState.SetBool(EvacAutoReturnKey,false);
                string json=SessionState.GetString(EvacPrefsKey,"");if(json.Length==0)return;
                var saved=JsonUtility.FromJson<PreparationPreferenceSnapshot>(json);
                foreach(string key in QuakePreferenceKeys())PlayerPrefs.DeleteKey(key);
                foreach(var entry in saved.entries)
                    if(entry.kind==0)PlayerPrefs.SetString(entry.key,entry.value);
                    else if(entry.kind==1)PlayerPrefs.SetFloat(entry.key,float.Parse(entry.value,System.Globalization.CultureInfo.InvariantCulture));
                    else PlayerPrefs.SetInt(entry.key,int.Parse(entry.value,System.Globalization.CultureInfo.InvariantCulture));
                PlayerPrefs.Save();SessionState.SetString(EvacPrefsKey,"");
            };
        }
        [MenuItem("Tools/Yan Yana/QA/Review Together Outside")]
        static void ReviewTogetherOutside()=>BeginEvacReview(true);
        [MenuItem("Tools/Yan Yana/QA/Review Together Outside From Edit Mode")]
        static void ReviewTogetherOutsideFromEditMode()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Start this review in Edit Mode.");
            SessionState.SetBool(EvacPoseProbeKey,false);YanYanaQA.SetGameView(1080,1920);
            SessionState.SetBool(EvacAftershockOnlyKey,false);
            SessionState.SetBool(EvacAutoReturnKey,true);EditorApplication.isPlaying=true;
        }
        [MenuItem("Tools/Yan Yana/QA/Record Together Outside")]
        static void RecordTogetherOutside()=>BeginEvacReview(false);
        static void BeginEvacReview(bool regressions)
        {
            if(!EditorApplication.isPlaying||physicalCheckRunning||recordedRouteRunning)throw new InvalidOperationException("Enter Play mode and finish other reviews.");
            if(SessionState.GetString(EvacPrefsKey,"").Length==0)
            {
                var entries=new List<PreparationPreference>();
                foreach(var key in QuakePreferenceKeys())
                {
                    string text=PlayerPrefs.GetString(key,"__NOT_STRING__");object value=text!="__NOT_STRING__"?(object)text:key.EndsWith("playSeconds")?(object)PlayerPrefs.GetFloat(key):PlayerPrefs.GetInt(key);
                    entries.Add(new PreparationPreference{key=key,kind=value is string?0:value is float?1:2,value=Convert.ToString(value,System.Globalization.CultureInfo.InvariantCulture)});
                }
                SessionState.SetString(EvacPrefsKey,JsonUtility.ToJson(new PreparationPreferenceSnapshot{entries=entries.ToArray()}));
            }
            evacRun=EvacEvidence+"/run-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");Directory.CreateDirectory(evacRun);
            StartEvacuationRenderChecks();StartPhysicalCheck(EvacGuard(regressions),"evacuation-review");
        }
        static IEnumerable<object> EvacGuard(bool regressions)
        {
            try{foreach(var frame in EvacSequence(regressions))yield return frame;}
            finally{StopEvacuationRenderChecks();YanYanaDeliveryTools.StopRecording();string report=physicalCheckReport,output=evacRun+"/test-log.txt";EditorApplication.delayCall+=()=>{File.Copy(report,output,true);if(SessionState.GetBool(EvacAutoReturnKey,false))EditorApplication.isPlaying=false;};}
        }
        static void EvacCheck(bool value,string label)
        {
            File.AppendAllText(physicalCheckReport,(value?"PASS ":"FAIL ")+label+"\n");if(!value)throw new InvalidOperationException(label);
        }
        static float EvacNumber(string key)=>Convert.ToSingle(Variables.Object(Flow).Get(key));
        static bool EvacBool(string key)=>Convert.ToBoolean(Variables.Object(Flow).Get(key));
        static void EvacFrame(string name)
        {
            ScreenCapture.CaptureScreenshot(evacRun+"/"+name+".png");
            File.AppendAllText(physicalCheckReport,"FRAME "+name+" camera="+Camera.main.transform.position+" angle="+Camera.main.transform.eulerAngles+" Ada="+Find("Ada").transform.position+" Efe="+Find("Efe").transform.position+"\n");
        }
        static RaycastResult EvacRay(Vector2 point)
        {
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
            if(hits.Count==0)throw new InvalidOperationException("No screen target at "+point);return hits[0];
        }
        static Vector2 EvacPoint(GameObject target)
        {
            return RequireStreetTouch(target).position;
        }
        static void EvacClick(GameObject target)
        {
            var at=EvacPoint(target);var hit=EvacRay(at);var data=new PointerEventData(EventSystem.current){position=at,pressPosition=at,pointerId=-1,button=PointerEventData.InputButton.Left,pointerCurrentRaycast=hit,pointerPressRaycast=hit,pointerPress=target};
            ExecuteEvents.Execute(target,data,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(target,data,ExecuteEvents.pointerUpHandler);ExecuteEvents.Execute(target,data,ExecuteEvents.pointerClickHandler);
        }
        static void EvacButton(string name)
        {
            var target=Find(name);var button=target.GetComponent<Button>();var point=RectTransformUtility.WorldToScreenPoint(null,target.transform.position);var hit=EvacRay(point);
            EvacCheck(button.IsInteractable()&&ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject)==target,"Visible, reachable UI button "+name);
            var data=new PointerEventData(EventSystem.current){position=point,pressPosition=point,pointerId=-1,button=PointerEventData.InputButton.Left,pointerCurrentRaycast=hit,pointerPressRaycast=hit};
            ExecuteEvents.Execute(target,data,ExecuteEvents.pointerClickHandler);
        }
        static void EvacFloor(Vector3 destination)
        {
            var point=Camera.main.WorldToScreenPoint(destination+Vector3.up*.015f);var hit=EvacRay(point);var target=ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit.gameObject);
            EvacCheck(target&&target.name.StartsWith("COLLIDER_"),"Floor tap at "+destination+" resolves to "+hit.gameObject.name);
            var data=new PointerEventData(EventSystem.current){position=point,pressPosition=point,pointerId=-1,button=PointerEventData.InputButton.Left,pointerCurrentRaycast=hit,pointerPressRaycast=hit,pointerPress=target};ExecuteEvents.Execute(target,data,ExecuteEvents.pointerDownHandler);
        }
        static void EvacPress(GameObject target)
        {
            var at=EvacPoint(target);var hit=EvacRay(at);evacPointerTarget=target;
            evacPointer=new PointerEventData(EventSystem.current){position=at,pressPosition=at,pointerId=71,button=PointerEventData.InputButton.Left,pointerDrag=target,pointerPress=target,pointerCurrentRaycast=hit,pointerPressRaycast=hit};
            ExecuteEvents.Execute(target,evacPointer,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(target,evacPointer,ExecuteEvents.initializePotentialDrag);ExecuteEvents.Execute(target,evacPointer,ExecuteEvents.beginDragHandler);evacPointer.dragging=true;
        }
        static void EvacMove(Vector2 position){evacPointer.delta=position-evacPointer.position;evacPointer.position=position;ExecuteEvents.Execute(evacPointerTarget,evacPointer,ExecuteEvents.dragHandler);}
        static void EvacRelease(){ExecuteEvents.Execute(evacPointerTarget,evacPointer,ExecuteEvents.pointerUpHandler);ExecuteEvents.Execute(evacPointerTarget,evacPointer,ExecuteEvents.endDragHandler);evacPointer.dragging=false;}
        static IEnumerable<object> EvacDrag(GameObject target,Vector3 destination,float seconds=.9f)
        {
            EvacPress(target);Vector2 from=evacPointer.position,to=Camera.main.WorldToScreenPoint(destination);double began=EditorApplication.timeSinceStartup;
            while(EditorApplication.timeSinceStartup-began<seconds){EvacMove(Vector2.Lerp(from,to,Mathf.Clamp01((float)(EditorApplication.timeSinceStartup-began)/seconds)));yield return null;}
            EvacMove(to);EvacRelease();
        }
        static void EvacPhysicalCheck(string label)
        {
            foreach(string who in new[]{"Ada","Efe"})
            {
                var root=Find(who);var actor=root.GetComponent<Collider>();
                foreach(var wall in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c=>c.name.Contains("Wall")||c.name=="Dairenin kesit duvarı"||c.name=="Kapı yan duvarı"))
                    EvacCheck(!Physics.ComputePenetration(actor,actor.transform.position,actor.transform.rotation,wall,wall.transform.position,wall.transform.rotation,out _,out float distance)||distance<.035f,label+" "+who+" clear of "+wall.name);
                float bottom=root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled&&r.gameObject.activeInHierarchy).SelectMany(YanYanaGaitReview.VisibleSurface).Min(v=>v.y);
                var floor=Physics.RaycastAll(root.transform.position+Vector3.up*.3f,Vector3.down,1.2f).Where(h=>h.collider.name.StartsWith("COLLIDER_")).OrderBy(h=>h.distance).FirstOrDefault();
                File.AppendAllText(physicalCheckReport,label+" "+who+" foot gap="+(bottom-floor.point.y).ToString("F4")+" sole="+bottom+" floorY="+floor.point.y+" floor="+(floor.collider?floor.collider.name:"none")+"\n");
                EvacCheck(floor.collider&&bottom-floor.point.y<.06f&&bottom-floor.point.y>-.05f,label+" "+who+" grounded");
            }
        }
        static void EvacProtectionSurfaceCheck(bool palms)
        {
            foreach(string who in new[]{"Ada","Efe"})
            {
                var actor=Find(who);var animator=actor.GetComponentInChildren<Animator>();var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);var bake=YanYanaEvacuationVisualRepairs.ReadBake(who);
                var source=AssetDatabase.LoadAssetAtPath<Mesh>(bake.sourceMesh);var sourceWeights=source.boneWeights;var vertices=YanYanaEditableCharacterExport.EvaluateSurface(skin,includeBlendShapes:true);var used=source.triangles.Distinct().ToArray();
                foreach(bool right in new[]{false,true})
                {
                    var foot=animator.GetBoneTransform(right?HumanBodyBones.RightFoot:HumanBodyBones.LeftFoot);var ids=new HashSet<int>(skin.bones.Select((b,i)=>(b,i)).Where(p=>p.b==foot||p.b.IsChildOf(foot)).Select(p=>p.i));
                    var sole=used.Where(i=>{var w=sourceWeights[i];return (ids.Contains(w.boneIndex0)?w.weight0:0)+(ids.Contains(w.boneIndex1)?w.weight1:0)+(ids.Contains(w.boneIndex2)?w.weight2:0)+(ids.Contains(w.boneIndex3)?w.weight3:0)>.6f;}).Select(i=>vertices[i]).OrderBy(p=>p.y).ToArray();
                    var hit=Physics.RaycastAll(sole[0]+Vector3.up*.3f,Vector3.down,.6f).Where(h=>h.collider.name.StartsWith("COLLIDER_")).OrderBy(h=>h.distance).FirstOrDefault();float gap=sole[Math.Max(0,sole.Length/20)].y-hit.point.y;
                    EvacCheck(hit.collider&&gap>-.04f&&gap<.04f,who+" "+(right?"right":"left")+" rendered sole has floor support, 5% band gap="+gap.ToString("F4"));
                    var d=bake.hands.hands.Single(h=>h.right==right);var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
                    var upper=animator.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);
                    var elbow=animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);
                    float elbowForward=actor.transform.InverseTransformPoint(elbow.position).z-actor.transform.InverseTransformPoint(upper.position).z;
                    EvacCheck(elbowForward>.015f,who+" "+(right?"right":"left")+" elbow remains in front of shoulder, forward="+elbowForward.ToString("F4"));
                    if(!palms)
                    {
                        var chest=skin.bones.First(b=>b.name=="Chest");
                        float forward=actor.transform.InverseTransformPoint(hand.TransformPoint(d.palm)).z-actor.transform.InverseTransformPoint(chest.position).z;
                        EvacCheck(forward>.015f,who+" "+(right?"right":"left")+" half-protection palm travels in front of torso, forward="+forward.ToString("F4"));continue;
                    }
                    bool primary=who=="Ada"?right:!right;var target=actor.GetComponentsInChildren<Transform>(true).Single(t=>t.name==(primary?"Başta güvenli avuç teması · ":"İkinci koruyucu avuç · ")+who);float error=Vector3.Distance(hand.TransformPoint(d.palm),target.position);
                    EvacCheck(error<.055f,who+" "+(right?"right":"left")+" sampled palm protects head, actual error="+error.ToString("F4"));
                }
            }
        }
        static void EvacSupportFramingCheck()
        {
            foreach(string who in new[]{"Ada","Efe","Yusuf","EVAC · Yusuf’a destek görevlisi"})
            {
                var points=Find(who).GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>s.enabled).SelectMany(YanYanaGaitReview.VisibleSurface).Select(Camera.main.WorldToViewportPoint).ToArray();
                var low=new Vector2(points.Min(p=>p.x),points.Min(p=>p.y));var high=new Vector2(points.Max(p=>p.x),points.Max(p=>p.y));
                EvacCheck(points.All(p=>p.z>0)&&low.x>.03f&&high.x<.97f&&low.y>.18f&&high.y<.86f,who+" whole body visible during support arrival; viewport="+low.ToString("F3")+".."+high.ToString("F3"));
            }
        }
        static IEnumerable<object> EvacSequence(bool regressions)
        {
            File.AppendAllText(physicalCheckReport,"ISOLATED CHAPTER ENTRY: prior home/quake prerequisites supplied. No aftershock, neighbor, report or route outcomes are assigned. Screen raycasts and existing pointer handlers drive all chapter outcomes.\n");
            YanYanaDeliveryTools.StartRecording(1080,1920);foreach(var f in FramesFor(1))yield return f;
            foreach(bool help in new[]{true,false})
            {
                StageEvacuationEntry();var v=Variables.Object(Flow);
                foreach(string key in new[]{"EvacFacadeNoticed","EvacNeighborReported","EvacSafeRoute","GasNoticed","GasRetreated","GasReported","YusufPlanStage"})v.Set(key,0);
                foreach(string key in new[]{"EvacAfterHeld","EvacAfterRising","EvacBoxReady","EvacBoxHeld","EvacBoxReturning"})v.Set(key,false);
                foreach(string key in new[]{"EvacAfterAmount","EvacAfterTarget","EvacAfterHold","EvacBoxAmount"})v.Set(key,0f);
                CustomEvent.Trigger(Flow,"RestorePhysicalObjects");
                foreach(var f in WaitPhysical(()=>State("Phase")==31&&!EvacBool("Busy"),"Children gather on landing"))yield return f;
                foreach(var f in FramesFor(.8f))yield return f;string route=help?"help":"staff";EvacFrame(route+"-01-aftershock-start");
                if(help)
                {
                    var noise=Find("Yakından incele · aftershock").GetComponent<CinemachineBasicMultiChannelPerlin>();
                    EvacCheck(noise&&noise.NoiseProfile,"Aftershock shot has an authored noise profile");
                    bool reduced=EvacBool("ReducedMotion");v.Set("ReducedMotion",false);
                    Vector3 previous=Camera.main.transform.position;float travel=0;float angleTravel=0;var previousRotation=Camera.main.transform.rotation;
                    foreach(var f in FramesFor(.6f)){travel+=Vector3.Distance(previous,Camera.main.transform.position);angleTravel+=Quaternion.Angle(previousRotation,Camera.main.transform.rotation);previous=Camera.main.transform.position;previousRotation=Camera.main.transform.rotation;yield return f;}
                    EvacCheck(noise.AmplitudeGain>.9f&&travel>.04f&&angleTravel>1f,"Dialogue is accompanied by actual rendered camera shake: travel="+travel+" angle="+angleTravel);
                    var dust=Find("EVAC · ara sarsıntı tozu ve sesi").GetComponentInChildren<ParticleSystem>(true);
                    EvacCheck(dust.gameObject.activeInHierarchy&&dust.particleCount>0,"Aftershock has visible falling dust");
                    v.Set("ReducedMotion",true);foreach(var f in FramesFor(.2f))yield return f;
                    EvacCheck(noise.AmplitudeGain==0&&dust.gameObject.activeInHierarchy,"Reduced motion stops camera shake and retains the scene cue");
                    v.Set("ReducedMotion",reduced);
                }
                var ada=Find("Ada");
                if(regressions&&help)
                {
                    EvacPress(ada);EvacMove(evacPointer.pressPosition+Vector2.up*Screen.height*.12f);foreach(var f in FramesFor(.8f))yield return f;EvacRelease();
                    EvacCheck(State("AftershockDone")==0&&EvacNumber("EvacAfterAmount")<.01f,"Wrong direction cannot complete protection");
                    EvacPress(ada);EvacMove(evacPointer.pressPosition+Vector2.down*Screen.height*.05f);foreach(var f in FramesFor(.7f))yield return f;
                    EvacCheck(EvacNumber("EvacAfterAmount")>.45f&&EvacNumber("EvacAfterAmount")<.55f,"Half drag gives a half crouch");EvacFrame("help-01b-half-protection");EvacProtectionSurfaceCheck(false);
                    foreach(var f in FramesFor(.2f))yield return f;
                    if(SessionState.GetBool(EvacPoseProbeKey,false)){foreach(var f in EvacPoseProbeSequence())yield return f;yield break;}
                    var foreign=new PointerEventData(EventSystem.current){pointerId=72,position=evacPointer.pressPosition+Vector2.down*Screen.height*.25f,pressPosition=evacPointer.pressPosition};ExecuteEvents.Execute(ada,foreign,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(ada,foreign,ExecuteEvents.dragHandler);ExecuteEvents.Execute(ada,foreign,ExecuteEvents.pointerUpHandler);
                    EvacCheck(Mathf.Abs(EvacNumber("EvacAfterTarget")-.5f)<.01f,"Second touch cannot steal protection");EvacRelease();foreach(var f in FramesFor(.8f))yield return f;
                    EvacCheck(State("AftershockDone")==0&&EvacNumber("EvacAfterHold")==0,"Partial protection is not accepted");
                    EvacPress(ada);EvacMove(evacPointer.pressPosition+Vector2.down*Screen.height*.12f);foreach(var f in FramesFor(.8f))yield return f;EvacButton("Pause");foreach(var f in FramesFor(.3f))yield return f;
                    EvacCheck(EvacBool("Paused")&&!EvacBool("EvacAfterHeld")&&EvacNumber("EvacAfterHold")==0&&State("AftershockDone")==0,"Pause cancels held protection without awarding completion");EvacRelease();EvacButton("Resume");foreach(var f in FramesFor(.8f))yield return f;
                }
                EvacPress(ada);Vector2 start=evacPointer.position;double begin=EditorApplication.timeSinceStartup;Vector3 cameraStart=Camera.main.transform.position;
                while(EditorApplication.timeSinceStartup-begin<.9f){EvacMove(start+Vector2.down*Screen.height*.12f*Mathf.Clamp01((float)(EditorApplication.timeSinceStartup-begin)/.9f));yield return null;}
                foreach(var f in FramesFor(.65f))yield return f;EvacFrame(route+"-02-protected");EvacPhysicalCheck("Protected");
                EvacProtectionSurfaceCheck(true);
                EvacCheck(Vector3.Distance(Camera.main.transform.position,cameraStart)<.05f,"Protection camera keeps its framing during the authored small shake");
                foreach(var f in WaitPhysical(()=>State("AftershockDone")==1&&ReadyIn(""),"Sustained protection and smooth rise"))yield return f;EvacRelease();
                EvacCheck(State("AftershockDone")==1,"Protection completes only after sustained hold");EvacFrame(route+"-03-stairs");
                EvacCheck(Find("Yakından incele · aftershock").GetComponent<CinemachineBasicMultiChannelPerlin>().AmplitudeGain==0,"Aftershock camera shake ends with protection completion");
                EvacCheck(!Find("EVAC · ara sarsıntı tozu ve sesi").GetComponent<AudioSource>().isPlaying&&!Find("EVAC · ara sarsıntı tozu ve sesi").GetComponentInChildren<ParticleSystem>(true).gameObject.activeSelf,"Rumble and dust end with protection completion");
                if(SessionState.GetBool(EvacAftershockOnlyKey,false))yield break;
                EvacFloor(Find("Street_StairsEnd").transform.position);foreach(var f in WaitPhysical(()=>Find("Ada").transform.position.z< -7.1f&&ReadyIn(""),"Descend real stair path"))yield return f;
                foreach(var f in FramesFor(1.2f))yield return f;EvacPhysicalCheck("Courtyard");EvacFrame(route+"-04-neighbor");
                EvacClick(Find("Yusuf"));foreach(var f in WaitPhysical(()=>State("NeighborAsked")==1,"Approach and ask Yusuf"))yield return f;
                EvacCheck(Find("Yusuf’a nasıl destek olalım").activeInHierarchy,"Both neighbor choices are visible");
                EvacFrame(route+"-04b-choice");foreach(var f in FramesFor(.25f))yield return f;
                if(help)
                {
                    EvacButton("NeighborWalk");foreach(var f in WaitPhysical(()=>State("YusufPlanStage")==1,"Help begins with a spatial parking choice"))yield return f;
                    foreach(var f in FramesFor(.7f))yield return f;EvacFrame("help-04c-parking-choice");
                    EvacCheck(!EvacBool("EvacBoxReady")&&State("NeighborTogether")==0,"Help selection does not enable pushing or award cooperation");
                    foreach(var f in FramesFor(.2f))yield return f;
                    EvacClick(Find("YUSUF · merdiven önü"));foreach(var f in FramesFor(.3f))yield return f;
                    EvacCheck(State("YusufPlanStage")==1&&!EvacBool("EvacBoxReady"),"A parking place that blocks the stairs is rejected");EvacFrame("help-04d-stairs-rejected");
                    foreach(var f in FramesFor(.25f))yield return f;
                    EvacButton("Pause");foreach(var f in FramesFor(.2f))yield return f;
                    EvacCheck(State("YusufPlanStage")==1&&PlayerPrefs.GetInt(YanYanaAdventureBuilder.SavePrefix+"physical.YusufPlanStage",-1)==1,"Parking decision survives pause and is checkpointed before pushing");
                    EvacButton("Resume");foreach(var f in FramesFor(.4f))yield return f;
                    EvacClick(Find("Kutuyu geçişin dışına koy"));foreach(var f in WaitPhysical(()=>EvacBool("EvacBoxReady")&&!EvacBool("Busy"),"Chosen alcove unlocks approach to the actual light box"))yield return f;foreach(var f in FramesFor(.9f))yield return f;
                    var box=Find("Yusuf’un önündeki hafif boş kutu");var park=new Vector3(-.4f,-.465f,-9.1f);
                    EvacFrame("help-05-box-contact");
                    EvacCheck(State("NeighborBoxClear")==0&&!EvacBool("EvacBoxHeld"),"Approaching the box does not complete the task");
                    EvacCheck(EvacNumber("AdaRightGripError")<.04f&&EvacNumber("AdaLeftGripError")<.04f,"Both palms touch the box: "+EvacNumber("AdaRightGripError")+", "+EvacNumber("AdaLeftGripError"));
                    EvacPhysicalCheck("Box contact");
                    if(regressions)
                    {
                        foreach(var f in EvacDrag(box,park+Vector3.back*.8f,2.0f))yield return f;
                        EvacCheck(State("NeighborBoxClear")==0,"Off-target release cannot solve the box even when motion is clamped");
                        foreach(var f in WaitPhysical(()=>!EvacBool("EvacBoxReturning"),"Wrong drop returns physically"))yield return f;
                        EvacCheck(Vector3.Distance(box.transform.position,new Vector3(-1.55f,-.48f,-9.1f))<.01f,"Failed drop returns to its grounded start");
                    }
                    bool sawPush=false;var pushCamera=Camera.main.transform.position;var pushAngle=Camera.main.transform.rotation;
                    foreach(var f in EvacDrag(box,park,regressions?.25f:1.8f))
                    {
                        if(!sawPush&&box.transform.position.x> -1.0f){sawPush=true;EvacFrame("help-05b-grounded-push");EvacPhysicalCheck("Box push");EvacCheck(EvacNumber("AdaRightGripError")<.04f&&EvacNumber("AdaLeftGripError")<.04f,"Both palms stay on the moving box");}
                        yield return f;
                    }
                    foreach(var f in WaitPhysical(()=>State("NeighborBoxClear")==1&&ReadyIn(""),"Box physically reaches its parking area and hands release"))
                    {
                        if(!sawPush&&box.transform.position.x> -1.0f&&EvacBool("EvacBoxReady")){sawPush=true;EvacFrame("help-05b-grounded-push");EvacPhysicalCheck("Box push");EvacCheck(EvacNumber("AdaRightGripError")<.04f&&EvacNumber("AdaLeftGripError")<.04f,"Both palms stay on the moving box");}
                        yield return f;
                    }
                    EvacCheck(sawPush,"The box is physically pushed before completion");
                    EvacCheck(evacRenderedBoxFrames>8&&evacLegPenetration<.01f,"Rendered legs stay outside the box: frames="+evacRenderedBoxFrames+" max depth="+evacLegPenetration);
                    EvacCheck(evacRenderedPalmError<.04f,"Palms remain in contact in rendered frames: max error="+evacRenderedPalmError);
                    EvacCheck(evacSoleGap<.025f,"At least one visible shoe sole stays on the floor throughout the push: max gap="+evacSoleGap);
                    EvacCheck(evacSoleBandGap<.035f,"The bottom fifth-percentile shoe surface supports the body: max gap="+evacSoleBandGap);
                    EvacCheck(evacNativeDifference<.002f,"GPU vertex buffer matches authored body throughout sampled push frames: max difference="+evacNativeDifference);
                    EvacCheck(evacNativeSoleGap<.025f,"Native rendered support shoe stays on the visible courtyard surface: max gap="+evacNativeSoleGap);
                    EvacCheck(Vector3.Distance(pushCamera,Camera.main.transform.position)<.03f&&Quaternion.Angle(pushAngle,Camera.main.transform.rotation)<.5f,"Dragging does not change the box camera");
                    EvacCheck(State("NeighborTogether")==0&&State("YusufPlanStage")==3&&!Find("EVAC · avlu çıkışı").activeInHierarchy,"Moving the box alone does not finish help or unlock the exit");
                    EvacFrame("help-06a-passage-needs-check");foreach(var f in FramesFor(.3f))yield return f;
                    EvacClick(Find("Yusuf"));foreach(var f in WaitPhysical(()=>State("YusufPlanStage")==4,"Ask Yusuf and make room for his passage test"))yield return f;
                    foreach(var f in FramesFor(.35f))yield return f;
                    var beforePause=Find("Yusuf").transform.position;EvacButton("Pause");foreach(var f in FramesFor(.25f))yield return f;
                    EvacCheck(State("YusufPlanStage")==3&&State("NeighborTogether")==0&&Vector3.Distance(beforePause,Find("Yusuf").transform.position)<.04f,"Pause cancels unfinished passage without a success award or position jump");
                    EvacButton("Resume");foreach(var f in FramesFor(.4f))yield return f;
                    EvacClick(Find("Yusuf"));foreach(var f in WaitPhysical(()=>State("YusufPlanStage")==4,"An interrupted passage remains retryable"))yield return f;
                    var yusuf=Find("Yusuf");var previous=yusuf.transform.position;float traveled=0,maxJump=0,maxOverlap=0;bool sawCrossing=false;var yusufHit=yusuf.GetComponent<Collider>();
                    foreach(var f in WaitPhysical(()=>State("YusufPlanStage")==5&&ReadyIn(""),"Yusuf actually traverses the cleared opening"))
                    {
                        float distance=Vector3.Distance(previous,yusuf.transform.position);traveled+=distance;maxJump=Mathf.Max(maxJump,distance);previous=yusuf.transform.position;
                        foreach(var wall in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Where(c=>c.name=="EVAC · avlu saksılığı"||c.gameObject==box))
                            if(Physics.ComputePenetration(yusufHit,yusufHit.transform.position,yusufHit.transform.rotation,wall,wall.transform.position,wall.transform.rotation,out _,out float depth))maxOverlap=Mathf.Max(maxOverlap,depth);
                        if(!sawCrossing&&yusuf.transform.position.z< -8.9f){sawCrossing=true;EvacFrame("help-06b-yusuf-crossing");}
                        yield return f;
                    }
                    EvacCheck(sawCrossing&&traveled>1.1f&&maxJump<.30f,"Yusuf walks through the passage without teleporting: travel="+traveled+" max step="+maxJump);
                    EvacCheck(maxOverlap<.035f,"Yusuf stays outside the box and planters throughout passage: max overlap="+maxOverlap);
                    EvacCheck(State("NeighborTogether")==1&&yusuf.GetComponent<StorySiblingFollower>().IsFollowing,"Cooperation is awarded only after Yusuf crosses using his own navigation");EvacFrame("help-06-open-passage");
                }
                else{EvacButton("NeighborTeam");EvacCheck(State("EvacNeighborReported")==0,"Choosing to inform staff does not pretend a report happened");}
                foreach(var f in WaitPhysical(()=>Find("EVAC · avlu çıkışı").activeInHierarchy,"Exit marker is shown after the choice"))yield return f;
                foreach(var f in FramesFor(.15f))yield return f;
                EvacClick(Find("EVAC · avlu çıkışı"));foreach(var f in WaitPhysical(()=>State("Phase")==4&&ReadyIn(""),"Leave courtyard into street"))yield return f;foreach(var f in FramesFor(.8f))yield return f;EvacFrame(route+"-07-street");
                if(regressions&&help){EvacClick(Find("Duvarın açığındaki güvenli adım"));foreach(var f in FramesFor(.25f))yield return f;EvacCheck(State("FacadeReported")==0&&State("EvacSafeRoute")==0,"Walking cue cannot fabricate a hazard report");}
                EvacClick(Find("Cephedeki tehlikeyi güvenli taraftan gör"));foreach(var f in WaitPhysical(()=>State("EvacFacadeNoticed")==1&&ReadyIn(""),"Notice damaged wall from safe point"))yield return f;
                EvacCheck(State("FacadeReported")==0,"Noticing a hazard and telling staff are separate actions");EvacFrame(route+"-08-observed-wall");
                bool sawSupport=false;EvacClick(Find("Park sakini · Eren · sokak güvenlik görevlisi"));foreach(var f in WaitPhysical(()=>State("FacadeReported")==1&&ReadyIn(""),"Approach staff, transmit report, open route",45))
                {
                    if(!help&&!sawSupport&&EvacBool("EvacSupportInTransit")&&State("EvacNeighborReported")==1){sawSupport=true;EvacFrame("staff-08b-support-arrives");EvacSupportFramingCheck();}
                    yield return f;
                }
                EvacCheck(Find("Görevlinin kapattığı cephe şeridi").activeInHierarchy&&!Find("EVAC · bildirimle açılan geçiş").activeInHierarchy,"Report visibly closes the unsafe edge and opens the staffed passage");
                if(!help)EvacCheck(State("EvacNeighborReported")==1&&Vector3.Distance(Find("EVAC · Yusuf’a destek görevlisi").transform.position,Find("Yusuf").transform.position)<1.8f,"Requested support actually reaches Yusuf");
                EvacFrame(route+"-09-staff-response");EvacClick(Find("Duvarın açığındaki güvenli adım"));foreach(var f in WaitPhysical(()=>State("EvacSafeRoute")==1&&ReadyIn(""),"Walk through the opened route"))yield return f;
                EvacFrame(route+"-10-finished");EvacPhysicalCheck("Completed route");
                CustomEvent.Trigger(Flow,"CommitCheckpoint");EvacCheck(PlayerPrefs.GetInt(YanYanaAdventureBuilder.SavePrefix+"physical.EvacSafeRoute",-1)==1,"New route result is persisted by the existing save graph");
                if(help)EvacCheck(PlayerPrefs.GetInt(YanYanaAdventureBuilder.SavePrefix+"physical.YusufPlanStage",-1)==5,"Verified Yusuf passage is persisted separately from box movement");
                foreach(var f in FramesFor(1))yield return f;
            }
            File.AppendAllText(physicalCheckReport,"COMPLETE: both chapter branches, production screen input and normal-time movement. Physical device and child session remain separate.\n");
        }
    }
}

