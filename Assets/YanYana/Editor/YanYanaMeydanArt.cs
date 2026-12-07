using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace YanYana.Editor
{
    internal sealed class YanYanaMeydanArt
    {
        const string Dir = "Assets/YanYana/Art/NeighborhoodDesign/";
        readonly GameObject models;
        readonly Quaternion facing;
        readonly float unit;
        readonly Dictionary<string,Material> materials = new Dictionary<string,Material>();
        static readonly Dictionary<string,string> Paint = new Dictionary<string,string> {
            {"FireRed","AB4539"},{"Highlight","DC7957"},{"Cream","F0DFB8"},{"Bodywork","CF5444"},{"Graphite","414C50"},{"Tyre","353B3F"},
            {"Alloy","A8AFAB"},{"Glass","517A80"},{"BrightGlass","84A8AA"},{"Amber","EDA747"},{"BlueLight","528AA4"},
            {"Plaster","D7BA8F"},{"Stone","B5A184"},{"Roof","617C79"},{"RoofLight","80968D"},{"Frame","356864"},{"Sage","84A295"},
            {"AmberWood","B98252"},{"CutWood","D8AD78"},{"WornWood","926A4C"},{"Charcoal","504846"},{"Brick","A46C56"},
            {"Iron","4B6366"},{"Rubber","454C4E"},{"Linen","E8D5A5"},{"Leaf","7C956D"},{"PaleLeaf","A0AF7B"},
            {"Kirec","D0C2A7"},{"Tas","C6B79B"},{"AcikTas","D7CCB6"},{"Derz","AFA38F"},{"Bazalt","A59B8D"},
            {"Kor","FB7640"},{"KorIci","FFC066"},{"Zeytinlik","97A789"},{"Sirt","91A6A0"},{"UzakDag","A2B2AC"},{"Servis","878681"},{"Siva","D1BEA3"},{"Kenar","BFB298"},{"Cimen","A0AB82"},{"Rozet","A88567"}
        };
        internal YanYanaMeydanArt()
        {
            models=AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"MeydanVeAtolye.fbx");
            if(!models)throw new FileNotFoundException("MeydanVeAtolye.fbx");
            var origin=models.transform.Find("Origin").position;
            var direction=models.transform.Find("Front").position-origin;
            facing=Quaternion.AngleAxis(Vector3.SignedAngle(direction,Vector3.forward,Vector3.up),Vector3.up);
            unit=1f/(models.transform.Find("Right").position-origin).magnitude;
        }
        internal Material Finish(string key)
        {
            if(materials.TryGetValue(key,out var result)) return result;
            string path=Dir+"Materials/Meydan "+key+".mat";
            result=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!result)
            {
                result=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                ColorUtility.TryParseHtmlString("#"+Paint[key],out var color);
                result.SetColor("_BaseColor",color);
                result.SetFloat("_Smoothness",key=="Glass"||key=="BrightGlass"?.38f:.17f);
                result.SetFloat("_Metallic",key=="Alloy"?.30f:0f);
                if(key=="Kor" || key=="KorIci")
                {
                    result.EnableKeyword("_EMISSION");
                    result.SetColor("_EmissionColor",color*(key=="KorIci"?1.9f:1.35f));
                }
                AssetDatabase.CreateAsset(result,path);
            }
            materials[key]=result;
            return result;
        }
        internal static Transform Group(Transform parent,string name,Vector3 at)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.position=at;
            return t;
        }
        internal Transform Model(Transform parent,string name,string model,Vector3 at,float yaw=0,float scale=1)
        {
            var original=models.GetComponentsInChildren<MeshFilter>(true).Single(t=>t.name==model);
            var root=Group(parent,name,Vector3.zero);
            var mesh=Group(root,model,Vector3.zero);
            mesh.rotation=facing*original.transform.rotation;
            mesh.localScale=original.transform.lossyScale*(unit*scale);
            mesh.gameObject.AddComponent<MeshFilter>().sharedMesh=original.sharedMesh;
            var renderer=mesh.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=original.GetComponent<MeshRenderer>().sharedMaterials.Select(m=>Finish(m.name)).ToArray();
            var bounds=renderer.bounds;
            mesh.position-=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
            root.rotation=Quaternion.Euler(0,yaw,0);
            root.position=at;
            return root;
        }
        internal static void FitStreetGate(Transform gate)
        {
            // The gameplay graph opens this object and also restores its saved state.
            // Both freestanding barricades must travel with the collider it controls.
            var beam = gate.GetComponent<MeshRenderer>();
            beam.enabled = false;
            EditorUtility.SetDirty(beam);
            var art = new YanYanaMeydanArt();
            foreach (int side in new[] { -1, 1 })
            {
                string name = side < 0 ? "Sol yol bariyeri" : "Sağ yol bariyeri";
                if (gate.Find(name)) continue;
                var position = gate.position + Vector3.right * (side * .7f);
                position.y = StreetSurfaceY(position);
                var stand = art.Model(null, name, "SafetyTrestle", position);
                var mesh = stand.GetComponentInChildren<MeshRenderer>();
                if (mesh.bounds.size.z > mesh.bounds.size.x) stand.rotation = Quaternion.Euler(0, 90, 0);
                stand.localScale *= 1.38f / mesh.bounds.size.x;
                stand.position += Vector3.up * (position.y - mesh.bounds.min.y);
                stand.SetParent(gate, true);
            }
        }

        internal static void SeatStreetCones(Transform row)
        {
            foreach (Transform cone in row)
            {
                if (cone.name != "Cone") continue;
                float lowest = float.PositiveInfinity;
                foreach (var mesh in cone.GetComponentsInChildren<MeshFilter>(true))
                {
                    var bounds = mesh.sharedMesh.bounds;
                    foreach (float x in new[] { bounds.min.x, bounds.max.x })
                    foreach (float y in new[] { bounds.min.y, bounds.max.y })
                    foreach (float z in new[] { bounds.min.z, bounds.max.z })
                        lowest = Mathf.Min(lowest, mesh.transform.TransformPoint(new Vector3(x, y, z)).y);
                }
                if (float.IsInfinity(lowest)) throw new InvalidOperationException("Koninin tabanı bulunamadı.");
                cone.position += Vector3.up * (StreetSurfaceY(cone.position) - lowest);
                PrefabUtility.RecordPrefabInstancePropertyModifications(cone);
            }
        }

        static float StreetSurfaceY(Vector3 at)
        {
            const float streetLevel = -.48f;
            var origin = new Vector3(at.x, streetLevel + .14f, at.z);
            return Physics.RaycastAll(origin, Vector3.down, .30f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Where(hit => hit.normal.y > .9f && (hit.collider.name.StartsWith("COLLIDER_", StringComparison.Ordinal) || hit.collider.gameObject.isStatic))
                .Select(hit => hit.point.y).DefaultIfEmpty(streetLevel).Max();
        }

        internal Transform Slab(Transform parent,string name,Vector3 center,Vector3 size,string material,bool solid=false)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=name;go.transform.SetParent(parent,false);go.transform.position=center;go.transform.localScale=size;
            go.GetComponent<Renderer>().sharedMaterial=Finish(material);
            if(!solid)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            return go.transform;
        }
        internal void Walkway(Transform parent,string name,Vector3 center,float width,float depth,float stoneX,float stoneZ,bool yard=false)
        {
            var vertices=new List<Vector3>();var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};
            void Tile(float x0,float z0,float x1,float z1,int material)
            {
                int n=vertices.Count;
                vertices.Add(new Vector3(x0,0,z0));vertices.Add(new Vector3(x0,0,z1));
                vertices.Add(new Vector3(x1,0,z1));vertices.Add(new Vector3(x1,0,z0));
                triangles[material].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            var random=new System.Random(314);
            float seam=yard?.020f:.012f;
            for(int row=0;row*stoneZ<depth;row++)
            {
                float z0=row*stoneZ-depth/2f,z1=Mathf.Min(depth/2f,z0+stoneZ);
                for(float start=-width/2f-(row%2)*stoneX*.5f;start<width/2f;start+=stoneX)
                {
                    float x0=Mathf.Max(-width/2f,start),x1=Mathf.Min(width/2f,start+stoneX);
                    if(x1-x0>seam && z1-z0>seam)Tile(x0+seam/2,z0+seam/2,x1-seam/2,z1-seam/2,random.Next(3));
                }
            }
            var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.subMeshCount=3;
            for(int i=0;i<3;i++)mesh.SetTriangles(triangles[i],i);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            var path=Dir+"Meshes/"+name+".asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved){EditorUtility.CopySerialized(mesh,saved);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);}
            else {saved=mesh;AssetDatabase.CreateAsset(mesh,path);}
            var surface=Group(parent,name,center);surface.gameObject.AddComponent<MeshFilter>().sharedMesh=saved;
            var renderer=surface.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=(yard?new[]{"Bazalt","Kenar","Derz"}:new[]{"Tas","AcikTas","Kirec"}).Select(Finish).ToArray();
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            Slab(parent,name+" · temel",center-Vector3.up*.052f,new Vector3(width,.10f,depth),"Derz",true);
        }
        internal void Turnaround(Transform yard,Vector3 at)
        {
            const string path=Dir+"Meshes/Servis yolu dönüş cebi.asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!saved)
            {
                // The eastern approach opens into the turning head between the workshop and the homes.
                const int slices=40;
                var vertices=new List<Vector3>();var road=new List<int>();var kerb=new List<int>();
                Vector3 Point(float r,float a,float y)=>new Vector3(r*Mathf.Cos(a),y,r*Mathf.Sin(a));
                void Face(List<int> faces,Vector3 a,Vector3 b,Vector3 c)
                {
                    int n=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);
                    faces.AddRange(new[]{n,n+1,n+2});
                }
                for(int i=0;i<slices;i++)
                {
                    float a=i*2*Mathf.PI/slices,b=(i+1)*2*Mathf.PI/slices;
                    Face(road,Vector3.zero,Point(4.12f,b,0),Point(4.12f,a,0));
                    if(Mathf.Abs(Mathf.DeltaAngle(0,(a+b)*.5f*Mathf.Rad2Deg))<35)continue;
                    var p=Point(4.1f,a,.1f);var q=Point(4.1f,b,.1f);
                    var r=Point(4.45f,a,.1f);var s=Point(4.45f,b,.1f);
                    Face(kerb,p,q,r);Face(kerb,q,s,r);
                    Face(kerb,p-Vector3.up*.105f,q,p);Face(kerb,p-Vector3.up*.105f,q-Vector3.up*.105f,q);
                }
                saved=new Mesh{name="Sokağın dönüş cebi"};saved.SetVertices(vertices);saved.subMeshCount=2;
                saved.SetTriangles(road,0);saved.SetTriangles(kerb,1);saved.RecalculateNormals();saved.RecalculateBounds();
                AssetDatabase.CreateAsset(saved,path);
            }
            var end=Group(yard,"Sokağın dönüş cebi",at);
            end.gameObject.AddComponent<MeshFilter>().sharedMesh=saved;
            end.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{Finish("Servis"),Finish("Kenar")};
        }
        internal Transform Embers(Transform area,Vector3 at)
        {
            const string name="Kasadaki kızgın kömürler";
            const string path=Dir+"Meshes/Köz.asset";
            var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!saved)
            {
                // Split charcoal cross-sections with a glowing fissure through each crown.
                var vertices=new List<Vector3>();
                var faces=new[]{new List<int>(),new List<int>(),new List<int>()};
                void Triangle(Vector3 a,Vector3 b,Vector3 c,int material)
                {
                    int start=vertices.Count;vertices.Add(a);vertices.Add(b);vertices.Add(c);
                    faces[material].AddRange(new[]{start,start+1,start+2});
                }
                for(int i=0;i<6;i++)
                {
                    var center=new Vector3((i%3-1)*.141f,(i%2)*.019f,(i/3-.5f)*.14f);
                    var ring=new Vector3[7];
                    for(int j=0;j<ring.Length;j++)
                    {
                        float angle=-j*Mathf.PI*2f/ring.Length+i*.38f;
                        ring[j]=center+new Vector3(Mathf.Cos(angle)*(.082f+.008f*Mathf.Sin(i+j)),.018f+.010f*Mathf.Cos(j*2+i),Mathf.Sin(angle)*.085f);
                    }
                    var crown=center+new Vector3(.013f,.067f,-.015f);
                    for(int j=0;j<ring.Length;j++)
                    {
                        var a=ring[j];var b=ring[(j+1)%ring.Length];
                        Triangle(a,b,crown,j==i?1:0);
                        Triangle(a+Vector3.down*.035f,b,a,0);
                    }
                    var crack=ring[(i+2)%7]+Vector3.up*.003f;
                    var top=crown+Vector3.up*.002f;
                    Triangle(crack,top+Vector3.right*.008f,top-Vector3.right*.008f,2);
                }
                saved=new Mesh{name=name};saved.SetVertices(vertices);saved.subMeshCount=3;
                for(int i=0;i<3;i++)saved.SetTriangles(faces[i],i);
                saved.RecalculateNormals();saved.RecalculateBounds();AssetDatabase.CreateAsset(saved,path);
            }
            var bed=Group(area,name,at);bed.rotation=Quaternion.Euler(0,16,0);
            bed.gameObject.AddComponent<MeshFilter>().sharedMesh=saved;
            bed.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{Finish("Charcoal"),Finish("Kor"),Finish("KorIci")};
            return bed;
        }
        // The ring is a distant, non-walkable backdrop. It uses the same olive models as the neighborhood.
        internal void Landscape(Transform area, Transform world)
        {
            var backdrop=Group(area,"Zeytinlikler ve uzak sırtlar",Vector3.zero);
            var olive=world.GetComponentsInChildren<Transform>(true).First(t=>t.name=="Avludaki zeytin");
            foreach(var location in new[]{(-32f,-36f,1.5f),(-34f,-54f,1.9f),(-16f,-57f,1.5f),(-4f,-62f,1.65f),(13f,-56f,1.6f),(28f,-52f,1.75f),(38f,-39f,1.55f),(51f,-31f,1.85f),(55f,-16f,1.2f),(53f,-3f,1.7f),(29f,12f,1.6f),(-32f,-7f,1.8f)})
            {
                var tree=UnityEngine.Object.Instantiate(olive.gameObject,backdrop).transform;
                tree.name="Yamaç zeytini";tree.gameObject.SetActive(true);
                tree.SetPositionAndRotation(new Vector3(location.Item1,-.51f,location.Item2),Quaternion.Euler(0,location.Item1*11f,0));
                tree.localScale=Vector3.one*location.Item3;
            }
            const int sections=55;
            var vertices=new Vector3[sections*3];
            var faces=new[]{new List<int>(),new List<int>(),new List<int>()};
            for(int i=0;i<sections;i++)
            {
                var angle=i*Mathf.PI*2f/sections;
                var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float crest=9.2f+2.7f*Mathf.Cos(angle*3.0f)+1.8f*Mathf.Sin(angle*7.0f+.63f)+.9f*Mathf.Sin(angle*12.0f);
                var center=new Vector3(6f,0,-19f);
                vertices[i*3]=center+radial*(53+3*Mathf.Sin(angle*5.0f))+Vector3.down*2.0f;
                vertices[i*3+1]=center+radial*(69+4*Mathf.Cos(angle*3.0f))+Vector3.up*(crest*.49f);
                vertices[i*3+2]=center+radial*(86+5*Mathf.Sin(angle*2.0f))+Vector3.up*crest;
                for(int j=0;j<2;j++)
                {
                    int a=i*3+j,b=((i+1)%sections)*3+j;
                    faces[j+(i%6==2?1:0)].AddRange(new[]{a,b,a+1,b,b+1,a+1});
                }
            }
            var mesh=new Mesh{name="Mahalle sırtları"};mesh.vertices=vertices;mesh.subMeshCount=3;
            for(int i=0;i<3;i++)mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            const string path=Dir+"Meshes/Mahalle sırtları.asset";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(saved){EditorUtility.CopySerialized(mesh,saved);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(saved);}
            else{saved=mesh;AssetDatabase.CreateAsset(mesh,path);}
            var ridge=Group(backdrop,"Dağ etekleri",Vector3.zero);
            ridge.gameObject.AddComponent<MeshFilter>().sharedMesh=saved;
            var surface=ridge.gameObject.AddComponent<MeshRenderer>();
            surface.sharedMaterials=new[]{"Zeytinlik","Sirt","UzakDag"}.Select(Finish).ToArray();
            surface.shadowCastingMode=ShadowCastingMode.Off;
        }
        internal static void Block(Transform root,Vector3 center,Vector3 size)
        {
            var hit=root.gameObject.AddComponent<BoxCollider>();hit.center=center;hit.size=size;
        }
    }
}

