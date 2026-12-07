// Focused Editor migration: chapter 5 uses scene graphs and existing native managers.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Events;
using UnityEditor.Animations;
using Deprem.Accessibility;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Unity.AI.Navigation;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Unity.VisualScripting;
using Unity.Cinemachine;
using Deprem.Story;

namespace YanYana.Editor
{
    public static partial class YanYanaAdventureBuilder
    {
        const string EvacPrefix = "Birlikte dışarı · ";
        static readonly Vector3 EvacBoxStart = new Vector3(-1.55f,-.48f,-9.1f);
        static readonly Vector3 EvacBoxPark = new Vector3(-.40f,-.48f,-9.1f);
        static readonly Vector3 EvacStaffPlace = new Vector3(-3.6f,-.48f,-11.8f);
        internal static readonly Vector3 EvacStairEye = new Vector3(-5.38f, 3.05f, -11.20f);
        internal static readonly Vector3 EvacStairFocus = new Vector3(-3.06f, .24f, -5.95f);
        internal static readonly Vector3 EvacCrossingEye = new Vector3(-5.45f, 2.4f, -3.6f);
        internal static readonly Vector3 EvacCrossingFocus = new Vector3(-5.42f, .32f, -11.55f);
        static readonly Vector3 EvacRouteEnd = new Vector3(-4.3f,-.48f,-14.0f);
        static ValueOutput EvacPhase(YanYanaGraphAuthor g,int phase)=>Is(g,g.Var("Phase",flow),phase);
        static ValueOutput EvacNear(YanYanaGraphAuthor g,object point,float distance)=>g.Binary<Less>(g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},g.Get(typeof(Transform),"position",cast["Ada"].transform),point).result,distance);
        static ValueOutput EvacUnpaused(YanYanaGraphAuthor g)=>Is(g,g.Var("Paused",flow),false);
        static object EvacRead(FlowGraph graph,ValueInput port)=>port.unit.defaultValues.TryGetValue(port.key,out var value)?value:(graph.valueConnections.FirstOrDefault(c=>c.destination==port)?.source.unit as Literal)?.value;

        [MenuItem("Tools/Yan Yana/Art/Author Together Outside Gameplay")]
        public static void ApplyTogetherOutsideGameplay()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying||scene.path!=ScenePath)throw new InvalidOperationException("Open Adventure in Edit Mode.");
            System.IO.Directory.CreateDirectory("ClientExports/YanYana/Reports");
            HydrateQuakeContext();CalibrateCoverOffsets();
            foreach(var t in QuakeAll<Transform>().Where(t=>t.name.StartsWith("Street_")))street[t.name.Substring(7)]=t;
            neighborChoices=QuakeFind("Yusuf’a nasıl destek olalım").gameObject;
            facadeBarrier=QuakeFind("Görevlinin kapattığı cephe şeridi").gameObject;
            neighborFollower=cast["Yusuf"].GetComponent<StorySiblingFollower>();
            Serialized(neighborFollower,"target",cast["Efe"].transform);var followerSettings=new SerializedObject(neighborFollower);followerSettings.FindProperty("followDistance").floatValue=1.25f;followerSettings.ApplyModifiedPropertiesWithoutUndo();
            var original=flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Kesintisiz macera · gerçek nesne durumları");
            Undo.RecordObject(original,"Repair evacuation interactions");
            foreach(var ev in original.graph.units.OfType<CustomEvent>())
                if(EvacRead(original.graph,ev.name) is string name&&new[]{"ProtectAftershock","TalkNeighbor","ReportFacade","WalkOpenWallRoute"}.Contains(name))ev.defaultValues[ev.name.key]="Superseded evacuation "+name;
            foreach(var ev in original.graph.units.OfType<BoltUnityEvent>())
                if(EvacRead(original.graph,ev.name) is string name&&new[]{"NeighborWalk","NeighborTeam"}.Contains(name))ev.defaultValues[ev.name.key]="Superseded evacuation "+name;
            EditorUtility.SetDirty(original);
            foreach(var machine in QuakeAll<ScriptMachine>().Where(m=>m.graph.title.StartsWith(EvacPrefix)||new[]{"Hafif kutuyu yolun dışına taşı; Yusuf kendi yürür","Artçıda yürümeyi bırakıp yeniden korun","Artçıda iki çocuğun korunmasını birlikte göster"}.Contains(m.graph.title)).ToArray())UnityEngine.Object.DestroyImmediate(machine);
            foreach(var t in QuakeAll<Transform>().Where(t=>(t.name.StartsWith("EVAC · ")||t.name.StartsWith("KKTC_Evac_"))).ToArray())if(t)UnityEngine.Object.DestroyImmediate(t.gameObject);
            var g=new YanYanaGraphAuthor(flow,EvacPrefix+"oynanış ve sonuçlar");
            foreach(var key in new[]{"EvacFacadeNoticed","EvacNeighborReported","EvacSafeRoute"})
            {
                if(!Variables.Object(flow).IsDefined(key))g.Initial(key,0);
                foreach(var literal in original.graph.units.OfType<Literal>())if(literal.value is List<string> keys&&keys.Contains("AftershockDone")&&!keys.Contains(key))keys.Add(key);
            }
            BindStreetSaveState(flow);
            foreach(var key in new[]{"EvacBoxReady","EvacBoxHeld","EvacBoxReturning","EvacBoxSettling","EvacBoxBacking","EvacAfterHeld","EvacAfterRising"})g.Initial(key,false);
            foreach(var key in new[]{"EvacAfterAmount","EvacAfterTarget","EvacAfterHold","EvacBoxAmount","EvacBoxPointerX"})g.Initial(key,0f);
            g.Initial("EvacBoxTargetX",EvacBoxStart.x);g.Initial("EvacSupportInTransit",false);
            g.Initial("EvacFinger",-999);g.Initial("EvacAfterFinger",-999);g.Initial("EvacBoxPointerStart",Vector2.zero);g.Initial("EvacBoxStartX",0f);
            CalibrateEvacuationCoverFloor();
            AuthorEvacuationPushAnimation();
            MountApartmentExitLight();
            AuthorEvacuationCameras(g);
            AuthorEvacuationBox(g);
            AuthorEvacuationAftershock(g);
            AuthorEvacuationSoleAlignment(g);
            AuthorEvacuationReports(g);
            AuthorEvacuationLabels(g);
            YanYanaInterfaceArtDirection.ExtendActionCaption(flow);
            YanYanaInterfaceArtDirection.SynchronizeWallObjective(flow);
            GateEvacuationCompletion(original,g);
            RepairEvacuationNavigation();
            g.Dirty();RefreshPresentationPause();
            var linker=System.Xml.Linq.XDocument.Load(Root+"link.xml");var assembly=linker.Root.Elements("assembly").Single(e=>(string)e.Attribute("fullname")=="Assembly-CSharp");
            if(!assembly.Elements("type").Any(e=>(string)e.Attribute("fullname")==typeof(ReadingFreeYanYanaGuide).FullName))
            {assembly.Add(new System.Xml.Linq.XElement("type",new System.Xml.Linq.XAttribute("fullname",typeof(ReadingFreeYanYanaGuide).FullName),new System.Xml.Linq.XAttribute("preserve","all")));linker.Save(Root+"link.xml");}
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Debug.Log("TOGETHER OUTSIDE: grounded box, held protection, real staff reports and gated route authored; play review required.");
        }
        static void RepairEvacuationNavigation()
        {
            // Touch markers are interface surfaces, never raised walking geometry.
            Physics.SyncTransforms();
            foreach(var ring in QuakeAll<Transform>().Where(t=>t.name=="Açık rota halkası"))
            {
                var marker=ring.parent.gameObject;var modifier=marker.GetComponent<NavMeshModifier>()??marker.AddComponent<NavMeshModifier>();modifier.ignoreFromBuild=true;
                var ground=Physics.RaycastAll(marker.transform.position+Vector3.up,Vector3.down,2f).Where(h=>h.collider.name.StartsWith("COLLIDER_")&&h.normal.y>.8f).OrderBy(h=>h.distance).FirstOrDefault();
                if(ground.collider){var position=marker.transform.position;position.y=ground.point.y+.002f;marker.transform.position=position;}
                ring.localPosition=Vector3.up*.007f;var scale=ring.localScale;scale.y=.003f;ring.localScale=scale;
                foreach(Transform footprint in marker.transform)if(footprint.name.StartsWith("Adım izi")){var position=footprint.localPosition;position.y=.014f;footprint.localPosition=position;scale=footprint.localScale;scale.y=.003f;footprint.localScale=scale;}
            }
            var surface=world.GetComponent<NavMeshSurface>();var saved=surface.navMeshData;surface.BuildNavMesh();var generated=surface.navMeshData;
            if(!generated)throw new InvalidOperationException("Evacuation navigation did not bake.");
            if(saved&&saved!=generated){surface.RemoveData();EditorUtility.CopySerialized(generated,saved);surface.navMeshData=saved;surface.AddData();EditorUtility.SetDirty(saved);UnityEngine.Object.DestroyImmediate(generated);}
            var helper=QuakeFind("EVAC · Yusuf’a destek görevlisi").GetComponent<NavMeshAgent>();
            if(NavMesh.SamplePosition(helper.transform.position,out var hit,1f,NavMesh.AllAreas))helper.baseOffset=helper.transform.position.y-hit.position.y;
        }

        static CinemachineCamera EvacShot(string name,Vector3 eye,Vector3 focus,float fov)
        {
            var go=Group("EVAC · "+name,presentation.transform,eye);go.transform.LookAt(focus);
            var c=go.AddComponent<CinemachineCamera>();var lens=c.Lens;lens.ModeOverride=LensSettings.OverrideModes.Perspective;lens.FieldOfView=fov;lens.NearClipPlane=.05f;lens.FarClipPlane=70;c.Lens=lens;c.Priority=45;go.SetActive(false);return c;
        }
        static void AuthorEvacuationCameras(YanYanaGraphAuthor g)
        {
            var stair=EvacShot("merdiven",EvacStairEye,EvacStairFocus,56);
            var court=EvacShot("Yusuf ve kutu",new Vector3(-6.3f,2.5f,-11.8f),new Vector3(-1.9f,.45f,-8.9f),54);
            var streetView=EvacShot("bildirim ve geçiş",EvacCrossingEye,EvacCrossingFocus,67);
            var after=QuakeFind("Yakından incele · aftershock").GetComponent<CinemachineCamera>();after.Priority=46;
            // A fixed landing shot prevents head-height changes from swinging the camera during a drag.
            after.transform.position=new Vector3(-3.1f,1.75f,-1.3f);after.transform.LookAt(new Vector3(-2.75f,.5f,-4.4f));var lens=after.Lens;lens.FieldOfView=60;after.Lens=lens;
            var z=g.Get(typeof(Vector3),"z",g.Get(typeof(Transform),"position",cast["Ada"].transform));
            var p=g.Add(new Unity.VisualScripting.LateUpdate()).trigger;
            p=g.Active(p,after.gameObject,EvacPhase(g,31));
            p=g.Active(p,stair.gameObject,And(g,EvacPhase(g,3),g.Binary<Greater>(z,-7.2f)));
            p=g.Active(p,court.gameObject,Or(g,g.Var("EvacSupportInTransit",flow),And(g,EvacPhase(g,3),g.Binary<LessOrEqual>(z,-7.2f))));
            p=g.Active(p,streetView.gameObject,And(g,And(g,EvacPhase(g,4),Is(g,g.Var("EvacSafeRoute",flow),0)),Is(g,g.Var("EvacSupportInTransit",flow),false)));
            var blends=brain.CustomBlends;
            if(blends)
            {
                Undo.RecordObject(blends,"Stable chapter 5 interaction cuts");var entries=blends.CustomBlends.ToList();
                var names=new[]{stair.name,court.name,streetView.name,after.name};
                entries.RemoveAll(b=>names.Contains(b.From)||names.Contains(b.To));
                foreach(string name in names){entries.Add(new CinemachineBlenderSettings.CustomBlend{From="**ANY CAMERA**",To=name,Blend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0)});entries.Add(new CinemachineBlenderSettings.CustomBlend{From=name,To="**ANY CAMERA**",Blend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0)});}
                blends.CustomBlends=entries.ToArray();EditorUtility.SetDirty(blends);
            }
        }
        static void AuthorEvacuationBox(YanYanaGraphAuthor g)
        {
            var box=QuakeFind("Yusuf’un önündeki hafif boş kutu").gameObject;Undo.RecordObject(box.transform,"Ground Yusuf's light box");box.transform.position=EvacBoxStart;box.transform.localScale=new Vector3(1.6f,3.8f,1.6f);
            foreach(var renderer in box.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=renderer.name=="Tape"?mats["YY_cream"]:Mat("YY_EvacCardboard","#B6814C");
            var hit=box.GetComponent<BoxCollider>();hit.center=Vector3.up*.13f;hit.size=new Vector3(.38f,.27f,.28f);
            var obstacle=box.GetComponent<NavMeshObstacle>();if(!obstacle)obstacle=box.AddComponent<NavMeshObstacle>();obstacle.shape=NavMeshObstacleShape.Box;obstacle.center=hit.center;obstacle.size=hit.size;obstacle.carving=true;obstacle.carveOnlyStationary=false;
            // The short alcove has a real narrow opening for Yusuf's cane, rather than an arbitrary obstacle in an empty square.
            foreach(float railX in new[]{-2.20f,-.9f})
            {
                var rail=Shape("EVAC · avlu saksılığı",PrimitiveType.Cube,world.transform,new Vector3(railX,-.20f,-8.05f),new Vector3(.30f,.56f,1.22f),mats["YY_cream"],true);
                var nav=rail.AddComponent<NavMeshObstacle>();nav.shape=NavMeshObstacleShape.Box;nav.size=Vector3.one;nav.carving=true;
                Shape("EVAC · saksılık toprağı",PrimitiveType.Cube,rail.transform,new Vector3(0,.51f,0),new Vector3(.83f,.025f,.88f),mats["YY_terracotta"]);
            }
            var parking=QuakeFind("Kutuyu geçişin dışına koy");parking.position=EvacBoxPark+Vector3.up*.009f;parking.localScale=new Vector3(.70f,.012f,.62f);
            parking.GetComponent<Renderer>().sharedMaterial=mats["YY_mustard"];
            cast["Yusuf"].transform.position=new Vector3(-1.55f,-.48f,-8.10f);
            foreach(var machine in cast["Yusuf"].GetComponents<ScriptMachine>().Where(m=>m.graph.title=="Yakından etkileşim · TalkNeighbor").ToArray())UnityEngine.Object.DestroyImmediate(machine);
            ApproachEvent(cast["Yusuf"],new Vector3(-2.55f,-.48f,-8.75f),"TalkNeighbor",3);
            var notice=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,And(g,EvacPhase(g,3),Is(g,g.Var("NeighborAsked",flow),0)),g.Binary<Less>(g.Get(typeof(Vector3),"z",g.Get(typeof(Transform),"position",cast["Ada"].transform)),-7.2f)));
            var noticed=Text(g,notice.ifTrue,goalText,"Yusuf’un yanına git");noticed=Text(g,noticed,gestureText,"Yusuf’a dokun");Text(g,noticed,lineText,"Yusuf: Bu kutu bastonumun geçişini kapatıyor. Yardım eder misiniz?");
            var talk=g.Event("TalkNeighbor");var fresh=g.Branch(talk.trigger,And(g,Is(g,g.Var("NeighborBoxClear",flow),0),g.Binary<Less>(g.Var("NeighborAsked",flow),3)));
            var p=g.SetVar(fresh.ifTrue,"NeighborAsked",1);p=g.Active(p,neighborChoices,true);p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,true);p=g.Do(p,typeof(StoryPlayerMovement),"FaceTowards",movers["Ada"],new[]{typeof(Vector3)},cast["Yusuf"].transform.position);p=Text(g,p,goalText,"Yusuf’a nasıl destek olalım?");Text(g,p,lineText,"Yusuf: Bu hafif boş kutu bastonumun geçişini kapatıyor. Birlikte açabiliriz ya da görevliyi çağırabilirsin.");
            g.Send(EvacChoice(g,"NeighborWalk","Kutuyu kaydır"),flow,"EvacPrepareBox");
            var prep=g.Event("EvacPrepareBox",true);p=g.Active(prep.trigger,neighborChoices,false);p=g.SetVar(p,"NeighborAsked",2);p=g.SetVar(p,"Busy",true);p=Text(g,p,goalText,"Kutuyu boş alana kaydır");p=Text(g,p,gestureText,"Kutuyu tut · işaretli yere sürükle · bırak");
            p=WalkAndWait(g,p,movers["Ada"],EvacBoxStart+Vector3.left*.78f,.18f);p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,true);p=g.Do(p,typeof(StoryPlayerMovement),"FaceTowards",movers["Ada"],new[]{typeof(Vector3)},EvacBoxStart);p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",follower,OneBool,false);p=g.SetVar(p,"EvacBoxLastX",g.Get(typeof(Vector3),"x",g.Get(typeof(Transform),"position",cast["Ada"].transform)));p=g.Set(p,typeof(Behaviour),"enabled",movers["Ada"],false);p=g.SetVar(p,"EvacBoxReady",true);g.SetVar(p,"Busy",false);
            p=g.Active(EvacChoice(g,"NeighborTeam","Görevliye haber ver"),neighborChoices,false);p=g.SetVar(p,"NeighborAsked",3);p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,false);p=Text(g,p,goalText,"Yusuf için görevliyi çağır");p=Text(g,p,lineText,"Ada: Merdivenin ilerisindeki turuncu yelekli görevliye haber vereceğim.");p=Text(g,p,gestureText,"Görevliye dokun · Yusuf’un yerini bildir");g.Send(p,flow,"CommitCheckpoint");
            var input=new YanYanaGraphAuthor(box,EvacPrefix+"zeminde kontrollü kutu");
            object Allowed()=>And(input,And(input,EvacPhase(input,3),And(input,EvacUnpaused(input),Is(input,input.Var("EvacBoxSettling",flow),false))),And(input,And(input,input.Var("EvacBoxReady",flow),Is(input,input.Var("EvacBoxReturning",flow),false)),Is(input,input.Var("NeighborBoxClear",flow),0)));
            var down=input.Add(new OnPointerDown());input.Bind(down.target,box);var start=input.Branch(down.trigger,And(input,Allowed(),Is(input,input.Var("EvacBoxHeld",flow),false)));
            p=input.SetVar(start.ifTrue,"EvacFinger",input.Get(typeof(PointerEventData),"pointerId",down.data),flow);p=input.SetVar(p,"EvacBoxHeld",true,flow);p=input.SetVar(p,"EvacBoxPointerStart",input.Get(typeof(PointerEventData),"position",down.data),flow);p=input.SetVar(p,"EvacBoxStartX",input.Get(typeof(Vector3),"x",input.Get(typeof(Transform),"position",box.transform)),flow);
            p=input.SetVar(p,"EvacBoxTargetX",input.Var("EvacBoxStartX",flow),flow);
            var origin=PointerOnPlane(input,p,down.data,EvacBoxStart.y+.2f);input.SetVar(origin.path,"EvacBoxPointerX",input.Get(typeof(Vector3),"x",origin.point),flow);
            var drag=input.Add(new OnDrag());input.Bind(drag.target,box);var valid=input.Branch(drag.trigger,And(input,Allowed(),And(input,input.Var("EvacBoxHeld",flow),Is(input,input.Var("EvacFinger",flow),input.Get(typeof(PointerEventData),"pointerId",drag.data)))));
            var at=PointerOnPlane(input,valid.ifTrue,drag.data,EvacBoxStart.y+.2f);var x=Sum(input,input.Var("EvacBoxStartX",flow),input.Binary<ScalarSubtract>(input.Get(typeof(Vector3),"x",at.point),input.Var("EvacBoxPointerX",flow)));var clamp=input.Call(typeof(Mathf),"Clamp",null,new[]{typeof(float),typeof(float),typeof(float)},x,EvacBoxStart.x,EvacBoxPark.x).result;
            input.SetVar(at.path,"EvacBoxTargetX",clamp,flow);
            var pushing=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,Or(g,g.Var("EvacBoxHeld",flow),g.Var("EvacBoxSettling",flow)),EvacUnpaused(g)));
            g.Set(pushing.ifTrue,typeof(Transform),"position",box.transform,g.Call(typeof(Vector3),"MoveTowards",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},g.Get(typeof(Transform),"position",box.transform),V3(g,g.Var("EvacBoxTargetX",flow),EvacBoxStart.y,EvacBoxStart.z),g.Binary<ScalarMultiply>(g.Get(typeof(Time),"deltaTime"),.32f)).result);
            var drop=input.Add(new OnEndDrag());input.Bind(drop.target,box);var ends=input.Branch(drop.trigger,And(input,Allowed(),And(input,input.Var("EvacBoxHeld",flow),Is(input,input.Var("EvacFinger",flow),input.Get(typeof(PointerEventData),"pointerId",drop.data)))));
            p=input.SetVar(ends.ifTrue,"EvacBoxHeld",false,flow);var rawDrop=PointerOnPlane(input,p,drop.data,EvacBoxStart.y+.015f);
            var rawX=input.Call(typeof(Mathf),"Abs",null,OneFloat,input.Binary<ScalarSubtract>(input.Get(typeof(Vector3),"x",rawDrop.point),EvacBoxPark.x)).result;
            var rawZ=input.Call(typeof(Mathf),"Abs",null,OneFloat,input.Binary<ScalarSubtract>(input.Get(typeof(Vector3),"z",rawDrop.point),EvacBoxPark.z)).result;
            var fits=input.Branch(rawDrop.path,And(input,input.Binary<LessOrEqual>(rawX,.37f),input.Binary<LessOrEqual>(rawZ,.33f)));
            input.Send(fits.ifTrue,flow,"EvacBoxPlaceRequest");input.Send(fits.ifFalse,flow,"EvacBoxReset");
            var up=input.Add(new OnPointerUp());input.Bind(up.target,box);var released=input.Branch(up.trigger,And(input,And(input,Allowed(),input.Var("EvacBoxHeld",flow)),And(input,Is(input,input.Get(typeof(PointerEventData),"dragging",up.data),false),Is(input,input.Var("EvacFinger",flow),input.Get(typeof(PointerEventData),"pointerId",up.data)))));input.Send(released.ifTrue,flow,"EvacBoxReset");input.Dirty();
            var reset=g.Event("EvacBoxReset");p=g.SetVar(reset.trigger,"EvacBoxHeld",false);p=g.SetVar(p,"EvacBoxReturning",true);Text(g,p,lineText,"Kutuyu işaretli boş alana kadar kaydırıp bırak.");
            var returning=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,g.Var("EvacBoxReturning",flow),EvacUnpaused(g)));
            p=g.Set(returning.ifTrue,typeof(Transform),"position",box.transform,g.Call(typeof(Vector3),"MoveTowards",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},g.Get(typeof(Transform),"position",box.transform),EvacBoxStart,g.Binary<ScalarMultiply>(g.Get(typeof(Time),"deltaTime"),.32f)).result);
            var returned=g.Branch(p,g.Binary<Less>(g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},g.Get(typeof(Transform),"position",box.transform),EvacBoxStart).result,.005f));g.SetVar(returned.ifTrue,"EvacBoxReturning",false);
            var placing=g.Event("EvacBoxPlaceRequest");p=g.SetVar(placing.trigger,"EvacBoxSettling",true);p=g.SetVar(p,"EvacBoxTargetX",EvacBoxPark.x);g.SetVar(p,"Busy",true);
            var parked=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,And(g,g.Var("EvacBoxSettling",flow),EvacUnpaused(g)),g.Binary<Less>(g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},g.Get(typeof(Transform),"position",box.transform),EvacBoxPark).result,.005f)));g.Send(parked.ifTrue,flow,"EvacBoxComplete");
            var done=g.Event("EvacBoxComplete",true);p=g.SetVar(done.trigger,"EvacBoxSettling",false);p=g.SetVar(p,"Busy",true);p=g.SetVar(p,"EvacBoxHeld",false);p=g.SetVar(p,"EvacBoxReady",false);p=g.Set(p,typeof(Transform),"position",box.transform,EvacBoxPark);p=g.SetVar(p,"NeighborBoxClear",1);p=g.SetVar(p,"NeighborTogether",1);p=g.SetVar(p,"NeighborAsked",4);
            var stood=g.Add(new WaitUntilUnit());g.Bind(stood.condition,g.Binary<Less>(g.Var("EvacBoxAmount",flow),.01f));g.Link(p,stood.enter);p=g.SetVar(stood.exit,"EvacBoxBacking",true);var backed=g.Add(new WaitUntilUnit());g.Bind(backed.condition,g.Binary<Less>(g.Get(typeof(Vector3),"x",g.Get(typeof(Transform),"position",cast["Ada"].transform)),EvacBoxPark.x-.905f));g.Link(p,backed.enter);p=g.SetVar(backed.exit,"EvacBoxBacking",false);p=EvacReleaseBoxBody(g,p);p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",follower,OneBool,true);p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",neighborFollower,OneBool,true);p=Text(g,p,goalText,"Geçiş açıldı · birlikte ilerleyin");p=Text(g,p,lineText,"Yusuf: Bastonum için yer açıldı. Şimdi kendi hızımla size katılabilirim.");p=Text(g,p,gestureText,"Avlunun çıkışına dokun");p=g.SetVar(p,"Busy",false);g.Send(p,flow,"CommitCheckpoint");
            // The existing walking clip drives the legs; only the two palms are constrained to the carton.
            var body=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,Or(g,g.Var("EvacBoxBacking",flow),Or(g,g.Var("EvacBoxReady",flow),g.Binary<Greater>(g.Var("EvacBoxAmount",flow),0f))),EvacUnpaused(g)));
            var pos=Add(g,g.Get(typeof(Transform),"position",box.transform),V3(g,g.Binary<ScalarSubtract>(-.58f,g.Binary<ScalarMultiply>(g.Call(typeof(Convert),"ToSingle",null,OneBool,g.Var("EvacBoxBacking",flow)).result,.35f)),0f,0f));
            var target=g.Call(typeof(Convert),"ToSingle",null,OneBool,g.Var("EvacBoxReady",flow)).result;
            p=g.SetVar(body.ifTrue,"EvacBoxAmount",g.Call(typeof(Mathf),"MoveTowards",null,new[]{typeof(float),typeof(float),typeof(float)},g.Var("EvacBoxAmount",flow),target,g.Binary<ScalarMultiply>(g.Get(typeof(Time),"deltaTime"),3f)).result);
            p=g.Do(p,typeof(StoryPlayerMovement),"SetAuthoredPose",movers["Ada"],new[]{typeof(Vector3),typeof(Quaternion)},g.Call(typeof(Vector3),"MoveTowards",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},g.Get(typeof(Transform),"position",cast["Ada"].transform),pos,g.Binary<ScalarMultiply>(g.Get(typeof(Time),"deltaTime"),g.Binary<ScalarSubtract>(1.4f,g.Binary<ScalarMultiply>(g.Call(typeof(Convert),"ToSingle",null,OneBool,g.Var("EvacBoxBacking",flow)).result,.95f)))).result,g.Call(typeof(Quaternion),"RotateTowards",null,new[]{typeof(Quaternion),typeof(Quaternion),typeof(float)},g.Get(typeof(Transform),"rotation",cast["Ada"].transform),Quaternion.Euler(0,90,0),g.Binary<ScalarMultiply>(g.Get(typeof(Time),"deltaTime"),220f)).result);
            p=g.SetVar(p,"EvacBoxVelocity",g.Binary<ScalarDivide>(g.Binary<ScalarSubtract>(g.Get(typeof(Vector3),"x",g.Get(typeof(Transform),"position",cast["Ada"].transform)),g.Var("EvacBoxLastX",flow)),g.Call(typeof(Mathf),"Max",null,new[]{typeof(float),typeof(float)},g.Get(typeof(Time),"deltaTime"),.001f).result));
            var animator=cast["Ada"].GetComponentInChildren<Animator>();
            p=g.Do(p,typeof(Animator),"SetInteger",animator,new[]{typeof(string),typeof(int)},"Pose",4);
            p=g.Do(p,typeof(Animator),"SetFloat",animator,new[]{typeof(string),typeof(float)},"Speed",g.Call(typeof(Mathf),"Abs",null,OneFloat,g.Var("EvacBoxVelocity",flow)).result);
            p=g.Do(p,typeof(Animator),"SetFloat",animator,new[]{typeof(string),typeof(float)},"EvacWalkDirection",g.Call(typeof(Mathf),"Sign",null,OneFloat,g.Var("EvacBoxVelocity",flow)).result);
            p=g.Set(p,typeof(Transform),"localPosition",animator.transform,idleOffsets["Ada"]);
            g.SetVar(p,"EvacBoxLastX",g.Get(typeof(Vector3),"x",g.Get(typeof(Transform),"position",cast["Ada"].transform)));
            var hands=g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,And(g,EvacUnpaused(g),g.Binary<Greater>(g.Var("EvacBoxAmount",flow),0f)));p=hands.ifTrue;
            foreach(bool right in new[]{false,true})p=EvacBoxPalm(g,p,Add(g,g.Get(typeof(Transform),"position",box.transform),new Vector3(-.295f,.84f,right?-.13f:.13f)),right);
            var restore=g.Event("RestorePhysicalObjects");p=g.SetVar(restore.trigger,"EvacBoxHeld",false);var pending=g.Branch(p,And(g,EvacPhase(g,3),Is(g,g.Var("NeighborAsked",flow),2)));g.Send(pending.ifTrue,flow,"EvacPrepareBox");
            p=g.Do(g.Event("RestorePhysicalObjects").trigger,typeof(StorySiblingFollower),"SetFollowing",neighborFollower,OneBool,Is(g,g.Var("NeighborTogether",flow),1));var waiting=g.Branch(p,Is(g,g.Var("NeighborTogether",flow),0));g.Do(waiting.ifTrue,typeof(NavMeshAgent),"Warp",cast["Yusuf"].GetComponent<NavMeshAgent>(),new[]{typeof(Vector3)},new Vector3(-1.55f,-.48f,-8.1f));
            var pause=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,g.Var("Paused",flow),g.Var("EvacBoxHeld",flow)));g.Send(pause.ifTrue,flow,"EvacBoxReset");
        }
        static void CalibrateEvacuationCoverFloor()
        {
            foreach(string who in new[]{"Ada","Efe"})
            {
                var actor=cast[who];var a=actor.GetComponentInChildren<Animator>();
                a.SetInteger("Pose",3);a.SetFloat("QuakeCrouch",1);a.Play("Parmakla kontrollü çöküş",0,0);a.Update(0);a.transform.localPosition=coverOffsets[who];
                coverOffsets[who]+=Vector3.up*(actor.transform.position.y-actor.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled&&r.gameObject.activeInHierarchy).SelectMany(YanYanaGaitReview.VisibleSurface).Min(v=>v.y));
                a.SetInteger("Pose",0);a.SetFloat("QuakeCrouch",0);a.Play("Duruş ve yürüyüş",0,0);a.Update(0);a.transform.localPosition=idleOffsets[who];
            }
        }
        static void AuthorEvacuationPushAnimation()
        {
            var assigned=cast["Ada"].GetComponentInChildren<Animator>().runtimeAnimatorController;
            while(assigned is AnimatorOverrideController variant)assigned=variant.runtimeAnimatorController;
            var controller=assigned as AnimatorController;if(!controller)throw new InvalidOperationException("Ada needs a native Animator Controller.");
            var legacy=AssetDatabase.LoadAssetAtPath<AnimatorController>(Root+"Animation/AdventureCharacters.controller");
            if(legacy&&legacy!=controller)
            {
                var old=legacy.layers[0].stateMachine;var unused=old.states.Select(s=>s.state).FirstOrDefault(s=>s.name=="Kutu itişi");
                if(unused){foreach(var edge in old.anyStateTransitions.Where(t=>t.destinationState==unused).ToArray())old.RemoveAnyStateTransition(edge);old.RemoveState(unused);var parameter=legacy.parameters.FirstOrDefault(p=>p.name=="EvacWalkDirection");if(parameter!=null)legacy.RemoveParameter(parameter);EditorUtility.SetDirty(legacy);}
            }
            var machine=controller.layers[0].stateMachine;var idle=machine.states.Select(s=>s.state).Single(s=>s.name=="Duruş ve yürüyüş");
            if(!controller.parameters.Any(p=>p.name=="EvacWalkDirection"))controller.AddParameter(new AnimatorControllerParameter{name="EvacWalkDirection",type=AnimatorControllerParameterType.Float,defaultFloat=1});
            var state=machine.states.Select(s=>s.state).FirstOrDefault(s=>s.name=="Kutu itişi");
            if(!state)
            {
                state=machine.AddState("Kutu itişi");
                var enter=machine.AddAnyStateTransition(state);enter.hasExitTime=false;enter.duration=.2f;enter.hasFixedDuration=true;enter.canTransitionToSelf=false;enter.AddCondition(AnimatorConditionMode.Equals,4,"Pose");
                var leave=state.AddTransition(idle);leave.hasExitTime=false;leave.duration=.18f;leave.hasFixedDuration=true;leave.AddCondition(AnimatorConditionMode.NotEqual,4,"Pose");
            }
            var locomotion=(BlendTree)idle.motion;
            var source=locomotion.children.Last(c=>c.motion is AnimationClip&&c.threshold>.01f).motion as AnimationClip;
            var walk=CreateEvacuationPushClip(source,out var pushIdle);

            string clipPath=Root+"Animation/Evacuation_ShortPushSteps.anim";
            var saved=AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if(saved){EditorUtility.CopySerialized(walk,saved);UnityEngine.Object.DestroyImmediate(walk);}else{AssetDatabase.CreateAsset(walk,clipPath);saved=walk;}EditorUtility.SetDirty(saved);
            string idlePath=Root+"Animation/Evacuation_PushHold.anim";var savedIdle=AssetDatabase.LoadAssetAtPath<AnimationClip>(idlePath);
            if(savedIdle){EditorUtility.CopySerialized(pushIdle,savedIdle);UnityEngine.Object.DestroyImmediate(pushIdle);}else{AssetDatabase.CreateAsset(pushIdle,idlePath);savedIdle=pushIdle;}EditorUtility.SetDirty(savedIdle);
            string treePath=Root+"Animation/EvacuationPush.asset";var tree=AssetDatabase.LoadAssetAtPath<BlendTree>(treePath);
            if(!tree){tree=new BlendTree{name="Kısa adımlarla kutu itişi"};AssetDatabase.CreateAsset(tree,treePath);}
            tree.blendType=BlendTreeType.Simple1D;tree.blendParameter="Speed";tree.useAutomaticThresholds=false;
            tree.children=new[]{new ChildMotion{motion=savedIdle,threshold=0,timeScale=1},new ChildMotion{motion=saved,threshold=.05f,timeScale=.05f/.56f},new ChildMotion{motion=saved,threshold=.32f,timeScale=.32f/.56f},new ChildMotion{motion=saved,threshold=1.4f,timeScale=1.4f/.56f}};
            state.motion=tree;state.speed=1;state.speedParameter="EvacWalkDirection";state.speedParameterActive=true;state.iKOnFeet=false;EditorUtility.SetDirty(tree);
            EditorUtility.SetDirty(controller);
        }
        static AnimationClip CreateEvacuationPushClip(AnimationClip source,out AnimationClip pushIdle)
        {
            // Bake the largest stride that fits behind the carton. A backward-biased stance gives
            // the feet space without extending the hands or solving legs at runtime.
            pushIdle=null;var report=new List<string>{"Source="+AssetDatabase.GetAssetPath(source),"Body distance=0.58; carton face=+0.292; hand targets=+0.285"};
            foreach(float scale in new[]{.75f,.60f,.45f,.30f})
            foreach(float lowerScale in new[]{.6f,.8f,1f})
            foreach(float bias in new[]{0f,.15f,.30f,.45f,.60f})
            {
                var candidate=UnityEngine.Object.Instantiate(source);candidate.name="Evacuation_ShortPushSteps";
                foreach(var binding in AnimationUtility.GetCurveBindings(candidate).Where(b=>b.propertyName.EndsWith("Upper Leg Front-Back")||b.propertyName.EndsWith("Lower Leg Stretch")))
                {
                    var curve=AnimationUtility.GetEditorCurve(candidate,binding);var keys=curve.keys;
                    float amount=binding.propertyName.EndsWith("Lower Leg Stretch")?lowerScale:scale;float offset=binding.propertyName.EndsWith("Lower Leg Stretch")?0:bias;
                    for(int i=0;i<keys.Length;i++){keys[i].value=Mathf.Clamp(keys[i].value*amount+offset,-1,1);keys[i].inTangent*=amount;keys[i].outTangent*=amount;}
                    AnimationUtility.SetEditorCurve(candidate,binding,new AnimationCurve(keys));
                }
                var extent=MeasureEvacuationPushPose(candidate);
                report.Add($"scale={scale} lower={lowerScale} bias={bias} leg range={extent.x:F4}..{extent.y:F4}");
                if(extent.y<.282f&&extent.x>-.65f)
                {
                    try
                    {
                        YanYanaGaitAuthoring.CalibrateCopy(candidate,"Ada");
                        var grounded=MeasureEvacuationPushPose(candidate);report.Add($"calibrated leg range={grounded.x:F4}..{grounded.y:F4}");
                        if(grounded.y<.282f&&grounded.x>-.65f)
                        foreach(float lean in new[]{0f,.15f,.30f,.45f})
                        {
                            var moving=WithEvacuationLean(candidate,lean);
                            try{YanYanaGaitAuthoring.CalibrateCopy(moving,"Ada");}
                            catch(Exception ex){report.Add("Rejected final ankle/contact calibration: "+ex.Message);UnityEngine.Object.DestroyImmediate(moving);continue;}
                            var holding=FreezeEvacuationStance(moving,report);
                            var movingFit=MeasureEvacuationPushPose(moving);var holdingFit=MeasureEvacuationPushPose(holding);
                            report.Add($"lean={lean} moving hand reach={movingFit.z:F4} holding hand reach={holdingFit.z:F4} front leg={Mathf.Max(movingFit.y,holdingFit.y):F4}");
                            if(movingFit.z<.012f&&holdingFit.z<.012f&&Mathf.Max(movingFit.y,holdingFit.y)<.282f)
                            {pushIdle=holding;UnityEngine.Object.DestroyImmediate(candidate);report.Add("Selected: grounded short steps and a forward leaning hold; visible legs have at least 10 mm carton clearance.");System.IO.File.WriteAllLines("ClientExports/YanYana/Reports/evacuation-push-authoring.txt",report);return moving;}
                            UnityEngine.Object.DestroyImmediate(moving);UnityEngine.Object.DestroyImmediate(holding);
                        }
                    }
                    catch(Exception ex){report.Add("Rejected calibration: "+ex.Message);}
                }
                UnityEngine.Object.DestroyImmediate(candidate);
            }
            System.IO.File.WriteAllLines("ClientExports/YanYana/Reports/evacuation-push-authoring.txt",report);
            throw new InvalidOperationException("No push stride fits behind the box. Inspect the leg-range report.");
        }
        static AnimationClip WithEvacuationLean(AnimationClip source,float lean)
        {
            var result=UnityEngine.Object.Instantiate(source);result.name=source.name;
            foreach(string muscle in new[]{"Spine Front-Back","Chest Front-Back"})
            {
                var binding=EditorCurveBinding.FloatCurve("",typeof(Animator),muscle);var curve=AnimationUtility.GetEditorCurve(source,binding)??AnimationCurve.Constant(0,source.length,0);var keys=curve.keys;
                for(int i=0;i<keys.Length;i++)keys[i].value=Mathf.Clamp(keys[i].value+lean,-1,1);AnimationUtility.SetEditorCurve(result,binding,new AnimationCurve(keys));
            }
            return result;
        }
        static AnimationClip FreezeEvacuationStance(AnimationClip source,List<string> report)
        {
            // A stationary push holds the same two-foot stance as the moving clip.
            // Select double support from the actual shoe surfaces, then bake constant native curves.
            var scene=EditorSceneManager.NewPreviewScene();var graph=PlayableGraph.Create("Evacuation double support");
            float atTime=0,bestGap=100;
            try
            {
                var actor=YanYanaGaitContactCalibration.CloneActor("Ada",scene,out var a);var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();var visible=skin.sharedMesh.triangles.Distinct().ToArray();
                var feet=new[]{a.GetBoneTransform(HumanBodyBones.LeftFoot),a.GetBoneTransform(HumanBodyBones.RightFoot)};
                var indices=feet.Select(foot=>{var bones=new HashSet<int>(skin.bones.Select((b,i)=>(b,i)).Where(p=>p.b==foot||p.b.IsChildOf(foot)).Select(p=>p.i));var weights=skin.sharedMesh.boneWeights;return visible.Where(i=>{var w=weights[i];return (bones.Contains(w.boneIndex0)?w.weight0:0)+(bones.Contains(w.boneIndex1)?w.weight1:0)+(bones.Contains(w.boneIndex2)?w.weight2:0)+(bones.Contains(w.boneIndex3)?w.weight3:0)>.6f;}).ToArray();}).ToArray();
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var motion=AnimationClipPlayable.Create(graph,source);motion.SetApplyFootIK(false);AnimationPlayableOutput.Create(graph,"Support",a).SetSourcePlayable(motion);graph.Play();
                for(int frame=0;frame<80;frame++){float time=source.length*frame/80;motion.SetTime(time);graph.Evaluate(0);var vertices=YanYanaEditableCharacterExport.EvaluateSurface(skin);float gap=Mathf.Abs(indices[0].Min(i=>vertices[i].y)-indices[1].Min(i=>vertices[i].y));if(gap<bestGap){bestGap=gap;atTime=time;}}
            }
            finally{graph.Destroy();EditorSceneManager.ClosePreviewScene(scene);}
            if(bestGap>.012f)throw new InvalidOperationException("No two-foot push hold: sole height difference="+bestGap);
            report.Add($"Holding at {atTime:F4}s; two sole height difference={bestGap:F4}");
            var clip=UnityEngine.Object.Instantiate(source);clip.name="Evacuation_PushHold";
            foreach(var binding in AnimationUtility.GetCurveBindings(source))AnimationUtility.SetEditorCurve(clip,binding,AnimationCurve.Constant(0,1,AnimationUtility.GetEditorCurve(source,binding).Evaluate(atTime)));
            var settings=AnimationUtility.GetAnimationClipSettings(clip);settings.startTime=0;settings.stopTime=1;settings.loopTime=true;AnimationUtility.SetAnimationClipSettings(clip,settings);return clip;
        }
        static Vector3 MeasureEvacuationPushPose(AnimationClip clip)
        {
            var scene=EditorSceneManager.NewPreviewScene();var graph=PlayableGraph.Create("Evacuation push clearance");
            try
            {
                var actor=YanYanaGaitContactCalibration.CloneActor("Ada",scene,out var a);var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();
                var left=a.GetBoneTransform(HumanBodyBones.LeftUpperLeg);var right=a.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                var bones=new HashSet<int>(skin.bones.Select((b,i)=>(b,i)).Where(p=>p.b==left||p.b==right||p.b.IsChildOf(left)||p.b.IsChildOf(right)).Select(p=>p.i));
                var indices=skin.sharedMesh.boneWeights.Select((w,i)=>(w,i)).Where(p=>(bones.Contains(p.w.boneIndex0)?p.w.weight0:0)+(bones.Contains(p.w.boneIndex1)?p.w.weight1:0)+(bones.Contains(p.w.boneIndex2)?p.w.weight2:0)+(bones.Contains(p.w.boneIndex3)?p.w.weight3:0)>.6f).Select(p=>p.i).ToArray();
                var visible=new HashSet<int>(skin.sharedMesh.triangles);indices=indices.Where(visible.Contains).ToArray();
                if(indices.Length<100)throw new InvalidOperationException("Missing visible leg surface for push clearance.");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);var motion=AnimationClipPlayable.Create(graph,clip);motion.SetApplyFootIK(false);AnimationPlayableOutput.Create(graph,"Push",a).SetSourcePlayable(motion);graph.Play();
                float near=100,far=-100,reach=0;
                for(int frame=0;frame<=48;frame++)
                {
                    motion.SetTime(clip.length*frame/48);graph.Evaluate(0);var vertices=YanYanaEditableCharacterExport.EvaluateSurface(skin);
                    foreach(int i in indices){var at=vertices[i];near=Mathf.Min(near,at.z);far=Mathf.Max(far,at.z);}
                    foreach(bool isRight in new[]{false,true})
                    {
                        var upper=a.GetBoneTransform(isRight?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=a.GetBoneTransform(isRight?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var hand=a.GetBoneTransform(isRight?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
                        var definition=HandDefinition("Ada",isRight);hand.rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward)*Quaternion.Inverse(Quaternion.LookRotation(definition.forward,definition.normal));
                        var wrist=new Vector3(isRight?.13f:-.13f,.84f,.285f)-hand.TransformVector(definition.palm);
                        reach=Mathf.Max(reach,Vector3.Distance(upper.position,wrist)-Vector3.Distance(upper.position,lower.position)-Vector3.Distance(lower.position,hand.position)+.001f);
                    }
                }
                return new Vector3(near,far,reach);
            }
            finally{graph.Destroy();EditorSceneManager.ClosePreviewScene(scene);}
        }
        static ControlOutput EvacBoxPalm(YanYanaGraphAuthor g,ControlOutput p,object contact,bool right)
        {
            var a=cast["Ada"].GetComponentInChildren<Animator>();var definition=HandDefinition("Ada",right);var hand=InteractionHand("Ada",right);string key=right?"EvacRight":"EvacLeft";
            var rotation=Quaternion.LookRotation(Vector3.up,Vector3.right)*Quaternion.Inverse(Quaternion.LookRotation(definition.forward,definition.normal));
            p=g.SetVar(p,key+"Contact",g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},HandContactPoint(g,"Ada",right,"Open"),contact,g.Var("EvacBoxAmount",flow)).result);
            p=g.SetVar(p,key+"Rotation",g.Call(typeof(Quaternion),"Slerp",null,new[]{typeof(Quaternion),typeof(Quaternion),typeof(float)},g.Get(typeof(Transform),"rotation",hand),rotation,g.Var("EvacBoxAmount",flow)).result);
            p=g.Set(p,typeof(Transform),"rotation",hand,g.Var(key+"Rotation",flow));
            var wrist=g.Call(typeof(Vector3),"op_Subtraction",null,new[]{typeof(Vector3),typeof(Vector3)},g.Var(key+"Contact",flow),g.Call(typeof(Transform),"TransformVector",hand,new[]{typeof(Vector3)},definition.palm).result).result;
            p=g.Do(p,typeof(Deprem.Minigames.FirefighterExtinguishManager),"SolveArm",null,new[]{typeof(Transform),typeof(Transform),typeof(Transform),typeof(Vector3),typeof(Vector3)},a.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm),a.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm),hand,wrist,g.Call(typeof(Transform),"TransformDirection",cast["Ada"].transform,new[]{typeof(Vector3)},new Vector3(right?.60f:-.60f,-.4f,.3f)).result);
            p=g.Set(p,typeof(Transform),"rotation",hand,g.Var(key+"Rotation",flow));
            return g.SetVar(p,"Ada"+(right?"Right":"Left")+"GripError",g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},HandContactPoint(g,"Ada",right,"Open"),contact).result);
        }
        static ControlOutput EvacChoice(YanYanaGraphAuthor g,string id,string caption)
        {
            var button=QuakeFind(id).GetComponent<Button>();
            while(button.onClick.GetPersistentEventCount()>0)UnityEventTools.RemovePersistentListener(button.onClick,0);
            UnityEventTools.AddStringPersistentListener(button.onClick,g.Machine.TriggerUnityEvent,id);
            var label=button.GetComponentInChildren<TMP_Text>(true);label.name="KKTC_YusufChoice_"+id;label.text=caption;label.enabled=true;
            var e=g.Add(new BoltUnityEvent());g.Bind(e.name,id);return e.trigger;
        }
        static ControlOutput EvacReleaseBoxBody(YanYanaGraphAuthor g,ControlOutput p)
        {
            var a=cast["Ada"].GetComponentInChildren<Animator>();p=g.Do(p,typeof(Animator),"SetInteger",a,new[]{typeof(string),typeof(int)},"Pose",0);p=g.Set(p,typeof(Transform),"localPosition",a.transform,idleOffsets["Ada"]);p=g.Do(p,typeof(StoryPlayerMovement),"ReleaseAuthoredPose",movers["Ada"],new[]{typeof(Vector3)},g.Get(typeof(Transform),"position",cast["Ada"].transform));p=g.Set(p,typeof(Behaviour),"enabled",movers["Ada"],true);return g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,false);
        }

        static void AuthorEvacuationSoleAlignment(YanYanaGraphAuthor g)
        {
            // The baked navigation height is slightly above the visible courtyard. Align the existing
            // visual root to those authored floor colliders; movement still belongs to the native agent.
            foreach(string who in new[]{"Ada","Efe"})
            {
                var actor=cast[who];var a=actor.GetComponentInChildren<Animator>();
                a.SetInteger("Pose",0);a.SetFloat("Speed",0);a.Play("Duruş ve yürüyüş",0,0);a.Update(0);a.transform.localPosition=idleOffsets[who];
                float sole=actor.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled&&r.gameObject.activeInHierarchy).SelectMany(YanYanaGaitReview.VisibleSurface).Min(v=>v.y)-actor.transform.position.y;
                string was="EvacGrounded"+who,height="EvacFloor"+who;g.Initial(was,false);
                var position=g.Get(typeof(Transform),"position",actor.transform);
                object active=Or(g,EvacPhase(g,3),EvacPhase(g,4));
                if(who=="Ada")active=And(g,active,And(g,Is(g,g.Var("EvacBoxBacking",flow),false),And(g,Is(g,g.Var("EvacBoxReady",flow),false),g.Binary<LessOrEqual>(g.Var("EvacBoxAmount",flow),0f))));
                var frame=g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,active);
                var p=g.SetVar(frame.ifTrue,was,true);p=g.SetVar(p,height,-100f);
                foreach(string name in new[]{"COLLIDER_Avlu","COLLIDER_AnaYol"})
                {
                    var bounds=QuakeFind(name).GetComponent<Collider>().bounds;
                    var x=g.Get(typeof(Vector3),"x",position);var z=g.Get(typeof(Vector3),"z",position);
                    var contains=g.Branch(p,And(g,And(g,g.Binary<GreaterOrEqual>(x,bounds.min.x),g.Binary<LessOrEqual>(x,bounds.max.x)),And(g,g.Binary<GreaterOrEqual>(z,bounds.min.z),g.Binary<LessOrEqual>(z,bounds.max.z))));
                    var set=g.SetVar(contains.ifTrue,height,g.Call(typeof(Mathf),"Max",null,new[]{typeof(float),typeof(float)},g.Var(height,flow),bounds.max.y).result);
                    var join=g.Add(new Unity.VisualScripting.Sequence{outputCount=1});g.Link(set,join.enter);g.Link(contains.ifFalse,join.enter);p=join.multiOutputs[0];
                }
                var found=g.Branch(p,g.Binary<Greater>(g.Var(height,flow),-90f));
                var correction=g.Binary<ScalarSubtract>(g.Binary<ScalarSubtract>(g.Var(height,flow),g.Get(typeof(Vector3),"y",position)),sole);
                g.Set(found.ifTrue,typeof(Transform),"localPosition",a.transform,Add(g,idleOffsets[who],V3(g,0f,correction,0f)));
                g.Set(found.ifFalse,typeof(Transform),"localPosition",a.transform,idleOffsets[who]);
                var release=g.Branch(frame.ifFalse,g.Var(was,flow));p=g.SetVar(release.ifTrue,was,false);g.Set(p,typeof(Transform),"localPosition",a.transform,idleOffsets[who]);
            }
        }
        static void BindAftershockPointer(GameObject actor, GameObject story)
        {
            const string title=EvacPrefix+"sürükle ve korunmayı sürdür";
            if(actor.GetComponents<ScriptMachine>().Any(m=>m.graph?.title==title))return;
            var input=new YanYanaGraphAuthor(actor,title);
            object Allowed()=>And(input,Is(input,input.Var("Phase",story),31),And(input,Is(input,input.Var("Paused",story),false),Is(input,input.Var("EvacAfterRising",story),false)));
            var down=input.Add(new OnPointerDown());input.Bind(down.target,actor);var can=input.Branch(down.trigger,And(input,Allowed(),Is(input,input.Var("EvacAfterHeld",story),false)));var p=input.SetVar(can.ifTrue,"EvacAfterFinger",input.Get(typeof(PointerEventData),"pointerId",down.data),story);input.SetVar(p,"EvacAfterHeld",true,story);
            var drag=input.Add(new OnDrag());input.Bind(drag.target,actor);can=input.Branch(drag.trigger,And(input,Allowed(),And(input,input.Var("EvacAfterHeld",story),Is(input,input.Var("EvacAfterFinger",story),input.Get(typeof(PointerEventData),"pointerId",drag.data)))));
            var delta=input.Binary<ScalarSubtract>(input.Get(typeof(Vector2),"y",input.Get(typeof(PointerEventData),"pressPosition",drag.data)),input.Get(typeof(Vector2),"y",input.Get(typeof(PointerEventData),"position",drag.data)));
            input.SetVar(can.ifTrue,"EvacAfterTarget",input.Call(typeof(Mathf),"Clamp01",null,OneFloat,input.Binary<ScalarDivide>(delta,input.Binary<ScalarMultiply>(input.Get(typeof(Screen),"height"),.10f))).result,story);
            var up=input.Add(new OnPointerUp());input.Bind(up.target,actor);can=input.Branch(up.trigger,And(input,Is(input,input.Var("Phase",story),31),Is(input,input.Var("EvacAfterFinger",story),input.Get(typeof(PointerEventData),"pointerId",up.data))));p=input.SetVar(can.ifTrue,"EvacAfterHeld",false,story);input.SetVar(p,"EvacAfterTarget",0f,story);input.Dirty();
        }
        static void AuthorEvacuationAftershock(YanYanaGraphAuthor g)
        {
            BindAftershockPointer(cast["Ada"],flow);
            BindAftershockPointer(cast["Efe"],flow);
            var active=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,EvacPhase(g,31),EvacUnpaused(g)));var dt=g.Get(typeof(Time),"deltaTime");
            var p=g.SetVar(active.ifTrue,"EvacAfterAmount",g.Call(typeof(Mathf),"MoveTowards",null,new[]{typeof(float),typeof(float),typeof(float)},g.Var("EvacAfterAmount",flow),g.Var("EvacAfterTarget",flow),g.Binary<ScalarMultiply>(dt,2f)).result);
            p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,true);p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",follower,OneBool,false);
            p=g.SetVar(p,"Busy",g.Binary<Greater>(g.Var("EvacAfterAmount",flow),.05f));
            foreach(string who in new[]{"Ada","Efe"}){var a=cast[who].GetComponentInChildren<Animator>();p=g.Do(p,typeof(Animator),"SetInteger",a,new[]{typeof(string),typeof(int)},"Pose",3);p=g.Do(p,typeof(Animator),"SetFloat",a,new[]{typeof(string),typeof(float)},"QuakeCrouch",g.Var("EvacAfterAmount",flow));p=g.Set(p,typeof(Transform),"localPosition",a.transform,g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},idleOffsets[who],coverOffsets[who],g.Var("EvacAfterAmount",flow)).result);}
            var hold=g.Branch(p,And(g,g.Var("EvacAfterHeld",flow),g.Binary<GreaterOrEqual>(g.Var("EvacAfterAmount",flow),.96f)));g.SetVar(hold.ifTrue,"EvacAfterHold",Sum(g,g.Var("EvacAfterHold",flow),dt));var unfinished=g.Branch(hold.ifFalse,Is(g,g.Var("EvacAfterRising",flow),false));g.SetVar(unfinished.ifTrue,"EvacAfterHold",0f);
            var enough=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,And(g,EvacPhase(g,31),EvacUnpaused(g)),And(g,Is(g,g.Var("EvacAfterRising",flow),false),g.Binary<GreaterOrEqual>(g.Var("EvacAfterHold",flow),2.5f))));p=g.SetVar(enough.ifTrue,"EvacAfterRising",true);p=g.SetVar(p,"EvacAfterTarget",0f);g.SetVar(p,"EvacAfterHeld",false);
            var stand=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,EvacPhase(g,31),And(g,g.Var("EvacAfterRising",flow),g.Binary<Less>(g.Var("EvacAfterAmount",flow),.01f))));p=stand.ifTrue;
            foreach(string who in new[]{"Ada","Efe"})p=g.Do(p,typeof(Animator),"SetInteger",cast[who].GetComponentInChildren<Animator>(),new[]{typeof(string),typeof(int)},"Pose",0);
            p=g.SetVar(p,"AftershockDone",1);p=g.SetVar(p,"Phase",3);p=g.SetVar(p,"Busy",false);p=g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",movers["Ada"],OneBool,false);p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",follower,OneBool,true);p=Text(g,p,goalText,"Sarsıntı durdu · merdivenden inin");p=Text(g,p,gestureText,"Merdivenin altındaki avluya dokun");g.Send(p,flow,"CommitCheckpoint");
            var pause=g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger,And(g,EvacPhase(g,31),g.Var("Paused",flow)));p=g.SetVar(pause.ifTrue,"EvacAfterHeld",false);p=g.SetVar(p,"EvacAfterTarget",0f);g.SetVar(p,"EvacAfterHold",0f);
        }

        internal static void BindStreetSaveState(GameObject story)
        {
            var machine = story.GetComponents<ScriptMachine>().Single(m => m.graph?.title == "Kesintisiz macera · gerçek nesne durumları");
            var graph = new YanYanaGraphAuthor(machine);
            var fresh = graph.Graph.units.OfType<BoltUnityEvent>()
                .Single(e => Equals(EvacRead(graph.Graph, e.name), "NewPhysical"));
            var first = graph.Graph.controlConnections.Single(c => c.source == fresh.trigger);
            if (first.destination.unit is SetVariable set && Equals(EvacRead(graph.Graph, set.name), "EvacSafeRoute")) return;

            // These three saved values were added after the original new-game graph was authored.
            var next = first.destination;
            graph.Graph.controlConnections.Remove(first);
            var path = graph.SetVar(fresh.trigger, "EvacSafeRoute", 0, story);
            path = graph.SetVar(path, "EvacFacadeNoticed", 0, story);
            path = graph.SetVar(path, "EvacNeighborReported", 0, story);
            graph.Link(path, next);

            // Older saves can record a traversed crossing without the report that removes its barrier.
            var load = graph.Graph.units.OfType<TriggerCustomEvent>()
                .Single(e => Equals(EvacRead(graph.Graph, e.name), "MigrateIntroSave"));
            var entry = graph.Graph.controlConnections.Single(c => c.destination == load.enter);
            var previous = entry.source;
            graph.Graph.controlConnections.Remove(entry);
            var reported = graph.Choose(Is(graph, graph.Var("EvacSafeRoute", story), 1), 1, graph.Var("FacadeReported", story));
            graph.Link(graph.SetVar(previous, "FacadeReported", reported, story), load.enter);
            graph.Dirty();
        }

        static void AuthorEvacuationReports(YanYanaGraphAuthor g)
        {
            var staff=QuakeFind("Park sakini · Eren · sokak güvenlik görevlisi").gameObject;staff.transform.position=EvacStaffPlace;staff.transform.rotation=Quaternion.Euler(0,0,0);
            var staffObstacle=staff.GetComponent<NavMeshObstacle>();if(!staffObstacle)staffObstacle=staff.AddComponent<NavMeshObstacle>();staffObstacle.shape=NavMeshObstacleShape.Capsule;staffObstacle.center=Vector3.up*.8f;staffObstacle.radius=.32f;staffObstacle.height=1.6f;staffObstacle.carving=true;
            var assistant=UnityEngine.Object.Instantiate(QuakeFind("Park sakini · Gül").gameObject,staff.transform.parent);assistant.name="EVAC · Yusuf’a destek görevlisi";assistant.transform.position=new Vector3(-4.7f,-.48f,-12.45f);if(assistant.GetComponent<NavMeshObstacle>())UnityEngine.Object.DestroyImmediate(assistant.GetComponent<NavMeshObstacle>());
            foreach(var m in assistant.GetComponents<ScriptMachine>())UnityEngine.Object.DestroyImmediate(m);
            var support=assistant.GetComponent<StoryPlayerMovement>();if(!support){if(!assistant.GetComponent<NavMeshAgent>())assistant.AddComponent<NavMeshAgent>();support=assistant.AddComponent<StoryPlayerMovement>();Serialized(support,"animator",assistant.GetComponentInChildren<Animator>());}var agent=assistant.GetComponent<NavMeshAgent>();agent.radius=.24f;agent.speed=1.2f;agent.stoppingDistance=.1f;agent.enabled=false;support.enabled=false;var awake=g.Set(g.Add(new Unity.VisualScripting.Start()).trigger,typeof(Behaviour),"enabled",agent,true);g.Set(awake,typeof(Behaviour),"enabled",support,true);
            var gate=Shape("EVAC · bildirimle açılan geçiş",PrimitiveType.Cube,world.transform,new Vector3(-4.15f,.05f,-13.2f),new Vector3(2.8f,.12f,.12f),mats["YY_mustard"],true);var nav=gate.AddComponent<NavMeshObstacle>();nav.shape=NavMeshObstacleShape.Box;nav.size=new Vector3(1,8,4);nav.carving=true;
            YanYanaMeydanArt.FitStreetGate(gate.transform);
            var observe=g.Event("ReportFacade");var can=g.Branch(observe.trigger,Is(g,g.Var("FacadeReported",flow),0));var p=g.SetVar(can.ifTrue,"EvacFacadeNoticed",1);p=Text(g,p,goalText,"Duvarın yerini görevliye bildir");p=Text(g,p,lineText,"Ada: Bahçe duvarından parçalar kopmuş. Eren’e yerini gösterelim.");p=Text(g,p,gestureText,"Turuncu yelekli Eren’e dokun");g.Send(p,flow,"CommitCheckpoint");
            var reportInput=new YanYanaGraphAuthor(staff,EvacPrefix+"yakından görevliye bildirim");var click=reportInput.Add(new OnPointerClick());reportInput.Bind(click.target,staff);var ready=reportInput.Branch(click.trigger,And(reportInput,CanExplore(reportInput),And(reportInput,EvacPhase(reportInput,4),Is(reportInput,reportInput.Var("EvacSafeRoute",flow),0))));reportInput.Send(ready.ifTrue,flow,"EvacReportToStaff");reportInput.Dirty();
            // The older gas listener remains available after this chapter's staffed crossing.
            foreach(var m in staff.GetComponents<ScriptMachine>().Where(m=>m.graph.title=="Eren · güvenli mesafeden gaz bildirimi"&&!Variables.Object(flow).IsDefined("EvacStaffReportGateV1")))
            {var a=new YanYanaGraphAuthor(m);foreach(var ev in m.graph.units.OfType<OnPointerClick>().ToArray()){var edge=m.graph.controlConnections.FirstOrDefault(c=>c.source==ev.trigger);if(edge==null)continue;var next=edge.destination;m.graph.controlConnections.Remove(edge);var allowed=a.Branch(ev.trigger,Is(a,a.Var("EvacSafeRoute",flow),1));a.Link(allowed.ifTrue,next);}a.Dirty();}
            g.Initial("EvacStaffReportGateV1",true);
            var report=g.Event("EvacReportToStaff",true);p=g.SetVar(report.trigger,"Busy",true);p=WalkAndWait(g,p,movers["Ada"],EvacStaffPlace+new Vector3(-.7f,0,.65f),.18f);p=g.Do(p,typeof(StoryPlayerMovement),"FaceTowards",movers["Ada"],new[]{typeof(Vector3)},EvacStaffPlace);
            var neighbor=g.Branch(p,And(g,Is(g,g.Var("NeighborAsked",flow),3),Is(g,g.Var("EvacNeighborReported",flow),0)));
            var n=Text(g,neighbor.ifTrue,lineText,"Ada: Yusuf merdivenin avlusunda bekliyor. Eren: Arkadaşım şimdi yanına gidiyor.");n=Text(g,n,goalText,"Görevli Yusuf’un yanına gidiyor");n=Text(g,n,gestureText,"Yusuf için destek geliyor");n=g.SetVar(n,"EvacSupportInTransit",true);n=WalkAndWait(g,n,support,new Vector3(-2.7f,-.48f,-9.05f),.20f);n=g.Do(n,typeof(StoryPlayerMovement),"FaceTowards",support,new[]{typeof(Vector3)},cast["Yusuf"].transform.position);n=g.SetVar(n,"EvacNeighborReported",1);n=g.SetVar(n,"NeighborAsked",5);n=Text(g,n,lineText,"Görevli Yusuf’un yanına ulaştı. Yusuf artık yalnız beklemiyor.");n=g.Wait(n,1.2f);n=g.SetVar(n,"EvacSupportInTransit",false);
            var join=g.Add(new Unity.VisualScripting.Sequence{outputCount=1});g.Link(n,join.enter);g.Link(neighbor.ifFalse,join.enter);
            var wall=g.Branch(join.multiOutputs[0],Is(g,g.Var("EvacFacadeNoticed",flow),1));p=g.SetVar(wall.ifTrue,"FacadeReported",1);p=g.Active(p,facadeBarrier,true);p=g.Active(p,gate,false);p=Text(g,p,goalText,"Görevlinin açtığı geçişten ilerleyin");p=Text(g,p,lineText,"Eren: Tehlikeli duvarın önünü kapattık. Açık geçiş hazır.");p=Text(g,p,gestureText,"Açılan geçişe dokun");p=g.SetVar(p,"Busy",false);g.Send(p,flow,"CommitCheckpoint");
            p=Text(g,wall.ifFalse,goalText,"Kırık duvarı güvenli mesafeden incele");p=Text(g,p,lineText,"Eren: İlerideki bahçe duvarını kontrol ediyoruz. Kopan parçaları görürsen yerini bildir.");p=g.SetVar(p,"Busy",false);g.Send(p,flow,"CommitCheckpoint");
            var route=g.Event("WalkOpenWallRoute",true);can=g.Branch(route.trigger,And(g,CanExplore(g),Is(g,g.Var("FacadeReported",flow),1)));p=g.SetVar(can.ifTrue,"Busy",true);p=WalkAndWait(g,p,movers["Ada"],EvacRouteEnd,.18f);var together=g.Add(new WaitUntilUnit());g.Bind(together.condition,And(g,EvacUnpaused(g),And(g,g.Binary<Less>(g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},g.Get(typeof(Transform),"position",cast["Ada"].transform),g.Get(typeof(Transform),"position",cast["Efe"].transform)).result,1.35f),Or(g,Is(g,g.Var("NeighborTogether",flow),0),g.Binary<Less>(g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},g.Get(typeof(Transform),"position",cast["Yusuf"].transform),g.Get(typeof(Transform),"position",cast["Efe"].transform)).result,1.6f)))));g.Link(p,together.enter);p=g.Wait(together.exit,.4f);p=g.SetVar(p,"WallRouteChosen",1);p=g.SetVar(p,"EvacSafeRoute",1);p=Text(g,p,goalText,"İdil’in yardım noktasına ulaştınız");p=Text(g,p,gestureText,"İdil’e dokun");p=g.SetVar(p,"Busy",false);g.Send(p,flow,"CommitCheckpoint");Text(g,can.ifFalse,lineText,"Geçişi görevlinin açması gerekiyor. Önce duvarı bildir.");
            var cue=QuakeFind("Duvarın açığındaki güvenli adım");cue.position=new Vector3(-5.3f,-.46f,-12.8f);
            var exit=Group("EVAC · avlu çıkışı",interactions.transform,new Vector3(-2.45f,-.46f,-9.8f));
            Shape("EVAC · çıkış ok gövdesi",PrimitiveType.Cube,exit.transform,new Vector3(0,0,.08f),new Vector3(.08f,.02f,.48f),mats["YY_mustard"]);
            foreach(float side in new[]{-1f,1f}){var wing=Shape("EVAC · çıkış ok ucu",PrimitiveType.Cube,exit.transform,new Vector3(side*.1f,0,-.12f),new Vector3(.07f,.02f,.3f),mats["YY_mustard"]);wing.transform.localRotation=Quaternion.Euler(0,side*45,0);}
            var exitHit=exit.AddComponent<BoxCollider>();exitHit.center=Vector3.up*.02f;exitHit.size=new Vector3(.65f,.12f,.65f);
            var exitGraph=new YanYanaGraphAuthor(exit,EvacPrefix+"avludan sokağa yürüyüş");var exitClick=exitGraph.Add(new OnPointerClick());exitGraph.Bind(exitClick.target,exit);var exitAllowed=exitGraph.Branch(exitClick.trigger,And(exitGraph,CanExplore(exitGraph),EvacPhase(exitGraph,3)));exitGraph.Do(exitAllowed.ifTrue,typeof(StoryPlayerMovement),"TrySetDestination",movers["Ada"],new[]{typeof(Vector3)},new Vector3(-3.4f,-.48f,-10.55f));exitGraph.Dirty();
            var leaving=And(g,EvacPhase(g,3),g.Binary<GreaterOrEqual>(g.Var("NeighborAsked",flow),3));g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,exit,leaving);
            var exitHint=g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,And(g,leaving,Is(g,g.Var("Busy",flow),false)));Text(g,exitHint.ifTrue,gestureText,"Sokağa ilerlemek için yerdeki oka dokun");
            var restore=g.Event("RestorePhysicalObjects");p=g.Active(restore.trigger,gate,Is(g,g.Var("FacadeReported",flow),0));p=g.Active(p,facadeBarrier,Is(g,g.Var("FacadeReported",flow),1));var helped=g.Branch(p,Is(g,g.Var("EvacNeighborReported",flow),1));g.Do(helped.ifTrue,typeof(StoryPlayerMovement),"Warp",support,new[]{typeof(Vector3)},new Vector3(-2.7f,-.48f,-9.05f));
        }
        static void AuthorEvacuationLabels(YanYanaGraphAuthor g)
        {
            var phase=Or(g,EvacPhase(g,3),Or(g,EvacPhase(g,31),And(g,EvacPhase(g,4),Is(g,g.Var("EvacSafeRoute",flow),0))));
            foreach(var source in new[]{chapterText,goalText,lineText,gestureText})
            {
                var clone=UnityEngine.Object.Instantiate(source.gameObject,source.transform.parent);clone.name="EVAC · label "+source.name;
                foreach(Transform child in clone.transform.Cast<Transform>().ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
                var text=clone.GetComponent<TMP_Text>();text.name="KKTC_Evac_"+source.name;text.enabled=true;text.raycastTarget=false;
                var copiedGroup=clone.GetComponent<CanvasGroup>();if(copiedGroup)UnityEngine.Object.DestroyImmediate(copiedGroup);
                var p=g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,clone,phase);p=g.Set(p,typeof(TMP_Text),"text",text,source==chapterText?(object)"BİRLİKTE DIŞARI":g.Get(typeof(TMP_Text),"text",source));
                var sourceGroup=source.GetComponent<CanvasGroup>();if(!sourceGroup)sourceGroup=source.gameObject.AddComponent<CanvasGroup>();
                g.Set(p,typeof(CanvasGroup),"alpha",sourceGroup,g.Call(typeof(Convert),"ToSingle",null,OneBool,Is(g,phase,false)).result);
            }
            var after=g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,EvacPhase(g,31));var afterPath=Text(g,after.ifTrue,goalText,"Dur · birlikte yeniden korun");var held=g.Branch(afterPath,g.Var("EvacAfterHeld",flow));Text(g,held.ifTrue,gestureText,"Başını koru · parmağını bırakmadan bekle");Text(g,held.ifFalse,gestureText,"Ada’yı tut · aşağı sürükle · parmağını bırakma");
            var progress=Panel("EVAC · korunma süresi",safeRect,Vector2.zero,new Vector2(1,0),new Vector2(64,193),new Vector2(-64,199),new Color(.09f,.16f,.17f,.9f)).gameObject;
            var fill=Panel("EVAC · korunma ilerlemesi",progress.transform,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero,Hex("#FFCB69")).rectTransform;fill.pivot=new Vector2(0,.5f);
            afterPath=g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,progress,EvacPhase(g,31));g.Set(afterPath,typeof(Transform),"localScale",fill,V3(g,g.Call(typeof(Mathf),"Clamp01",null,OneFloat,g.Binary<ScalarDivide>(g.Var("EvacAfterHold",flow),2.5f)).result,1f,1f));
            var quiet=g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,phase);afterPath=g.SetVar(quiet.ifTrue,"IdleSeconds",0f);g.Active(afterPath,QuakeFind("On saniyede dikkat, yirmi beşte hareket").gameObject,false);
            // The generic guide points to Yusuf/Idil regardless of this chapter's active interaction.
            g.Initial("EvacGuide",null);
            g.SetVar(g.Add(new Unity.VisualScripting.Start()).trigger,"EvacGuide",g.Call(typeof(UnityEngine.Object),"FindFirstObjectByType",null,new[]{typeof(Type)},typeof(ReadingFreeYanYanaGuide)).result);
            var guide=g.Var("EvacGuide",flow);
            var found=g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,g.Binary<NotEqual>(guide,null));
            var oldCanvas=g.Get(typeof(ReadingFreeYanYanaGuide),"canvas",guide);var initialized=g.Branch(found.ifTrue,g.Binary<NotEqual>(oldCanvas,null));
            g.Initial("EvacGuideSuppressed",false);g.Initial("EvacGuideWasEnabled",true);g.Initial("EvacGuideCanvasWasActive",true);
            var hide=g.Branch(initialized.ifTrue,And(g,phase,Is(g,g.Var("EvacGuideSuppressed",flow),false)));
            var guidePath=g.SetVar(hide.ifTrue,"EvacGuideWasEnabled",g.Get(typeof(Behaviour),"enabled",guide));guidePath=g.SetVar(guidePath,"EvacGuideCanvasWasActive",g.Get(typeof(GameObject),"activeSelf",g.Get(typeof(Component),"gameObject",oldCanvas)));guidePath=g.SetVar(guidePath,"EvacGuideSuppressed",true);guidePath=g.Set(guidePath,typeof(Behaviour),"enabled",guide,false);g.Do(guidePath,typeof(GameObject),"SetActive",g.Get(typeof(Component),"gameObject",oldCanvas),OneBool,false);
            var show=g.Branch(hide.ifFalse,And(g,Is(g,phase,false),g.Var("EvacGuideSuppressed",flow)));guidePath=g.Set(show.ifTrue,typeof(Behaviour),"enabled",guide,g.Var("EvacGuideWasEnabled",flow));guidePath=g.Do(guidePath,typeof(GameObject),"SetActive",g.Get(typeof(Component),"gameObject",oldCanvas),OneBool,g.Var("EvacGuideCanvasWasActive",flow));g.SetVar(guidePath,"EvacGuideSuppressed",false);
        }
        static void GateEvacuationCompletion(ScriptMachine original,YanYanaGraphAuthor g)
        {
            if(Variables.Object(flow).IsDefined("EvacCompletionGatesV2"))return;
            var old=new YanYanaGraphAuthor(original);
            foreach(var set in original.graph.units.OfType<SetVariable>().Where(s=>EvacRead(original.graph,s.name) as string=="Phase"&&Equals(EvacRead(original.graph,s.input),4)).ToArray())
            {
                var edge=original.graph.controlConnections.FirstOrDefault(c=>c.destination==set.assign);if(!(edge?.source.unit is If test))continue;
                var existing=original.graph.valueConnections.FirstOrDefault(c=>c.destination==test.condition);if(existing==null)continue;var value=existing.source;original.graph.valueConnections.Remove(existing);old.Bind(test.condition,And(old,value,Is(old,old.Var("AftershockDone",flow),1)));
            }
            foreach(var machine in cast["Idil"].GetComponents<ScriptMachine>().Where(m=>m.graph.title=="Yakından etkileşim · EnterFirefighter"))
            {
                var a=new YanYanaGraphAuthor(machine);
                foreach(var click in machine.graph.units.OfType<OnPointerClick>().ToArray())
                {var edge=machine.graph.controlConnections.FirstOrDefault(c=>c.source==click.trigger);if(edge==null)continue;var next=edge.destination;machine.graph.controlConnections.Remove(edge);var ready=a.Branch(click.trigger,Is(a,a.Var("EvacSafeRoute",flow),1));a.Link(ready.ifTrue,next);Text(a,ready.ifFalse,lineText,"İdil: Önce Eren’e duvarı bildirip açılan geçişi kullanın.");}
                foreach(var trigger in machine.graph.units.OfType<TriggerCustomEvent>().Where(e=>EvacRead(machine.graph,e.name) as string=="EnterFirefighter").ToArray())
                {var edge=machine.graph.controlConnections.FirstOrDefault(c=>c.destination==trigger.enter);if(edge==null)continue;var before=edge.source;machine.graph.controlConnections.Remove(edge);var ready=a.Branch(before,Is(a,a.Var("EvacSafeRoute",flow),1));a.Link(ready.ifTrue,trigger.enter);Text(a,ready.ifFalse,lineText,"İdil: Önce Eren’e duvarı bildirip onun açtığı geçişi kullanın.");}a.Dirty();
            }
            old.Dirty();g.Initial("EvacCompletionGatesV2",true);
        }
    }
}





