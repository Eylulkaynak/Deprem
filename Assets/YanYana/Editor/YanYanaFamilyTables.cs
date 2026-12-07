using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace YanYana.Editor
{
    internal static partial class YanYanaFamilyTables
    {
        const string Art="Assets/YanYana/Art/";
        const string Version="FamilyPreparationTables";
        static readonly Quaternion FaceUp=Quaternion.Euler(0,180,0);
        static readonly int[] Streets={0,2,3,5,6,7,9,10,11};
        static object Constant(ValueInput input)=>YanYanaActivityPresentation.Constant(input);
        static YanYanaGraphAuthor Graph(GameObject flow,string name)=>new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title==name));
        static ValueOutput Is(YanYanaGraphAuthor g,object a,object b)=>g.Binary<Equal>(a,b);
        static Transform Child(Transform parent,string name)
        {
            var t=parent.Find(name);
            if(t) return t;
            t=new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }
        static void Hide(Renderer r)
        {
            if(!r || !r.enabled) return;
            r.enabled=false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            EditorUtility.SetDirty(r);
        }
        [MenuItem("Tools/Yan Yana/Art/Prepare the Family Supplies, Blanket and Map")]
        public static void ApplyBatch()
        {
            var scene=EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);
            var roots=scene.GetRootGameObjects();
            var nodes=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToLookup(t=>t.name);
            Dress(roots.Single(r=>r.name.StartsWith("01 Akış")),n=>nodes[n].Single());
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the family preparation tables.");
            AssetDatabase.SaveAssets();
            Debug.Log("Family preparation tables saved.");
        }
        internal static void Dress(GameObject flow,Func<string,Transform> find)
        {
            var kit=new YanYanaPackingArt.Kit(Art+"Models/FamilyPreparationTables.fbx");
            var packetMeshes=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"Models/FamilyPreparationTables.fbx")
                .GetComponentsInChildren<MeshFilter>(true).Where(f=>f.name.EndsWith("Biscuit")).ToDictionary(f=>f.name,f=>f.sharedMesh);
            foreach(var mesh in flow.scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<MeshFilter>(true)))
                if(mesh.name=="Kanvas · Food" || mesh.name=="Kanvas · FoodOpen")
                    mesh.sharedMesh=packetMeshes[mesh.name.EndsWith("Open")?"OpenedBiscuit":"SealedBiscuit"];
            foreach(var key in new[]{"Water","Food"}) Supply(flow,find,kit,key);
            ResetFacesBeforeLoad(flow);
            Blanket(flow,find,kit);
            Map(flow,find,kit);
            var header=Graph(flow,"Tezgahtaki eşya ve ilerleme");
            if(!header.Graph.variables.IsDefined(Version)) Presentation(header,find);
            MapFeedback(header,find("Haritadaki aile taşı").gameObject);
            ClearWorktopView(header,find);
            UpdateInstructions(flow);
        }

        static void Blanket(GameObject flow,Func<string,Transform> find,YanYanaPackingArt.Kit kit)
        {
            var root=find("İki kez katlanan battaniye");
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
                if(!r.name.StartsWith("Kanvas · ")) Hide(r);
            foreach(var t in root.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="Battaniye kumaşı"))
            {
                var at=root.InverseTransformPoint(t.position);
                var name="Quilt"+(at.z<0?"Near":"Far")+(at.x<0?"Left":"Right");
                kit.Mesh(t,name,t.position,FaceUp);
            }
            foreach(var row in new[]{("Battaniye sol köşesi","RoundPull"),("Battaniye ilk kat hedefi","RoundMate"),
                                       ("Battaniye alt köşesi","DiamondPull"),("Battaniye ikinci kat hedefi","DiamondMate")})
            {
                var t=find(row.Item1);
                var at=t.position;
                // Targets sit on the upper surface of the stack. Keep the source contacts at the existing hinge height.
                at.y=root.position.y+(row.Item2.StartsWith("Round")?.012f:.033f);
                kit.Mesh(t,row.Item2,at,FaceUp);
            }
            foreach(var pair in new[]{("Battaniye ilk kat hedefi",Vector3.left*.098f,0f),
                                      ("Battaniye ikinci kat hedefi",Vector3.back*.098f,-90f)})
            {
                var t=find(pair.Item1);
                var at=t.position+pair.Item2;
                at.y=root.position.y+(pair.Item3==0?.013f:.034f);
                kit.Mesh(t,"FoldArrow",at,Quaternion.AngleAxis(pair.Item3,Vector3.up)*FaceUp);
            }
            var focus=root.position+Vector3.up*.025f;
            Frame(flow,find("Yakından incele · blanket"),focus,31,3,1.83f,49);
        }

        static void Frame(GameObject flow,Transform shot,Vector3 focus,float pitch,float yaw,float distance,float fov)
        {
            var camera=shot.GetComponent<CinemachineCamera>();
            var rotation=Quaternion.Euler(pitch,yaw,0);
            shot.SetPositionAndRotation(focus-rotation*Vector3.forward*distance,rotation);
            var lens=camera.Lens;lens.FieldOfView=fov;camera.Lens=lens;
            var layout=Graph(flow,"Çentik ve sistem çubuklarından uzak arayüz");
            if(!layout.Graph.units.OfType<SetMember>().Any(s=>s.member.name=="Lens" && Equals(Constant(s.target),camera)))
            {
                // The folding table was added after the original list of adaptive workbench cameras.
                var width=layout.Graph.units.OfType<SetVariable>().Single(s=>Equals(Constant(s.name),"Width"));
                var link=layout.Graph.controlConnections.Single(c=>c.destination==width.assign);
                var before=link.source;layout.Graph.controlConnections.Remove(link);
                var aspect=layout.Binary<ScalarDivide>(layout.Get(typeof(Screen),"height"),layout.Get(typeof(Screen),"width"));
                var factor=layout.Call(typeof(Mathf),"Max",null,new[]{typeof(float),typeof(float)},1f,layout.Binary<ScalarMultiply>(aspect,9f/16f)).result;
                var half=layout.Call(typeof(Mathf),"Atan",null,new[]{typeof(float)},layout.Binary<ScalarMultiply>(Mathf.Tan(fov*.5f*Mathf.Deg2Rad),factor)).result;
                var field=layout.Add(new SetMember(new Member(typeof(LensSettings),"FieldOfView")){chainable=true});
                layout.Bind(field.target,layout.Get(typeof(CinemachineCamera),"Lens",camera));layout.Bind(field.input,layout.Binary<ScalarMultiply>(half,2f*Mathf.Rad2Deg));
                layout.Link(before,field.assign);
                layout.Link(layout.Set(field.assigned,typeof(CinemachineCamera),"Lens",camera,field.targetOutput),width.assign);layout.Dirty();
            }
            YanYanaMotionPresentationAuthoring.PatchLens(flow,camera,fov);
            EditorUtility.SetDirty(camera);
        }

        static void Map(GameObject flow,Func<string,Transform> find,YanYanaPackingArt.Kit kit)
        {
            var board=find("Ailecek denenen resimli mahalle planı");
            var token=find("Haritadaki aile taşı");
            var top=find("Harita tahtası");
            foreach(var r in board.GetComponentsInChildren<Renderer>(true))
            {
                if(r.transform==top || r.name.StartsWith("Kanvas · "))continue;
                Hide(r);
            }
            foreach(var r in token.GetComponentsInChildren<Renderer>(true))
                if(!r.name.StartsWith("Kanvas · "))Hide(r);
            kit.Mesh(board,"FamilyRouteBoard",board.position,FaceUp);
            kit.Mesh(token,"FamilyPawn",token.position,FaceUp);
            var tokenHit=token.GetComponent<BoxCollider>();
            if(tokenHit) tokenHit.size=new Vector3(1.65f,1.48f,1.7f);
            var marks=new Dictionary<int,GameObject>();
            foreach(int cell in Streets)
            {
                var tile=find("Plan karesi "+cell);
                var marker=kit.Mesh(tile,"WalkHere",tile.position+Vector3.up*.021f,FaceUp).gameObject;
                marker.SetActive(false);
                marks.Add(cell,marker);
            }
            Frame(flow,find("Yakından incele · map"),board.position+new Vector3(.22f,.050f,.32f),32,9,2.24f,50);
            var g=new YanYanaGraphAuthor(token.GetComponent<ScriptMachine>());
            if(g.Graph.variables.IsDefined(Version))return;
            var here=g.Var("MapCell",flow);
            var p=g.Event("MarkNextStreets").trigger;
            foreach(int cell in Streets)
            {
                object adjacent=false;
                foreach(int neighbour in Streets.Where(n=>Math.Abs(n%3-cell%3)+Math.Abs(n/3-cell/3)==1))
                    adjacent=g.Binary<Or>(adjacent,Is(g,here,neighbour));
                p=g.Active(p,marks[cell],g.Binary<And>(adjacent,g.Binary<And>(Is(g,g.Var("Workspace",flow),"map"),Is(g,g.Var("FamilyPlan",flow),0))));
            }
            foreach(var update in g.Graph.units.OfType<SetMember>().Where(s=>s.member.name=="position" && Equals(Constant(s.target),token)).ToArray())
            {
                // Play feedback at the tile boundary, even before the finger releases.
                var after=update.assigned.connection;
                if(after!=null)g.Graph.controlConnections.Remove(after);
                var next=g.Send(update.assigned,token.gameObject,"MarkNextStreets");
                if(after!=null)g.Link(next,after.destination);
            }
            var end=g.Add(new OnEndDrag());g.Bind(end.target,token.gameObject);
            g.Send(g.Branch(end.trigger,Is(g,g.Var("Workspace",flow),"map")).ifTrue,flow,"CommitCheckpoint");
            g.Graph.variables.Set(Version,true);g.Dirty();
        }

        static void Presentation(YanYanaGraphAuthor g,Func<string,Transform> find)
        {
            var flow=g.Owner;
            void Card(string station,string icon,object title,object goal)
            {
                var work=g.Graph.units.OfType<SwitchOnString>().Single(s=>s.options.Contains("bagfit") && s.options.Contains("supplyWater"));
                var send=(TriggerCustomEvent)work.branches.Single(b=>b.Key==station).Value.connection.destination.unit;
                var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Textures/Family"+icon+"Icon.png");
                if(!tex)throw new FileNotFoundException(icon+" icon");
                g.Replace(send.arguments[1],tex);g.Replace(send.arguments[2],title);g.Replace(send.arguments[3],goal);
            }
            foreach(var key in new[]{"Water","Food"})
            {
                var last=g.Var("LastPackage"+key);
                var noun=key=="Water"?"şişe":"paket";
                var date=g.Choose(Is(g,last,0),"Sol "+noun+" · 09/2025","Sağ "+noun+" · 09/2028");
                var turned=g.Choose(Is(g,last,0),g.Var(FaceKey(key,0)),g.Var(FaceKey(key,1)));
                var front=key=="Water"?"Kapağı ve mührü incele":"Paketin dikişini incele";
                var start=key=="Water"?"Bir şişeye dokun ve çevir":"Bir pakete dokun ve çevir";
                Card("supply"+key,key,(key=="Water"?"Su":"Yiyecek")+" · Eylül 2026",g.Choose(g.Binary<Less>(last,0),start,g.Choose(Is(g,turned,1),date,front)));
            }
            var step=g.Var("BlanketFoldStep");
            Card("blanket","Blanket","Aile battaniyesi",g.Choose(Is(g,step,0),"Yuvarlak işaretleri eşleştir",g.Choose(Is(g,step,1),"Baklava işaretlerini eşleştir","Battaniye katlandı")));
            Card("map","Route","Aile buluşma planı",g.Choose(Is(g,g.Var("FamilyPlan"),1),"Buluşma yerine ulaştın","Aile taşını ağaca götür"));
            // The shared camera already owns the room/flashlight switching. Extend its single contour selection.
            var ink=g.Graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="SetRenderer");
            var select=(SelectUnit)ink.inputParameters[0].connection.source.unit;
            var close=select.condition.connection.source;
            var station=g.Graph.units.OfType<CustomEvent>().Single(c=>Equals(Constant(c.name),"DrawStationHeader") &&
                c.trigger.hasValidConnection && c.trigger.connection.destination.unit is SetMember alpha && alpha.member.name=="alpha");
            var mode=station.argumentPorts[0];
            var supply=g.Binary<Or>(Is(g,mode,"supplyWater"),Is(g,mode,"supplyFood"));
            var blanket=Is(g,mode,"blanket");var map=Is(g,mode,"map");
            var family=g.Binary<Or>(supply,g.Binary<Or>(blanket,map));
            var oldConsumers=g.Graph.valueConnections.Where(c=>c.source==close).Select(c=>c.destination).ToArray();
            var expanded=g.Binary<Or>(close,family);
            // The change detector and the actual renderer index must use the same predicate.
            foreach(var input in oldConsumers)g.Replace(input,expanded);
            var speech=(SetMember)station.trigger.connection.destination.unit;
            var old=speech.input.connection.source;
            g.Replace(speech.input,g.Choose(blanket,0f,g.Choose(supply,g.Choose(Is(g,g.Var("PackageFeedback"),1),1f,0f),old)));
            var anchor=g.Graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="SetActive" && Equals(Constant(u.target),find("Anchor_RadioWork").gameObject));
            g.Replace(anchor.inputParameters[0],g.Binary<And>(anchor.inputParameters[0].connection.source,g.Negate(supply)));
            var header=g.Event("DrawStationHeader",arguments:1);
            var p=g.Active(header.trigger,find("Anchor_FamilyMap").gameObject,g.Negate(Is(g,header.argumentPorts[0],"map")));
            g.Send(p,find("Haritadaki aile taşı").gameObject,"MarkNextStreets");
            var helper=Graph(flow,"Hazırlıkta el işareti gerçek tutamağın üstünde");
            var cue=helper.Graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="SetActive" && Equals(Constant(u.target),find("On saniyede dikkat, yirmi beşte hareket").gameObject));
            var work=helper.Var("Workspace");
            var reviewing=helper.Binary<Or>(Is(helper,work,"blanket"),helper.Binary<Or>(Is(helper,work,"supplyWater"),Is(helper,work,"supplyFood")));
            var idle=helper.Binary<And>(helper.Binary<Greater>(helper.Var("IdleSeconds"),10f),helper.Negate(helper.Var("Dragging")));
            helper.Replace(cue.inputParameters[0],helper.Binary<And>(cue.inputParameters[0].connection.source,helper.Binary<Or>(helper.Negate(reviewing),idle)));
            foreach(string key in new[]{"Water","Food"})
            {
                foreach(var u in helper.Graph.units.OfType<GetMember>().Where(u=>u.member.name=="position" && Equals(Constant(u.target),find("Ambalajı çevir · "+key))).ToArray())
                    helper.Replace(u.target,helper.Choose(Is(helper,helper.Var("LastPackage"+key),0),find("İncelenen "+key+" 1"),find("İncelenen "+key+" 0")));
            }
            helper.Dirty();
            g.Graph.variables.Set(Version,true);g.Dirty();
        }

        static void UpdateInstructions(GameObject flow)
        {
            var words=new Dictionary<string,string>{
                {"Ortadaki düğmeyi sürükle","Sağlam olanı cebe sürükle"},{"Ambalaja dokunarak çevir","Sağlam olanı cebe sürükle"},
                {"Seçtiğini yeşil alana sürükle","Seçtiğini cebe sürükle"},
                {"Daireleri üst üste getir","Yuvarlak işaretleri eşleştir"},{"Baklavaları üst üste getir","Baklava işaretlerini eşleştir"},
                {"Sol köşeyi sağdaki yeşile katla","Sol kenarı sağa katla"},{"Alt köşeyi üstteki yeşile katla","Alt kenarı ileri katla"},
                {"Aile taşını açık yoldan sürükle","Komşu ayak izine sürükle"}
            };
            foreach(var machine in flow.GetComponents<ScriptMachine>())
            {
                bool changed=false;
                foreach(var unit in machine.graph.units)
                {
                    if(unit is Literal lit && lit.value is string s && words.TryGetValue(s,out var text)){lit.value=text;changed=true;}
                    foreach(string id in unit.defaultValues.Keys.ToArray())
                        if(unit.defaultValues[id] is string label && words.TryGetValue(label,out var word)){unit.defaultValues[id]=word;changed=true;}
                }
                if(changed)EditorUtility.SetDirty(machine);
            }
        }

        static void ClearWorktopView(YanYanaGraphAuthor g,Func<string,Transform> find)
        {
            const string hardware="FamilyMapShelfView";
            if(!g.Graph.variables.IsDefined(hardware))
            {
                // The shelf's bracing plates project immediately behind the meeting tree in the map camera.
                var station=g.Event("DrawStationHeader",arguments:1);
                var atMap=Is(g,station.argumentPorts[0],"map");
                var path=station.trigger;
                foreach(var part in new[]{"wallPlate","furniturePlate","webbing","screwSlot","fastener"})
                    foreach(var r in find("Safety_shelf_"+part).GetComponentsInChildren<Renderer>(true))
                        path=g.Set(path,typeof(Renderer),"forceRenderingOff",r,atMap);
                g.Graph.variables.Set(hardware,true);g.Dirty();
            }
            const string marker="FamilyTableRoomProps";
            if(g.Graph.variables.IsDefined(marker))return;
            Renderer RoomProp(string key)=>find("Odada bulunacak · "+key).Find("Kanvas · "+key).GetComponent<Renderer>();
            // The packing table already switches its nearby pickups with the station header.
            var whistle=RoomProp("Whistle");
            var draw=g.Graph.units.OfType<CustomEvent>().Single(e=>Equals(Constant(e.name),"DrawStationHeader") &&
                e.trigger.connection?.destination.unit is SetMember set && set.member.name=="forceRenderingOff" && Equals(Constant(set.target),whistle));
            var edge=draw.trigger.connection;
            var first=(SetMember)edge.destination.unit;
            var previous=first.input.connection.source;
            var consumers=g.Graph.valueConnections.Where(c=>c.source==previous).Select(c=>c.destination).ToArray();
            var work=draw.argumentPorts[0];
            var family=g.Binary<Or>(g.Binary<Or>(Is(g,work,"supplyWater"),Is(g,work,"supplyFood")),g.Binary<Or>(Is(g,work,"blanket"),Is(g,work,"map")));
            var hidden=g.Binary<Or>(previous,family);
            foreach(var input in consumers)g.Replace(input,hidden);
            g.Graph.controlConnections.Remove(edge);
            var p=draw.trigger;
            foreach(var key in new[]{"Water","Food","Blanket","FirstAid"})
                p=g.Set(p,typeof(Renderer),"forceRenderingOff",RoomProp(key),family);
            g.Link(p,first.assign);
            g.Graph.variables.Set(marker,true);g.Dirty();
        }

        static void MapFeedback(YanYanaGraphAuthor header,GameObject token)
        {
            const string blocked="FamilyStreetBlocked";
            if(header.Graph.variables.IsDefined(blocked))return;
            header.Initial(blocked,false);
            var draw=header.Graph.units.OfType<CustomEvent>().Single(c=>Equals(Constant(c.name),"DrawStationHeader") &&
                c.trigger.hasValidConnection && c.trigger.connection.destination.unit is SetMember alpha && alpha.member.name=="alpha");
            var panel=(SetMember)draw.trigger.connection.destination.unit;
            header.Replace(panel.input,header.Choose(Is(header,draw.argumentPorts[0],"map"),
                header.Choose(header.Var(blocked),1f,0f),panel.input.connection.source));
            var open=header.Event("OpenWork",arguments:3);
            var opened=header.Branch(open.trigger,Is(header,open.argumentPorts[0],"map"));
            header.Send(header.SetVar(opened.ifTrue,blocked,false),header.Owner,"DrawStationHeader","map");
            var g=new YanYanaGraphAuthor(token.GetComponent<ScriptMachine>());
            var route=g.Graph.units.OfType<SwitchOnInteger>().Single(s=>s.options.Contains(11));
            foreach(var choice in route.branches)
            {
                var output=choice.Value;
                if(!Streets.Contains(choice.Key))
                {
                    var link=output.connection;var original=link.destination;g.Graph.controlConnections.Remove(link);
                    g.Link(g.Send(output,token,"SetStreetFeedback",true),original);
                }
            }
            foreach(var set in g.Graph.units.OfType<SetVariable>().Where(u=>Equals(Constant(u.name),"MapCell")).ToArray())
            {
                var link=set.assigned.connection;var dest=link.destination;g.Graph.controlConnections.Remove(link);
                g.Link(g.Send(set.assigned,token,"SetStreetFeedback",false),dest);
            }
            var changed=g.Event("SetStreetFeedback",arguments:1);
            var gate=g.Branch(changed.trigger,g.Negate(Is(g,g.Var(blocked,header.Owner),changed.argumentPorts[0])));
            g.Send(g.SetVar(gate.ifTrue,blocked,changed.argumentPorts[0],header.Owner),header.Owner,"DrawStationHeader","map");
            header.Graph.variables.Set(blocked,true);header.Dirty();g.Dirty();
        }
    }
}
