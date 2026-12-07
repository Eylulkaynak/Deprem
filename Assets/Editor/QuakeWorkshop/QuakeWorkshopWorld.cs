using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class QuakeWorkshopAuthoring
{
    public sealed class WorkshopWorld
    {
        public Transform tower;
        public GameObject[] floors = new GameObject[3];
        public GameObject[] heavyFloors = new GameObject[3];
        public GameObject[] braces = new GameObject[3];
        public ParticleSystem placement, success, dust;
        public Camera camera;
    }

    private const string WorkshopArt = "Assets/QuakeWorkshop/Art";
    private const string FinishFolder = WorkshopArt + "/Finishes";

    // A single bevelled mesh is shared by the worktop, beams, enamel panels and crane.
    // Flat normals on the bevels give the model a painted wooden-toy finish.
    private static Mesh WorkshopBlockMesh()
    {
        const string path = WorkshopArt + "/WorkshopBlock.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        Vector3[] Ring(float half, float cut, float y) => new[] {
            new Vector3(-half + cut,y,-half), new Vector3(-half,y,-half + cut),
            new Vector3(-half,y,half - cut), new Vector3(-half + cut,y,half),
            new Vector3(half - cut,y,half), new Vector3(half,y,half - cut),
            new Vector3(half,y,-half + cut), new Vector3(half - cut,y,-half)
        };
        var rings = new[] { Ring(.47f,.04f,-.5f), Ring(.5f,.06f,-.47f),
            Ring(.5f,.06f,.47f), Ring(.47f,.04f,.5f) };
        void Face(params Vector3[] v)
        {
            int n = vertices.Count;
            vertices.AddRange(v);
            for (int i = 1; i < v.Length - 1; i++)
                indices.AddRange(new[] { n, n + i, n + i + 1 });
        }
        for (int row = 0; row < 3; row++)
            for (int j = 0; j < 8; j++)
            {
                int k = (j + 1) % 8;
                Face(rings[row][j], rings[row][k], rings[row+1][k], rings[row+1][j]);
            }
        Face(rings[3]);
        Array.Reverse(rings[0]);
        Face(rings[0]);
        mesh = new Mesh { name = "Workshop toy block" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // Low, faceted mounds soften the skyline behind the angular buildings.
    private static Mesh WorkshopHillMesh()
    {
        const string path = WorkshopArt + "/ParkHill.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh) return mesh;
        const int sides = 9;
        var vertices = new List<Vector3>();
        var indices = new List<int>();
        var rings = new[] { new Vector2(.53f,0), new Vector2(.44f,.46f),
            new Vector2(.27f,.81f), new Vector2(.09f,1) };
        foreach (var ring in rings)
            for (int i = 0; i < sides; i++)
            {
                float angle = 2 * Mathf.PI * i / sides;
                vertices.Add(new Vector3(Mathf.Cos(angle) * ring.x - .07f * ring.y,
                    ring.y, Mathf.Sin(angle) * ring.x));
            }
        for (int j = 0; j < rings.Length - 1; j++)
            for (int i = 0; i < sides; i++)
            {
                int a = j * sides + i, b = j * sides + (i + 1) % sides;
                indices.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
            }
        int top = (rings.Length - 1) * sides;
        for (int i = 1; i < sides - 1; i++) indices.AddRange(new[] { top, top + i + 1, top + i });
        mesh = new Mesh { name = "Park hill" };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(indices, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh,path);
        return mesh;
    }

    private sealed class WorkshopModel
    {
        private readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
        private readonly Mesh block = WorkshopBlockMesh();
        public Material ink, blue, cream, aqua, mint, yellow, orange, brick, sand, green, ground, rubber, glass;

        public WorkshopModel()
        {
            if (!AssetDatabase.IsValidFolder(FinishFolder))
                AssetDatabase.CreateFolder(WorkshopArt, "Finishes");
            ink = Finish("Deep petrol", "#294A53"); blue = Finish("Enamel blue", "#397985");
            cream = Finish("Chalk", "#FFF1D1"); aqua = Finish("Pool", "#51B8BE");
            mint = Finish("Pistachio", "#A2DABE"); yellow = Finish("Saffron", "#FFC14C");
            orange = Finish("Tangerine", "#ED813D"); brick = Finish("Fired clay", "#BC5940");
            sand = Finish("Plywood", "#D6B187"); green = Finish("Grass", "#89BC9B");
            ground = Finish("Studio floor", "#B4DCD0"); rubber = Finish("Rubber", "#465B61");
            glass = Finish("Window", "#477487");
        }

        public Material Finish(string name, string html, Texture map = null, bool particle = false)
        {
            if (palette.TryGetValue(name, out var material)) return material;
            string path = FinishFolder + "/" + name + ".mat";
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            ColorUtility.TryParseHtmlString(html, out Color tint);
            var shader = Shader.Find(particle ? "Universal Render Pipeline/Particles/Unlit" :
                "Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find(particle ? "Particles/Standard Unlit" : "Standard");
            if (!material)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            material.color = tint;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
            if (map) material.mainTexture = map;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .22f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            palette[name] = material;
            return material;
        }

        public static Transform Group(Transform parent, string name, Vector3 local = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false); t.localPosition = local;
            return t;
        }

        public Transform Box(Transform parent, string name, Vector3 center, Vector3 size, Material paint)
        {
            var t = Group(parent, name, center);
            t.localScale = size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = block;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint;
            return t;
        }

        public void Beam(Transform group, string name, Vector3 a, Vector3 b, float width, Material paint)
        {
            var t = Box(group, name, (a + b) / 2, new Vector3(width, (b-a).magnitude, width), paint);
            t.localRotation = Quaternion.FromToRotation(Vector3.up, b-a);
        }

        public Transform Disc(Transform parent, string name, Vector3 center, Vector3 size, Material paint)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = center;
            t.localScale = new Vector3(size.x, size.y * .5f, size.z);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = paint;
            return t;
        }

        // Measure imported extents before parenting to rotated slots. Most FBXs have a
        // bottom pivot; normalizing the bounds also handles models with offset pivots.
        public Transform Prop(Transform parent, string pack, string file, Vector3 bottom,
            float yaw, float height, Vector2 footprint = default, Material paint = null)
        {
            string prefix = WorkshopArt + "/Kenney/" + pack + "/";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefix + file + ".fbx");
            if (!asset) throw new InvalidOperationException("Missing workshop model: " + prefix + file);
            var slot = Group(null, file);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            model.transform.SetParent(slot, false);
            var renderers = model.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length == 0) throw new InvalidOperationException("Empty workshop model: " + file);
            var bounds = renderers[0].bounds;
            var mat = paint ? paint : Finish(pack + " palette", "#FFFFFF",
                AssetDatabase.LoadAssetAtPath<Texture2D>(prefix + "Textures/colormap.png"));
            foreach (var r in renderers)
            {
                bounds.Encapsulate(r.bounds);
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = mats[i] && mats[i].name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0
                        ? glass : mat;
                r.sharedMaterials = mats;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            model.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
            float scale = height / bounds.size.y;
            slot.localScale = footprint == default ? Vector3.one * scale : new Vector3(
                footprint.x / bounds.size.x, scale, footprint.y / bounds.size.z);
            slot.SetParent(parent, false);
            slot.localPosition = bottom;
            slot.localRotation = Quaternion.Euler(0,yaw,0);
            return slot;
        }

        public void BuildPad(Transform yard, Transform tower)
        {
            Box(yard,"Birch platform",new Vector3(0,-.38f,0),new Vector3(7.6f,.56f,5.25f),sand);
            Box(yard,"Green work surface",new Vector3(0,-.115f,0),new Vector3(7.59f,.16f,5.24f),green);
            Box(tower,"Shake table housing",new Vector3(0,.065f,0),new Vector3(3.65f,.31f,2.95f),ink);
            Box(tower,"Steel band",new Vector3(0,.22f,0),new Vector3(3.53f,.12f,2.85f),blue);
            Box(tower,"Test plate",new Vector3(0,.30f,0),new Vector3(3.43f,.15f,2.74f),cream);
            for (int i = -2; i <= 2; i++)
                Box(tower,"Bench routing",new Vector3(i*.56f,.376f,0),new Vector3(.018f,.012f,2.18f),sand);
            for (int i = -1; i <= 1; i++)
                Box(tower,"Bench routing",new Vector3(0,.376f,i*.65f),new Vector3(2.96f,.012f,.018f),sand);
            foreach (int side in new[] {-1,1})
                foreach (int end in new[] {-1,1})
                    Disc(tower,"Mounting peg",new Vector3(side*1.24f,.402f,end*.93f),
                        new Vector3(.31f,.1f,.31f),orange);
            for (int i = 0; i < 7; i++)
            {
                var stripe = Box(tower,"Warning stripe",new Vector3(-.54f+i*.18f,.11f,-1.469f),
                    new Vector3(.092f,.16f,.025f),yellow);
                stripe.localRotation = Quaternion.Euler(0,0,-24);
            }
        }

        public void Floor(Transform room, bool heavy)
        {
            Material wall = heavy ? orange : mint, trim = heavy ? brick : aqua;
            Box(room,"Foot rail",new Vector3(0,.07f,0),new Vector3(2.88f,.14f,2.2f),trim);
            Box(room,"Interior core",new Vector3(0,.79f,0),new Vector3(2.49f,1.31f,1.83f),wall);
            Box(room,"Ceiling band",new Vector3(0,1.45f,0),new Vector3(2.86f,.19f,2.19f),trim);
            Box(room,"Roof plate",new Vector3(0,1.55f,0),new Vector3(2.96f,.10f,2.27f),cream);
            foreach (int x in new[] {-1,1})
                foreach (int z in new[] {-1,1})
                    Box(room,"Corner post",new Vector3(x*1.28f,.78f,z*.96f),
                        new Vector3(heavy ? .29f : .19f, 1.4f, heavy ? .28f : .18f), cream);
            if (heavy)
            {
                Box(room,"Roller shutter frame",new Vector3(0,.74f,-.95f),new Vector3(1.83f,1.12f,.10f),brick);
                Box(room,"Roller shutter",new Vector3(0,.69f,-1.016f),new Vector3(1.61f,.95f,.065f),blue);
                for (int i = 0; i < 5; i++)
                    Box(room,"Shutter rib",new Vector3(0,.38f+i*.145f,-1.057f),new Vector3(1.52f,.038f,.028f),ink);
                Box(room,"Handle",new Vector3(0,.32f,-1.079f),new Vector3(.32f,.045f,.048f),cream);
            }
            else
            {
                Box(room,"Window surround",new Vector3(0,.86f,-.953f),new Vector3(2.13f,.93f,.13f),cream);
                Box(room,"Two windows",new Vector3(0,.87f,-1.027f),new Vector3(1.98f,.77f,.045f),glass);
                Box(room,"Window centre",new Vector3(0,.86f,-1.06f),new Vector3(.09f,.86f,.046f),cream);
                Box(room,"Windowsill",new Vector3(0,.382f,-1.02f),new Vector3(2.18f,.09f,.19f),aqua);
                for (int i = 0; i < 2; i++)
                    Box(room,"Glass reflection",new Vector3(-.76f+.99f*i,1.05f,-1.053f),
                        new Vector3(.27f,.045f,.016f),mint);
            }
            Prop(room,"BuildingKit","wall-window-wide-round-detailed",new Vector3(1.276f,.18f,0),
                0,1.16f,new Vector2(.12f,1.69f),heavy ? brick : cream);
            for (int i = -1; i <= 1; i++)
                foreach (int j in new[] {-1,1})
                    Disc(room,"Stacking stud",new Vector3(i*.9f,1.623f,j*.68f),new Vector3(.27f,.076f,.27f),trim);
        }

        public void Bracing(Transform brace)
        {
            foreach (int dir in new[] {-1,1})
            {
                Beam(brace,"Front cross member",new Vector3(dir*1.27f,.19f,-1.16f),
                    new Vector3(-dir*1.27f,1.37f,-1.16f),.132f,yellow);
                Beam(brace,"Side cross member",new Vector3(1.46f,.19f,dir*.95f),
                    new Vector3(1.46f,1.37f,-dir*.95f),.12f,yellow);
                foreach (float y in new[] {.2f,1.35f})
                {
                    var bolt = Disc(brace,"Anchor washer",new Vector3(dir*1.26f,y,-1.24f),
                        new Vector3(.18f,.06f,.18f),ink);
                    bolt.localRotation = Quaternion.Euler(90,0,0);
                }
            }
        }

        public void Crane(Transform yard)
        {
            var crane = Group(yard,"Tower crane",new Vector3(-2.72f,-.04f,.19f));
            Box(crane,"Footing",new Vector3(0,.14f,0),new Vector3(.94f,.28f,.96f),cream);
            Box(crane,"Pedestal",new Vector3(0,.36f,0),new Vector3(.68f,.2f,.7f),ink);
            foreach (int x in new[] {-1,1})
                foreach (int z in new[] {-1,1})
                    Box(crane,"Mast",new Vector3(x*.18f,1.7f,z*.18f),new Vector3(.09f,2.68f,.09f),yellow);
            for (int j=0;j<5;j++)
            {
                float y=.44f+j*.5f;
                Beam(crane,"Mast lattice",new Vector3(-.18f,y,-.18f),new Vector3(.18f,y+.48f,-.18f),.064f,orange);
                Beam(crane,"Mast lattice",new Vector3(.18f,y,-.18f),new Vector3(.18f,y+.48f,.18f),.064f,orange);
                Box(crane,"Mast collar",new Vector3(0,y,0),new Vector3(.48f,.064f,.48f),yellow);
            }
            var head = Group(crane,"Rotating jib",new Vector3(0,3,0));
            head.localRotation = Quaternion.Euler(0,-16,0);
            Box(head,"Cab",new Vector3(-.26f,.06f,0),new Vector3(.62f,.53f,.55f),yellow);
            Box(head,"Cab glass",new Vector3(-.26f,.11f,-.276f),new Vector3(.41f,.28f,.035f),glass);
            Box(head,"Counterweight",new Vector3(-.85f,.11f,0),new Vector3(.37f,.43f,.58f),ink);
            Box(head,"Boom",new Vector3(.43f,.35f,0),new Vector3(2.7f,.18f,.33f),yellow);
            Box(head,"Boom crown",new Vector3(0,.65f,0),new Vector3(.12f,.52f,.12f),orange);
            Beam(head,"Suspension stay",new Vector3(0,.89f,0), new Vector3(1.68f,.42f,0),.054f,cream);
            Beam(head,"Suspension stay",new Vector3(0,.89f,0), new Vector3(-.83f,.4f,0),.054f,cream);
            Box(head,"Trolley",new Vector3(1.40f,.23f,0),new Vector3(.28f,.2f,.31f),orange);
            Beam(head,"Lift cable",new Vector3(1.4f,.21f,0),new Vector3(1.4f,-.53f,0),.033f,ink);
            Box(head,"Hook block",new Vector3(1.4f,-.55f,0),new Vector3(.18f,.15f,.15f),yellow);
            Beam(head,"Hook",new Vector3(1.4f,-.57f,0),new Vector3(1.4f,-.76f,0),.055f,ink);
            Beam(head,"Hook toe",new Vector3(1.4f,-.76f,0),new Vector3(1.53f,-.7f,0),.055f,ink);
        }

        public void Surroundings(Transform yard)
        {
            Box(yard,"Studio floor",new Vector3(0,-.81f,0),new Vector3(100,.26f,100),ground);
            Prop(yard,"CarKit","tractor-shovel",new Vector3(2.61f,-.039f,-.24f),-58,.96f);
            Prop(yard,"BuildingKit","stairs-closed-short",new Vector3(.91f,-.04f,-1.74f),0,.43f,
                new Vector2(.79f,.69f),sand);
            Prop(yard,"CarKit","cone",new Vector3(2.08f,-.033f,-1.37f),11,.42f);
            Prop(yard,"CarKit","cone",new Vector3(2.44f,-.033f,-1.6f),-2,.42f);
            Worker(yard);
            var lumber = Group(yard,"Stacked timbers",new Vector3(-2.44f,-.036f,-1.22f));
            lumber.localRotation = Quaternion.Euler(0,8,0);
            for (int j=0;j<3;j++)
                for (int i=0;i<2;i++)
                    Box(lumber,"Cut timber",new Vector3(i*.27f,j*.14f+.07f,0),new Vector3(.24f,.13f,1.05f),sand);

            var street = Group(yard,"Neighbourhood",new Vector3(0,-.67f,0));
            Box(street,"Back lane",new Vector3(0,.023f,6.5f),new Vector3(32,.05f,1.5f),blue);
            for (int i=-7;i<=7;i++)
                Box(street,"Road marking",new Vector3(i*2,.058f,6.5f),new Vector3(.72f,.018f,.056f),cream);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*5.6f;
                Box(street,"Park verge",new Vector3(x,.11f,4.4f),new Vector3(4.4f,.2f,2.45f),green);
                Prop(street,"Suburban",side<0?"building-type-p":"building-type-c",
                    new Vector3(x+.13f,.20f,4.17f),side<0?169:153,1.52f);
                Prop(street,"Suburban","tree-large",new Vector3(x-1.53f,.19f,4.66f),15,1.75f);
                Prop(street,"Suburban","tree-small",new Vector3(x+1.51f,.19f,4.08f),7,1.02f);
            }
            Prop(street,"Suburban","tree-small",new Vector3(-3.33f,0,-2.10f),7,.85f);
            Prop(street,"Suburban","tree-large",new Vector3(4.14f,0,1.97f),24,1.22f);
            DistantPark(street);
        }

        private void DistantPark(Transform street)
        {
            var park = Group(street,"Yolun karşısındaki park");
            var hillside = Finish("Sage ridge", "#80AF9F");
            var blueHill = Finish("Distant ridge", "#6D9DA4");
            var mesh = WorkshopHillMesh();
            void Hill(float across, float depth, float width, float height, float yaw, Material color)
            {
                var center = new Vector3(across * .832f - depth * .555f, 0, across * .555f + depth * .832f);
                var t = Group(park,"Tepe",center);
                t.localScale = new Vector3(width,height,width * .48f);
                t.localRotation = Quaternion.Euler(0,yaw,0);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = t.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = color;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
            }
            Hill(-5.4f,14.5f,8.8f,1.95f,-25,blueHill);
            Hill(2.8f,14.0f,9.3f,1.73f,-43,blueHill);
            Hill(8.6f,14.2f,7.1f,2.15f,-16,blueHill);
            Hill(-4.3f,12.7f,6.1f,1.23f,-39,hillside);
            Hill(.25f,12.7f,5.6f,.88f,-17,hillside);
            Hill(4.9f,12.2f,5.8f,1.29f,-23,hillside);

            Box(park,"Park lawn",new Vector3(-5.2f,.055f,9.05f),new Vector3(18,.11f,3.1f),green);
            Prop(park,"Suburban","building-type-c",new Vector3(-8.7f,.11f,8.5f),12,1.12f);
            Prop(park,"Suburban","building-type-p",new Vector3(-5.6f,.11f,8.66f),-8,1.06f);
            Prop(park,"Suburban","building-type-c",new Vector3(-1.86f,.11f,8.7f),-3,1.17f);
            Prop(park,"Suburban","tree-small",new Vector3(-10.45f,.11f,8.5f),18,.89f);
            Prop(park,"Suburban","tree-large",new Vector3(-6.97f,.11f,8.85f),5,1.21f);
            Prop(park,"Suburban","tree-small",new Vector3(-3.8f,.11f,8.2f),24,1.06f);
            Prop(park,"Suburban","tree-large",new Vector3(.25f,.11f,8.75f),42,1.3f);
        }

        private void Worker(Transform yard)
        {
            var person = Group(yard,"Usta ve bareti",new Vector3(-1.30f,-.035f,-1.95f));
            person.localRotation = Quaternion.Euler(0,-20,0);
            var skin = Finish("Apricot", "#C58A62");
            foreach (int side in new[] {-1,1})
            {
                Box(person,"Work boot",new Vector3(side*.105f,.065f,-.036f),new Vector3(.173f,.13f,.26f),ink);
                Box(person,"Trouser",new Vector3(side*.105f,.235f,0),new Vector3(.163f,.27f,.18f),blue);
            }
            Box(person,"Safety vest",new Vector3(0,.49f,0),new Vector3(.43f,.33f,.22f),orange);
            Box(person,"Reflector",new Vector3(0,.44f,-.113f),new Vector3(.396f,.042f,.014f),cream);
            Box(person,"Face",new Vector3(0,.795f,-.006f),new Vector3(.358f,.31f,.305f),skin);
            foreach (int side in new[] {-1,1})
                Box(person,"Eye",new Vector3(side*.079f,.797f,-.16f),new Vector3(.035f,.048f,.015f),ink);
            Beam(person,"Smile",new Vector3(-.047f,.738f,-.164f),new Vector3(.014f,.725f,-.164f),.017f,ink);
            Beam(person,"Smile",new Vector3(.014f,.725f,-.164f),new Vector3(.054f,.743f,-.164f),.017f,ink);
            Box(person,"Helmet visor",new Vector3(0,.924f,-.035f),new Vector3(.421f,.069f,.388f),yellow);
            Box(person,"Hard hat",new Vector3(0,.977f,0),new Vector3(.353f,.114f,.324f),yellow);
            Box(person,"Helmet ridge",new Vector3(0,1.036f,.008f),new Vector3(.075f,.036f,.27f),orange);
            Beam(person,"Sleeve",new Vector3(-.214f,.57f,0),new Vector3(-.305f,.43f,0),.15f,mint);
            Beam(person,"Hand",new Vector3(-.305f,.454f,0),new Vector3(-.32f,.34f,-.008f),.124f,skin);
            Beam(person,"Sleeve",new Vector3(.208f,.565f,0),new Vector3(.331f,.617f,-.024f),.144f,mint);
            Beam(person,"Waving hand",new Vector3(.34f,.60f,-.025f),new Vector3(.408f,.748f,-.04f),.125f,skin);
        }

        public ParticleSystem Burst(Transform parent, string name, Vector3 p, int count, bool dustCloud,
            bool celebration)
        {
            var t = Group(parent,name,p);
            t.localRotation = Quaternion.Euler(-90,0,0);
            var ps = t.gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false; main.playOnAwake = false; main.duration = .12f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(celebration ? .9f : .25f, celebration ? 1.6f : .64f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(celebration ? 2f : .6f, celebration ? 4.6f : 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(.055f, dustCloud ? .14f : .115f);
            main.startColor = new ParticleSystem.MinMaxGradient(dustCloud ? cream.color : yellow.color,
                dustCloud ? sand.color : (celebration ? aqua.color : orange.color));
            main.gravityModifier = celebration ? .37f : .17f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0,(short)count) });
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = celebration ? .9f : .6f; shape.angle = celebration ? 40 : 60;
            var size = ps.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0,1,1,0));
            var spin = ps.rotationOverLifetime; spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-5f,5f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = Finish("Paint flecks","#FFFFFF",null,true);
            renderer.renderMode = ParticleSystemRenderMode.Mesh; renderer.mesh = block;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }
    }

    // The scene's Animation components play this short clip whenever a piece is placed.
    private static AnimationClip SettleClip()
    {
        const string path = WorkshopArt + "/Settle.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip) return clip;
        clip = new AnimationClip { name = "Parçayı oturt", legacy = true, wrapMode = WrapMode.Once };
        var lift = new AnimationCurve(new Keyframe(0f, .62f, 0f, -2f),
            new Keyframe(.14f, 0f), new Keyframe(.19f, .045f), new Keyframe(.24f, 0f));
        clip.SetCurve("", typeof(Transform), "localPosition.y", lift);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static Transform AnimatedPart(Transform root, AnimationClip clip)
    {
        var detail = WorkshopModel.Group(root, "Takılan parça");
        var animation = detail.gameObject.AddComponent<Animation>();
        animation.AddClip(clip, clip.name);
        animation.clip = clip;
        animation.playAutomatically = true;
        animation.cullingType = AnimationCullingType.AlwaysAnimate;
        return detail;
    }

    public static WorkshopWorld BuildWorld()
    {
        var model = new WorkshopModel();
        var world = new WorkshopWorld();
        var yard = WorkshopModel.Group(null,"Blok Atölyesi");
        world.tower = WorkshopModel.Group(yard,"Sarsıntı tablası");
        model.BuildPad(yard,world.tower);
        model.Crane(yard);
        model.Surroundings(yard);
        var settle = SettleClip();
        for (int i=0;i<3;i++)
        {
            var origin = new Vector3(0,.38f+i*1.6f,0);
            var floor = WorkshopModel.Group(world.tower,"Hafif oda " + (i+1),origin);
            var heavy = WorkshopModel.Group(world.tower,"Atölye katı " + (i+1),origin);
            var brace = WorkshopModel.Group(world.tower,"Çapraz destek " + (i+1),origin);
            model.Floor(AnimatedPart(floor,settle),false);
            model.Floor(AnimatedPart(heavy,settle),true);
            model.Bracing(AnimatedPart(brace,settle));
            world.floors[i] = floor.gameObject; world.heavyFloors[i] = heavy.gameObject;
            world.braces[i] = brace.gameObject;
            floor.gameObject.SetActive(false); heavy.gameObject.SetActive(false); brace.gameObject.SetActive(false);
        }
        world.placement = model.Burst(yard,"Yerleştirme talaşı",new Vector3(0,.48f,0),23,false,false);
        world.success = model.Burst(yard,"Renkli konfeti",new Vector3(0,2.7f,0),75,false,true);
        world.dust = model.Burst(yard,"Tabla tozu",new Vector3(0,.38f,0),22,true,false);

        var cameraRoot = WorkshopModel.Group(yard,"Atölye kamerası");
        var focus = new Vector3(0,2.32f,0);
        cameraRoot.position = focus + new Vector3(8,6.7f,-12);
        cameraRoot.LookAt(focus);
        world.camera = cameraRoot.gameObject.AddComponent<Camera>();
        world.camera.orthographic = true; world.camera.orthographicSize = 6.15f;
        world.camera.clearFlags = CameraClearFlags.SolidColor;
        world.camera.backgroundColor = model.ground.color;
        world.camera.nearClipPlane = .1f; world.camera.farClipPlane = 90;
        cameraRoot.tag = "MainCamera";
        cameraRoot.gameObject.AddComponent<AudioListener>();
        var lightRoot = WorkshopModel.Group(yard,"Sabah güneşi");
        lightRoot.rotation = Quaternion.Euler(51,-33,0);
        var key = lightRoot.gameObject.AddComponent<Light>();
        key.type = LightType.Directional; key.color = new Color(1f,.95f,.85f); key.intensity = 1.13f;
        key.shadows = LightShadows.Soft; key.shadowStrength = .52f;
        RenderSettings.sun = key;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.88f,.93f,.99f);
        RenderSettings.ambientEquatorColor = new Color(.80f,.86f,.88f);
        RenderSettings.ambientGroundColor = new Color(.64f,.7f,.69f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color32(200,232,221,255);
        RenderSettings.fogStartDistance = 19f;
        RenderSettings.fogEndDistance = 34f;
        return world;
    }
}
