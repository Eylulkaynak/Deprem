using System;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

namespace YanYana.Editor
{
    // Authors the existing station, pointer handlers, and saved tuning circuit in the scene.
    internal static class YanYanaRadioBench
    {
        const string Art = "Assets/YanYana/Art/";
        const string Installed = "FamilyRadioBench";
        internal const float DegreesPerScreen = 540f;
        internal const string Broadcast = "Radyo: Resmî duyuruları takip edin. Güvenli yollardan toplanma alanına gidin.";
        static readonly Vector3 Left = new Vector3(-.091f,.0645f,.037f);
        static readonly Vector3 Right = new Vector3(.091f,.0645f,.037f);

        [MenuItem("Tools/Yan Yana/Art/Prepare the Family Radio")]
        public static void ApplyBatch()
        {
            var scene = EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);
            var roots = scene.GetRootGameObjects();
            var nodes = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToLookup(t => t.name);
            Dress(roots.Single(r => r.name.StartsWith("01 Akış")), name => nodes[name].Single());
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the family radio.");
            AssetDatabase.SaveAssets();
            Debug.Log("Family radio workbench saved.");
        }

        internal static void Dress(GameObject flow, Func<string,Transform> find)
        {
            var kit = new YanYanaPackingArt.Kit(Art+"Models/FamilyRadioBench.fbx");
            var room = find("Ayarlanabilir radyo");
            var mechanism = find("Radyonun bütün çalışma parçaları");
            foreach (var old in mechanism.GetComponentsInChildren<Renderer>(true))
            {
                if (!old.enabled || old.name.StartsWith("Kanvas · ",StringComparison.Ordinal)) continue;
                old.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(old);
                EditorUtility.SetDirty(old);
            }
            var mount = mechanism.Find("Radyo kasası ve kadran");
            if (!mount)
            {
                mount = new GameObject("Radyo kasası ve kadran").transform;
                mount.SetParent(mechanism,false);
            }
            var table = find("Workbench_Top").GetComponent<Renderer>().bounds.max.y;
            var anchor = find("Anchor_RadioWork");
            mount.localScale = Vector3.one;
            // Leave a clear line of sight to the food packet from the room's walking camera.
            mount.SetPositionAndRotation(new Vector3(anchor.position.x+.32f,table+.135f,anchor.position.z),Quaternion.Euler(-60,0,0));
            var orientation = mount.rotation * Quaternion.Euler(0,180,0);
            kit.Mesh(mount,"FamilyReceiver",mount.position,orientation);
            Transform MovingPart(string owner,string mesh,Vector3 pivot)
            {
                var part = find(owner);
                part.SetParent(mount,false);
                part.localScale = Vector3.one;
                part.localRotation = Quaternion.identity;
                part.localPosition = pivot;
                kit.Mesh(part,mesh,part.position,orientation);
                return part;
            }
            var dial = MovingPart("Frekans düğmesi","TuningWheel",new Vector3(.075f,.059f,-.013f));
            var needle = MovingPart("Frekans göstergesi","TuningPointer",Vector3.Lerp(Left,Right,20f/180));
            MovingPart("Yayın netleşti","StationLock",Vector3.zero);
            var first = kit.Mesh(mount,"FirstSignalBar",mount.position,orientation).gameObject;
            var second = kit.Mesh(mount,"SecondSignalBar",mount.position,orientation).gameObject;
            first.SetActive(false);
            second.SetActive(false);
            dial.localRotation = Quaternion.AngleAxis(-70,Vector3.up);
            var touch = dial.GetComponent<BoxCollider>();
            touch.center = new Vector3(0,.002f,0);
            touch.size = new Vector3(.078f,.035f,.078f);
            mount.localScale = Vector3.one*1.90f;
            var bounds = new Bounds(room.InverseTransformPoint(mount.TransformPoint(new Vector3(0,.03f,0))),Vector3.zero);
            foreach (var x in new[]{-.124f,.124f})
                foreach (var y in new[]{-.002f,.070f})
                    foreach (var z in new[]{-.074f,.088f})
                        bounds.Encapsulate(room.InverseTransformPoint(mount.TransformPoint(new Vector3(x,y,z))));
            var roomHit = room.GetComponent<BoxCollider>();
            roomHit.center = bounds.center;
            roomHit.size = bounds.size;
            var view = find("Yakından incele · radio").GetComponent<CinemachineCamera>();
            var angle = Quaternion.Euler(18,-10,0);
            var focus = mount.TransformPoint(new Vector3(-.005f,.040f,.018f));
            view.transform.SetPositionAndRotation(focus-angle*Vector3.forward*1.23f,angle);
            var lens = view.Lens;
            lens.FieldOfView = 49;
            view.Lens = lens;
            YanYanaMotionPresentationAuthoring.PatchLens(flow,view,lens.FieldOfView);
            EditorUtility.SetDirty(view);

            var camera = flow.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).Single(c=>c.CompareTag("MainCamera"));
            AuthorDial(flow,dial,camera);
            var main = Graph(flow,"Kesintisiz macera · gerçek nesne durumları");
            if (!main.Graph.variables.IsDefined(Installed))
                AuthorReceiver(main,dial,needle,first,second,find("Radyonun gerçek frekans sesi").GetComponent<AudioSource>());
            var header = Graph(flow,"Tezgahtaki eşya ve ilerleme");
            if (!header.Graph.variables.IsDefined(Installed)) AuthorHeader(header,find,dial);
        }

        static YanYanaGraphAuthor Graph(GameObject flow,string title) =>
            new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title==title));

        static void Replace(YanYanaGraphAuthor g,ValueInput input,object value)
        {
            if (input.hasValidConnection) g.Graph.valueConnections.Remove(input.connection);
            g.Bind(input,value);
        }

        static ValueOutput Choose(YanYanaGraphAuthor g,object condition,object yes,object no)
        {
            var choice = g.Add(new SelectUnit());
            g.Bind(choice.condition,condition);
            g.Bind(choice.ifTrue,yes);
            g.Bind(choice.ifFalse,no);
            return choice.selection;
        }

        static void AuthorDial(GameObject flow,Transform dial,Camera camera)
        {
            var machine = dial.GetComponent<ScriptMachine>();
            const string version = "RelativeRadioTuning";
            if (machine.graph.variables.IsDefined(version)) return;
            machine.nest.embed = new FlowGraph { title = machine.graph.title };
            var g = new YanYanaGraphAuthor(machine);
            g.Initial("Held",false);
            g.Initial("Finger",-1);
            g.Initial("Linear",false);
            g.Initial("LastX",0f);
            g.Initial("LastAngle",0f);
            g.Initial("RimDirectionValid",false);
            g.Initial("Degrees",20f);
            var inside = g.Binary<Equal>(g.Var("Workspace",flow),"radio");
            var available = g.Negate(g.Binary<Or>(g.Var("Paused",flow),g.Var("Busy",flow)));
            var allowed = g.Binary<And>(inside,available);
            var width = g.Get(typeof(Camera),"pixelWidth",camera);
            var center = g.Call(typeof(Camera),"WorldToScreenPoint",camera,new[]{typeof(Vector3)},g.Get(typeof(Transform),"position",dial)).result;
            ValueOutput Pointer(ValueOutput data,string member) => g.Get(typeof(PointerEventData),member,data);
            ValueOutput Coord(ValueOutput data,string axis) => g.Get(typeof(Vector2),axis,Pointer(data,"position"));
            ValueOutput Offset(ValueOutput data,string axis) => g.Binary<ScalarSubtract>(Coord(data,axis),g.Get(typeof(Vector3),axis,center));
            ValueOutput Direction(ValueOutput data) => g.Binary<ScalarMultiply>(Mathf.Rad2Deg,
                g.Call(typeof(Mathf),"Atan2",null,new[]{typeof(float),typeof(float)},Offset(data,"x"),Offset(data,"y")).result);
            ValueOutput NearCenter(ValueOutput data,float fraction)
            {
                var dx = Offset(data,"x");
                var dy = Offset(data,"y");
                var radius = g.Binary<ScalarMultiply>(width,fraction);
                return g.Binary<Less>(g.Binary<ScalarSum>(g.Binary<ScalarMultiply>(dx,dx),g.Binary<ScalarMultiply>(dy,dy)),g.Binary<ScalarMultiply>(radius,radius));
            }
            ValueOutput Owns(ValueOutput data) => g.Binary<And>(g.Var("Held"),g.Binary<Equal>(Pointer(data,"pointerId"),g.Var("Finger")));
            var down = g.Add(new OnPointerDown());
            g.Bind(down.target,dial.gameObject);
            var p = g.Branch(down.trigger,g.Binary<And>(allowed,g.Negate(g.Var("Held")))).ifTrue;
            p = g.SetVar(p,"Held",true);
            p = g.SetVar(p,"Finger",Pointer(down.data,"pointerId"));
            p = g.SetVar(p,"Linear",NearCenter(down.data,.044f));
            p = g.SetVar(p,"RimDirectionValid",true);
            p = g.SetVar(p,"Degrees",g.Var("RadioDial",flow));
            p = g.SetVar(p,"LastX",Coord(down.data,"x"));
            p = g.SetVar(p,"LastAngle",Direction(down.data));
            p = g.SetVar(p,"IdleSeconds",0f,flow);
            g.SetVar(p,"RadioPower",1,flow);

            var drag = g.Add(new OnDrag());
            g.Bind(drag.target,dial.gameObject);
            p = g.Branch(drag.trigger,g.Binary<And>(allowed,Owns(drag.data))).ifTrue;
            var x = Coord(drag.data,"x");
            var angle = Direction(drag.data);
            var horizontal = g.Binary<ScalarMultiply>(DegreesPerScreen,g.Binary<ScalarDivide>(g.Binary<ScalarSubtract>(x,g.Var("LastX")),width));
            var around = g.Call(typeof(Mathf),"DeltaAngle",null,new[]{typeof(float),typeof(float)},g.Var("LastAngle"),angle).result;
            var outside = g.Negate(NearCenter(drag.data,.026f));
            var rimStep = Choose(g,g.Binary<And>(outside,g.Var("RimDirectionValid")),around,0f);
            var degrees = g.Binary<ScalarSum>(g.Var("Degrees"),Choose(g,g.Var("Linear"),horizontal,rimStep));
            p = g.SetVar(p,"Degrees",g.Call(typeof(Mathf),"Clamp",null,new[]{typeof(float),typeof(float),typeof(float)},degrees,0f,180f).result);
            p = g.SetVar(p,"RimDirectionValid",outside);
            p = g.SetVar(p,"LastX",x);
            p = g.SetVar(p,"LastAngle",angle);
            p = g.SetVar(p,"IdleSeconds",0f,flow);
            var value = g.Call(typeof(Mathf),"RoundToInt",null,new[]{typeof(float)},g.Var("Degrees")).result;
            p = g.Branch(p,g.Negate(g.Binary<Equal>(value,g.Var("RadioDial",flow)))).ifTrue;
            p = g.SetVar(p,"RadioDial",value,flow);
            g.Send(p,flow,"TuneRadio");
            void Release(ControlOutput trigger,ValueOutput data)
            {
                var release = g.Branch(trigger,Owns(data));
                var released = g.SetVar(release.ifTrue,"Held",false);
                g.Send(released,flow,"CommitCheckpoint");
            }
            var up = g.Add(new OnPointerUp());
            g.Bind(up.target,dial.gameObject);
            Release(up.trigger,up.data);
            var end = g.Add(new OnEndDrag());
            g.Bind(end.target,dial.gameObject);
            Release(end.trigger,end.data);
            g.SetVar(g.Event("CancelTuning").trigger,"Held",false);
            g.Graph.variables.Set(version,true);
            g.Dirty();
        }

        static void AuthorReceiver(YanYanaGraphAuthor g,Transform dial,Transform needle,GameObject first,GameObject second,AudioSource noise)
        {
            var angle = g.Var("RadioDial");
            var distance = g.Call(typeof(Mathf),"Abs",null,new[]{typeof(float)},g.Binary<ScalarSubtract>(angle,120f)).result;
            void Substitute(Transform part,string previous,Func<ControlOutput,ControlOutput> write)
            {
                var old = g.Graph.units.OfType<SetMember>().Single(u=>u.member.name==previous && Equals(YanYanaActivityPresentation.Constant(u.target),part));
                var before = old.assign.connections.Single().source;
                var after = old.assigned.connection.destination;
                g.Graph.units.Remove(old);
                g.Link(write((ControlOutput)before),after);
            }
            Substitute(dial,"eulerAngles",p=>g.Set(p,typeof(Transform),"localRotation",dial,
                g.Call(typeof(Quaternion),"AngleAxis",null,new[]{typeof(float),typeof(Vector3)},g.Binary<ScalarSubtract>(angle,90f),Vector3.up).result));
            Substitute(needle,"position",p=>
            {
                var position = g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},Left,Right,g.Binary<ScalarDivide>(angle,180f)).result;
                p = g.Set(p,typeof(Transform),"localPosition",needle,position);
                p = g.Active(p,first,g.Binary<LessOrEqual>(distance,60f));
                p = g.Active(p,second,g.Binary<LessOrEqual>(distance,28f));
                var strength = g.Binary<ScalarDivide>(g.Binary<ScalarSubtract>(distance,8f),57f);
                return g.Set(p,typeof(AudioSource),"volume",noise,g.Call(typeof(Mathf),"Lerp",null,new[]{typeof(float),typeof(float),typeof(float)},.028f,.18f,strength).result);
            });
            foreach (var text in g.Graph.units.OfType<SelectUnit>().Where(u=>Equals(YanYanaActivityPresentation.Constant(u.ifTrue),"Radyo yayını net.")).ToArray())
                Replace(g,text.ifTrue,Broadcast);
            foreach (var evt in new[]{"LeaveWorkspace","PauseAdventure","RestorePhysicalObjects"})
                g.Send(g.Event(evt,arguments:evt=="LeaveWorkspace"?1:0).trigger,dial.gameObject,"CancelTuning");
            g.Graph.variables.Set(Installed,true);
            g.Dirty();
        }

        static void AuthorHeader(YanYanaGraphAuthor g,Func<string,Transform> find,Transform dial)
        {
            var card = g.Graph.units.OfType<TriggerCustomEvent>().Single(u=>Equals(YanYanaActivityPresentation.Constant(u.name),"SetStationCard")
                && Equals(YanYanaActivityPresentation.Constant(u.arguments[2]),"El radyosu"));
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Textures/FamilyRadioIcon.png");
            if (!icon) throw new FileNotFoundException("Family radio icon");
            Replace(g,card.arguments[1],icon);
            var degrees = g.Var("RadioDial");
            var delta = g.Binary<ScalarSubtract>(degrees,120f);
            var distance = g.Call(typeof(Mathf),"Abs",null,new[]{typeof(float)},delta).result;
            var clear = g.Binary<LessOrEqual>(distance,8f);
            var closer = Choose(g,g.Binary<Less>(degrees,120),"Biraz sağa çevir","Biraz sola çevir");
            Replace(g,card.arguments[3],Choose(g,clear,"Yayın net",Choose(g,g.Binary<LessOrEqual>(distance,28f),closer,"İbreyi işaretli aralığa getir")));
            var station = g.Event("DrawStationHeader",arguments:1);
            var radio = g.Binary<Equal>(station.argumentPorts[0],"radio");
            var flashlight = g.Binary<Equal>(station.argumentPorts[0],"flashlight");
            var close = g.Binary<Or>(flashlight,radio);
            // Reuse the flashlight's fine contour and restore the ordinary room camera on exit.
            void Bypass(ControlInput input,ControlOutput output)
            {
                var incoming = g.Graph.controlConnections.Single(c=>c.destination==input);
                var outgoing = output.connection;
                var before = (ControlOutput)incoming.source;
                var after = outgoing.destination;
                g.Graph.controlConnections.Remove(incoming);
                g.Graph.controlConnections.Remove(outgoing);
                g.Link(before,after);
            }
            var renderer = g.Graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="SetRenderer");
            Bypass(renderer.enter,renderer.exit);
            var slot = (SelectUnit)renderer.inputParameters[0].connection.source.unit;
            Replace(g,slot.condition,close);
            var dim = g.Graph.units.OfType<SetMember>().Single(u=>u.member.name=="alpha" && Equals(YanYanaActivityPresentation.Constant(u.target),find("Kısa konuşma").GetComponent<CanvasGroup>()));
            Bypass(dim.assign,dim.assigned);
            Replace(g,dim.input,Choose(g,g.Binary<Or>(flashlight,g.Binary<And>(radio,g.Negate(clear))),0f,1f));
            g.Link(station.trigger,dim.assign);
            var p = g.Active(dim.assigned,find("Anchor_RadioWork").gameObject,g.Negate(radio));
            g.Initial("CloseUpReceiverInk",false);
            var changed = g.Branch(p,g.Negate(g.Binary<Equal>(g.Var("CloseUpReceiverInk"),close)));
            g.Link(g.SetVar(changed.ifTrue,"CloseUpReceiverInk",close),renderer.enter);

            var cue = Graph(g.Owner,"Hazırlıkta el işareti gerçek tutamağın üstünde");
            var cueObject = find("On saniyede dikkat, yirmi beşte hareket").gameObject;
            var show = cue.Graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="SetActive" && Equals(YanYanaActivityPresentation.Constant(u.target),cueObject));
            var here = cue.Binary<Equal>(cue.Var("Workspace"),"radio");
            var idle = cue.Binary<Greater>(cue.Var("IdleSeconds"),10f);
            var working = cue.Binary<Or>(cue.Var("Held",dial.gameObject),cue.Binary<Equal>(cue.Var("RadioReady"),1));
            Replace(cue,show.inputParameters[0],cue.Binary<Or>(cue.Negate(here),cue.Binary<And>(idle,cue.Negate(working))));
            cue.Dirty();
            foreach (var machine in g.Owner.GetComponents<ScriptMachine>())
            {
                var hints = new YanYanaGraphAuthor(machine);
                var labels = hints.Graph.units.OfType<SelectUnit>().Where(u=>Equals(YanYanaActivityPresentation.Constant(u.ifTrue),"Düğmeyi çevir")).ToArray();
                foreach (var label in labels)
                    Replace(hints,label.ifTrue,Choose(hints,hints.Binary<Equal>(hints.Var("RadioReady"),1),"Hazır · odaya dön","Düğmeyi çevir"));
                if (labels.Length>0) hints.Dirty();
            }
            g.Graph.variables.Set(Installed,true);
            g.Dirty();
        }
    }
}
