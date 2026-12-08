// Scene migration only. The player uses the existing movement/IK managers and native graphs.
using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;
using Unity.VisualScripting;
using Unity.Cinemachine;
using Deprem.Story;
using static YanYana.Editor.YanYanaHomeSafetyReview;

namespace YanYana.Editor
{
    public static class YanYanaHomeSafetyGameplay
    {
        const string Prefix = "Güvenli Ev · ";
        static readonly Type[] None = Type.EmptyTypes, Bool = { typeof(bool) }, Vec = { typeof(Vector3) };
        public static readonly Vector3 BoxStart = new Vector3(-3.1f, .017f, -2.23f);
        public static readonly Vector3 BoxPark = new Vector3(-3.55f, .021f, -.15f);
        public static readonly Vector3 BoxApproach = new Vector3(-3.1f, 0, -1.90f);
        public static readonly Vector3 BoxDestination = new Vector3(-3.21f, 0, -.15f);
        static GameObject rig, flow, ada, derya, box;
        static StoryPlayerMovement adaMover, adultMover;
        static StorySiblingFollower efe;
        static TMP_Text goal, line, gesture;
        static Material teal, gold, metal;
        static YanYanaGraphAuthor hub;
        struct SafetyPalm { public Vector3 center, forward, normal; }
        static SafetyPalm[] adultPalms;
        static Quaternion adultLean;
        static object Read(YanYanaGraphAuthor g, ValueInput input) => input.unit.defaultValues.TryGetValue(input.key, out var value) ? value : (g.Graph.valueConnections.FirstOrDefault(c => c.destination == input)?.source.unit as Literal)?.value;
        static ValueOutput Eq(YanYanaGraphAuthor g, object a, object b) => g.Binary<Equal>(a,b);
        static ValueOutput And(YanYanaGraphAuthor g, object a, object b) => g.Binary<And>(a,b);
        static ValueOutput Or(YanYanaGraphAuthor g, object a, object b) => g.Binary<Or>(a,b);
        static ValueOutput Add(YanYanaGraphAuthor g, object a, object b) => g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},a,b).result;
        static ValueOutput Lerp(YanYanaGraphAuthor g, object a, object b, object t) => g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},a,b,t).result;
        static ValueOutput Pos(YanYanaGraphAuthor g, GameObject o) => g.Get(typeof(Transform),"position",o.transform);
        static ValueOutput Near(YanYanaGraphAuthor g, GameObject o, object target, float distance=.24f) => g.Binary<Less>(g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},Pos(g,o),target).result,distance);
        static ValueOutput Available(YanYanaGraphAuthor g) => And(g,Eq(g,g.Var("Phase",flow),0),And(g,Eq(g,g.Var("Paused",flow),false),Eq(g,g.Var("Busy",flow),false)));
        static ValueOutput Explore(YanYanaGraphAuthor g) => And(g,Available(g),And(g,Eq(g,g.Var("Workspace",flow),""),Eq(g,g.Var("IntroDone",flow),1)));
        static ValueOutput Work(YanYanaGraphAuthor g, string id) => And(g,Available(g),Eq(g,g.Var("Workspace",flow),id));
        static ControlOutput Text(YanYanaGraphAuthor g, ControlOutput p, TMP_Text target, string value) => g.Set(p,typeof(TMP_Text),"text",target,value);
        static ControlOutput Move(YanYanaGraphAuthor g, ControlOutput p, StoryPlayerMovement mover, Vector3 at) => g.Do(p,typeof(StoryPlayerMovement),"TrySetDestination",mover,Vec,at);
        static ControlOutput Lock(YanYanaGraphAuthor g, ControlOutput p, StoryPlayerMovement mover, bool value) => g.Do(p,typeof(StoryPlayerMovement),"SetStoryInputLocked",mover,Bool,value);
        static ControlOutput WaitUntil(YanYanaGraphAuthor g, ControlOutput p, object condition) { var u=g.Add(new WaitUntilUnit());g.Bind(u.condition,condition);g.Link(p,u.enter);return u.exit; }
        static ControlOutput Arrive(YanYanaGraphAuthor g, ControlOutput p, object condition)
        {
            p=g.SetVar(p,"ArrivalDeadline",g.Binary<ScalarSubtract>(g.Get(typeof(Time),"time"),-25f));
            p=WaitUntil(g,p,Or(g,condition,g.Binary<Greater>(g.Get(typeof(Time),"time"),g.Var("ArrivalDeadline"))));
            var arrived=g.Branch(p,condition);g.Send(arrived.ifFalse,flow,"Explore");return arrived.ifTrue;
        }
        static CustomEvent Listen(YanYanaGraphAuthor g, string name) { var e=g.Add(new CustomEvent());g.Bind(e.name,name);g.Bind(e.target,flow);return e; }
        static GameObject Group(string name, Transform parent, Vector3 world)
        { var o=new GameObject(name);o.transform.SetParent(parent,false);o.transform.position=world;return o; }
        static GameObject Cube(string name, Transform parent, Vector3 world, Vector3 size, Material material)
        { var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=name;UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());o.transform.SetParent(parent,true);o.transform.position=world;o.transform.localScale=size;o.GetComponent<Renderer>().sharedMaterial=material;return o; }
        static Material Mat(string name, Color color)
        { string path="Assets/YanYana/Art/Materials/"+name+".mat"; var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.2f);EditorUtility.SetDirty(m);return m; }
        static CinemachineCamera View(string key, Vector3 position, Vector3 target, float fov=48)
        {
            var o=Group("Safety_Camera_"+key,rig.transform,position);o.transform.LookAt(target);var view=o.AddComponent<CinemachineCamera>();
            var lens=view.Lens;lens.ModeOverride=LensSettings.OverrideModes.Perspective;lens.FieldOfView=fov;lens.NearClipPlane=.04f;lens.FarClipPlane=25;view.Lens=lens;view.Priority=55;o.SetActive(false);
            var blends=Camera.main.GetComponent<CinemachineBrain>().CustomBlends;
            if(blends){blends.CustomBlends=(blends.CustomBlends??Array.Empty<CinemachineBlenderSettings.CustomBlend>()).Where(b=>b.From!=o.name&&b.To!=o.name).Concat(new[]{
                new CinemachineBlenderSettings.CustomBlend{From="**ANY CAMERA**",To=o.name,Blend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0)},
                new CinemachineBlenderSettings.CustomBlend{From=o.name,To="**ANY CAMERA**",Blend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0)}}).ToArray();EditorUtility.SetDirty(blends);}
            return view;
        }
        [MenuItem("Tools/Yan Yana/Art/Apply Home Safety Gameplay")]
        public static void ApplyAndSave()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=ScenePath)throw new InvalidOperationException("Open the adventure in Edit mode.");
            Directory.CreateDirectory(Evidence);
            flow=YanYanaHomeSafetyReview.Flow;ada=Find("Ada");derya=Find("Derya");box=Find("Çıkış önündeki hafif oyuncak kutusu");
            adaMover=ada.GetComponent<StoryPlayerMovement>();adultMover=derya.GetComponent<StoryPlayerMovement>();efe=Find("Efe").GetComponent<StorySiblingFollower>();
            ReadAdultPalms();
            // Derya prepares the shelf hardware in the work bay, clear of the shared kitchen passage.
            derya.transform.position=new Vector3(3.07f,0,2.64f);
            derya.GetComponent<NavMeshAgent>().stoppingDistance=.025f;
            var movementSettings=new SerializedObject(adultMover);movementSettings.FindProperty("arrivalPadding").floatValue=.015f;movementSettings.ApplyModifiedPropertiesWithoutUndo();
            var primary=new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Kesintisiz macera · gerçek nesne durumları"));
            var labels=primary.Graph.units.OfType<SetMember>().Where(u=>u.member.targetType==typeof(TMP_Text)&&u.member.name=="text").ToArray();
            TMP_Text Label(string value)=>labels.Where(u=>Read(primary,u.input) as string==value).Select(u=>Read(primary,u.target) as TMP_Text).First(t=>t);
            goal=Label("Çantanı işe yarar hâle getir");gesture=Label("Zemine dokunarak odada dolaş");line=Label("Efe: Önce işe yarıyorlar mı bakalım. Sonra çantaya koyarız.");
            foreach(var m in All<ScriptMachine>().Where(m=>m.graph.title.StartsWith(Prefix)).ToArray())UnityEngine.Object.DestroyImmediate(m);
            foreach(var t in All<Transform>().Where(t=>t.name=="Safety_Gameplay").ToArray())UnityEngine.Object.DestroyImmediate(t.gameObject);
            rig=Group("Safety_Gameplay",SceneManager.GetActiveScene().GetRootGameObjects().First(o=>o.name.StartsWith("04 ")).transform,Vector3.zero);
            teal=Mat("Safety_Teal",new Color(.08f,.4f,.37f));gold=Mat("Safety_Gold",new Color(1,.70f,.25f));metal=Mat("Safety_Metal",new Color(.55f,.62f,.60f));
            var wallMaterial=All<MeshRenderer>().First(r=>r.name.Contains("Wall")&&r.bounds.center.z>3).sharedMaterial;
            var sideWall=Cube("Safety_WardrobeSideWall",rig.transform,new Vector3(-3.90f,1.35f,3.13f),new Vector3(.16f,2.70f,1.42f),wallMaterial);sideWall.AddComponent<BoxCollider>();
            hub=new YanYanaGraphAuthor(flow,Prefix+"çalışma ve dönüş");
            foreach(string variable in new[]{"SafetyActive","SafetyPressed","SafetyPose"})hub.Initial(variable,false);
            hub.Initial("SafetyStage",0);hub.Initial("SafetyProgress",0f);hub.Initial("SafetyLift",0f);hub.Initial("SafetyPointer",-999);hub.Initial("SafetyStartScreen",Vector2.zero);
            AuthorCaptions();
            AuthorFurniture("shelf",Find("Hazırlanabilir raf"),"ShelfSecured",new Vector3(3.07f,0,2.64f),new Vector3(3.56f,1.03f,2.865f),new Vector3(3.75f,.96f,2.52f));
            AuthorFurniture("wardrobe",Find("Hazırlanabilir dolap"),"WardrobeSecured",new Vector3(-3.43f,0,2.46f),new Vector3(-3.68f,1.03f,2.73f),new Vector3(-3.75f,.96f,2.42f));
            AuthorBox(primary);
            var cleanup=hub.Event("Explore");var p=cleanup.trigger;
            p=hub.Set(p,typeof(UnityEngine.UI.Selectable),"interactable",Find("ActivityBack").GetComponent<UnityEngine.UI.Button>(),true);
            foreach(var view in rig.GetComponentsInChildren<CinemachineCamera>(true))p=hub.Active(p,view.gameObject,false);
            p=hub.SetVar(p,"SafetyActive",false);p=hub.SetVar(p,"SafetyPressed",false);p=hub.SetVar(p,"SafetyPose",false);p=hub.SetVar(p,"Role","Ada");p=hub.SetVar(p,"AdultWorking",false);
            hub.Do(p,typeof(Animator),"SetInteger",ada.GetComponentInChildren<Animator>(),new[]{typeof(string),typeof(int)},"Pose",0);
            var controls=hub.Add(new Unity.VisualScripting.LateUpdate());var safetyWork=hub.Branch(controls.trigger,hub.Call(typeof(string),"StartsWith",hub.Var("Workspace"),new[]{typeof(string)},"homesafety").result);
            var occupied=And(hub,Eq(hub,hub.Var("Workspace"),"homesafetybox"),hub.Binary<Greater>(hub.Var("SafetyStage"),0));
            p=hub.Active(safetyWork.ifTrue,Find("ActivityBack"),Eq(hub,occupied,false));hub.Set(p,typeof(UnityEngine.UI.Selectable),"interactable",Find("ActivityBack").GetComponent<UnityEngine.UI.Button>(),Eq(hub,hub.Var("Busy"),false));
            var pause=hub.Event("PauseAllPhysical");p=hub.SetVar(pause.trigger,"SafetyPressed",false);p=hub.SetVar(p,"SafetyPointer",-999);
            var lifting=hub.Branch(p,Eq(hub,hub.Var("SafetyStage"),0));hub.SetVar(lifting.ifTrue,"SafetyLift",0f);
            var lowering=hub.Branch(lifting.ifFalse,Eq(hub,hub.Var("SafetyStage"),2));hub.SetVar(lowering.ifTrue,"SafetyLift",1f);
            hub.Dirty();primary.Dirty();
            // The movable obstacle must not leave a permanent baked hole at its original position.
            var modifier=box.GetComponent<NavMeshModifier>()??box.AddComponent<NavMeshModifier>();modifier.ignoreFromBuild=true;
            var surface=All<NavMeshSurface>().First(s=>s.gameObject.scene==SceneManager.GetActiveScene());var saved=surface.navMeshData;surface.BuildNavMesh();
            if(saved){var generated=surface.navMeshData;surface.RemoveData();EditorUtility.CopySerialized(generated,saved);surface.navMeshData=saved;surface.AddData();EditorUtility.SetDirty(saved);}
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();Inspect();
            File.WriteAllText(Evidence+"/authoring.txt","Scene migration applied. Existing movement and arm solver only; no new runtime C#. Input and geometry validation pending.\n");
        }
        static void AuthorCaptions()
        {
            // Other preparation/quake presentation graphs also toggle these shared source labels.
            // Keep their normal rules, and exclude this workspace from each of those writes.
            if(!Variables.Object(flow).IsDefined("SafetyCaptionRulesV1"))
            {
                foreach(var machine in All<ScriptMachine>().Where(m=>!m.graph.title.StartsWith(Prefix)))
                {
                    var existing=new YanYanaGraphAuthor(machine);
                    foreach(var setter in existing.Graph.units.OfType<InvokeMember>().Where(u=>u.member.targetType==typeof(GameObject)&&u.member.name=="SetActive"&&new[]{goal.gameObject,line.gameObject,gesture.gameObject}.Contains(Read(existing,u.target) as GameObject)).ToArray())
                    {
                        var input=setter.inputParameters[0];object before=input.hasValidConnection?(object)input.connection.source:Read(existing,input);
                        foreach(var c in existing.Graph.valueConnections.Where(c=>c.destination==input).ToArray())existing.Graph.valueConnections.Remove(c);
                        var at=existing.Call(typeof(string),"StartsWith",existing.Var("Workspace",flow),new[]{typeof(string)},"homesafety").result;
                        existing.Bind(input,And(existing,before,Eq(existing,at,false)));
                    }
                    existing.Dirty();
                }
                hub.Initial("SafetyCaptionRulesV1",true);
            }
            foreach(var source in new[]{goal,line,gesture})
            {
                string name="KKTC_Safety_"+source.transform.parent.name;
                var old=source.transform.parent.Find(name);if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
                var copy=UnityEngine.Object.Instantiate(source.gameObject,source.transform.parent);copy.name=name;
                foreach(Transform child in copy.transform.Cast<Transform>().ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
                var label=copy.GetComponent<TMP_Text>();label.enabled=true;label.raycastTarget=false;label.enableAutoSizing=true;label.fontSizeMax=source==goal?30:source==gesture?23:25;label.fontSizeMin=17;label.overflowMode=TextOverflowModes.Ellipsis;copy.SetActive(false);
                var frame=hub.Add(new Unity.VisualScripting.LateUpdate());
                var at=hub.Branch(frame.trigger,hub.Call(typeof(string),"StartsWith",hub.Var("Workspace"),new[]{typeof(string)},"homesafety").result);
                var p=hub.Active(at.ifTrue,source.gameObject,false);p=hub.Active(p,copy,true);hub.Set(p,typeof(TMP_Text),"text",label,hub.Get(typeof(TMP_Text),"text",source));
                hub.Active(at.ifFalse,copy,false);var leave=hub.Event("Explore");hub.Active(leave.trigger,source.gameObject,true);
            }
        }
        static void AuthorFurniture(string key, GameObject furniture, string flag, Vector3 approach, Vector3 work, Vector3 cameraPosition)
        {
            foreach(var m in furniture.GetComponents<ScriptMachine>())UnityEngine.Object.DestroyImmediate(m);
            var strap=furniture.transform.Find("SafetyStrap").gameObject;
            foreach(Transform child in strap.transform.Cast<Transform>().ToArray())UnityEngine.Object.DestroyImmediate(child.gameObject);
            foreach(var component in strap.GetComponents<Component>().Where(c=>c is Renderer||c is MeshFilter||c is Collider).ToArray())UnityEngine.Object.DestroyImmediate(component);
            strap.transform.localScale=Vector3.one;strap.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            float sign=key=="shelf"?1:-1;var meshBounds=Bounds(furniture);
            float furnitureX=work.x, wallX=key=="shelf"?3.811f:-3.811f;
            Cube("Safety_"+key+"_webbing",strap.transform,new Vector3((furnitureX+wallX)*.5f,work.y,work.z),new Vector3(Mathf.Abs(wallX-furnitureX),.055f,.035f),teal);
            Cube("Safety_"+key+"_wallPlate",rig.transform,new Vector3(wallX,work.y,work.z),new Vector3(.018f,.15f,.12f),metal);
            var plateName="Safety_"+key+"_furniturePlate";
            var oldPlate=furniture.transform.Find(plateName);
            if(oldPlate)UnityEngine.Object.DestroyImmediate(oldPlate.gameObject);
            var plate=Cube(plateName,rig.transform,new Vector3(furnitureX-sign*.055f,work.y-.045f,work.z+.023f),new Vector3(.25f,.24f,.018f),metal);
            plate.transform.SetParent(furniture.transform,true);
            strap.SetActive(false);
            var control=Cube("Safety_"+key+"_fastener",rig.transform,work,new Vector3(.065f,.09f,.09f),gold);
            var slot=Cube("Safety_"+key+"_screwSlot",control.transform,work+Vector3.back*.049f,new Vector3(.043f,.010f,.008f),metal);slot.transform.localScale=new Vector3(.043f/.065f,.010f/.09f,.008f/.09f);
            var hit=control.AddComponent<BoxCollider>();hit.size=new Vector3(3.2f,2.4f,2.4f);control.SetActive(false);
            var view=View(key,cameraPosition,work+new Vector3(-sign*.02f,-.04f,0),70);
            Group("Safety_"+key+"_approach",rig.transform,approach);
            var g=new YanYanaGraphAuthor(furniture,Prefix+key+" yetişkinden yardım ve sabitleme");g.Initial("Working",false);g.Initial("AtFurniture",false);
            var click=g.Add(new OnPointerClick());g.Bind(click.target,furniture);
            var allowed=g.Branch(click.trigger,And(g,Explore(g),And(g,Eq(g,g.Var(flag,flow),0),Eq(g,g.Var("AdultWorking",flow),false))));
            var request=g.Event("SafetyRequest");g.Link(request.trigger,allowed.enter);
            var help=Group("Safety_"+key+"_help",rig.transform,key=="shelf"?new Vector3(3.44f,1.58f,2.878f):new Vector3(-3.18f,1.69f,2.748f));
            help.AddComponent<BoxCollider>().size=new Vector3(.30f,.16f,.025f);
            var helpGraph=new YanYanaGraphAuthor(flow,Prefix+key+" görünür yardım çağrısı");var helpClick=helpGraph.Add(new OnPointerClick());helpGraph.Bind(helpClick.target,help);helpGraph.Send(helpClick.trigger,furniture,"SafetyRequest");
            var helpUpdate=helpGraph.Add(new Unity.VisualScripting.Update());helpGraph.Active(helpUpdate.trigger,help,And(helpGraph,Eq(helpGraph,helpGraph.Var(flag,flow),0),And(helpGraph,Eq(helpGraph,helpGraph.Var("Phase",flow),0),Eq(helpGraph,helpGraph.Var("Workspace",flow),""))));helpGraph.Dirty();
            var p=g.SetVar(allowed.ifTrue,"AdultWorking",true,flow);p=g.SetVar(p,"Working",true);p=g.SetVar(p,"Busy",true,flow);
            p=Text(g,p,goal,"Derya’dan yardım iste");p=Text(g,p,line,"Derya: Gel, ben aletleri tutayım. Sen malzemeyi uzat.");g.Send(p,furniture,"SafetyBegin");
            // Make room through the existing navigation managers before the adult enters the work area.
            // The player never has to discover an artificial detour around their companion.
            var observer=key=="shelf"?new Vector3(1.50f,0,1.20f):new Vector3(-1.70f,0,.65f);
            var sibling=key=="shelf"?new Vector3(.60f,0,1.75f):new Vector3(-.95f,0,.45f);
            Group("Safety_"+key+"_observer",rig.transform,observer);Group("Safety_"+key+"_sibling",rig.transform,sibling);
            var begin=g.Event("SafetyBegin",true);p=Lock(g,begin.trigger,adaMover,false);
            p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",efe,Bool,false);
            p=g.Set(p,typeof(NavMeshAgent),"stoppingDistance",efe.GetComponent<NavMeshAgent>(),.12f);
            p=g.Do(p,typeof(NavMeshAgent),"SetDestination",efe.GetComponent<NavMeshAgent>(),Vec,sibling);
            p=Move(g,p,adaMover,observer);
            p=Arrive(g,p,And(g,Near(g,ada,observer,.38f),Near(g,efe.gameObject,sibling,.25f)));
            p=Lock(g,p,adaMover,true);p=g.Do(p,typeof(StoryPlayerMovement),"FaceTowards",adaMover,Vec,work);
            p=g.Do(p,typeof(StorySiblingFollower),"FaceTowards",efe,Vec,work);
            p=Lock(g,p,adultMover,false);p=Move(g,p,adultMover,approach);
            p=Arrive(g,p,Near(g,derya,approach,.055f));p=g.Do(p,typeof(StoryPlayerMovement),"Stop",adultMover,None);
            p=g.Do(p,typeof(StoryPlayerMovement),"FaceTowards",adultMover,Vec,Add(g,Pos(g,derya),Vector3.forward));
            p=Lock(g,p,adultMover,true);p=Lock(g,p,adaMover,true);p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",efe,Bool,false);
            p=g.SetVar(p,"Workspace","homesafety"+key,flow);p=g.SetVar(p,"Role","Derya",flow);p=g.SetVar(p,"SafetyProgress",0f,flow);p=g.SetVar(p,"SafetyPressed",false,flow);
            p=g.Active(p,view.gameObject,true);p=g.Active(p,control,true);p=g.Active(p,Find("ActivityBack"),true);p=g.SetVar(p,"AtFurniture",true);
            p=Text(g,p,goal,key=="shelf"?"Rafı duvara sabitle":"Dolabı duvara sabitle");p=Text(g,p,gesture,"Sarı bağlantıyı basılı tut");p=Text(g,p,line,"Derya: Sabitlemeyi ben yaparım. Sen biraz geri çekil.");p=g.Wait(p,.5f);g.SetVar(p,"Busy",false,flow);
            var input=new YanYanaGraphAuthor(control,Prefix+key+" bağlantı girişi");
            var down=input.Add(new OnPointerDown());input.Bind(down.target,control);var gate=input.Branch(down.trigger,And(input,Work(input,"homesafety"+key),Eq(input,input.Var("SafetyPressed",flow),false)));
            p=input.SetVar(gate.ifTrue,"SafetyPressed",true,flow);input.SetVar(p,"SafetyPointer",input.Get(typeof(PointerEventData),"pointerId",down.data),flow);
            var up=input.Add(new OnPointerUp());input.Bind(up.target,control);gate=input.Branch(up.trigger,Eq(input,input.Var("SafetyPointer",flow),input.Get(typeof(PointerEventData),"pointerId",up.data)));input.SetVar(gate.ifTrue,"SafetyPressed",false,flow);
            var update=input.Add(new Unity.VisualScripting.Update());gate=input.Branch(update.trigger,And(input,Work(input,"homesafety"+key),input.Var("SafetyPressed",flow)));
            var progress=input.Call(typeof(Mathf),"Clamp01",null,new[]{typeof(float)},input.Binary<ScalarSubtract>(input.Var("SafetyProgress",flow),input.Binary<ScalarMultiply>(input.Get(typeof(Time),"deltaTime"),-.55f))).result;
            p=input.SetVar(gate.ifTrue,"SafetyProgress",progress,flow);p=input.Set(p,typeof(Transform),"eulerAngles",control.transform,input.Call(typeof(Vector3),"op_Multiply",null,new[]{typeof(Vector3),typeof(float)},Vector3.forward,input.Binary<ScalarMultiply>(progress,540f)).result);
            var done=input.Branch(p,input.Binary<GreaterOrEqual>(input.Var("SafetyProgress",flow),.999f));p=input.SetVar(done.ifTrue,"Busy",true,flow);p=input.SetVar(p,"SafetyPressed",false,flow);input.Send(p,furniture,"SafetyComplete");
            var complete=g.Event("SafetyComplete",true);p=g.Active(complete.trigger,strap,true);p=g.Active(p,control,false);p=g.SetVar(p,flag,1,flow);
            p=Text(g,p,line,"Derya: Tamamdır, artık oynamıyor.");p=Text(g,p,gesture,"Duvar bağlantısı tamamlandı");p=g.Wait(p,1f);p=g.SetVar(p,"AtFurniture",false);p=g.SetVar(p,"Working",false);p=g.SetVar(p,"AdultWorking",false,flow);p=g.SetVar(p,"Role","Ada",flow);p=g.Active(p,view.gameObject,false);p=Lock(g,p,adultMover,false);p=g.Send(p,flow,"Explore");
            var late=g.Add(new Unity.VisualScripting.LateUpdate());var contact=g.Branch(late.trigger,And(g,g.Var("AtFurniture"),Eq(g,g.Var("Workspace",flow),"homesafety"+key)));
            var rightContact=Group("Safety_"+key+"_hand_right",rig.transform,work+(key=="shelf"?new Vector3(-.085f,-.07f,.010f):new Vector3(.48f,-.17f,.010f)));
            var leftContact=Group("Safety_"+key+"_hand_left",rig.transform,work+(key=="shelf"?new Vector3(-.72f,-.17f,.010f):new Vector3(.085f,-.07f,.010f)));
            var spine=derya.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.Spine);
            p=g.Set(contact.ifTrue,typeof(Transform),"localRotation",spine,adultLean);
            p=SolvePalm(g,p,true,rightContact);p=SolvePalm(g,p,false,leftContact);
            var leave=Listen(g,"Explore");p=g.SetVar(leave.trigger,"AtFurniture",false);p=g.SetVar(p,"Working",false);p=g.Active(p,control,false);p=g.Set(p,typeof(NavMeshAgent),"stoppingDistance",efe.GetComponent<NavMeshAgent>(),1.05f);Lock(g,p,adultMover,false);
            var releaseUpdate=input.Add(new Unity.VisualScripting.Update());var release=input.Branch(releaseUpdate.trigger,Eq(input,input.Var("Paused",flow),true));input.SetVar(release.ifTrue,"SafetyPressed",false,flow);
            g.Dirty();input.Dirty();
        }
        static void ReadAdultPalms()
        {
            // Read the actual skin once while authoring. Runtime graphs contain only the
            // measured palm offsets and native bone/arm operations.
            var preview=EditorSceneManager.NewPreviewScene();adultPalms=new SafetyPalm[2];
            try
            {
                var actor=UnityEngine.Object.Instantiate(derya);SceneManager.MoveGameObjectToScene(actor,preview);actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var animator=actor.GetComponentInChildren<Animator>();animator.Rebind();animator.Update(0);
                var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();var points=YanYanaEditableCharacterExport.EvaluateSurface(skin);var weights=skin.sharedMesh.boneWeights;
                var spine=animator.GetBoneTransform(HumanBodyBones.Spine);spine.rotation=Quaternion.AngleAxis(18,Vector3.right)*spine.rotation;adultLean=spine.localRotation;
                foreach(bool right in new[]{false,true})
                {
                    var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);var lower=animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);
                    // Evaluate before the lean, using the unchanged hand's original matrix.
                    spine.rotation=Quaternion.AngleAxis(-18,Vector3.right)*spine.rotation;
                    bool HandBone(int index)=>skin.bones[index]==hand||skin.bones[index].IsChildOf(hand);
                    var local=points.Where((point,i)=>{var w=weights[i];return (HandBone(w.boneIndex0)?w.weight0:0)+(HandBone(w.boneIndex1)?w.weight1:0)+(HandBone(w.boneIndex2)?w.weight2:0)+(HandBone(w.boneIndex3)?w.weight3:0)>.7f;}).Select(hand.InverseTransformPoint).ToArray();
                    if(local.Length<20)throw new InvalidOperationException("Derya hand surface could not be identified.");
                    var mean=local.Aggregate(Vector3.zero,(a,b)=>a+b)/local.Length;var covariance=Matrix4x4.zero;covariance[3,3]=1;
                    foreach(var point in local){var d=point-mean;for(int r=0;r<3;r++)for(int c=0;c<3;c++)covariance[r,c]+=d[r]*d[c]/local.Length;}for(int i=0;i<3;i++)covariance[i,i]+=1e-7f;
                    var normal=new Vector3(.27f,.43f,.71f);var inverse=covariance.inverse;for(int i=0;i<24;i++)normal=inverse.MultiplyVector(normal).normalized;
                    if(Vector3.Dot(hand.TransformDirection(normal),right?Vector3.left:Vector3.right)<0)normal=-normal;
                    var forward=Vector3.ProjectOnPlane(mean-hand.InverseTransformPoint(lower.position),normal).normalized;
                    var palmPoints=local.Where(v=>Vector3.Dot(v-mean,forward)<.02f).ToArray();var center=palmPoints.Aggregate(Vector3.zero,(a,b)=>a+b)/palmPoints.Length;
                    var depths=palmPoints.Select(v=>Vector3.Dot(v-center,normal)).OrderBy(v=>v).ToArray();center+=normal*depths[(int)(depths.Length*.8f)];
                    adultPalms[right?1:0]=new SafetyPalm{center=center,normal=normal,forward=forward};spine.rotation=Quaternion.AngleAxis(18,Vector3.right)*spine.rotation;
                }
            }
            finally{EditorSceneManager.ClosePreviewScene(preview);}
        }
        static ControlOutput SolvePalm(YanYanaGraphAuthor g,ControlOutput p,bool right,GameObject contact)
        {
            var definition=adultPalms[right?1:0];var animator=derya.GetComponentInChildren<Animator>();var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
            var vars=contact.AddComponent<Variables>();vars.declarations.Set("PalmCenter",definition.center);
            var rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward)*Quaternion.Inverse(Quaternion.LookRotation(definition.forward,definition.normal));
            for(int i=0;i<2;i++)
            {
                p=g.Set(p,typeof(Transform),"rotation",hand,rotation);
                var target=g.Binary<Vector3Subtract>(Pos(g,contact),g.Call(typeof(Transform),"TransformVector",hand,Vec,definition.center).result);
                p=Solve(g,p,derya,right,target);
            }
            return g.Set(p,typeof(Transform),"rotation",hand,rotation);
        }
        static ControlOutput Solve(YanYanaGraphAuthor g, ControlOutput p, GameObject actor, bool right, object target)
        {
            var animator=actor.GetComponentInChildren<Animator>();
            return g.Do(p,typeof(Deprem.Minigames.FirefighterExtinguishManager),"SolveArm",null,new[]{typeof(Transform),typeof(Transform),typeof(Transform),typeof(Vector3),typeof(Vector3)},animator.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm),animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm),animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand),target,new Vector3(right?.5f:-.5f,-1,0));
        }
        static void AuthorBox(YanYanaGraphAuthor primary)
        {
            var original=box.transform.position;var oldPark=Find("Kutunun güvenli köşesi").transform.position-Vector3.up*.012f;
            foreach(var m in box.GetComponents<ScriptMachine>())UnityEngine.Object.DestroyImmediate(m);
            box.transform.SetPositionAndRotation(BoxStart,Quaternion.identity);
            var mat=Find("Kutunun güvenli köşesi");mat.transform.position=BoxPark-Vector3.up*.006f;mat.transform.localScale=new Vector3(.46f,.01f,.37f);mat.GetComponent<Renderer>().sharedMaterial=teal;
            Find("Anchor_ExitBox").transform.position=BoxStart;
            var collider=box.GetComponent<BoxCollider>();collider.center=new Vector3(0,.14f,0);collider.size=new Vector3(.40f,.28f,.29f);
            var obstacle=box.GetComponent<NavMeshObstacle>();obstacle.center=collider.center;obstacle.size=collider.size;obstacle.carvingTimeToStationary=.05f;
            foreach(var setter in primary.Graph.units.OfType<SetMember>().Where(u=>u.member.name=="position"&&Read(primary,u.target) as Transform==box.transform).ToArray())
            {
                object value=Read(primary,setter.input);if(!(value is Vector3 v))continue;
                foreach(var connection in primary.Graph.valueConnections.Where(c=>c.destination==setter.input).ToArray())primary.Graph.valueConnections.Remove(connection);
                primary.Bind(setter.input,Vector3.Distance(v,original)<.1f?BoxStart:BoxPark);
            }
            Group("Safety_BoxApproach",rig.transform,BoxApproach);Group("Safety_BoxDestination",rig.transform,BoxDestination);
            var view=View("box",new Vector3(-1.2f,1.70f,-1.9f),new Vector3(-3.1f,.65f,-1.90f),62);
            var placeView=View("box_place",new Vector3(-3.70f,2.0f,-1.35f),new Vector3(-3.28f,.65f,-.15f),64);
            var g=new YanYanaGraphAuthor(box,Prefix+"hafif kutuyu kaldır taşı bırak");g.Initial("Approaching",false);
            var click=g.Add(new OnPointerClick{coroutine=true});g.Bind(click.target,box);var gate=g.Branch(click.trigger,And(g,Explore(g),Eq(g,g.Var("ExitBoxMoved",flow),0)));
            float normalStop=ada.GetComponent<NavMeshAgent>().stoppingDistance;
            float normalPadding=new SerializedObject(adaMover).FindProperty("arrivalPadding").floatValue;
            var p=g.SetVar(gate.ifTrue,"ApproachTarget",box,flow);p=g.Set(p,typeof(NavMeshAgent),"stoppingDistance",ada.GetComponent<NavMeshAgent>(),.025f);p=g.Set(p,typeof(StoryPlayerMovement),"arrivalPadding",adaMover,.005f);p=g.Set(p,typeof(Behaviour),"enabled",obstacle,false);p=g.Wait(p,.15f);var stillRequested=g.Branch(p,Eq(g,g.Var("ApproachTarget",flow),box));p=Move(g,stillRequested.ifTrue,adaMover,BoxApproach);g.SetVar(p,"Approaching",true);
            p=g.Set(stillRequested.ifFalse,typeof(Behaviour),"enabled",obstacle,true);p=g.Set(p,typeof(NavMeshAgent),"stoppingDistance",ada.GetComponent<NavMeshAgent>(),normalStop);g.Set(p,typeof(StoryPlayerMovement),"arrivalPadding",adaMover,normalPadding);
            var cancelTick=g.Add(new Unity.VisualScripting.Update());var cancelled=g.Branch(cancelTick.trigger,And(g,g.Var("Approaching"),Eq(g,Eq(g,g.Var("ApproachTarget",flow),box),false)));
            p=g.SetVar(cancelled.ifTrue,"Approaching",false);p=g.Set(p,typeof(Behaviour),"enabled",obstacle,true);p=g.Set(p,typeof(NavMeshAgent),"stoppingDistance",ada.GetComponent<NavMeshAgent>(),normalStop);g.Set(p,typeof(StoryPlayerMovement),"arrivalPadding",adaMover,normalPadding);
            var update=g.Add(new Unity.VisualScripting.Update());gate=g.Branch(update.trigger,And(g,g.Var("Approaching"),And(g,Eq(g,g.Var("ApproachTarget",flow),box),And(g,Explore(g),Near(g,ada,BoxApproach,.065f)))));
            p=g.SetVar(gate.ifTrue,"Approaching",false);p=g.SetVar(p,"Busy",true,flow);g.Send(p,box,"SafetyBoxOpen");
            var open=g.Event("SafetyBoxOpen",true);p=Lock(g,open.trigger,adaMover,true);p=g.Do(p,typeof(StoryPlayerMovement),"FaceTowards",adaMover,Vec,BoxStart);
            p=g.Do(p,typeof(StorySiblingFollower),"SetFollowing",efe,Bool,false);p=g.SetVar(p,"Workspace","homesafetybox",flow);p=g.SetVar(p,"SafetyStage",0,flow);p=g.SetVar(p,"SafetyLift",0f,flow);p=g.SetVar(p,"SafetyPressed",false,flow);
            p=g.Active(p,view.gameObject,true);p=g.Active(p,Find("ActivityBack"),true);p=Text(g,p,goal,"Hafif kutuyu kaldır");p=Text(g,p,gesture,"Kutuyu yukarı sürükle");p=Text(g,p,line,"Ada: Kutu hafif. Şu boş köşeye koysam yol açılır.");p=g.Wait(p,.65f);p=g.SetVar(p,"SafetyPose",true,flow);g.SetVar(p,"Busy",false,flow);
            var down=g.Add(new OnPointerDown());g.Bind(down.target,box);gate=g.Branch(down.trigger,And(g,Work(g,"homesafetybox"),Eq(g,g.Var("SafetyPressed",flow),false)));p=g.SetVar(gate.ifTrue,"SafetyPointer",g.Get(typeof(PointerEventData),"pointerId",down.data),flow);p=g.SetVar(p,"SafetyStartScreen",g.Get(typeof(PointerEventData),"position",down.data),flow);g.SetVar(p,"SafetyPressed",true,flow);
            var drag=g.Add(new OnDrag());g.Bind(drag.target,box);gate=g.Branch(drag.trigger,And(g,Work(g,"homesafetybox"),And(g,g.Var("SafetyPressed",flow),Eq(g,g.Var("SafetyPointer",flow),g.Get(typeof(PointerEventData),"pointerId",drag.data)))));
            var delta=g.Binary<ScalarSubtract>(g.Get(typeof(Vector2),"y",g.Get(typeof(PointerEventData),"position",drag.data)),g.Get(typeof(Vector2),"y",g.Var("SafetyStartScreen",flow)));
            var amount=g.Call(typeof(Mathf),"Clamp01",null,new[]{typeof(float)},g.Binary<ScalarDivide>(delta,g.Binary<ScalarMultiply>(g.Get(typeof(Camera),"pixelHeight",Camera.main),.16f))).result;
            var placing=g.Add(new SelectUnit());g.Bind(placing.condition,Eq(g,g.Var("SafetyStage",flow),2));g.Bind(placing.ifTrue,g.Binary<ScalarSubtract>(1f,g.Call(typeof(Mathf),"Clamp01",null,new[]{typeof(float)},g.Binary<ScalarMultiply>(amount,-1f)).result));
            // Pick-up is an upward drag; placement is a downward drag from the held height.
            var lower=g.Call(typeof(Mathf),"Clamp01",null,new[]{typeof(float)},g.Binary<ScalarSubtract>(1f,g.Binary<ScalarDivide>(delta,g.Binary<ScalarMultiply>(g.Get(typeof(Camera),"pixelHeight",Camera.main),-.16f)))).result;
            foreach(var connection in g.Graph.valueConnections.Where(c=>c.destination==placing.ifTrue).ToArray())g.Graph.valueConnections.Remove(connection);g.Bind(placing.ifTrue,lower);g.Bind(placing.ifFalse,amount);g.SetVar(gate.ifTrue,"SafetyLift",placing.selection,flow);
            var end=g.Add(new OnEndDrag());g.Bind(end.target,box);gate=g.Branch(end.trigger,And(g,Work(g,"homesafetybox"),Eq(g,g.Var("SafetyPointer",flow),g.Get(typeof(PointerEventData),"pointerId",end.data))));p=g.SetVar(gate.ifTrue,"SafetyPressed",false,flow);
            var stage=g.Branch(p,Eq(g,g.Var("SafetyStage",flow),0));var picked=g.Branch(stage.ifTrue,g.Binary<GreaterOrEqual>(g.Var("SafetyLift",flow),.98f));g.Send(picked.ifTrue,box,"SafetyBoxCarry");g.SetVar(picked.ifFalse,"SafetyLift",0f,flow);
            var placed=g.Branch(stage.ifFalse,g.Binary<LessOrEqual>(g.Var("SafetyLift",flow),.02f));g.Send(placed.ifTrue,box,"SafetyBoxPlaced");g.SetVar(placed.ifFalse,"SafetyLift",1f,flow);
            var up=g.Add(new OnPointerUp());g.Bind(up.target,box);gate=g.Branch(up.trigger,And(g,Eq(g,g.Get(typeof(PointerEventData),"dragging",up.data),false),Eq(g,g.Var("SafetyPointer",flow),g.Get(typeof(PointerEventData),"pointerId",up.data))));g.SetVar(gate.ifTrue,"SafetyPressed",false,flow);
            var carry=g.Event("SafetyBoxCarry",true);p=g.SetVar(carry.trigger,"Busy",true,flow);p=g.SetVar(p,"SafetyStage",1,flow);p=g.SetVar(p,"SafetyLift",1f,flow);p=g.Set(p,typeof(Behaviour),"enabled",obstacle,false);p=Text(g,p,goal,"Kutuyu boş köşeye taşı");p=Text(g,p,gesture,"Ada kutuyu taşıyor");
            p=g.Do(p,typeof(Animator),"SetInteger",ada.GetComponentInChildren<Animator>(),new[]{typeof(string),typeof(int)},"Pose",0);p=Lock(g,p,adaMover,false);p=Move(g,p,adaMover,BoxDestination);p=Arrive(g,p,Near(g,ada,BoxDestination,.065f));p=Lock(g,p,adaMover,true);p=g.Do(p,typeof(StoryPlayerMovement),"FaceTowards",adaMover,Vec,BoxPark);p=g.Wait(p,.7f);
            p=g.SetVar(p,"SafetyStage",2,flow);p=g.Active(p,view.gameObject,false);p=g.Active(p,placeView.gameObject,true);p=Text(g,p,goal,"Kutuyu köşeye bırak");p=Text(g,p,gesture,"Kutuyu aşağı sürükle");p=Text(g,p,line,"Ada: Tamam, artık yolun üstünde değil.");g.SetVar(p,"Busy",false,flow);
            var finish=g.Event("SafetyBoxPlaced",true);p=g.SetVar(finish.trigger,"Busy",true,flow);p=g.SetVar(p,"SafetyPose",false,flow);p=g.SetVar(p,"SafetyStage",3,flow);p=g.Set(p,typeof(Transform),"position",box.transform,BoxPark);p=g.Set(p,typeof(Transform),"rotation",box.transform,Quaternion.Euler(0,270,0));p=g.Set(p,typeof(Behaviour),"enabled",obstacle,true);
            p=g.SetVar(p,"ExitBoxMoved",1,flow);p=g.SetVar(p,"ExitCleared",1,flow);p=Text(g,p,goal,"Çıkış yolu açık");p=Text(g,p,line,"Efe: Tamam! Kapının önü artık açık.");p=Text(g,p,gesture,"Hafif kutu güvenli köşesinde");p=g.Wait(p,1f);p=g.Active(p,view.gameObject,false);g.Send(p,flow,"Explore");
            AuthorBoxPose(g);
            var cameraTick=g.Add(new Unity.VisualScripting.LateUpdate());var tracking=g.Branch(cameraTick.trigger,And(g,g.Var("SafetyPose",flow),Eq(g,g.Var("SafetyStage",flow),1)));
            p=g.Set(tracking.ifTrue,typeof(Transform),"position",view.transform,Add(g,Pos(g,ada),new Vector3(1.9f,1.7f,-.1f)));g.Do(p,typeof(Transform),"LookAt",view.transform,Vec,Add(g,Pos(g,ada),new Vector3(0,.65f,-.1f)));
            var reset=Listen(g,"Explore");p=g.SetVar(reset.trigger,"Approaching",false);p=g.SetVar(p,"SafetyPose",false,flow);p=g.Set(p,typeof(Behaviour),"enabled",obstacle,true);p=g.Set(p,typeof(NavMeshAgent),"stoppingDistance",ada.GetComponent<NavMeshAgent>(),normalStop);p=g.Set(p,typeof(StoryPlayerMovement),"arrivalPadding",adaMover,normalPadding);
            var solved=g.Branch(p,Eq(g,g.Var("ExitBoxMoved",flow),1));p=g.Set(solved.ifTrue,typeof(Transform),"position",box.transform,BoxPark);g.Set(p,typeof(Transform),"rotation",box.transform,Quaternion.Euler(0,270,0));p=g.Set(solved.ifFalse,typeof(Transform),"position",box.transform,BoxStart);g.Set(p,typeof(Transform),"rotation",box.transform,Quaternion.identity);
            g.Dirty();
        }
        static void AuthorBoxPose(YanYanaGraphAuthor g)
        {
            // The opening resets Ada's arm rig every LateUpdate. Give this action exclusive
            // ownership while it reuses that same fitted carrying rig and hand contact solver.
            if(!Variables.Object(flow).IsDefined("SafetyPoseOwnsArmsV1"))
            {
                var intro=new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı"));
                foreach(var tick in intro.Graph.units.OfType<Unity.VisualScripting.LateUpdate>().ToArray())
                {
                    var wire=intro.Graph.controlConnections.Single(c=>c.source==tick.trigger);var next=wire.destination;intro.Graph.controlConnections.Remove(wire);
                    var available=intro.Branch(tick.trigger,Eq(intro,intro.Var("SafetyPose",flow),false));intro.Link(available.ifTrue,next);
                }
                intro.Dirty();hub.Initial("SafetyPoseOwnsArmsV1",true);
            }
            var animator=ada.GetComponentInChildren<Animator>();var idle=animator.transform.localPosition;
            // Calibrate the existing native crouch against its foot position; no new pose controller.
            animator.Rebind();animator.Update(0);float ankle=animator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y;
            animator.SetInteger("Pose",3);animator.SetFloat("QuakeCrouch",1);animator.Play("Parmakla kontrollü çöküş",0,0);animator.Update(0);
            Vector3 crouch=idle+Vector3.up*(ankle-animator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y);
            animator.SetInteger("Pose",0);animator.SetFloat("QuakeCrouch",0);animator.Play("Duruş ve yürüyüş",0,0);animator.Update(0);animator.transform.localPosition=idle;
            var late=g.Add(new Unity.VisualScripting.LateUpdate());var active=g.Branch(late.trigger,And(g,g.Var("SafetyPose",flow),Eq(g,g.Var("Phase",flow),0)));
            var held=g.Call(typeof(Transform),"TransformPoint",ada.transform,Vec,new Vector3(0,.56f,.32f)).result;
            var source=g.Add(new SelectUnit());g.Bind(source.condition,Eq(g,g.Var("SafetyStage",flow),0));g.Bind(source.ifTrue,BoxStart);g.Bind(source.ifFalse,BoxPark);
            var p=g.Set(active.ifTrue,typeof(Transform),"position",box.transform,Lerp(g,source.selection,held,g.Var("SafetyLift",flow)));
            p=g.Set(p,typeof(Transform),"rotation",box.transform,g.Get(typeof(Transform),"rotation",ada.transform));
            var still=g.Branch(p,Eq(g,g.Var("SafetyStage",flow),1));var stationary=still.ifFalse;
            stationary=g.Do(stationary,typeof(Animator),"SetInteger",animator,new[]{typeof(string),typeof(int)},"Pose",3);
            var low=g.Binary<ScalarSubtract>(1f,g.Var("SafetyLift",flow));stationary=g.Do(stationary,typeof(Animator),"SetFloat",animator,new[]{typeof(string),typeof(float)},"QuakeCrouch",low);
            // Evaluate the existing manual crouch blend before solving the hands. Gesture
            // cancellation must not leave the body one rendered frame behind the box.
            stationary=g.Do(stationary,typeof(Animator),"Play",animator,new[]{typeof(string),typeof(int),typeof(float)},"Parmakla kontrollü çöküş",0,0f);
            stationary=g.Do(stationary,typeof(Animator),"Update",animator,new[]{typeof(float)},0f);
            stationary=g.Set(stationary,typeof(Transform),"localPosition",animator.transform,Lerp(g,idle,crouch,low));
            var join=g.Add(new Unity.VisualScripting.Sequence{outputCount=1});g.Link(stationary,join.enter);g.Link(still.ifTrue,join.enter);p=join.multiOutputs[0];
            foreach(bool right in new[]{false,true})
            {
                var target=g.Call(typeof(Transform),"TransformPoint",box.transform,Vec,new Vector3(right?.14f:-.14f,.13f,-.14f)).result;
                p=YanYanaIntroArmPoseAuthoring.Arm(g,p,ada,target,right);
            }
            var reset=Listen(g,"Explore");g.Set(reset.trigger,typeof(Transform),"localPosition",animator.transform,idle);
        }
    }
}
