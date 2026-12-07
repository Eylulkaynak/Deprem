using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    internal static class YanYanaApartmentArt
    {
        internal const string Root = "Assets/YanYana/Art/Apartment";
        const string Surfaces = Root + "/Surfaces/";
        const string Group = "Salon · aile evi";
        const string ShelfArt = "Kitaplık · ahşap işçiliği";
        const string WardrobeArt = "Gardırop · boyalı ahşap";

        [MenuItem("Tools/Yan Yana/Art/Salonu ve aile planını uygula")]
        public static void ApplyAndSave()
        {
            var scene=SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying || scene.path!=YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Macerayı düzenleme modunda aç.");
            var roots=scene.GetRootGameObjects();
            var people=roots.Single(r=>r.name.StartsWith("03 Karakterler")).transform;
            var flow=roots.Single(r=>r.name.StartsWith("01 Akış"));
            YanYanaTapNavigationAuthoring.AuthorFamilyGuides(flow,people);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException(scene.path);
            AssetDatabase.SaveAssets();
        }

        static Color ColorOf(string hex)
        {
            if(!ColorUtility.TryParseHtmlString("#"+hex,out var color))throw new ArgumentException(hex);
            return color;
        }

        internal static Material Finish(string name,string hex,string image=null,float tile=1,bool unlit=false)
        {
            string path=Surfaces+name+".mat";
            var material=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!material)
            {
                material=new Material(Shader.Find(unlit?"Universal Render Pipeline/Unlit":"Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material,path);
            }
            material.SetColor("_BaseColor",ColorOf(hex));
            if(image!=null)
            {
                var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(image);
                if(!tex)throw new FileNotFoundException(image);
                material.SetTexture("_BaseMap",tex);material.SetTextureScale("_BaseMap",Vector2.one*tile);
            }
            if(!unlit)material.SetFloat("_Smoothness",.20f);
            EditorUtility.SetDirty(material);return material;
        }

        static void ClearGroup(Transform parent,string name)
        {
            var old=parent.Find(name);
            if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
        }

        static void Hide(Renderer renderer)
        {
            renderer.enabled=false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        static Bounds BoundsOf(Transform art)
        {
            var all=art.GetComponentsInChildren<MeshRenderer>(true);
            var b=all[0].bounds;foreach(var r in all.Skip(1))b.Encapsulate(r.bounds);
            return b;
        }

        static GameObject Source(string kit,string name)
        {
            if(kit=="Models")return AssetDatabase.LoadAssetAtPath<GameObject>("Assets/YanYana/Art/Models/"+name+".fbx");
            string extension=kit=="ITHappy"?".prefab":".fbx";
            string modelRoot = kit == "ITHappy" ? "Assets/ithappy/Cute_Furniture_Free/Prefabs" : Root + "/" + kit;
            string path=Directory.GetFiles(modelRoot,name+extension,SearchOption.AllDirectories).Single().Replace('\\','/');
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        internal static Transform Place(Transform parent,string name,string kit,string model,Vector3 center,Vector3 dimensions,float yaw,Func<Material,Material> finish)
        {
            var wrapper=new GameObject(name).transform;
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(Source(kit,model));
            instance.transform.SetParent(wrapper,false);
            instance.transform.localRotation=Quaternion.Euler(0,yaw,0)*instance.transform.localRotation;
            var b=BoundsOf(wrapper);
            wrapper.localScale=new Vector3(dimensions.x/b.size.x,dimensions.y/b.size.y,dimensions.z/b.size.z);
            wrapper.position+=center-BoundsOf(wrapper).center;
            foreach(var r in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterials=r.sharedMaterials.Select(finish).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            wrapper.SetParent(parent,true);
            return wrapper;
        }

        internal static Mesh SheetMesh(bool folded=false)
        {
            string path=Surfaces+(folded?"FoldedMap":"Surface")+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh)return mesh;
            var xs=folded?new[]{-.5f,-.167f,.167f,.5f}:new[]{-.5f,.5f};
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            for(int i=0;i<xs.Length;i++)
            {
                float z=folded?(i%2==0?.020f:-.020f):0;
                vertices.Add(new Vector3(xs[i],-.5f,z));
                vertices.Add(new Vector3(xs[i],.5f,z));
                uv.Add(new Vector2(xs[i]+.5f,0));uv.Add(new Vector2(xs[i]+.5f,1));
                if(i>0){int j=i*2;triangles.AddRange(new[]{j-2,j-1,j,j,j-1,j+1});}
            }
            mesh=new Mesh { name=folded?"Katlı kâğıt":"Kaplama yüzeyi" };
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);return mesh;
        }

        internal static Transform Sheet(Transform parent,string name,Vector3 center,Vector3 euler,Vector3 size,Material mat,bool folded=false)
        {
            var t=new GameObject(name).transform;t.SetParent(parent,false);
            t.localPosition=center;t.localRotation=Quaternion.Euler(euler);t.localScale=size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=SheetMesh(folded);
            var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return t;
        }

        static void HangShade(Transform world)
        {
            var original=world.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="Lamba başlığı" && t.parent.name=="Sallanan tavan lambası");
            var renderer=original.GetComponent<MeshRenderer>();var filter=original.GetComponent<MeshFilter>();
            string path=Surfaces+"Salondaki sarkıt.asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/PililiSarkit.fbx");
            var model=source.GetComponentInChildren<MeshFilter>();
            if(!existing)
            {
                existing=UnityEngine.Object.Instantiate(model.sharedMesh);existing.name="Pilili sarkıt";
                var points=existing.vertices.Select(v=>model.transform.TransformPoint(v)).ToArray();
                var bounds=new Bounds(points[0],Vector3.zero);foreach(var v in points)bounds.Encapsulate(v);
                var size=new Vector3(.52f,.29f,.52f);var center=original.parent.position+new Vector3(0,-.555f,0);
                for(int i=0;i<points.Length;i++)
                {
                    var offset=points[i]-bounds.center;
                    points[i]=original.InverseTransformPoint(center+new Vector3(offset.x*size.x/bounds.size.x,offset.y*size.y/bounds.size.y,offset.z*size.z/bounds.size.z));
                }
                existing.vertices=points;existing.RecalculateBounds();existing.RecalculateNormals();existing.RecalculateTangents();
                AssetDatabase.CreateAsset(existing,path);
            }
            filter.sharedMesh=existing;
            var fabric=Finish("Abajur keteni","E2C69B");fabric.SetFloat("_Cull",0);
            var lining=Finish("Abajur astarı","F8D9A2");
            var brass=Finish("Eskitilmiş pirinç","9C7C53");brass.SetFloat("_Metallic",.4f);brass.SetFloat("_Smoothness",.45f);
            var opal=Finish("Opal cam","FFF0CD");opal.EnableKeyword("_EMISSION");opal.SetColor("_EmissionColor",new Color(.38f,.29f,.18f));
            renderer.sharedMaterials=model.GetComponent<MeshRenderer>().sharedMaterials.Select(m=>m.name.StartsWith("Brass")?brass:m.name.StartsWith("Lining")?lining:m.name.StartsWith("Opal")?opal:fabric).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        internal static void Dress(GameObject flow)
        {
            var world=flow.scene.GetRootGameObjects().Single(r=>r.name.StartsWith("02 Dünya")).transform;
            var room=world.Find("HomeRoom");
            var shelf=world.Find("Hazırlanabilir raf");var wardrobe=world.Find("Hazırlanabilir dolap");
            ClearGroup(world,Group);ClearGroup(shelf,ShelfArt);ClearGroup(wardrobe,WardrobeArt);
            var art=new GameObject(Group).transform;art.SetParent(world,false);
            var atlas=Finish("Mobilya renkleri","FFFFFF",Root+"/ITHappy/Textures/Textures_4.png");
            var wood=Finish("Aile masasının meşesi","B58D68");
            var cream=Finish("Kırık beyaz keten","DAC29F");cream.SetFloat("_Cull",0);
            var walnut=Finish("Ceviz","795C47");var trim=Finish("Pencere pervazı","DCCBAD");
            var wall=Finish("Salon kireç badanası","EEE1CA");
            var side=Finish("Adaçayı salon duvarı","BECAB9");
            var parquet=Finish("Mat meşe parke","FFF9EE",Surfaces+"SalonParkesi.png",3);
            var rug=Finish("Anadolu kilimi","FFFAED",Surfaces+"AileKilimi.jpg");
            string[] hidden={"Sofa_","Workbench_","SafeTable_","FloorBoard","Rug_","Living_Rug","Curtain","PackingBench","Basil","CeramicPlantPot","Window_Sky","FamilyMap_Paper","FamilyMap_TreeMark"};
            foreach(Transform child in room)
            {
                var r=child.GetComponent<MeshRenderer>();if(!r)continue;
                if(hidden.Any(prefix=>child.name.StartsWith(prefix,StringComparison.Ordinal)))Hide(r);
                else if(child.name.StartsWith("Window")||child.name.StartsWith("Skirting"))
                {
                    r.sharedMaterial=child.name.StartsWith("Window_Sill")?walnut:trim;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                }
            }
            foreach(var owner in new[]{shelf,wardrobe})
                foreach(Transform child in owner)
                {
                    var r=child.GetComponent<MeshRenderer>();
                    if(r&&!child.name.StartsWith("Safety"))Hide(r);
                }
            Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            Sheet(art,"Mat meşe döşeme",V(0,.015f,0),V(90,0,0),V(7.79f,7.79f,1),parquet);
            Sheet(art,"El dokuması salon kilimi",V(.44f,.031f,.46f),V(90,0,0),V(3.31f,2.52f,1),rug);
            Sheet(art,"Oturma köşesi duvarı",V(3.813f,1.74f,0),V(0,90,0),V(7.81f,3.48f,1),side);
            for(int i=0;i<2;i++)
            {
                float x=i==0?-1.4f:2.2f;
                var drapes=Place(art,"Dökümlü perde "+(i+1),"Quaternius","Curtains_Double",V(x,2.02f,3.48f),V(2.04f,1.92f,.18f),180,m=>m&&m.name.Contains("Metal")?walnut:cream);
                YanYanaFurnitureFinish.OpenDrapes(drapes);
            }
            var hall=world.Find("Dairenin tamamlanmış duvarları");
            if(hall)
            {
                foreach(var r in hall.GetComponentsInChildren<MeshRenderer>())
                {
                    string name=r.name;
                    if(name.Contains("süpürgel") || name=="Yan pencerenin kasası")r.sharedMaterial=trim;
                    else if(name.StartsWith("Giriş sövesi") || name.Contains("alt pervaz"))r.sharedMaterial=walnut;
                    else if(name.StartsWith("Giriş duvarı") || name=="Sehpanın arkasındaki duvar")r.sharedMaterial=wall;
                }
                var door=world.Find("Apartmana açılan kapı/Kapalı kapı");
                if(door)
                {
                    var paint=Finish("Antre kapısı","7B9086");
                    var panels=Finish("Kapı tablaları","91A296");
                    foreach(var r in door.GetComponentsInChildren<MeshRenderer>())
                    {
                        if(r.name=="Kapalı kapı"||r.name=="Daire kapısının iç yüzü")r.sharedMaterial=paint;
                        else if(r.name.StartsWith("Kapının"))r.sharedMaterial=panels;
                        else if(r.name=="Kapı kolunun iç aynası")r.sharedMaterial=walnut;
                    }
                }
            }
            YanYanaSalonLayout.Arrange(flow,art,world,room,wall,trim,wood,atlas);
            Transform Furn(string label,string model,Vector3 center,Vector3 size,float yaw=0)
                =>Place(art,label,"ITHappy",model,center,size,yaw,m=>atlas);
            Furn("Kauçuk ağacı","Plants_19",V(3.52f,.59f,-1.51f),V(.37f,1.18f,.42f));
            Furn("Büfedeki bitki","Plants_15",V(-2.16f,1.00f,2.78f),V(.19f,.38f,.19f),18);
            Furn("Ceviz duvar saati","Clock_03",V(-.02f,2.06f,3.66f),V(.43f,.74f,.18f),180);
            Sheet(art,"Meydan baskısının paspartusu",V(3.683f,1.61f,1.85f),V(0,90,0),V(1.105f,.786f,1),Finish("Paspartu","E5DCC7"));
            Sheet(art,"Mahalle meydanında bir gün",V(3.677f,1.61f,1.85f),V(0,90,0),V(.966f,.644f,1),Finish("Meydan baskısı","FFF8E6",Surfaces+"MeydanBaskisi.jpg"));
            Furn("Okuma lambası","Light_05",V(3.49f,.75f,1.18f),V(.36f,1.50f,.36f));
            var lamp=new GameObject("Okuma ışığı").AddComponent<Light>();lamp.transform.SetParent(art,false);
            lamp.transform.position=V(3.35f,1.31f,1.05f);lamp.type=LightType.Point;lamp.range=2.6f;lamp.intensity=.7f;lamp.color=ColorOf("FFD39F");lamp.shadows=LightShadows.None;
            HangShade(world);
            YanYanaFamilyReading.Author(flow);
            YanYanaRoomInk.Apply(flow);
        }
    }
}
