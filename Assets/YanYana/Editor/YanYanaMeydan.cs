using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.AI.Navigation;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace YanYana.Editor
{
    internal static partial class YanYanaMeydan
    {
        internal const string District="Meydan ve marangozlar sokağı";
        const float Floor=-.48f;
        static Vector3 At(float x,float z,float height=0)=>new Vector3(x,Floor+height,z);
        static void Pose(Transform t,Vector3 position)
        {
            t.position=position;EditorUtility.SetDirty(t);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }
        static void Switch(GameObject go,bool on)
        {
            go.SetActive(on);EditorUtility.SetDirty(go);
            PrefabUtility.RecordPrefabInstancePropertyModifications(go);
        }
        static Vector3Int Key(Vector3 v)=>Vector3Int.RoundToInt(v*1000f);
        static readonly Vector3[] OldTents={At(0,-23.15f),At(3,-24.60f),At(6,-23.15f)};
        static readonly Vector3[] Tents={At(1.7f,-27.4f),At(6.7f,-29f),At(11.7f,-27.4f)};
        internal static readonly Vector3[] Stands={At(35.85f,-15.95f),At(38.75f,-16.1f),At(41.10f,-16.75f)};
        internal static readonly Vector3 Pump=At(34.0f,-11.50f,.10f);
        internal static readonly Vector3 YardStart=At(34.45f,-12.96f);
        internal static readonly Vector3 SafeWait=At(.4f,-16.45f);
        internal static readonly Vector3[][] Flames={
            new[]{At(35.95f,-19.15f,.33f)},
            new[]{At(38.15f,-19.65f,.55f),At(39.39f,-19.65f,.57f)},
            new[]{At(41.20f,-20.0f,.22f)}
        };
        [MenuItem("Tools/Yan Yana/Art/Meydan ve marangozlar sokağını düzenle")]
        public static void ApplyAndSave()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying||scene.path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Yan Yana macera sahnesini düzenleme modunda açın.");
            var roots=scene.GetRootGameObjects();
            var flow=roots.Single(t=>t.name.StartsWith("01 Akış"));
            var world=roots.Single(t=>t.name.StartsWith("02 Dünya")).transform;
            var park=world.Find("Mahalle Parkı · buluşma ve dayanışma");
            var houses=world.Find("KKTC · hacimli mahalle ve açık meydan");
            var cast=roots.Single(t=>t.name.StartsWith("03 Karakter")).transform;
            var old=world.Find(District);if(old)Object.DestroyImmediate(old.gameObject);
            var area=YanYanaMeydanArt.Group(world,District,Vector3.zero);
            var all=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToLookup(t=>t.name);
            Transform Find(string name)=>all[name].First();
            var art=new YanYanaMeydanArt();
            var moved=new Dictionary<Vector3Int,Vector3>();
            Plaza(art,area,park,houses,cast,world,Find,moved);
            YanYanaAdventureBuilder.BindSquareFloors(area.Find("Çınar meydanı"),flow);
            PublicPaths(art,area,world,flow);
            ServiceStreet(art,area);
            art.Landscape(area,world);
            YanYanaRoomInk.Apply(flow);
            Incident(art,world,area,flow,Find,moved);
            UpdateGraphConstants(roots,moved);
            YanYanaAdventureBuilder.RefreshImmersiveFireInput();
            YanYanaTapNavigationAuthoring.BindDestinationMarker(scene);
            Bake(world.GetComponent<NavMeshSurface>());
            ValidatePaths();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new IOException(scene.path);
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Yan Yana/Art/Meydan geçişindeki bariyerleri düzenle")]
        public static void RefreshStreetBarriers()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Yan Yana macera sahnesini düzenleme modunda açın.");

            var world = scene.GetRootGameObjects().Single(root => root.name.StartsWith("02 Dünya")).transform;
            var gate = world.Find("EVAC · bildirimle açılan geçiş");
            var facade = world.Find("Görevlinin kapattığı cephe şeridi");
            var service = world.Find("Gaz için görevlinin kapattığı şerit");
            if (!gate || !facade || !service) throw new InvalidOperationException("Sokak geçişinin sahne bağlantıları eksik.");

            foreach (var leg in world.Cast<Transform>().Where(t => t.name == "EVAC · geçiş şeridi ayağı").ToArray())
                Object.DestroyImmediate(leg.gameObject);
            foreach (var tape in new[] { facade.Find("EVAC · cephe güvenlik şeridi"), service.Find("Görevli güvenlik şeridi") })
                if (tape) Object.DestroyImmediate(tape.gameObject);

            Physics.SyncTransforms();
            YanYanaMeydanArt.FitStreetGate(gate);
            YanYanaMeydanArt.SeatStreetCones(facade);
            YanYanaMeydanArt.SeatStreetCones(service);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static void Plaza(YanYanaMeydanArt art,Transform area,Transform park,Transform scenery,Transform cast,Transform world,
            Func<string,Transform> find,Dictionary<Vector3Int,Vector3> moved)
        {
            var plaza=YanYanaMeydanArt.Group(area,"Çınar meydanı",Vector3.zero);
            art.Walkway(plaza,"Çınar meydanı kireçtaşı",At(0,-22.7f,.035f),32f,16.8f,1.48f,.82f);
            art.Walkway(plaza,"Park kenarı gezinti yolu",At(-9.4f,-35.9f,.023f),3.0f,9.6f,1.0f,.72f);
            art.Walkway(plaza,"Parkın ağaçlı arka yolu",At(.05f,-41.40f,.02f),33.9f,2.3f,1.4f,.74f);
            art.Walkway(plaza,"Batı yaya arkadı",At(-16.55f,-24.8f,.02f),2.3f,31.0f,1.18f,.73f);
            art.Walkway(plaza,"Doğu yaya arkadı",At(16.55f,-24.8f,.02f),2.3f,31.0f,1.18f,.73f);
            foreach(Transform parcel in scenery)
            {
                if(!parcel.name.StartsWith("Konut parseli "))continue;
                var p=parcel.position;int index=int.Parse(parcel.name.Split(' ')[2]);
                if(index<=5)Pose(parcel,new Vector3((index-3)*10.1f,p.y,-46.1f));
                else if(index<=11)Pose(parcel,new Vector3(index<9?-20.2f:20.2f,p.y,new[]{-11.8f,-24.1f,-36.4f}[(index-6)%3]));
            }
            var stations=world.Cast<Transform>().Where(t=>t.name=="AidStation").OrderBy(t=>t.position.x).ToArray();
            for(int i=0;i<3;i++)
            {
                var tent=scenery.Find("Yardım noktası "+i+" · yetişkin ölçüsünde gölgelik");
                var station=stations[i];
                Pose(tent,Tents[i]);Pose(station,Tents[i]);
                var symbol=world.Find("İhtiyaç simgesi "+i);Pose(symbol,Tents[i]+new Vector3(0,1.75f,1.20f));
                var oldQueue=At(.80f+i*2.20f,-19.85f);
                var queue=At(4.0f+i*2.60f,-22.85f+i%2*.55f);
                Pose(cast.Find("Yardım bekleyen komşu "+i),queue);
                Pose(find("Taşınan ihtiyaç işareti "+i),queue+Vector3.up*1.75f);
                moved[Key(oldQueue)]=queue;
                moved[Key(oldQueue+Vector3.up*1.75f)]=queue+Vector3.up*1.75f;
                // All three offsets are used by the screen drop, the destination and its arrival check.
                foreach(var offset in new[]{Vector3.zero,Vector3.forward*.95f,new Vector3(0,1.75f,1.20f)})
                    moved[Key(OldTents[i]+offset)]=Tents[i]+offset;
            }
            var familyDesk=find("Görevlinin aile doğrulama masası");
            var deskTarget=Tents[2]+Vector3.up*.61f;
            var adjustment=deskTarget-familyDesk.position;
            Pose(familyDesk,deskTarget);
            var familyView=find("Yakından incele · family");
            Pose(familyView,familyView.position+adjustment);
            moved[Key(OldTents[2]+Vector3.up*.61f)]=deskTarget;
            var oldTitles=new[]{"SU VE DİNLENME","SAĞLIK EKİBİ","AİLE BULUŞMA"};
            for(int i=0;i<oldTitles.Length;i++)
            {
                var title=world.Find(oldTitles[i]);
                if(title)Pose(title,Tents[i]+new Vector3(0,1.48f,-.5f));
            }
            var view=find("Yakından incele · aid").GetComponent<CinemachineCamera>();
            Pose(view.transform,new Vector3(6.7f,10.85f,-6.6f));view.transform.LookAt(At(6.7f,-25.7f,.85f));
            var lens=view.Lens;lens.ModeOverride=LensSettings.OverrideModes.Perspective;lens.FieldOfView=61;lens.FarClipPlane=130;view.Lens=lens;
            var play=park.Cast<Transform>().Single(t=>t.name.StartsWith("Çocuk parkı"));
            Pose(play,At(-4.7f,-36.9f));
            foreach(Transform t in park)
            {
                if(t.name=="MAHALLE PARKI · park tabelası")Pose(t,At(-8.25f,-35.75f));
                if(t.name=="SU VE DİNLENME · park tabelası"||t.name=="Water")Switch(t.gameObject,false);
                if(t.name.StartsWith("Seksek taşı ")){int i=int.Parse(t.name.Substring(12))-1;Pose(t,At(-4.45f+(i%2)*.55f,-33.35f-i*.48f,.028f));}
            }
            var benches=park.Cast<Transform>().Where(t=>t.name.StartsWith("Park bankı")).ToArray();
            var seats=new[]{At(-13.4f,-20.2f),At(-15.25f,-33.1f),At(9.15f,-34.8f),At(14.05f,-19.35f)};
            for(int i=0;i<benches.Length;i++)Pose(benches[i],seats[i]);
            foreach(var spec in new[]{(-13.4f,-20.2f,90f),(9.15f,-34.8f,0f)})
                art.Model(plaza,"Ahşap gölgeli oturma yeri","GardenArbour",At(spec.Item1,spec.Item2),spec.Item3);
            foreach(var spec in new[]{(-14f,-25.8f,90f),(-13.5f,-15.3f,0f),(14.1f,-17.0f,0f),(13.9f,-33.8f,-90f)})
            {
                var planter=art.Model(plaza,"Taş yalaklı oturma sırası","PlanterSeat",At(spec.Item1,spec.Item2),spec.Item3);
                YanYanaMeydanArt.Block(planter,new Vector3(0,.29f,0),new Vector3(2.85f,.58f,1.08f));
            }
            foreach(var x in new[]{-6.85f,-3.75f,1.70f,4.8f,7.9f})
                art.Model(plaza,"Park bahçesinin alçak çiti","GardenRail",At(x,-32.76f));
            var positions=new[]{("Ozan",12.0f,-32.5f),("Selma",12.95f,-32.7f),("Can",12.5f,-31.6f),
                ("Mert",7.55f,-35.3f),("Gül",8.32f,-35.8f),("Kemal dede",9.55f,-35.85f),("Elif",7.08f,-36.15f),
                ("Orhan",14.15f,-20.3f),("Suna",-13.7f,-18.85f),("Cem",-14.4f,-32.6f),("Ali dede",-13.58f,-33.1f),
                ("Umut",-13.62f,-31.75f),("Nermin",-8.13f,-37.25f),("Arda",-3.22f,-35.62f),("Lale",-2.65f,-36.42f),
                ("Deniz",-12.25f,-25.10f),("Aslı",-12.85f,-25.90f),("Mina",-11.75f,-25.85f)};
            foreach(var (name,x,z) in positions)
            {
                var t=cast.Find("Park sakini · "+name);
                if(!t)continue;
                if(name=="Deniz")moved[Key(At(-10.7f,-24.7f))]=At(x,z);
                if(name=="Gül")moved[Key(At(5.3f,-28.8f))]=At(x,z);
                if(name=="Mina")moved[Key(At(-9.7f,-24.3f))]=At(x,z);
                Pose(t,At(x,z));
            }
            var boy=park.Find("Ege · parkta ailesiyle");if(boy)Pose(boy,At(8.93f,-35.32f));
            // Keep the optional family game near the existing registration desk and out of the main crossing.
        }
        [MenuItem("Tools/Yan Yana/Art/Meydan ve park geçişlerini düzenle")]
        internal static void ApplyPublicPaths()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying || scene.path!=YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Yan Yana macera sahnesini düzenleme modunda açın.");
            var roots=scene.GetRootGameObjects();
            var world=roots.Single(root=>root.name.StartsWith("02 Dünya")).transform;
            var flow=roots.Single(root=>root.name.StartsWith("01 Akış"));
            PublicPaths(new YanYanaMeydanArt(),world.Find(District),world,flow);
            YanYanaTapNavigationAuthoring.BindDestinationMarker(scene);
            Bake(world.GetComponent<NavMeshSurface>());
            ValidatePaths();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(scene.path);
            AssetDatabase.SaveAssets();
        }

        static void PublicPaths(YanYanaMeydanArt art,Transform district,Transform world,GameObject flow)
        {
            AuthorSquarePace(flow);
            const string name="Meydandan parka yaya geçidi";
            var previous=district.Find(name);
            if(previous)Object.DestroyImmediate(previous.gameObject);
            var paths=YanYanaMeydanArt.Group(district,name,Vector3.zero);
            var scenery=world.Find("KKTC · hacimli mahalle ve açık meydan");
            var park=world.Find("Mahalle Parkı · buluşma ve dayanışma");
            // This is the opening between the two existing fence panels. Join both walks with a flush surface.
            art.Walkway(paths,"Park kapısının taş yolu",At(-1.04f,-35.70f,.029f),2.12f,9.40f,1.06f,.67f);
            YanYanaAdventureBuilder.BindSquareFloors(paths,flow);
            Pose(park.Find("MAHALLE PARKI · park tabelası"),At(-2.95f,-32.18f));
            var gateTree=scenery.Cast<Transform>().Single(t=>t.name.StartsWith("Park ağacı · ayrı yeşil cep") && Mathf.Abs(t.position.z+34.5f)<.02f);
            Pose(gateTree,At(1.20f,-34.5f));
            var eastSign=park.Cast<Transform>().Single(t=>t.name.StartsWith("Toplanma alanı · dört ok") && t.position.x>0);
            Pose(eastSign,At(13.65f,-24.35f));
            var stationBed=park.Cast<Transform>().Single(t=>t.name=="Çiçekli park adası" && Mathf.Abs(t.position.z+27.4f)<.02f);
            Pose(stationBed,At(14.5f,-27.4f));

            var print=AssetDatabase.LoadAllAssetsAtPath("Assets/YanYana/Art/YanYanaWorkshop.asset").ToDictionary(asset=>asset.name);
            void Inlay(string title,string shape,string finish,Vector3 at,float width,float depth)
            {
                var t=YanYanaMeydanArt.Group(paths,title,at);
                t.localScale=new Vector3(width,1,depth);
                // The camera looks back into the square from the north end of the street.
                t.rotation=Quaternion.Euler(0,180,0);
                t.gameObject.layer=2;
                t.gameObject.AddComponent<MeshFilter>().sharedMesh=(Mesh)print[shape];
                var r=t.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial=(Material)print[finish];r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Repeat the four inward arrows from the actual family map at the existing assembly point.
            var meeting=At(-7,-24.9f,.046f);
            Inlay("Buluşma taşı · dış halka","Open circle","Lagoon",meeting,3.15f,3.15f);
            Inlay("Aile haritasındaki dört ok","Meeting point","Lagoon",meeting,1.72f,1.72f);
            // Lay the same people symbol as the standing sign flat in the centre of the four arrows.
            var family=YanYanaMeydanArt.Group(paths,"Buluşma levhasındaki aile",meeting);
            family.rotation=Quaternion.Euler(-90,0,0);
            family.localScale=new Vector3(1.6f,1.6f,.012f);
            foreach(Transform figure in eastSign)
            {
                if(!figure.name.StartsWith("Aile ") || figure.localPosition.z<0)continue;
                var mark=new GameObject(figure.name,typeof(MeshFilter),typeof(MeshRenderer));
                mark.transform.SetParent(family,false);
                var p=figure.localPosition;
                mark.transform.localPosition=new Vector3(p.x,p.y-1.55f,.15f);
                mark.transform.localScale=figure.localScale;
                mark.layer=2;
                mark.GetComponent<MeshFilter>().sharedMesh=figure.GetComponent<MeshFilter>().sharedMesh;
                var render=mark.GetComponent<MeshRenderer>();
                render.sharedMaterial=(Material)print["Lagoon"];
                render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // Match the existing draggable visitor and station colours before the characters reach the tables.
            var finishes=new[]{"Cornflower","Vermilion","Lagoon"};
            for(int i=0;i<Tents.Length;i++)
            {
                var canopy=scenery.Find("Yardım noktası "+i+" · yetişkin ölçüsünde gölgelik");
                var cloth=(Material)print[finishes[i]];
                foreach(var r in canopy.GetComponentsInChildren<MeshRenderer>(true)
                             .Where(r=>r.name.StartsWith("Tente ·") || r.name=="Tentenin kumaş etekliği"))
                {
                    r.sharedMaterial=cloth;
                    EditorUtility.SetDirty(r);
                }
                var threshold=Tents[i]+new Vector3(0,.045f,.87f);
                foreach(float side in new[]{-1f,1f})
                    Inlay("Masa eşiği "+i+" · "+side,"Printed square",finishes[i],threshold+Vector3.right*(side*.83f),.56f,.21f);
            }
        }

        static void AuthorSquarePace(GameObject flow)
        {
            var machine=flow.GetComponents<ScriptMachine>().Single(m=>m.graph?.title=="Kesintisiz macera · gerçek nesne durumları");
            var family=flow.scene.GetRootGameObjects().Single(root=>root.name.StartsWith("03 Karakter")).transform;
            var ada=family.Find("Ada").GetComponent<NavMeshAgent>();
            var graph=new YanYanaGraphAuthor(machine);
            var explore=graph.Graph.units.OfType<CustomEvent>().SingleOrDefault(e=>
                Equals(YanYanaActivityPresentation.Constant(e.name),"Explore") &&
                e.trigger.connection?.destination.unit is SetMember set && set.member.name=="speed" &&
                Equals(YanYanaActivityPresentation.Constant(set.target),ada));
            if(explore==null)
            {
                var phase=graph.Var("Phase",flow);
                var outdoors=graph.Binary<Or>(graph.Binary<Equal>(phase,4),graph.Binary<Equal>(phase,6));
                explore=graph.Event("Explore");
                var path=explore.trigger;
                foreach(var (actor,pace) in new[]{("Ada",.90f),("Efe",1.12f)})
                {
                    var agent=family.Find(actor).GetComponent<NavMeshAgent>();
                    // These speeds match authored points in the locomotion blend tree.
                    path=graph.Set(path,typeof(NavMeshAgent),"speed",agent,graph.Choose(outdoors,pace,agent.speed));
                }
            }
            var apply=explore.trigger.connection.destination;
            if(graph.Graph.controlConnections.Any(c=>c.destination==apply && c.source.unit is CustomEvent e &&
                Equals(YanYanaActivityPresentation.Constant(e.name),"EnterRole")))return;
            graph.Link(graph.Event("EnterRole",arguments:1).trigger,apply);
            graph.Dirty();
        }

        static void Bake(NavMeshSurface surface)
        {
            var saved=surface.navMeshData;surface.BuildNavMesh();var baked=surface.navMeshData;
            if(!baked||!saved)throw new InvalidOperationException("Eksik mahalle yürüyüş ağı");
            if(baked==saved)return;
            surface.RemoveData();EditorUtility.CopySerialized(baked,saved);surface.navMeshData=saved;
            EditorUtility.SetDirty(saved);surface.AddData();Object.DestroyImmediate(baked);
        }
        internal static void ValidatePaths()
        {
            void Reach(Vector3 from,Vector3 to)
            {
                var path=new NavMeshPath();
                if(!NavMesh.SamplePosition(from,out var a,.9f,NavMesh.AllAreas)||!NavMesh.SamplePosition(to,out var b,.9f,NavMesh.AllAreas)||
                    !NavMesh.CalculatePath(a.position,b.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)
                    throw new InvalidOperationException("Yürüyüş yolu kesik "+from+" → "+to);
            }
            foreach(var dest in new[]{SafeWait,At(3,-21.1f),At(-9.4f,-21.5f),At(-7,-25),At(8,-24),At(-5,-35)})
                Reach(At(-3.1f,-7.5f),dest);
            foreach(var tent in Tents)Reach(At(3,-20),tent+Vector3.forward*.95f);
            foreach(var z in new[]{-32.7f,-35.7f,-40.45f})Reach(At(-1.04f,-30.5f),At(-1.04f,z));
            foreach(var stand in Stands)Reach(YardStart,stand);
            if(Flames.SelectMany(x=>x).Any(p=>Tents.Any(t=>Vector3.Distance(p,t)<22)))throw new InvalidOperationException("Yangın yardım masalarına fazla yakın");
        }
    }
}

