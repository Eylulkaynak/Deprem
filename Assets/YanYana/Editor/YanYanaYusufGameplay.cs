// Editor migration only. The scene uses existing navigation and native Visual Scripting.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using Unity.VisualScripting;
using Unity.Cinemachine;
using TMPro;
using Deprem.Story;

namespace YanYana.Editor
{
    public static partial class YanYanaAdventureBuilder
    {
        const string YusufGraph = "Yusuf · ihtiyacı dinle, yer seç, geçişi doğrula";
        const string YusufStage = "YusufPlanStage";
        static readonly Vector3 YusufCrossEnd = new Vector3(-1.55f,-.48f,-9.90f);

        [MenuItem("Tools/Yan Yana/Art/Author Meaningful Yusuf Help")]
        public static void AuthorMeaningfulYusufHelp()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying||scene.path!=ScenePath)throw new InvalidOperationException("Open Adventure in Edit Mode.");
            HydrateQuakeContext();
            foreach(string who in new[]{"Ada","Efe"})idleOffsets[who]=cast[who].GetComponentInChildren<Animator>().transform.localPosition;
            neighborChoices=QuakeFind("Yusuf’a nasıl destek olalım").gameObject;
            neighborFollower=cast["Yusuf"].GetComponent<StorySiblingFollower>();
            // Do not rebuild chapter 5: its accepted hand poses, mesh assets and aftershock stay authored.
            var legacy=flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title==EvacPrefix+"oynanış ve sonuçlar");
            var story=flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Kesintisiz macera · gerçek nesne durumları");
            foreach(var e in legacy.graph.units.OfType<CustomEvent>())
                if(EvacRead(legacy.graph,e.name) is string name&&(name=="TalkNeighbor"||name=="EvacBoxComplete"))
                    YusufBind(legacy.graph,e.name,"Yusuf replaced · "+name);
            // The old restore handler cannot start a push before the player has selected a place.
            foreach(var e in legacy.graph.units.OfType<TriggerCustomEvent>())
                if(EvacRead(legacy.graph,e.name) as string=="EvacPrepareBox")YusufBind(legacy.graph,e.name,"YusufResumePlan");
            if(!Variables.Object(flow).IsDefined("YusufPauseRestoreV1"))
            {
                var old=new YanYanaGraphAuthor(legacy);
                foreach(var call in legacy.graph.units.OfType<InvokeMember>().Where(u=>u.member.targetType==typeof(NavMeshAgent)&&u.member.name=="Warp"&&EvacRead(legacy.graph,u.target) as NavMeshAgent==cast["Yusuf"].GetComponent<NavMeshAgent>()).ToArray())
                {
                    var edge=legacy.graph.controlConnections.FirstOrDefault(c=>c.destination==call.enter);if(edge==null)continue;
                    var before=edge.source;legacy.graph.controlConnections.Remove(edge);var realLoad=old.Branch(before,EvacUnpaused(old));old.Link(realLoad.ifTrue,call.enter);
                }
                old.Initial("YusufPauseRestoreV1",true);old.Dirty();
            }
            EditorUtility.SetDirty(legacy);
            foreach(var m in QuakeAll<ScriptMachine>().Where(m=>m.graph.title==YusufGraph||m.graph.title.StartsWith("Yusuf · alan seçimi")).ToArray())UnityEngine.Object.DestroyImmediate(m);
            foreach(var t in QuakeAll<Transform>().Where(t=>t.name.StartsWith("YUSUF · ")).ToArray())if(t)UnityEngine.Object.DestroyImmediate(t.gameObject);
            foreach(var oldShot in QuakeAll<CinemachineCamera>().Where(c=>c.name=="EVAC · Yusuf geçiş planı"||c.name=="EVAC · Yusuf geçiş kontrolü").ToArray())UnityEngine.Object.DestroyImmediate(oldShot.gameObject);
            var g=new YanYanaGraphAuthor(flow,YusufGraph);g.Initial(YusufStage,0);g.Initial("YusufCrossDeadline",0f);
            foreach(var literal in story.graph.units.OfType<Literal>())
                if(literal.value is List<string> keys&&keys.Contains("AftershockDone")&&!keys.Contains(YusufStage))keys.Add(YusufStage);
            if(!Variables.Object(flow).IsDefined("YusufExitGateV1"))
            {
                var original=new YanYanaGraphAuthor(story);
                foreach(var set in story.graph.units.OfType<SetVariable>().Where(s=>EvacRead(story.graph,s.name) as string=="Phase"&&Equals(EvacRead(story.graph,s.input),4)).ToArray())
                {
                    var edge=story.graph.controlConnections.FirstOrDefault(c=>c.destination==set.assign);if(edge==null)continue;
                    var before=edge.source;story.graph.controlConnections.Remove(edge);
                    var gate=original.Branch(before,original.Binary<GreaterOrEqual>(original.Var("NeighborAsked",flow),3));original.Link(gate.ifTrue,set.assign);
                }
                original.Dirty();g.Initial("YusufExitGateV1",true);
            }
            EditorUtility.SetDirty(story);

            var park=QuakeFind("Kutuyu geçişin dışına koy").gameObject;
            var parkHit=park.GetComponent<BoxCollider>();if(!parkHit)parkHit=park.AddComponent<BoxCollider>();parkHit.size=new Vector3(1,8,1);
            var modifier=park.GetComponent<Unity.AI.Navigation.NavMeshModifier>();if(!modifier)modifier=park.AddComponent<Unity.AI.Navigation.NavMeshModifier>();modifier.ignoreFromBuild=true;
            var wrong=Shape("YUSUF · merdiven önü",PrimitiveType.Cube,world.transform,new Vector3(-3.15f,-.462f,-7.65f),new Vector3(.70f,.012f,.62f),mats["YY_mustard"]);
            wrong.AddComponent<BoxCollider>().size=new Vector3(1,8,1);
            wrong.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild=true;
            var shot=EvacShot("Yusuf geçiş planı",new Vector3(-5.9f,5.1f,-12.3f),new Vector3(-1.65f,-.35f,-8.55f),56);shot.Priority=48;
            var crossingShot=EvacShot("Yusuf geçiş kontrolü",new Vector3(1.3f,3.3f,-12.7f),new Vector3(-1.7f,.25f,-9f),60);crossingShot.Priority=48;
            var plan=And(g,EvacPhase(g,3),Is(g,g.Var(YusufStage,flow),1));
            var u=g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,shot.gameObject,plan);
            u=g.Active(u,crossingShot.gameObject,And(g,EvacPhase(g,3),Is(g,g.Var(YusufStage,flow),4)));
            u=g.Active(u,wrong,plan);g.Active(u,park,And(g,EvacPhase(g,3),And(g,g.Binary<GreaterOrEqual>(g.Var(YusufStage,flow),1),g.Binary<LessOrEqual>(g.Var(YusufStage,flow),2))));
            var wrongLabel=YusufAreaLabel(wrong,"Merdiven önü",shot);var parkLabel=YusufAreaLabel(park,"Boş girinti",shot);
            u=g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,wrongLabel,plan);g.Active(u,parkLabel,plan);
            var blends=brain.CustomBlends;if(blends)
            {
                var entries=blends.CustomBlends.Where(b=>b.From!=shot.name&&b.To!=shot.name&&b.From!=crossingShot.name&&b.To!=crossingShot.name).ToList();
                foreach(var view in new[]{shot,crossingShot})foreach(bool into in new[]{true,false})entries.Add(new CinemachineBlenderSettings.CustomBlend{From=into?"**ANY CAMERA**":view.name,To=into?view.name:"**ANY CAMERA**",Blend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0)});
                blends.CustomBlends=entries.ToArray();EditorUtility.SetDirty(blends);
            }
            AuthorYusufAreaInput(park,true);AuthorYusufAreaInput(wrong,false);

            var talk=g.Event("TalkNeighbor");var initial=g.Branch(talk.trigger,And(g,Is(g,g.Var(YusufStage,flow),0),g.Binary<Less>(g.Var("NeighborAsked",flow),3)));
            var p=g.SetVar(initial.ifTrue,"NeighborAsked",1);p=g.Active(p,neighborChoices,true);
            p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,true);
            p=g.Do(p,typeof(StoryPlayerMovement),"FaceTowards",movers["Ada"],new[]{typeof(Vector3)},cast["Yusuf"].transform.position);
            p=Text(g,p,goalText,"1/4 · Yusuf’un ihtiyacını dinle");p=Text(g,p,gestureText,"Birlikte yer açabilir veya görevli çağırabilirsin");
            Text(g,p,lineText,"Yusuf: Kendim yürüyebilirim. Bastonum kutuya takılıyor. Merdiveni kapatmadan yer açabilir misin?");
            var test=g.Branch(initial.ifFalse,And(g,Is(g,g.Var(YusufStage,flow),3),Is(g,g.Var("NeighborBoxClear",flow),1)));g.Send(test.ifTrue,flow,"YusufTestPassage");
            var choice=EvacChoice(g,"NeighborWalk","Geçişi birlikte açalım");var choose=g.Branch(choice,And(g,EvacPhase(g,3),And(g,Is(g,g.Var(YusufStage,flow),0),Is(g,g.Var("NeighborAsked",flow),1))));
            p=g.SetVar(choose.ifTrue,YusufStage,1);p=g.SetVar(p,"NeighborAsked",2);p=g.Active(p,neighborChoices,false);p=YusufPlanPrompt(g,p);g.Send(p,flow,"CommitCheckpoint");
            // Staff remains a real alternative; its existing listener walks to and reports to Eren.
            // Only rebind the help button above, never the staff button.

            var pick=g.Event("YusufChooseParking");var pickAllowed=g.Branch(pick.trigger,And(g,plan,EvacUnpaused(g)));
            p=g.SetVar(pickAllowed.ifTrue,YusufStage,2);p=g.Send(p,flow,"EvacPrepareBox");p=Text(g,p,goalText,"3/4 · Kutuyu seçtiğin yere kaydır");g.Send(p,flow,"CommitCheckpoint");
            var bad=g.Event("YusufRejectParking");var badAllowed=g.Branch(bad.trigger,And(g,plan,EvacUnpaused(g)));
            p=Text(g,badAllowed.ifTrue,goalText,"Merdiven önü açık kalmalı");Text(g,p,lineText,"Yusuf: Orası merdivenden inenlerin yolu. Kutu için geçişin dışındaki boş girintiyi seçelim.");

            var box=QuakeFind("Yusuf’un önündeki hafif boş kutu").gameObject;
            var complete=g.Event("EvacBoxComplete",true);var valid=g.Branch(complete.trigger,And(g,Is(g,g.Var(YusufStage,flow),2),g.Binary<Less>(g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},g.Get(typeof(Transform),"position",box.transform),EvacBoxPark).result,.015f)));
            p=g.SetVar(valid.ifTrue,"EvacBoxSettling",false);p=g.SetVar(p,"Busy",true);p=g.SetVar(p,"EvacBoxHeld",false);p=g.SetVar(p,"EvacBoxReady",false);p=g.SetVar(p,"NeighborBoxClear",1);p=g.SetVar(p,"NeighborTogether",0);p=g.SetVar(p,"NeighborAsked",2);p=g.SetVar(p,YusufStage,3);
            var stood=g.Add(new WaitUntilUnit());g.Bind(stood.condition,g.Binary<Less>(g.Var("EvacBoxAmount",flow),.01f));g.Link(p,stood.enter);
            p=g.SetVar(stood.exit,"EvacBoxBacking",true);var backed=g.Add(new WaitUntilUnit());g.Bind(backed.condition,g.Binary<Less>(g.Get(typeof(Vector3),"x",g.Get(typeof(Transform),"position",cast["Ada"].transform)),EvacBoxPark.x-.905f));g.Link(p,backed.enter);
            p=g.SetVar(backed.exit,"EvacBoxBacking",false);p=EvacReleaseBoxBody(g,p);p=g.SetVar(p,"Busy",false);p=YusufCheckPrompt(g,p);g.Send(p,flow,"CommitCheckpoint");
            AuthorYusufPassageCheck(g);

            var resume=g.Event("YusufResumePlan");var stillPlanning=g.Branch(resume.trigger,Is(g,g.Var(YusufStage,flow),1));YusufPlanPrompt(g,stillPlanning.ifTrue);
            var stillPushing=g.Branch(stillPlanning.ifFalse,And(g,Is(g,g.Var("NeighborBoxClear",flow),0),Is(g,g.Var(YusufStage,flow),2)));g.Send(stillPushing.ifTrue,flow,"EvacPrepareBox");
            var checkNeeded=g.Branch(stillPushing.ifFalse,And(g,Is(g,g.Var("NeighborBoxClear",flow),1),Is(g,g.Var("NeighborTogether",flow),0)));
            p=g.SetVar(checkNeeded.ifTrue,YusufStage,3);p=YusufCheckPrompt(g,p);g.SetVar(p,"Busy",false);
            var restored=g.Event("RestorePhysicalObjects");var fresh=g.Branch(restored.trigger,Is(g,g.Var("NeighborAsked",flow),0));g.SetVar(fresh.ifTrue,YusufStage,0);
            var known=g.Branch(fresh.ifFalse,Is(g,g.Var("NeighborTogether",flow),1));g.SetVar(known.ifTrue,YusufStage,5);
            var continued=g.Event("ResumePhysicalPhase",true);var resumed=g.Wait(continued.trigger,.5f);
            var ongoing=g.Branch(resumed,And(g,EvacPhase(g,3),Is(g,g.Var("NeighborAsked",flow),2)));g.Send(ongoing.ifTrue,flow,"YusufResumePlan");
            g.Dirty();park.SetActive(false);wrong.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("YUSUF_PLAN_AUTHORED: separate spatial choice, physical push and actual passage verification; gameplay review required.");
        }

        static void YusufBind(FlowGraph graph,ValueInput input,object value)
        {
            foreach(var c in graph.valueConnections.Where(c=>c.destination==input).ToArray())graph.valueConnections.Remove(c);
            input.unit.defaultValues[input.key]=value;
        }
        static GameObject YusufAreaLabel(GameObject area,string caption,CinemachineCamera shot)
        {
            var towardsView=Vector3.ProjectOnPlane(-shot.transform.forward,Vector3.up).normalized;
            var go=Group("YUSUF · "+caption+" etiketi",world.transform,area.transform.position+towardsView*.58f+Vector3.up*.045f);go.transform.rotation=shot.transform.rotation;
            var label=go.AddComponent<TextMeshPro>();label.font=font;label.fontSize=1.8f;label.text=caption;label.color=Hex("#173B3C");label.alignment=TextAlignmentOptions.Center;label.rectTransform.sizeDelta=new Vector2(1.8f,.5f);label.raycastTarget=false;
            go.SetActive(false);return go;
        }
        static void AuthorYusufAreaInput(GameObject area,bool suitable)
        {
            var g=new YanYanaGraphAuthor(area,"Yusuf · alan seçimi · "+area.name);var click=g.Add(new OnPointerClick());g.Bind(click.target,area);
            var allowed=g.Branch(click.trigger,And(g,EvacUnpaused(g),And(g,EvacPhase(g,3),Is(g,g.Var(YusufStage,flow),1))));
            g.Send(allowed.ifTrue,flow,suitable?"YusufChooseParking":"YusufRejectParking");g.Dirty();
        }
        static ControlOutput YusufPlanPrompt(YanYanaGraphAuthor g,ControlOutput p)
        {
            p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,true);
            p=Text(g,p,goalText,"2/4 · Kutunun yerini seç");p=Text(g,p,gestureText,"Yerdeki iki alandan uygun olana dokun");
            return Text(g,p,lineText,"Ada: Kutuyu çekmeden önce yerini seçelim. Hem Yusuf’un geçidi hem merdiven önü açık kalmalı.");
        }
        static ControlOutput YusufCheckPrompt(YanYanaGraphAuthor g,ControlOutput p)
        {
            p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,false);
            p=Text(g,p,goalText,"4/4 · Yusuf’a geçişi sor");p=Text(g,p,gestureText,"Yusuf’a dokun · geçebildiğini birlikte görelim");
            return Text(g,p,lineText,"Ada: Kutu kenarda. Yusuf, bastonun için yeterli yer açıldı mı? Hazırsan geçişi deneyelim.");
        }
        static void AuthorYusufPassageCheck(YanYanaGraphAuthor g)
        {
            var actor=cast["Yusuf"];var agent=actor.GetComponent<NavMeshAgent>();
            var begin=g.Event("YusufTestPassage",true);var allowed=g.Branch(begin.trigger,And(g,EvacUnpaused(g),And(g,Is(g,g.Var("Busy",flow),false),And(g,Is(g,g.Var(YusufStage,flow),3),Is(g,g.Var("NeighborBoxClear",flow),1)))));
            var p=g.SetVar(allowed.ifTrue,"Busy",true);p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",follower,OneBool,true);
            p=Text(g,p,gestureText,"Ada ve Efe geçişte yer açıyor");p=WalkAndWait(g,p,movers["Ada"],new Vector3(-2.6f,-.48f,-9.7f),.20f);
            p=g.SetVar(p,YusufStage,4);p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,true);
            p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",neighborFollower,OneBool,false);p=g.Set(p,typeof(NavMeshAgent),"stoppingDistance",agent,.08f);p=g.Set(p,typeof(NavMeshAgent),"isStopped",agent,false);
            p=g.SetVar(p,"YusufCrossDeadline",Sum(g,g.Get(typeof(Time),"time"),12f));
            var move=g.Call(typeof(NavMeshAgent),"SetDestination",agent,new[]{typeof(Vector3)},YusufCrossEnd);g.Link(p,move.enter);
            var accepted=g.Branch(move.exit,move.result);g.Send(accepted.ifFalse,flow,"YusufPassageRetry");
            p=Text(g,accepted.ifTrue,goalText,"Yusuf geçişi deniyor");p=Text(g,p,gestureText,"Bastonuyla birlikte geçişten çıkmasını bekle");Text(g,p,lineText,"Yusuf: Şimdi kendim deneyebilirim. Geçene kadar yanımda kalın.");
            var checking=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,EvacUnpaused(g),Is(g,g.Var(YusufStage,flow),4)));
            var reached=g.Branch(checking.ifTrue,g.Binary<Less>(g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},g.Get(typeof(Transform),"position",actor.transform),YusufCrossEnd).result,.20f));g.Send(reached.ifTrue,flow,"YusufPassageConfirmed");
            var timeout=g.Branch(reached.ifFalse,g.Binary<Greater>(g.Get(typeof(Time),"time"),g.Var("YusufCrossDeadline",flow)));g.Send(timeout.ifTrue,flow,"YusufPassageRetry");
            var done=g.Event("YusufPassageConfirmed");var once=g.Branch(done.trigger,Is(g,g.Var(YusufStage,flow),4));
            p=g.Do(once.ifTrue,typeof(NavMeshAgent),"ResetPath",agent,NoArgs);p=g.Set(p,typeof(NavMeshAgent),"stoppingDistance",agent,1.25f);
            p=g.SetVar(p,YusufStage,5);p=g.SetVar(p,"NeighborTogether",1);p=g.SetVar(p,"NeighborAsked",4);p=g.SetVar(p,"Busy",false);
            p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,false);p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",follower,OneBool,true);p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",neighborFollower,OneBool,true);
            p=Text(g,p,goalText,"Geçiş denendi · birlikte ilerleyin");p=Text(g,p,lineText,"Yusuf: Bastonum takılmadan geçebildim. Bana sorup yolu açık tuttuğunuz için teşekkür ederim.");g.Send(p,flow,"CommitCheckpoint");
            var retry=g.Event("YusufPassageRetry");p=g.Do(retry.trigger,typeof(NavMeshAgent),"ResetPath",agent,NoArgs);p=g.Set(p,typeof(NavMeshAgent),"stoppingDistance",agent,1.25f);p=g.SetVar(p,YusufStage,3);p=g.SetVar(p,"Busy",false);p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,false);
            p=YusufCheckPrompt(g,p);Text(g,p,lineText,"Yusuf: Henüz geçişten çıkamadım. Biraz yer açıp yeniden deneyelim.");
        }
    }
}
