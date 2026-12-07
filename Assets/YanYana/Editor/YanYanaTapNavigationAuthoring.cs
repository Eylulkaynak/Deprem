// Editor authoring only. Movement uses the scene graph and existing StoryPlayerMovement.
using System;
using System.Linq;
using Deprem.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static class YanYanaTapNavigationAuthoring
    {
        public const string GreetingGraph = "Dokunarak gezinme · açılışta Efe’ye yaklaş";
        internal const string PreparationHint = "Efe’ye, haritalı Emre’ye veya bir eşyaya dokun";
        const string MarkerName = "Zemine dokunma işareti";
        const string MarkerEvent = "ShowWalkDestination";

        internal static (ControlOutput trigger, ValueOutput data) FloorPress(YanYanaGraphAuthor graph)
        {
            var press = graph.Add(new OnPointerDown());
            graph.Bind(press.target, graph.Owner);
            var button = graph.Get(typeof(PointerEventData), nameof(PointerEventData.button), press.data);
            var primary = graph.Branch(press.trigger, graph.Binary<Equal>(button, PointerEventData.InputButton.Left));
            return (primary.ifTrue, press.data);
        }

        [MenuItem("Tools/Yan Yana/Navigation/Apply Immediate Floor Input")]
        public static void ApplyImmediateFloorInput()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Open YanYana_Adventure in Edit mode first.");
            var floors = FloorGraphs(scene);
            if (floors.Length == 0) throw new InvalidOperationException("No authored floor navigation graphs.");
            int changed = 0;
            foreach (var floor in floors)
            {
                var graph = new YanYanaGraphAuthor(floor);
                var click = graph.Graph.units.OfType<OnPointerClick>().SingleOrDefault();
                if (click == null) continue;
                var next = graph.Graph.controlConnections.Single(c => c.source == click.trigger).destination;
                var inputs = graph.Graph.valueConnections.Where(c => c.source == click.data).Select(c => c.destination).ToArray();
                Undo.RegisterCompleteObjectUndo(floor, "Walk when the floor is pressed");
                graph.Graph.units.Remove(click);
                var press = FloorPress(graph);
                graph.Link(press.trigger, next);
                foreach (var input in inputs) graph.Bind(input, press.data);
                graph.Dirty();
                changed++;
            }
            if (changed > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Floor input could not be saved.");
            }
            Debug.Log($"Verified {floors.Length} floor inputs, converted {changed} to pointer down.");
        }

        static ScriptMachine[] FloorGraphs(Scene scene) =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ScriptMachine>(true))
                .Where(machine => machine.graph?.title is "Serbest ve kesintisiz yürüme" or
                    "Oyun kutusunu taşırken zemine dokunarak yürü" or "Zemine dokunarak yürüme").ToArray();

        [MenuItem("Tools/Yan Yana/Navigation/Apply Floor Destination Marker")]
        public static void ApplyFloorDestinationMarker()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Open YanYana_Adventure in Edit mode first.");
            if (!BindDestinationMarker(scene)) return;
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Floor marker could not be saved.");
        }

        internal static bool BindDestinationMarker(Scene scene)
        {
            var floors = FloorGraphs(scene);
            if (floors.Length == 0) throw new InvalidOperationException("No authored floor navigation graphs.");
            var flow = scene.GetRootGameObjects().Single(go => go.name.StartsWith("01 Akış", StringComparison.Ordinal));
            var marker = flow.transform.Find(MarkerName);
            if (!marker) marker = CreateFloorMarker(flow.transform);
            int changed = 0;
            foreach (var floor in floors)
            {
                var graph = new YanYanaGraphAuthor(floor);
                if (graph.Graph.units.OfType<TriggerCustomEvent>().Any(e =>
                    Equals(YanYanaActivityPresentation.Constant(e.name), MarkerEvent))) continue;
                var move = graph.Graph.units.OfType<InvokeMember>().Single(u => u.member.name == nameof(StoryPlayerMovement.TrySetDestination));
                Undo.RegisterCompleteObjectUndo(floor, "Show accepted walking destination");
                var accepted = graph.Branch(move.exit, move.result);
                object mover = move.target.hasValidConnection ? move.target.connection.source : YanYanaActivityPresentation.Constant(move.target);
                // The existing mover stores the exact sampled target only after SetPath succeeds.
                var destination = graph.Get(typeof(StoryPlayerMovement), "activeDestination", mover);
                graph.Send(accepted.ifTrue, marker.gameObject, MarkerEvent, destination);
                graph.Dirty();
                changed++;
            }
            return changed > 0;
        }

        static Transform CreateFloorMarker(Transform parent)
        {
            var owner = new GameObject(MarkerName);
            owner.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(owner, "Add walking destination marker");
            var pulse = owner.AddComponent<ParticleSystem>();
            pulse.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = pulse.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startLifetime = main.duration = .56f;
            main.startSpeed = 0f;
            main.startSize = .76f;
            main.maxParticles = 1;
            main.useUnscaledTime = true;
            var shape = pulse.shape; shape.enabled = false;
            var emission = pulse.emission; emission.enabled = false;
            var size = pulse.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .58f, 1f, 1f));
            var fade = pulse.colorOverLifetime;
            fade.enabled = true;
            var color = new Gradient();
            color.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.95f, .42f), new GradientAlphaKey(0f, 1f) });
            fade.color = color;
            var renderer = pulse.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sharedMaterial = FloorMarkerMaterial();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var graph = new YanYanaGraphAuthor(owner, "Kabul edilen yürüme hedefini kısa süre göster");
            var show = graph.Event(MarkerEvent, arguments: 1);
            var at = graph.Call(typeof(Vector3), "op_Addition", null, new[] { typeof(Vector3), typeof(Vector3) },
                show.argumentPorts[0], Vector3.up * .055f).result;
            var path = graph.Do(show.trigger, typeof(ParticleSystem), nameof(ParticleSystem.Stop), pulse,
                new[] { typeof(bool), typeof(ParticleSystemStopBehavior) }, false, ParticleSystemStopBehavior.StopEmittingAndClear);
            path = graph.Set(path, typeof(Transform), nameof(Transform.position), owner.transform, at);
            path = graph.Do(path, typeof(ParticleSystem), nameof(ParticleSystem.Play), pulse, new[] { typeof(bool) }, false);
            graph.Do(path, typeof(ParticleSystem), nameof(ParticleSystem.Emit), pulse, new[] { typeof(int) }, 1);
            graph.Dirty();
            return owner.transform;
        }

        static Material FloorMarkerMaterial()
        {
            const string path = "Assets/YanYana/Art/Materials/WalkDestination.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            var source = AssetDatabase.LoadAssetAtPath<Material>("Assets/YanYana/Art/Materials/PhysicalWaterStream.mat");
            material = new Material(source) { name = "WalkDestination" };
            AssetDatabase.CreateAsset(material, path);
            const int width = 96;
            var image = new Texture2D(width, width, TextureFormat.RGBA32, true)
                { name = "Walking rings", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            Color teal = new Color32(18, 96, 103, 255);
            Color cream = new Color32(255, 253, 224, 255);
            for (int y = 0; y < width; y++)
            for (int x = 0; x < width; x++)
            {
                float radius = new Vector2(x + .5f - width / 2f, y + .5f - width / 2f).magnitude;
                float band = Mathf.Clamp01(5.5f - Mathf.Abs(radius - 39f));
                var ink = Color.Lerp(teal, cream, Mathf.Clamp01(3f - Mathf.Abs(radius - 39f)));
                ink.a = Mathf.Max(band, Mathf.Clamp01(5.5f - radius));
                image.SetPixel(x, y, ink);
            }
            image.Apply();
            AssetDatabase.AddObjectToAsset(image, material);
            material.SetTexture("_BaseMap", image);
            material.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssets();
            return material;
        }

        public static ScriptMachine AuthorIntroGreeting(GameObject flow, StoryPlayerMovement ada, GameObject efe)
        {
            var existing = efe.GetComponents<ScriptMachine>().SingleOrDefault(m => m.graph?.title == GreetingGraph);
            if (existing) return existing;

            var g = new YanYanaGraphAuthor(efe, GreetingGraph);
            var tap = g.Add(new OnPointerClick());
            g.Bind(tap.target, efe);
            ValueOutput Is(string key, object value) => g.Binary<Equal>(g.Var(key, flow), value);
            var available = g.Binary<And>(Is("Paused", false), Is("Busy", false));
            var opening = g.Binary<And>(Is("Phase", 0), Is("IntroDone", 0));
            var greeting = g.Binary<And>(Is("IntroStage", 0), Is("Workspace", ""));
            var allowed = g.Branch(tap.trigger, g.Binary<And>(available, g.Binary<And>(opening, greeting)));

            // The existing proximity graph advances the greeting. Keep this walk cancellable
            // by another floor tap; do not start a second coroutine or lock story input.
            var p = g.SetVar(allowed.ifTrue, "ApproachTarget", flow, flow);
            g.Do(p, typeof(StoryPlayerMovement), "TrySetDestination", ada,
                new[] { typeof(Vector3) }, g.Get(typeof(Transform), "position", efe.transform));
            g.Dirty();
            return g.Machine;
        }

        // Both the person and the actual workstation use the same approach, arrival and cancellation.
        static void BindStation(GameObject flow, GameObject person, ScriptMachine station, bool? flashlightReady = null)
        {
            var g = new YanYanaGraphAuthor(station);
            var tableTap = g.Graph.units.OfType<OnPointerClick>().Single(e => Equals(YanYanaActivityPresentation.Constant(e.target), g.Owner));
            if (g.Graph.units.OfType<OnPointerClick>().Any(e => Equals(YanYanaActivityPresentation.Constant(e.target), person))) return;
            var entry = g.Graph.controlConnections.Single(c => c.source == tableTap.trigger).destination;
            var tap = g.Add(new OnPointerClick());
            g.Bind(tap.target, person);
            var allowed = g.Branch(tap.trigger, g.Binary<Equal>(g.Var("Phase", flow), 0));
            var path = allowed.ifTrue;
            if (flashlightReady.HasValue)
            {
                var needed = g.Branch(path, g.Binary<Equal>(g.Var("FlashlightReady", flow), flashlightReady.Value ? 1 : 0));
                path = needed.ifTrue;
            }
            g.Link(path, entry);
            g.Dirty();
        }

        internal static void AuthorFamilyGuides(GameObject flow, Transform people)
        {
            var efe = people.Find("Efe").gameObject;
            var emre = people.Find("Emre").gameObject;
            var stations = flow.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ScriptMachine>(true)).ToArray();
            ScriptMachine Station(string key) => stations.Single(m => m.graph?.title == "Yaklaşınca " + key + " nesnesini incele");
            BindStation(flow, emre, Station("map"));
            BindStation(flow, efe, Station("flashlight"), false);
            BindStation(flow, efe, Station("bag"), true);
            var mapCamera = flow.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Unity.Cinemachine.CinemachineCamera>(true))
                .SingleOrDefault(c => c.name == "Aile haritasının yanında");
            if (mapCamera)
            {
                YanYanaMapPresentationAuthoring.FrameMapAisle(mapCamera);
                YanYanaMapPresentationAuthoring.FrameUnfinishedPlan(flow,mapCamera);
            }
            YanYanaMapPresentationAuthoring.ShowReturnAfterMap(flow);
            var bodies = flow.GetComponents<ScriptMachine>().Single(m => m.graph?.title == "Deprem etkileşimi · bedenler, kadraj ve sarsıntı");
            EnablePreparationGuidePicking(flow, bodies, efe);
            foreach (var machine in flow.GetComponents<ScriptMachine>())
            {
                bool changed = false;
                foreach (var unit in machine.graph.units)
                {
                    if (unit is Literal literal && Equals(literal.value, "Eşyaya dokun · Ada yanına yürüsün")) { literal.value = PreparationHint; changed = true; }
                    foreach (var key in unit.defaultValues.Keys.Where(k => Equals(unit.defaultValues[k], "Eşyaya dokun · Ada yanına yürüsün")).ToArray())
                    { unit.defaultValues[key] = PreparationHint; changed = true; }
                }
                if (changed) EditorUtility.SetDirty(machine);
            }
            YanYanaApartmentArt.Dress(flow);
        }

        internal static void EnablePreparationGuidePicking(GameObject flow, ScriptMachine machine, GameObject efe)
        {
            var g = new YanYanaGraphAuthor(machine);
            const string marker = "PreparationSiblingGuide";
            // The base quake graph already accepts Efe in the room. Only extend a scene
            // which has received the later preparation-specific collider restrictions.
            if (!g.Graph.variables.IsDefined("PreparationItemPicking") || g.Graph.variables.IsDefined(marker)) return;
            var hit = efe.GetComponent<CapsuleCollider>();
            var setter = g.Graph.units.OfType<SetMember>().Single(s => s.member.name == "enabled" && Equals(YanYanaActivityPresentation.Constant(s.target), hit));
            var prepared = g.Binary<And>(g.Binary<Equal>(g.Var("Phase", flow), 0), g.Binary<Equal>(g.Var("IntroDone", flow), 1));
            var room = g.Binary<And>(g.Binary<Equal>(g.Var("Workspace", flow), ""), g.Binary<Equal>(g.Var("BagCarryActive", flow), 0));
            var original = setter.input.connection.source;
            g.Replace(setter.input, g.Binary<Or>(original, g.Binary<And>(prepared, room)));
            g.Graph.variables.Set(marker, true);
            g.Dirty();
        }

        [MenuItem("Tools/Yan Yana/Navigation/Apply Family Preparation Guides")]
        public static void ApplyFamilyGuidesAndSave()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Open YanYana_Adventure in Edit mode first.");
            var roots = scene.GetRootGameObjects();
            AuthorFamilyGuides(roots.Single(r => r.name.StartsWith("01 Akış")), roots.Single(r => r.name.StartsWith("03 Karakterler")).transform);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Adventure scene save failed.");
        }

        [MenuItem("Tools/Yan Yana/Navigation/Apply Intro Tap And Save")]
        public static void ApplyAndSave()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Open YanYana_Adventure in Edit mode first.");

            var roots = scene.GetRootGameObjects();
            var flow = roots.Single(r => r.name.StartsWith("01 Akış", StringComparison.Ordinal));
            var characters = roots.Single(r => r.name.StartsWith("03 Karakterler", StringComparison.Ordinal));
            var ada = characters.GetComponentsInChildren<StoryPlayerMovement>(true).Single(m => m.name == "Ada");
            var efe = characters.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Efe").gameObject;
            if (!efe.GetComponent<Collider>()) throw new InvalidOperationException("Efe needs his existing pointer collider.");
            bool alreadyAuthored = efe.GetComponents<ScriptMachine>().Any(m => m.graph?.title == GreetingGraph);
            var machine = AuthorIntroGreeting(flow, ada, efe);
            if (!alreadyAuthored)
            {
                Undo.RegisterCreatedObjectUndo(machine, "Allow tapping Efe during the greeting");
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Adventure scene save failed.");
            }
            Debug.Log("Intro tap navigation authored: " + machine.graph.units.Count + " native graph units; existing mover retained.");
        }
    }
}
