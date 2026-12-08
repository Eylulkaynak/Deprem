using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;

namespace YanYana.Editor
{
    // The FBX, collider and existing native scene graphs own the shipped bag.
    public static class YanYanaPlayBag
    {
        internal const float CarryHeight = .485f, CarryDepth = .250f, TurnDepth = .125f;
        internal const float TableLift = .268f, TurnArc = .024f;
        internal static readonly Vector3 BodyCenter = Vector3.up * .05f;
        internal static readonly Vector3 BodyHalfExtents = new Vector3(.275f, .110f, .122f);
        internal static readonly Vector3 ShelfApproach = new Vector3(-2.13f,0,-2.9f);
        internal static readonly Vector3 ShelfBag = new Vector3(-2.33f,.64f,-2.9f);
        internal static readonly Vector3 PickupTarget = ShelfBag + Vector3.right*.16f;
        internal static Vector3 GuideEnd => PickupTarget + Quaternion.Euler(0,270,0)*YanYanaIntroHandSeams.GripLocal(true,0);
        const string Art = "Assets/YanYana/Art/";
        const string Model = Art + "Models/IntroToyKit.fbx";
        const string Canvas = "YY_PlayBagCanvas";

        static readonly Dictionary<string,string> Captions = new()
        {
            { "Oyun kutusunu al", "Sehpadaki çantayı al" },
            { "Sehpadaki oyuncak çantasını al", "Sehpadaki çantayı al" },
            { "Efe: Oyun kutum kapının yanındaki sehpada. Masaya götürelim mi?", "Efe: Masaya birlikte götürelim." },
            { "Kutuyu oyun masasına götür", "Çantayı masaya götür" },
            { "Çantayı oyun masasına götür", "Çantayı masaya götür" },
            { "Efe: Yere dokunup bir yol seç. Kutu sığmazsa yana sürükleyip çevir.", "Efe: Minderlerin arası dar. Kenardan mı dolanalım?" },
            { "Ada: Kutuyu tutacaklarından kendime doğru çekeyim.", "Ada: Tamam, iki tutacağından kaldırırım." },
            { "Ada: Kutuyu yan çevirsem geçer. Olmazsa minderlerin kenarından dolaşırım.", "Ada: Kutuyu yan çevireyim. Olmazsa kenardan dolaşırım." },
            { "Ada: Kutu buradan geçmiyor. Bir de yan çevireyim. Olmazsa kenardan giderim.", "Ada: Kutuyu yan çevireyim. Olmazsa kenardan dolaşırım." },
            { "Oyun kutusunu kavra", "Çantanın saplarını tut" },
            { "Kutuyu masadaki yere hizala", "Çantayı masaya bırak" },
            { "Efe: Ağaç işaretini gördüm! Kutuyu oraya koyalım.", "Efe: İşte ağaç işareti!" },
            { "Ada kutuyu masaya yerleştiriyor", "Ada çantayı masaya bırakıyor" },
            { "Ada: Kutuyu biraz kendime çekeyim. Tutacaklara yetişirim.", "Ada: Tamam, iki tutacağından kaldırırım." },
            { "Efe: Kutu böyle sığmıyor. Bir de yan çevirelim.", "Efe: Bir de yan çevirelim." },
            { "Kutuyu Ada’nın ellerine doğru sürükle", "Sapları Ada’ya doğru sürükle" },
            { "Sapları Ada’ya doğru çek", "Sapları Ada’ya doğru sürükle" },
        };

        internal static void FitInteraction(BoxCollider hit, Transform stand, Transform course)
        {
            hit.center = new Vector3(0, .102f, 0);
            hit.size = new Vector3(.57f, .342f, .257f);
            // The front lip overhangs the legs. Ada can reach the far strap with both feet on navigable floor.
            var top=stand.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="LowToyShelfTop");
            var direction=top.transform.InverseTransformDirection(Vector3.right);
            int axis=Mathf.Abs(direction.x)>.99f?0:Mathf.Abs(direction.y)>.99f?1:2;
            var scale=top.transform.localScale;
            scale[axis]*=.45f/top.bounds.size.x;
            top.transform.localScale=scale;
            top.transform.position+=Vector3.right*(-2.425f-top.bounds.center.x);
            PrefabUtility.RecordPrefabInstancePropertyModifications(top.transform);
            var baseY = hit.GetComponentsInChildren<MeshRenderer>().Min(r => r.bounds.min.y);
            var shelfY = stand.GetComponentsInChildren<MeshRenderer>().Max(r => r.bounds.max.y);
            stand.position += Vector3.up * (baseY-shelfY);
            foreach (var post in course.GetComponentsInChildren<NavMeshObstacle>(true).Where(p => p.name.StartsWith("Yumuşak geçit minderi ")))
            {
                var location = post.transform.position;
                location.z = location.z < -2.72f ? -3.18f : -2.26f;
                post.transform.position = location;
                // Recast already expands blockers by the agent radius. Keep a walkable centre line
                // between the soft inner edges; the full-size cushion colliders stop the actual bag.
                var size=post.size; size.x=.38f; post.size=size;
                var outward=Vector3.forward*(location.z < -2.72f ? -.04f : .04f);
                post.center=Vector3.up*.34f+post.transform.InverseTransformVector(outward);
            }
        }

        static Material BindCanvas()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "Textures/PlayBagCanvas.png");
            if (!texture) throw new InvalidOperationException("Missing painted play bag canvas.");
            var path = Art + "Materials/" + Canvas + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", .19f);
            material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            var importer = (ModelImporter)AssetImporter.GetAtPath(Model);
            var key = new AssetImporter.SourceAssetIdentifier(typeof(Material), Canvas);
            if (!importer.GetExternalObjectMap().TryGetValue(key, out var assigned) || assigned != material)
            {
                importer.AddRemap(key, material);
                importer.SaveAndReimport();
            }
            return material;
        }

        [MenuItem("Tools/Yan Yana/Art/Fit Efe's Play Bag")]
        public static void ApplyBatch()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Edit mode required.");
            var material = BindCanvas();
            var scene = EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);
            var nodes = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToLookup(t => t.name);
            var kit = nodes["Efe’nin taşınabilir oyun kutusu"].Single();
            kit.position=ShelfBag;
            nodes["Kutuyu kavrama noktası"].Single().position=GuideEnd;
            var renderers = kit.GetComponentsInChildren<MeshRenderer>(true);
            if (renderers.Length != 5 || renderers.Any(r => !r.GetComponent<MeshFilter>().sharedMesh))
                throw new InvalidOperationException("The game must use the sewn bag, handles, gussets, pocket and zipper.");
            foreach (var part in renderers.Where(r => r.sharedMaterial != material))
            {
                part.sharedMaterial = material;
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            }
            FitInteraction(kit.GetComponent<BoxCollider>(), nodes["Oyun kutusunun alçak sehpası"].Single(), nodes["Efe’nin minder geçidi"].Single());
            var owner = scene.GetRootGameObjects().Single(r => r.name.StartsWith("01 Akış"));
            var story = owner.GetComponents<ScriptMachine>().Single(m => m.graph.title == "Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");
            FitGraph(story);
            GuideHandle(owner,kit);
            var pointer = kit.GetComponents<ScriptMachine>().Single(m => m.graph.title.StartsWith("Kutuyu kavra,"));
            FitGraph(pointer);
            BindGrabOrigin(new YanYanaGraphAuthor(pointer), kit.gameObject, nodes.SelectMany(group => group).Select(t => t.GetComponent<Camera>()).Single(c => c && c.CompareTag("MainCamera")));
            foreach (var machine in owner.GetComponents<ScriptMachine>().Concat(kit.GetComponents<ScriptMachine>()))
                UpdateCaptions(machine);
            BindVoices(owner);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the fitted play bag.");
            AssetDatabase.SaveAssets();
            Debug.Log("Fitted play bag, two handle grips, shelf contact, cushion clearance and voiced instructions.");
        }

        static void GuideHandle(GameObject owner,Transform bag)
        {
            var machine=owner.GetComponents<ScriptMachine>().Single(m=>m.graph.title.StartsWith("İlerleme yoksa nesneyi göster"));
            var g=new YanYanaGraphAuthor(machine);
            var work=g.Graph.units.OfType<SwitchOnString>().Single(s=>s.options.Contains("intro"));
            var setter=work.branches.Single(b=>b.Key=="intro").Value.connection.destination.unit;
            var inputs=new HashSet<IUnit>();
            void Visit(IUnit unit)
            {
                if(!inputs.Add(unit)) return;
                foreach(var port in unit.valueInputs.Where(p=>p.hasValidConnection)) Visit(port.connection.source.unit);
            }
            Visit(setter);
            var position=inputs.OfType<InvokeMember>().Single(u=>u.member.name=="WorldToScreenPoint").inputParameters[0];
            if(position.hasValidConnection && position.connection.source.unit is InvokeMember prior && prior.member.name=="TransformPoint") return;
            if(position.hasValidConnection) g.Graph.valueConnections.Remove(position.connection);
            g.Bind(position,g.Call(typeof(Transform),"TransformPoint",bag,new[]{typeof(Vector3)},YanYanaIntroHandSeams.GripLocal(true,0)).result);
            g.Dirty();
        }

        internal static void BindGrabOrigin(YanYanaGraphAuthor g, GameObject kit, Camera camera)
        {
            const string offset = "PlayBagGrabOffset";
            if (Variables.Object(kit).IsDefined(offset)) return;
            var start = g.Graph.units.OfType<SetVariable>().Single(v => Equals(v.defaultValues[v.name.key], "IntroDragStart"));
            var down = g.Graph.units.OfType<OnPointerDown>().Single();
            var next = start.assigned.connection.destination;
            g.Graph.controlConnections.Remove(start.assigned.connection);
            var screen = g.Get(typeof(PointerEventData), "position", down.data);
            var press = YanYanaAdventureBuilder.WorkplanePoint(g,camera,screen,.64f);
            var difference = g.Binary<Vector3Subtract>(g.Get(typeof(Transform),"position",kit.transform),press);
            g.Initial(offset,Vector3.zero);
            g.Link(g.SetVar(start.assigned,offset,difference),next);
            var move = g.Graph.units.OfType<SetMember>().Single(s => s.member.name=="position" &&
                s.input.hasValidConnection && s.input.connection.source.unit is InvokeMember call && call.member.name=="GetPoint");
            var point = move.input.connection.source;
            g.Graph.valueConnections.Remove(move.input.connection);
            g.Bind(move.input,g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},point,g.Var(offset)).result);
            g.Dirty();
        }

        static void FitGraph(ScriptMachine machine)
        {
            var g = new YanYanaGraphAuthor(machine);
            foreach (var unit in g.Graph.units.ToArray())
            {
                if (unit is Literal literal && literal.value is Vector3 cue && (cue==new Vector3(-2.5f,.64f,-2.9f) || cue==new Vector3(-2.4f,.891f,-2.9f)))
                    literal.value=ShelfBag+Vector3.up*.251f;
                foreach (var key in unit.defaultValues.Keys.ToArray())
                {
                    var value = unit.defaultValues[key];
                    if (value is Vector3 step && step == new Vector3(-2.225f,0,-2.9f))
                        unit.defaultValues[key] = ShelfApproach;
                    else if (value is Vector3 source && (source==new Vector3(-2.5f,.64f,-2.9f) || source==new Vector3(-2.4f,.64f,-2.9f)))
                        unit.defaultValues[key]=ShelfBag;
                    else if (value is Vector3 goal && (goal==new Vector3(-2.34f,.64f,-2.9f) || goal==new Vector3(-2.24f,.64f,-2.9f)))
                        unit.defaultValues[key]=PickupTarget;
                    else if (value is Vector3 v && Mathf.Approximately(Mathf.Abs(v.x),.14f) && v.y == .04f && v.z == -.2f)
                        unit.defaultValues[key] = YanYanaIntroHandSeams.GripLocal(v.x > 0,0);
                    else if (value is Vector3 end && end.x == .458f && end.y == .04f && Mathf.Approximately(Mathf.Abs(end.z),.08f))
                        unit.defaultValues[key] = YanYanaIntroHandSeams.GripLocal(end.z > 0,1);
                    else if (value is Vector3 previousGrip && previousGrip==new Vector3(.063f,.251f,-.037f))
                        unit.defaultValues[key]=YanYanaIntroHandSeams.GripLocal(false,1);
                    else if (unit is ScalarSubtract && key == "minuend" && value is float basis)
                    {
                        if (basis == .65f) unit.defaultValues[key] = CarryHeight;
                        if (basis == .38f) unit.defaultValues[key] = CarryDepth;
                    }
                    else if (unit is ScalarMultiply && key == "b" && value is float scale)
                    {
                        if (scale == .12f || scale == .290f) unit.defaultValues[key] = TableLift;
                        if (scale == .26f || scale == .16f) unit.defaultValues[key] = TurnDepth;
                        if (scale == -.08f) unit.defaultValues[key] = TurnArc;
                    }
                }
                if (unit is InvokeMember probe && probe.member.name == "CheckBox" &&
                    Equals(probe.defaultValues[probe.inputParameters[1].key],new Vector3(.36f,.067f,.10f)))
                {
                    var input = probe.inputParameters[0];
                    var center = input.connection.source;
                    g.Graph.valueConnections.Remove(input.connection);
                    g.Bind(input,g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},center,BodyCenter).result);
                    g.Bind(probe.inputParameters[1],BodyHalfExtents);
                }
            }
            g.Dirty();
        }

        static void UpdateCaptions(ScriptMachine machine)
        {
            bool edited = false;
            foreach (var unit in machine.graph.units)
            {
                if (unit is Literal literal && literal.value is string line && Captions.TryGetValue(line,out var replacement))
                { literal.value=replacement; edited=true; }
                foreach (string key in unit.defaultValues.Keys.ToArray())
                    if (unit.defaultValues[key] is string s && Captions.TryGetValue(s,out var caption))
                    { unit.defaultValues[key]=caption; edited=true; }
            }
            if (edited) EditorUtility.SetDirty(machine);
        }

        static void BindVoices(GameObject owner)
        {
            const string original = "Efe: Oyun kutum kapının yanındaki sehpada. Masaya götürelim mi?";
            var machine = owner.GetComponents<ScriptMachine>().Single(m => m.graph.units.OfType<SwitchOnString>().Any(s => s.options.Contains(original)));
            var pick = machine.graph.units.OfType<SwitchOnString>().Single(s => s.options.Contains(original));
            var voiceSetter = (SetMember)pick.branches.Single(b => b.Key==original).Value.connection.destination.unit;
            var voice = (AudioSource)voiceSetter.defaultValues[voiceSetter.target.key];
            var list = JsonUtility.FromJson<YYPhysicalVoiceList>("{\"lines\":"+File.ReadAllText("ArtDirection/YanYana/Audio/Physical/manifest.json")+"}");
            var additions = list.lines.Where(l => l.ready && Captions.ContainsValue(l.line) && !pick.options.Contains(l.line)).ToArray();
            if (additions.Length == 0) return;
            pick.options.AddRange(additions.Select(l => l.line));
            pick.Define();
            var g = new YanYanaGraphAuthor(machine);
            foreach (var line in additions)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/YanYana/Audio/Physical/"+line.key+".wav");
                if (!clip) throw new InvalidOperationException("Missing play bag line "+line.line);
                var play = g.Set(pick.branches.Single(b => b.Key==line.line).Value,typeof(AudioSource),"clip",voice,clip);
                g.Do(play,typeof(AudioSource),"Play",voice,Type.EmptyTypes);
            }
            g.Dirty();
        }
    }
}
