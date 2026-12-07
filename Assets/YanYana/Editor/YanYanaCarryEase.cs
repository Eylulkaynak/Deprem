using System;
using System.Linq;
using Deprem.Story;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace YanYana.Editor
{
    // Bakes the first pickup, room waypoints and forgiving table interaction into the existing scene.
    public static class YanYanaCarryEase
    {
        const string Title = "Oyun çantasına ve masaya ulaş";
        const string PointName = "Çanta hedef işareti";
        static object Constant(ValueInput p) => YanYanaActivityPresentation.Constant(p);
        static ValueOutput Is(YanYanaGraphAuthor g,object a,object b) => g.Binary<Equal>(a,b);
        static Transform[] Nodes() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()
            .SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();

        [MenuItem("Tools/Yan Yana/Art/Prepare Accessible Play Bag")]
        public static void Apply()
        {
            var nodes=Nodes();
            Transform Find(string name) => nodes.Single(t=>t.name==name);
            var flow=nodes.Single(t=>t.name.StartsWith("01 Akış")).gameObject;
            var existing=flow.GetComponents<ScriptMachine>().FirstOrDefault(m=>m.graph.title==Title);
            if(existing)
            {
                ClearDoorFromCloseup(new YanYanaGraphAuthor(existing),Find("Kapalı kapı").gameObject);
                GuidePickupAndTable(flow,Find);
                EditorSceneManager.MarkSceneDirty(flow.scene);return;
            }
            var kit=Find("Efe’nin taşınabilir oyun kutusu").gameObject;
            var mat=Find("Oyun kutusunun masadaki yeri");
            var main=new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title.StartsWith("Bizim mahalle · hafif")));
            var gesture=new YanYanaGraphAuthor(kit.GetComponents<ScriptMachine>().Single(m=>m.graph.units.OfType<OnEndDrag>().Any()));
            var waypoint=new YanYanaGraphAuthor(flow,Title);
            var actor=nodes.Single(t=>t.name=="Ada" && t.GetComponent<StoryPlayerMovement>());
            var camera=nodes.Select(t=>t.GetComponent<Camera>()).First(c=>c && c.CompareTag("MainCamera"));
            var shelf=Find("Yakından incele · intro").GetComponent<CinemachineCamera>();

            Frame(shelf,new Vector3(-3.27f,1.51f,-4.19f),new Vector3(-2.12f,.83f,-2.88f),52,flow);


            Touch(gesture,flow,kit);
            Placement(main,kit);
            FitArms(main,actor,kit.transform);
            Mark(waypoint,nodes,actor,kit,mat,camera);
            ClearDoorFromCloseup(waypoint,Find("Kapalı kapı").gameObject);
            GuidePickupAndTable(flow,Find);
            UpdateWords(flow);
            main.Dirty();gesture.Dirty();waypoint.Dirty();
            EditorSceneManager.MarkSceneDirty(flow.scene);
        }

        static void GuidePickupAndTable(GameObject flow,Func<string,Transform> find)
        {
            var main=new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title.StartsWith("Bizim mahalle · hafif")));
            const string key="PlayBagTableFraming";
            if(main.Graph.variables.IsDefined(key))return;
            var table=find("Yakından incele · introDrop").GetComponent<CinemachineCamera>();
            Frame(table,new Vector3(2.72f,1.69f,-4.89f),new Vector3(1.24f,.84f,-3.26f),54,flow);
            // The picture guide and the touch surface both refer to the canvas body below the straps.
            var target=YanYanaPlayBag.ShelfBag+Vector3.up*.11f;
            find("Kutuyu kavrama noktası").position=target;
            foreach(var cue in main.Graph.units.OfType<SetVariable>().Where(u=>Equals(Constant(u.name),"IntroCuePosition")).ToArray())
                if(Constant(cue.input) is Vector3 v && Vector2.Distance(new Vector2(v.x,v.z),new Vector2(target.x,target.z))<.16f)
                    main.Replace(cue.input,target);
            main.Graph.variables.Set(key,true);main.Dirty();
        }

        static void ClearDoorFromCloseup(YanYanaGraphAuthor g,GameObject door)
        {
            const string key="PlayBagDoorRay";
            if(g.Graph.variables.IsDefined(key))return;
            g.Initial(key,false);
            // The opening cuts the door out visually, but its real evacuation collider must remain.
            var stage=g.Var("Workspace");
            var close=g.Binary<Or>(Is(g,stage,"intro"),Is(g,stage,"introDrop"));
            var tick=g.Add(new Unity.VisualScripting.LateUpdate());
            var changed=g.Branch(tick.trigger,g.Binary<NotEqual>(close,g.Var(key)));
            var latch=g.SetVar(changed.ifTrue,key,close);
            g.Set(latch,typeof(GameObject),"layer",door,g.Choose(close,2,door.layer));
            g.Graph.variables.Set(key,true);g.Dirty();
        }

        static void Frame(CinemachineCamera camera,Vector3 eye,Vector3 focus,float fov,GameObject flow)
        {
            camera.transform.position=eye;camera.transform.LookAt(focus);
            var lens=camera.Lens;lens.FieldOfView=fov;camera.Lens=lens;
            YanYanaMotionPresentationAuthoring.PatchLens(flow,camera,fov);
        }

        static void Touch(YanYanaGraphAuthor g,GameObject flow,GameObject kit)
        {
            // Input stays on the same object, so presses on the edge of the cloth resolve to the bag.
            var broad=kit.AddComponent<BoxCollider>();
            broad.size=new Vector3(1.72f,1.27f,1.26f);
            broad.center=new Vector3(0,.13f,0);broad.isTrigger=true;broad.enabled=false;
            var station=g.Var("Workspace",flow);
            var pickup=Is(g,station,"intro");var table=Is(g,station,"introDrop");
            var near=g.Binary<Or>(pickup,table);
            var frame=g.Add(new Unity.VisualScripting.Update());
            var free=g.Binary<And>(g.Negate(g.Var("Paused",flow)),g.Negate(g.Var("Busy",flow)));
            g.Set(frame.trigger,typeof(Collider),"enabled",broad,g.Binary<And>(near,free));
            // Preserve original pointer ownership and all horizontal turning while walking.
            var release=g.Graph.units.OfType<OnEndDrag>().Single();
            var start=g.Var("IntroDragStart",flow);
            var finger=g.Get(typeof(PointerEventData),"position",release.data);
            var delta=g.Binary<Vector2Subtract>(finger,start);
            var distance=g.Get(typeof(Vector2),"magnitude",delta);
            var threshold=g.Binary<ScalarMultiply>(g.Get(typeof(Screen),"width"),.016f);
            var moved=g.Binary<GreaterOrEqual>(distance,threshold);
            TriggerCustomEvent Send(string name)=>g.Graph.units.OfType<TriggerCustomEvent>().Single(e=>Equals(Constant(e.name),name));
            If Before(TriggerCustomEvent evt)=>(If)evt.enter.connections.Single().source.unit;
            var pick=Before(Send("IntroPicked"));
            g.Replace(pick.condition,moved);
            var aligned=Before(Send("IntroPlace"));
            var drop=(If)aligned.enter.connections.Single().source.unit;
            g.Replace(drop.condition,g.Binary<And>(table,moved));g.Replace(aligned.condition,true);

            var drag=g.Graph.units.OfType<OnDrag>().Single();
            var move=g.Graph.units.OfType<SetMember>().Single(s=>s.member.name=="position" && s.input.hasValidConnection);
            var travel=g.Get(typeof(Vector2),"magnitude",g.Binary<Vector2Subtract>(g.Get(typeof(PointerEventData),"position",drag.data),start));
            var progress=g.Call(typeof(Mathf),"Clamp01",null,new[]{typeof(float)},g.Binary<ScalarDivide>(travel,g.Binary<ScalarMultiply>(g.Get(typeof(Screen),"width"),.12f))).result;
            g.Replace(move.input,g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},YanYanaPlayBag.ShelfBag,YanYanaPlayBag.ShelfBag+Vector3.right*.035f,progress).result);
            var turn=g.Graph.units.OfType<SetVariable>().Single(v=>Equals(Constant(v.name),"IntroTurn") && v.input.connection?.source.unit is InvokeMember c && c.member.name=="Clamp01");
            g.Replace(turn.input,g.Choose(table,g.Var("IntroOrientation",flow),turn.input.connection.source));

            var tap=g.Add(new OnPointerClick());g.Bind(tap.target,kit);
            var clean=g.Binary<And>(free,g.Binary<And>(Is(g,g.Var("IntroDone",flow),0),g.Negate(g.Get(typeof(PointerEventData),"dragging",tap.data))));
            var can=g.Branch(tap.trigger,g.Binary<And>(near,g.Binary<And>(clean,g.Negate(g.Var("IntroDragging",flow))))).ifTrue;
            var atShelf=g.Branch(can,pickup);
            g.Send(atShelf.ifTrue,flow,"IntroPicked");g.Send(atShelf.ifFalse,flow,"IntroPlace");
        }

        static void Placement(YanYanaGraphAuthor g,GameObject kit)
        {
            const string start="Çantanın bırakılırken yönü";
            g.Initial(start,Quaternion.identity);
            var begin=g.Graph.units.OfType<CustomEvent>().Single(e=>Equals(Constant(e.name),"IntroPlace"));
            var link=begin.trigger.connection;var dest=link.destination;g.Graph.controlConnections.Remove(link);
            g.Link(g.SetVar(begin.trigger,start,g.Get(typeof(Transform),"rotation",kit.transform)),dest);
            var lower=g.Graph.units.OfType<SetMember>().Single(s=>s.member.name=="position" && Equals(Constant(s.target),kit.transform) &&
                s.input.connection?.source.unit is InvokeMember m && m.member.name=="Lerp");
            var glide=(InvokeMember)lower.input.connection.source.unit;
            var next=lower.assigned.connection;var after=next.destination;g.Graph.controlConnections.Remove(next);
            var blend=glide.inputParameters[2].connection.source;
            var smooth=g.Call(typeof(Mathf),"SmoothStep",null,new[]{typeof(float),typeof(float),typeof(float)},0f,1f,blend).result;
            g.Replace(glide.inputParameters[2],smooth);
            var rotate=g.Call(typeof(Quaternion),"Slerp",null,new[]{typeof(Quaternion),typeof(Quaternion),typeof(float)},g.Var(start),Quaternion.Euler(0,90,0),smooth).result;
            g.Link(g.Set(lower.assigned,typeof(Transform),"rotation",kit.transform,rotate),after);
        }

        static void FitArms(YanYanaGraphAuthor g,Transform actor,Transform bag)
        {
            var rightBone=actor.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.RightUpperArm);
            foreach(var solve in g.Graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="SolveArm").ToArray())
            {
                bool right=Equals(Constant(solve.inputParameters[0]),rightBone);
                var pole=solve.inputParameters[4].connection?.source.unit as InvokeMember;
                if(pole!=null && pole.member.name=="TransformDirection")
                    g.Replace(pole.inputParameters[0],new Vector3(right?1.05f:-1.05f,-.65f,-.13f));
            }
            foreach(var point in g.Graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="TransformPoint" && Equals(Constant(u.target),bag)).ToArray())
            {
                var p=point.inputParameters[0];
                if(Constant(p) is Vector3 v && Mathf.Abs(v.y-.251f)<.001f)
                {
                    bool right=v.x>0;
                    var loweringTurn=g.Binary<And>(Is(g,g.Var("IntroStage"),3),Is(g,g.Var("IntroOrientation"),1));
                    var time=g.Binary<ScalarDivide>(g.Var("IntroPlaceProgress"),.85f);
                    var fraction=g.Call(typeof(Mathf),"SmoothStep",null,new[]{typeof(float),typeof(float),typeof(float)},1f,0f,time).result;
                    var grip=g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},
                        YanYanaIntroHandSeams.GripLocal(right,0),YanYanaIntroHandSeams.GripLocal(right,1),g.Choose(loweringTurn,fraction,0f)).result;
                    g.Replace(p,grip);
                }
                else if(p.connection?.source.unit is InvokeMember path && path.member.name=="Lerp" && Constant(path.inputParameters[0]) is Vector3 from)
                {
                    bool right=from.x>0;
                    g.Replace(path.inputParameters[0],YanYanaIntroHandSeams.GripLocal(right,0));
                    g.Replace(path.inputParameters[1],YanYanaIntroHandSeams.GripLocal(right,1));
                }
            }
        }

        static void Mark(YanYanaGraphAuthor g,Transform[] nodes,Transform ada,GameObject kit,Transform mat,Camera camera)
        {
            var canvas=nodes.Single(t=>t.name=="Hareket ipucu").GetComponentInParent<Canvas>(true).rootCanvas;
            var pin=new GameObject(PointName,typeof(RectTransform),typeof(RawImage));
            var rect=(RectTransform)pin.transform;rect.SetParent(canvas.transform,false);rect.SetAsFirstSibling();
            rect.sizeDelta=new Vector2(67,67);rect.pivot=new Vector2(.5f,0);
            var icon=pin.GetComponent<RawImage>();
            icon.texture=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Story/UI/ThirdParty/CartoonUIPack/basic orange/arrow down.png");
            if(!icon.texture)throw new InvalidOperationException("Could not load the room's waypoint arrow.");
            var controller=new YanYanaGraphAuthor(pin,"Gösterilen hedefe yürü");
            var click=controller.Add(new OnPointerClick());controller.Bind(click.target,pin);
            var owner=g.Owner;
            var accept=controller.Binary<And>(controller.Negate(controller.Var("Busy",owner)),controller.Negate(controller.Var("Paused",owner)));
            var active=controller.Branch(click.trigger,accept).ifTrue;
            var source=controller.Branch(active,Is(controller,controller.Var("IntroStage",owner),1));
            controller.Send(source.ifTrue,owner,"ApproachIntroSource");
            controller.Do(source.ifFalse,typeof(StoryPlayerMovement),"TrySetDestination",ada.GetComponent<StoryPlayerMovement>(),new[]{typeof(Vector3)},new Vector3(1.4f,0,-3.2f));
            controller.Dirty();
            var shelf=Is(g,g.Var("IntroStage"),1);
            var work=Is(g,g.Var("Workspace"),"");
            var stage=g.Binary<Or>(shelf,Is(g,g.Var("IntroStage"),2));
            var show=g.Binary<And>(g.Binary<And>(Is(g,g.Var("IntroDone"),0),Is(g,g.Var("Phase"),0)),g.Binary<And>(work,stage));
            show=g.Binary<And>(show,g.Binary<And>(g.Negate(g.Var("Busy")),g.Negate(g.Var("Paused"))));
            var frame=g.Add(new Unity.VisualScripting.LateUpdate());
            var path=g.Active(frame.trigger,pin,show);
            var visible=g.Branch(path,show).ifTrue;
            var world=g.Choose(shelf,YanYanaPlayBag.ShelfBag+Vector3.up*.30f,mat.position+Vector3.up*.075f);
            var projected=g.Call(typeof(Camera),"WorldToViewportPoint",camera,new[]{typeof(Vector3)},world).result;
            var x=g.Get(typeof(Vector3),"x",projected);var y=g.Get(typeof(Vector3),"y",projected);
            var behind=g.Binary<Less>(g.Get(typeof(Vector3),"z",projected),0f);
            x=g.Call(typeof(Mathf),"Clamp",null,new[]{typeof(float),typeof(float),typeof(float)},g.Choose(behind,g.Binary<ScalarSubtract>(1f,x),x),.09f,.91f).result;
            y=g.Call(typeof(Mathf),"Clamp",null,new[]{typeof(float),typeof(float),typeof(float)},g.Choose(behind,.22f,y),.22f,.74f).result;


            var horizontal=g.Call(typeof(Vector2),"op_Multiply",null,new[]{typeof(Vector2),typeof(float)},Vector2.right,x).result;
            var vertical=g.Call(typeof(Vector2),"op_Multiply",null,new[]{typeof(Vector2),typeof(float)},Vector2.up,y).result;
            var point=g.Call(typeof(Vector2),"op_Addition",null,new[]{typeof(Vector2),typeof(Vector2)},horizontal,vertical).result;
            visible=g.Set(visible,typeof(RectTransform),"anchorMin",rect,point);
            visible=g.Set(visible,typeof(RectTransform),"anchorMax",rect,point);
            g.Set(visible,typeof(RectTransform),"anchoredPosition",rect,Vector2.zero);
            pin.SetActive(false);
        }

        static void UpdateWords(GameObject flow)
        {
            string Map(string line)
            {
                switch(line)
                {
                    case "Çantanın saplarını tut":return "Çantaya dokunup al";
                    case "Sapları Ada’ya doğru sürükle":return "Çantaya dokun";
                    case "Yana sürükle: çevir · aşağı sürükle: bırak":return "Masaya dokun";
                    case "Ada: İki tutamağından kavrayabilirim.":return "Ada: Çantayı aldığımda masaya götüreceğim.";
                    case "Efe: Ağaç işaretli yer!":return "Efe: Masaya dokunup çantayı bırakabilirsin.";
                    case "Çantayı masaya bırak":return "Masaya dokunup çantayı bırak";
                    default:return line;
                }
            }
            foreach(var machine in flow.GetComponents<ScriptMachine>())
            {
                foreach(var u in machine.graph.units)
                {
                    if(u is Literal l && l.value is string s)l.value=Map(s);
                    foreach(var key in u.defaultValues.Keys.ToArray())if(u.defaultValues[key] is string v)u.defaultValues[key]=Map(v);
                }
                EditorUtility.SetDirty(machine);
            }
        }
    }
}