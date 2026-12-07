using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace YanYana.Editor
{
    internal static class YanYanaSalonLayout
    {
        const string Base = YanYanaApartmentArt.Root;
        const string Presentation = "Salonda yalnız açık etkinliğin araçlarını göster";
        const float Top = .83f;
        internal static readonly Vector3 MapOrigin = new Vector3(.12f,Top+.008f,.42f);
        internal static readonly Vector3 MapApproach = new Vector3(.42f,.001f,-.31f);
        static readonly Dictionary<string,string> Colours = new Dictionary<string,string> {
            {"Oak","996E50"},{"OakLight","B48863"},{"Walnut","654A38"},{"Shadow","4E4135"},{"Wheat","BEA47B"},
            {"Wicker","B28C56"},{"Grass","75846B"},{"Petrol","517A77"},{"Canvas","77938E"},{"Seam","718B81"},
            {"Ochre","CA9759"},{"Cream","DDD0B5"},{"Blue","647E86"},{"Brick","A76552"},{"Ivory","D1CCB8"},
            {"Olive","7D8978"},{"Earthen","A56B51"},{"Ceramic","C1B18E"},{"Brass","AB8956"},{"Pages","D4C5AB"},
            {"Ink","384B52"},{"Rose","AE8070"},{"Leaf","557459"}
        };
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static void RemoveChild(Transform t,string name)
        {
            var child=t.Find(name);if(child)Object.DestroyImmediate(child.gameObject);
        }
        static void Active(GameObject go,bool on)
        {
            go.SetActive(on);EditorUtility.SetDirty(go);PrefabUtility.RecordPrefabInstancePropertyModifications(go);
        }
        static void Show(Renderer r,bool on)
        {
            if (!r) return;
            r.enabled=on;EditorUtility.SetDirty(r);PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        static void At(Transform t,Vector3 position)
        {
            t.position=position;EditorUtility.SetDirty(t);PrefabUtility.RecordPrefabInstancePropertyModifications(t);
        }

        [MenuItem("Tools/Yan Yana/Art/Salonu tek aile masasıyla düzenle")]
        public static void ApplyAndSave()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying||scene.path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("YanYana_Adventure düzenleme modunda açık olmalı.");
            var flow=scene.GetRootGameObjects().Single(r=>r.name.StartsWith("01 Akış"));
            YanYanaApartmentArt.Dress(flow);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(scene.path);
            AssetDatabase.SaveAssets();
        }

        internal sealed class Furniture
        {
            readonly GameObject kit;
            readonly Dictionary<string,Material> finishes=new Dictionary<string,Material>();
            readonly Vector3 front;
            internal Furniture(string file="SalonMobilyalari.fbx")
            {
                kit=AssetDatabase.LoadAssetAtPath<GameObject>(Base+"/"+file);
                if(!kit)throw new FileNotFoundException(file);
                front=(kit.transform.Find("StudioFront").position-kit.transform.Find("StudioOrigin").position).normalized;
            }
            Material Paint(Material imported)
            {
                string name=imported.name;
                if(finishes.TryGetValue(name,out var result))return result;
                if(!Colours.TryGetValue(name,out var swatch))throw new InvalidDataException("Bilinmeyen mobilya yüzeyi "+name);
                result=YanYanaApartmentArt.Finish("Salon "+name,swatch);
                result.SetFloat("_Smoothness",name=="Brass"?.39f:.20f);
                if(name=="Brass")result.SetFloat("_Metallic",.35f);
                finishes.Add(name,result);return result;
            }
            internal Transform Place(Transform parent,string label,string model,Vector3 center,Vector3 size,float yaw=0)
            {
                RemoveChild(parent,label);
                var source=kit.GetComponentsInChildren<MeshFilter>(true).Single(m=>m.name==model);
                var wrapper=new GameObject(label).transform;
                var t=new GameObject(model,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                t.SetParent(wrapper,false);t.rotation=source.transform.rotation;t.localScale=source.transform.lossyScale;
                t.GetComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                var r=t.GetComponent<MeshRenderer>();r.sharedMaterials=source.GetComponent<MeshRenderer>().sharedMaterials.Select(Paint).ToArray();
                wrapper.rotation=Quaternion.AngleAxis(Vector3.SignedAngle(front,Vector3.back,Vector3.up),Vector3.up);
                var b=r.bounds;
                var authored=wrapper.rotation;wrapper.rotation=Quaternion.identity;
                // The normalization axes are the room axes, independent of the FBX's forward convention.
                t.rotation=authored*t.rotation;
                wrapper.localScale=V(size.x/b.size.x,size.y/b.size.y,size.z/b.size.z);
                wrapper.Rotate(0,yaw,0,Space.World);
                wrapper.position+=center-r.bounds.center;wrapper.SetParent(parent,true);return wrapper;
            }
        }

        internal static void Arrange(GameObject flow,Transform art,Transform world,Transform room,Material wall,Material trim,Material wood,Material atlas)
        {
            var objects=flow.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToLookup(t=>t.name);
            Transform One(string name)=>objects[name].Single();
            var oldGraph=flow.GetComponents<ScriptMachine>().SingleOrDefault(m=>m.graph?.title==Presentation);
            if(oldGraph)Object.DestroyImmediate(oldGraph);
            var kit=new Furniture();
            WindowWall(art,room,wall,trim);
            GardenTrees(art,world);
            kit.Place(art,"İki oturumlu salon kanepesi","Sofa",V(3.13f,.472f,-.06f),V(2.20f,.913f,.96f),90);
            kit.Place(art,"Pencere altı meşe büfe","Console",V(-1.25f,.413f,2.55f),V(2.55f,.795f,.865f));
            kit.Place(art,"Keten sandığı","PackingChest",V(2.58f,.335f,-2.26f),V(1.67f,.642f,.86f),180);
            var tray=kit.Place(art,"Sandığın sürgülü iç tablası","PullOut",V(2.58f,.625f,-3.095f),V(1.26f,.063f,.86f));
            var table=YanYanaApartmentArt.Place(art,"Torna ayaklı aile masası","ITHappy","Kitchen_Table_09",V(.35f,(Top+.016f)/2,.75f),V(1.57f,Top-.016f,1.08f),0,m=>atlas);
            YanYanaFurnitureFinish.Project(table,"Aile masasının damarı",wood,atlas,0,false);
            kit.Place(art,"Pencereye yakın sandalye","Chair",V(-.465f,.419f,.81f),V(.44f,.807f,.46f),-90);
            kit.Place(art,"Emre’nin sandalyesi","Chair",V(.38f,.419f,1.475f),V(.44f,.807f,.46f),0);
            FitRoomColliders(room);
            foreach(string chairName in new[]{"Pencereye yakın sandalye","Emre’nin sandalyesi"})
            {
                var chair=art.Find(chairName);
                var seat=new GameObject(chairName+" · oturma alanı");
                seat.transform.SetParent(art,false);
                var bounds=chair.GetComponentInChildren<Renderer>().bounds;
                seat.transform.position=V(bounds.center.x,.354f,bounds.center.z);
                seat.layer=Physics.IgnoreRaycastLayer;
                seat.AddComponent<BoxCollider>().size=V(.37f,.69f,.38f);
            }
            var cupboard=world.Find("Hazırlanabilir dolap");var bookcase=world.Find("Hazırlanabilir raf");
            kit.Place(cupboard,"Çift kapılı keten dolabı","LinenPress",V(-3.18f,.902f,3.06f),V(1.12f,1.775f,.57f));
            kit.Place(bookcase,"Ailenin kitaplığı","Bookcase",V(3.19f,.861f,3.05f),V(.90f,1.69f,.43f));
            foreach(var key in new[]{"shelf","wardrobe"})
                foreach(var sign in objects["Safety_"+key+"_help"])
                {
                    RemoveChild(sign,"KKTC_Safety_HelpLabel");
                    var face=sign.GetComponent<MeshRenderer>();
                    var mesh=sign.GetComponent<MeshFilter>();
                    if(face)Object.DestroyImmediate(face);
                    if(mesh)Object.DestroyImmediate(mesh);
                }

            // These belong to the retired toy-delivery chapter. Old saves already migrate to family preparation.
            foreach(var name in new[]{"Efe’nin minder geçidi","Efe’nin taşınabilir oyun kutusu","Oyun kutusunun masadaki yeri","Efe’nin küçük köprü oyunu","Harita masasının yere basan desteği"})
                if(world.Find(name))Active(world.Find(name).gameObject,false);
            var basket=world.Find("Çıkış önündeki hafif oyuncak kutusu");
            foreach(Transform t in basket)if(t.name=="Lid"||t.name=="ToyBox")Show(t.GetComponent<Renderer>(),false);
            kit.Place(basket,"Oyuncak sepetinin dokuması","ToyBasket",basket.position+Vector3.up*.169f,V(.39f,.337f,.28f),142);
            var blanket=world.Find("Odada bulunacak · Blanket");
            var blanketPosition=V(2.88f,.539f,-.76f);At(blanket,blanketPosition);At(room.Find("Anchor_Blanket"),blanketPosition);
            foreach(var old in blanket.GetComponentsInChildren<MeshRenderer>(true))Show(old,false);
            kit.Place(blanket,"Kanepenin katlı örtüsü","Quilt",blanketPosition+Vector3.up*.042f,V(.33f,.085f,.24f));
            var fox=world.Find("Odada bulunacak · ComfortFox");
            At(fox,V(.986f,Top,.71f));
            float foxBase=fox.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.enabled).Min(r=>r.bounds.min.y);
            At(fox,fox.position+Vector3.up*(Top+.001f-foxBase));
            At(room.Find("Anchor_Comfort"),fox.position);
            var plan=world.Find("Ailecek denenen resimli mahalle planı");var pawn=world.Find("Haritadaki aile taşı");
            MoveMap(flow,plan,pawn,One);
            var pack=world.Find("Aile çantası");
            RemoveChild(pack,"Sandığın üstündeki sırt çantası");
            var closed=YanYanaApartmentArt.Place(pack,"Sandığın üstündeki sırt çantası","Models","BackpackClosed",V(2.58f,.916f,-2.23f),V(.43f,.52f,.31f),-9,m=>m);
            var mat=YanYanaApartmentArt.Finish("Çanta kumaşı","4D716C");
            var leather=YanYanaApartmentArt.Finish("Çanta derisi","986B4E");
            var lining=YanYanaApartmentArt.Finish("Çanta biyesi","CCB786");
            foreach(var rend in closed.GetComponentsInChildren<MeshRenderer>())
            {
                string n=rend.name.ToLowerInvariant();
                rend.sharedMaterials=rend.sharedMaterials.Select(m=>n.Contains("strap")||n.Contains("handle")?leather:n.Contains("zip")||n.Contains("buckle")?lining:mat).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(rend);
            }
            StageDetails(flow,world,One,plan,pawn,closed,tray);
            Physics.SyncTransforms();
            var surface=world.GetComponentInChildren<NavMeshSurface>(true);
            if(surface && surface.navMeshData)
            {
                var saved=surface.navMeshData;
                surface.BuildNavMesh();
                var baked=surface.navMeshData;
                if(baked && baked!=saved)
                {
                    surface.RemoveData();
                    EditorUtility.CopySerialized(baked,saved);
                    surface.navMeshData=saved;
                    surface.AddData();
                    EditorUtility.SetDirty(saved);
                    Object.DestroyImmediate(baked);
                }
            }
        }

        internal static void TranslateMap(GameObject flow,Transform board,Transform pawn)
        {
            var old=board.position;var delta=MapOrigin-old;
            if(delta.sqrMagnitude>.000001f)
            {
                var graph=pawn.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Yüksek binalardan uzak bir buluşma yolu çiz");
                var physical=flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Kesintisiz macera · gerçek nesne durumları");
                foreach(var machine in new[]{graph,physical})
                {
                    object Moved(object value)
                    {
                        if(value is Vector3 v && Mathf.Abs(v.y-old.y-.065f)<.001f)
                        {
                            if(machine==physical)return (v-(old+Vector3.up*.065f)).sqrMagnitude<.000001f?v+delta:v;
                            if(v.x>=old.x-.001f && v.x<=old.x+.441f && v.z>=old.z-.001f && v.z<=old.z+.661f)return v+delta;
                        }
                        if(machine==graph && value is float f)
                        {
                            if(Mathf.Abs(f-old.x)<.0001f)return MapOrigin.x;
                            if(Mathf.Abs(f-old.z)<.0001f)return MapOrigin.z;
                            if(Mathf.Abs(f-old.y-.065f)<.0001f)return MapOrigin.y+.065f;
                        }
                        return value;
                    }
                    foreach(var unit in machine.graph.units)
                    {
                        if(unit is Literal lit)lit.value=Moved(lit.value);
                        foreach(var key in unit.defaultValues.Keys.ToArray())
                        {
                            var value=unit.defaultValues[key];var changed=Moved(value);
                            if(!Equals(changed,value))unit.defaultValues[key]=changed;
                        }
                    }
                    EditorUtility.SetDirty(machine);
                }
                At(pawn,pawn.position+delta);At(board,MapOrigin);
            }
        }

        static void MoveMap(GameObject flow,Transform board,Transform pawn,Func<string,Transform> find)
        {
            TranslateMap(flow,board,pawn);
            Show(board.Find("Harita tahtası").GetComponent<Renderer>(),false);
            var place=find("Approach_FamilyMap");
            At(place,MapApproach);
            At(find("Anchor_FamilyMap"),MapOrigin+V(.22f,0,.33f));
            var approachGraph=new YanYanaGraphAuthor(board.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Yaklaşınca map nesnesini incele"));
            var current=approachGraph.Graph.units.OfType<GetMember>().FirstOrDefault(u=>
                u.member.name=="position" && Equals(YanYanaActivityPresentation.Constant(u.target),place));
            var destination=current!=null?current.value:approachGraph.Get(typeof(Transform),"position",place);
            var steps=approachGraph.Graph.units.OfType<InvokeMember>().ToArray();
            foreach(var step in steps)
            {
                if(step.member.name=="TrySetDestination")approachGraph.Replace(step.inputParameters[0],destination);
                if(step.member.name=="Distance" && step.member.targetType==typeof(Vector3))approachGraph.Replace(step.inputParameters[1],destination);
            }
            approachGraph.Dirty();
            var focus=MapOrigin+V(.22f,.036f,.33f);
            var shot=find("Yakından incele · map");var rotation=Quaternion.Euler(42,5,0);
            shot.SetPositionAndRotation(focus-rotation*Vector3.forward*2.23f,rotation);
            var approach=find("Aile haritasına yaklaş");approach.position=V(-1.45f,1.90f,-1.54f);approach.LookAt(V(.37f,.85f,.83f));
            var aisle=find("Aile haritasının yanında");aisle.position=V(-1.52f,1.74f,-2.4f);aisle.LookAt(V(.38f,.84f,.74f));
        }

        static void StageDetails(GameObject flow,Transform world,Func<string,Transform> find,Transform plan,Transform pawn,Transform closed,Transform tray)
        {
            var g=new YanYanaGraphAuthor(flow,Presentation);
            var work=g.Var("Workspace",flow);var phase=g.Var("Phase",flow);var zipped=g.Var("BagClosed",flow);
            g.Initial("Önceki tezgâh","--");g.Initial("Önceki bölüm",-1);g.Initial("Önceki fermuar",-1);
            var same=g.Binary<And>(g.Binary<Equal>(work,g.Var("Önceki tezgâh")),g.Binary<And>(g.Binary<Equal>(phase,g.Var("Önceki bölüm")),g.Binary<Equal>(zipped,g.Var("Önceki fermuar"))));
            var frame=g.Add(new Unity.VisualScripting.LateUpdate());
            var p=g.Branch(frame.trigger,g.Negate(same)).ifTrue;
            p=g.SetVar(p,"Önceki tezgâh",work);p=g.SetVar(p,"Önceki bölüm",phase);p=g.SetVar(p,"Önceki fermuar",zipped);
            var bag=g.Call(typeof(string),"StartsWith",work,new[]{typeof(string)},"bag").result;
            var map=g.Binary<Equal>(work,"map");var torch=g.Binary<Equal>(work,"flashlight");
            var inHouse=g.Binary<Less>(phase,3);
            void Toggle(GameObject go,object condition,bool initially)
            {
                Active(go,initially);
                p=g.Active(p,go,condition);
            }
            void Render(Renderer r,object condition,bool initially)
            {
                Show(r,initially);p=g.Set(p,typeof(Renderer),"enabled",r,condition);
            }
            Toggle(closed.gameObject,g.Binary<And>(inHouse,g.Binary<And>(g.Negate(bag),g.Binary<Equal>(zipped,0))),true);
            Toggle(tray.gameObject,bag,false);
            var openLayout=world.Find("Çantanın gerçek yerleşim alanı");
            Render(openLayout.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Kanvas · OpenBag"),bag,false);
            var cloth=world.Find("Bulduğun eşyalar için düzenleme bezi");
            Render(cloth.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Kanvas · SortingCloth"),bag,false);
            foreach(var r in world.Find("Çantayı kapatma tokası").GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("Kanvas")))
                Render(r,bag,false);
            RemoveChild(plan,"Masadaki açık kroki");
            var paper=YanYanaApartmentArt.Sheet(plan,"Masadaki açık kroki",V(.15f,.002f,.604f),V(90,180,0),V(.63f,.524f,1),
                YanYanaApartmentArt.Finish("Kroki kâğıdı","FFF9EC",Base+"/Surfaces/AileKrokisi.jpg"));
            Toggle(paper.gameObject,g.Negate(map),true);
            Render(plan.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Kanvas · FamilyRouteBoard"),map,false);
            foreach(var label in plan.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if(label.text=="EV")Toggle(label.gameObject,map,false);
            foreach(var r in pawn.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("Kanvas")))Render(r,map,false);
            foreach(var name in new[]{"AA pil 1","AA pil 2","Işığı görme kartı"})
                foreach(var r in world.Find(name).GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("Kanvas")))Render(r,torch,false);
            foreach(string key in new[]{"shelf","wardrobe"})
            {
                var repair=g.Binary<Equal>(work,"homesafety"+key);
                foreach(string part in new[]{"furniturePlate","wallPlate"})
                    Render(find("Safety_"+key+"_"+part).GetComponent<Renderer>(),repair,false);
            }
            var boxStation=g.Binary<Equal>(work,"homesafetybox");
            Render(world.Find("Kutunun güvenli köşesi").GetComponent<Renderer>(),boxStation,false);
            g.Dirty();
        }


        static void FitRoomColliders(Transform room)
        {
            void Fit(Transform t,Vector3 center,Vector3 size)
            {
                var hit=t.GetComponent<BoxCollider>();
                var localSize=Vector3.zero;
                // The imported room has axis-swapped FBX children. Measure each local axis in room space.
                for(int i=0;i<3;i++)
                {
                    var axis=Vector3.zero;
                    axis[i]=1;
                    var direction=t.TransformVector(axis);
                    int worldAxis=Mathf.Abs(direction.x)>Mathf.Abs(direction.y)?0:1;
                    if(Mathf.Abs(direction.z)>Mathf.Abs(direction[worldAxis]))worldAxis=2;
                    localSize[i]=size[worldAxis]/direction.magnitude;
                }
                hit.size=localSize;
                At(t,t.position+center-t.TransformPoint(hit.center));
                EditorUtility.SetDirty(hit);
                PrefabUtility.RecordPrefabInstancePropertyModifications(hit);
            }
            Fit(room.Find("COLLIDER_TableTop"),V(.35f,Top-.0385f,.75f),V(1.57f,.077f,1.08f));
            foreach(Transform t in room)
            {
                if(!t.name.StartsWith("COLLIDER_TableLeg",StringComparison.Ordinal))continue;
                var center=t.TransformPoint(t.GetComponent<BoxCollider>().center);
                center.y=(Top-.077f)*.5f;
                Fit(t,center,V(.115f,Top-.077f,.115f));
            }
            Fit(room.Find("COLLIDER_Sofa"),V(3.13f,.472f,-.06f),V(.96f,.913f,2.20f));
            Fit(room.Find("COLLIDER_PackingBench"),V(2.58f,.335f,-2.26f),V(1.67f,.642f,.86f));
        }

        static void GardenTrees(Transform art,Transform world)
        {
            var tree=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/YanYana/Art/Models/KKTC_OliveTree.fbx");
            var mesh=tree.GetComponentInChildren<MeshFilter>().sharedMesh;
            var matching=world.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(t=>t.sharedMesh==mesh);
            var palette=matching?matching.transform.parent.GetComponentsInChildren<MeshRenderer>(true)
                .SelectMany(r=>r.sharedMaterials).Where(m=>m).GroupBy(m=>m.name).ToDictionary(g=>g.Key,g=>g.First()):new Dictionary<string,Material>();
            foreach(var at in new[]{V(-3.02f,-.48f,7.68f),V(4.58f,-.48f,8.35f)})
            {
                var model=(GameObject)PrefabUtility.InstantiatePrefab(tree,art);
                model.name=at.x<0?"Avludaki zeytin":"Sokak köşesindeki zeytin";
                model.transform.localPosition=at;
                model.transform.localRotation=Quaternion.Euler(0,at.x*16,0);
                model.transform.localScale=Vector3.one*(at.x<0?.77f:.83f);
                foreach(var r in model.GetComponentsInChildren<MeshRenderer>())
                {
                    r.sharedMaterials=r.sharedMaterials.Select(m=>m && palette.TryGetValue(m.name,out var original)?original:m).ToArray();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
                var trunk=model.AddComponent<CapsuleCollider>();
                trunk.center=Vector3.up*1.18f;trunk.height=2.36f;trunk.radius=.16f;
            }
        }

        static void WindowWall(Transform art,Transform room,Material wall,Material trim)
        {
            Show(room.Find("Architecture_NorthWall").GetComponent<Renderer>(),false);
            foreach(Transform child in room)
                if(child.name.StartsWith("WindowFrame")||child.name.StartsWith("Window_Sky"))
                    Show(child.GetComponent<Renderer>(),false);
            // Continuous inside and outside faces with two open reveals in the actual apartment shell.
            var verts=new List<Vector3>();var uvs=new List<Vector2>();
            var masonry=new List<int>();var joinery=new List<int>();
            void Block(float x0,float x1,float y0,float y1,float z0,float z1,List<int> triangles)
            {
                void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
                {
                    int i=verts.Count;verts.AddRange(new[]{a,b,c,d});
                    foreach(var p in new[]{a,b,c,d})uvs.Add(new Vector2((p.x+p.z)/3f,p.y/3f));
                    triangles.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
                }
                Face(V(x0,y0,z0),V(x0,y1,z0),V(x1,y1,z0),V(x1,y0,z0));
                Face(V(x1,y0,z1),V(x1,y1,z1),V(x0,y1,z1),V(x0,y0,z1));
                Face(V(x0,y0,z1),V(x0,y1,z1),V(x0,y1,z0),V(x0,y0,z0));
                Face(V(x1,y0,z0),V(x1,y1,z0),V(x1,y1,z1),V(x1,y0,z1));
                Face(V(x0,y1,z0),V(x0,y1,z1),V(x1,y1,z1),V(x1,y1,z0));
                Face(V(x0,y0,z1),V(x0,y0,z0),V(x1,y0,z0),V(x1,y0,z1));
            }
            const float bottom=1.21f,top=2.79f,h=3.48f;
            float left=-3.95f;
            foreach(float x in new[]{-1.4f,2.2f})
            {
                float a=x-.80f,b=x+.80f;
                Block(left,a,0,h,3.812f,3.985f,masonry);
                Block(a,b,0,bottom,3.812f,3.985f,masonry);Block(a,b,top,h,3.812f,3.985f,masonry);
                Block(a-.028f,a+.048f,bottom-.032f,top+.034f,3.703f,4.004f,joinery);
                Block(b-.048f,b+.028f,bottom-.032f,top+.034f,3.703f,4.004f,joinery);
                Block(a+.048f,b-.048f,bottom-.026f,bottom+.045f,3.703f,4.004f,joinery);
                Block(a+.048f,b-.048f,top-.047f,top+.034f,3.703f,4.004f,joinery);left=b;
            }
            Block(left,3.95f,0,h,3.812f,3.985f,masonry);
            const string path=Base+"/Surfaces/AvluPencereleri.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh){mesh=new Mesh{name="Pencere boşluklu duvar"};AssetDatabase.CreateAsset(mesh,path);}else mesh.Clear();
            mesh.SetVertices(verts);mesh.SetUVs(0,uvs);mesh.subMeshCount=2;mesh.SetTriangles(masonry,0);mesh.SetTriangles(joinery,1);
            mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var wallObject=new GameObject("Avluya açılan pencere duvarı",typeof(MeshFilter),typeof(MeshRenderer));wallObject.transform.SetParent(art,false);
            wallObject.GetComponent<MeshFilter>().sharedMesh=mesh;wallObject.GetComponent<MeshRenderer>().sharedMaterials=new[]{wall,trim};
        }
    }
}

