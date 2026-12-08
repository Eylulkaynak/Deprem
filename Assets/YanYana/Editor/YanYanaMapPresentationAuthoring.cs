// Focused Editor migration. The scene uses native Cinemachine and Visual Scripting.
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static class YanYanaMapPresentationAuthoring
    {
        const string ShotName = "Aile haritasının yanında";
        internal static void FrameMapAisle(CinemachineCamera shot)
        {
            // Look back into the room when Ada leaves the map, with the carpet and aisle in reach.
            shot.transform.position = new Vector3(1f, 1.85f, 3.5f);
            shot.transform.LookAt(new Vector3(1.2f, .78f, .8f));
            var lens = shot.Lens;
            lens.ModeOverride = LensSettings.OverrideModes.Perspective;
            lens.FieldOfView = 66;
            shot.Lens = lens;
            shot.Priority = 19;
        }

        internal static void FrameUnfinishedPlan(GameObject flow, CinemachineCamera aisle)
        {
            const string title = "Masaya yaklaşınca henüz tamamlanmamış planı göster";
            if (flow.GetComponents<ScriptMachine>().Any(m => m.graph?.title == title)) return;
            var view = new GameObject("Aile haritasına yaklaş").AddComponent<CinemachineCamera>();
            view.transform.SetParent(aisle.transform.parent,true);
            view.transform.position = new Vector3(.12f,2.45f,-.78f);
            view.transform.LookAt(new Vector3(2.26f,.93f,1.56f));
            view.Lens = aisle.Lens;
            view.Priority = 20;
            view.gameObject.SetActive(false);
            var g = new YanYanaGraphAuthor(flow,title);
            var unopened = g.Binary<Equal>(g.Var("FamilyPlan",flow),0);
            var byTable = g.Get(typeof(GameObject),"activeInHierarchy",aisle.gameObject);
            g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,view.gameObject,g.Binary<And>(byTable,unopened));
            g.Dirty();
        }

        internal static void ShowReturnAfterMap(GameObject flow)
        {
            var station = flow.scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ScriptMachine>(true))
                .Single(m => m.graph?.title == "Yüksek binalardan uzak bir buluşma yolu çiz");
            var token = new YanYanaGraphAuthor(station);
            const string parked = "MeetingPointReached";
            if (!token.Graph.variables.IsDefined(parked))
            {
                var drag = token.Graph.units.OfType<OnDrag>().Single();
                var link = drag.trigger.connection;
                var next = link.destination;
                token.Graph.controlConnections.Remove(link);
                var finished = token.Binary<And>(token.Binary<Equal>(token.Var("FamilyPlan", flow), 1), token.Binary<Equal>(token.Var("MapCell", flow), 11));
                token.Link(token.Branch(drag.trigger, finished).ifFalse, next);
                token.Graph.variables.Set(parked, true);
                token.Dirty();
            }
            var room = flow.GetComponents<ScriptMachine>().SingleOrDefault(m => m.graph?.title == "Ev hazırlığı · açık kadraj ve dokunma alanı");
            if (!room) return;
            var g = new YanYanaGraphAuthor(room);
            foreach (var label in g.Graph.units.OfType<SetMember>().Where(s => s.member.name == "text").ToArray())
            {
                var prompt = YanYanaActivityPresentation.Constant(label.input) as string;
                if (prompt != "Komşu ayak izine sürükle" && prompt != "Aile taşını açık yoldan sürükle") continue;
                g.Replace(label.input, g.Choose(g.Binary<Equal>(g.Var("FamilyPlan", flow), 1), "Geri ile odaya dön", prompt));
                g.Dirty();
            }
        }
        static Transform Find(string name) => UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(t => t.name == name);
        static void Rewrite(ScriptMachine machine, Func<object, object> replace)
        {
            Undo.RecordObject(machine, "Clarify family map feedback");
            foreach (var unit in machine.graph.units)
            {
                if (unit is Literal literal) literal.value = replace(literal.value);
                foreach (var key in unit.defaultValues.Keys.ToArray()) unit.defaultValues[key] = replace(unit.defaultValues[key]);
            }
            EditorUtility.SetDirty(machine);
        }

        [MenuItem("Tools/Yan Yana/Art/Clarify Family Map Presentation")]
        public static void Author()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Author the saved scene outside Play Mode.");
            var flow = SceneManager.GetActiveScene().GetRootGameObjects().Single(o => o.name.StartsWith("01 Akış"));
            var board = Find("Ailecek denenen resimli mahalle planı");
            var token = Find("Haritadaki aile taşı");
            var cameraVolume = Find("Oyun alanı kamera sınırı").gameObject;
            Undo.RecordObject(cameraVolume, "Keep camera-only geometry out of pointer raycasts");
            cameraVolume.layer = 2; // Ignore Raycast; Cinemachine still reads the collider directly.
            var pointer = Camera.main.GetComponent<PhysicsRaycaster>();
            Undo.RecordObject(pointer, "Exclude Ignore Raycast from the existing pointer camera");
            pointer.eventMask = pointer.eventMask.value & ~(1 << 2);
            foreach (var machine in board.GetComponents<ScriptMachine>())
                Rewrite(machine, value => value as string == "Derya: Taşı açık yoldan ağaca götür. Ailece orada buluşacağız." ? "Taşı ağaca sürükle" : value);
            foreach (var machine in token.GetComponents<ScriptMachine>())
                Rewrite(machine, value => value as string == "Emre: Binaların dibinden gitmeyelim. Şu açık yoldan yürüyelim." ? "Binalardan uzak dur" :
                    value as string == "Efe: Buluşma yerimiz büyük ağacın yanı. Tamam, aklımda!" ? "Buluşma yerimiz bu ağaç" : value);

            // Keep the destination token visible beside the tree instead of inside its canopy.
            var trunk = board.Find("Buluşma ağacı"); var crown = board.Find("Ağacın tacı");
            Undo.RecordObjects(new UnityEngine.Object[] { trunk, crown }, "Leave room for the family token at the meeting tree");
            trunk.localPosition = new Vector3(.515f, .055f, .74f); trunk.localScale = new Vector3(.018f, .055f, .018f);
            crown.localPosition = new Vector3(.515f, .115f, .74f); crown.localScale = Vector3.one * .11f;

            var room = Find("Ada ile odada gezin").GetComponent<CinemachineCamera>();
            var shot = UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).SingleOrDefault(c => c.name == ShotName);
            if (!shot)
            {
                var go = new GameObject(ShotName); Undo.RegisterCreatedObjectUndo(go, "Frame the family beside the map");
                go.transform.SetParent(room.transform.parent); shot = Undo.AddComponent<CinemachineCamera>(go);
            }
            Undo.RecordObjects(new UnityEngine.Object[] { shot, shot.transform }, "Frame characters from the open side of the furniture");
            shot.Lens = room.Lens;
            FrameMapAisle(shot);
            FrameUnfinishedPlan(flow,shot);
            shot.gameObject.SetActive(false);

            var body = flow.GetComponents<ScriptMachine>().Single(m => m.graph.title == "Deprem etkileşimi · bedenler, kadraj ve sarsıntı");
            if (!Variables.Object(flow).IsDefined("FamilyMapPresentationV1"))
            {
                Undo.RecordObject(body, "Author family-map camera region and progress feedback");
                var g = new YanYanaGraphAuthor(body); g.Initial("FamilyMapPresentationV1", true);
                var ada = flow.scene.GetRootGameObjects().Single(o => o.name.StartsWith("03 Karakterler")).transform.Find("Ada");
                var position = g.Get(typeof(Transform), "position", ada);
                var region = g.Binary<And>(g.Binary<Greater>(g.Get(typeof(Vector3), "z", position), 1.35f), g.Binary<Greater>(g.Get(typeof(Vector3), "x", position), 1.1f));
                var preparation = g.Binary<And>(g.Binary<Equal>(g.Var("Phase", flow), 0), g.Binary<Equal>(g.Var("IntroDone", flow), 1));
                var roomVisible = g.Binary<And>(preparation, g.Binary<And>(g.Binary<Equal>(g.Var("Workspace", flow), ""), region));
                var tick = g.Add(new Unity.VisualScripting.LateUpdate());
                g.Active(tick.trigger, shot.gameObject, roomVisible);

                var atMap = g.Binary<And>(preparation, g.Binary<Equal>(g.Var("Workspace", flow), "map"));
                var onMap = g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger, atMap);
                var goal = Find("Tek amaç").GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Efe’nin yanına git");
                var gesture = Find("Hareket ipucu").GetComponentsInChildren<TMP_Text>(true).First();
                var p = g.Set(onMap.ifTrue, typeof(TMP_Text), "text", gesture, "Sürükle");
                var complete = g.Branch(p, g.Binary<Equal>(g.Var("FamilyPlan", flow), 1));
                g.Set(complete.ifTrue, typeof(TMP_Text), "text", goal, "Aile planı tamam");

                var plain = board.Find("Plan karesi 0").GetComponent<Renderer>().sharedMaterial;
                var green = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("YY_teal t:Material", new[] { "Assets/YanYana/Art/Materials" }).First(id => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(id)).name == "YY_teal")));
                foreach (int cell in new[] { 0, 3, 6, 7, 10, 11 })
                {
                    var tile = board.Find("Plan karesi " + cell).GetComponent<Renderer>();
                    var reached = g.Binary<Or>(g.Binary<Equal>(g.Var("FamilyPlan", flow), 1), g.Binary<GreaterOrEqual>(g.Var("MapCell", flow), cell));
                    var branch = g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger, reached);
                    g.Set(branch.ifTrue, typeof(Renderer), "sharedMaterial", tile, green);
                    g.Set(branch.ifFalse, typeof(Renderer), "sharedMaterial", tile, plain);
                }
                g.Dirty();
            }
            if (!Variables.Object(flow).IsDefined("FamilyMapCameraBoundsV1"))
            {
                Undo.RecordObject(body, "Limit the family shot to the map corner");
                var g = new YanYanaGraphAuthor(body);
                object Constant(ValueInput input) => input.hasValidConnection && input.connection.source.unit is Literal literal ? literal.value : input.unit.defaultValues.TryGetValue(input.key, out var value) ? value : null;
                var activation = body.graph.units.OfType<InvokeMember>().Single(u => u.member.name == "SetActive" && Constant(u.target) as UnityEngine.Object == shot.gameObject);
                var input = activation.inputParameters[0]; var old = input.connection.source;
                var ada = flow.scene.GetRootGameObjects().Single(o => o.name.StartsWith("03 Karakterler")).transform.Find("Ada");
                var position = g.Get(typeof(Transform), "position", ada);
                var inside = g.Binary<And>(g.Binary<Less>(g.Get(typeof(Vector3), "z", position), 2.35f), g.Binary<Less>(g.Get(typeof(Vector3), "x", position), 2.8f));
                var bounded = g.Binary<And>(old, inside);
                body.graph.valueConnections.Remove(input.connection); g.Bind(input, bounded);
                g.Initial("FamilyMapCameraBoundsV1", true); g.Dirty();
            }
            var blends = AssetDatabase.LoadAssetAtPath<CinemachineBlenderSettings>("Assets/YanYana/Animation/ImmersionCameraBlends.asset");
            Undo.RecordObject(blends, "Use clean cuts for the map and family shot");
            var entries = blends.CustomBlends.ToList();
            foreach (string other in new[] { room.name, "Yakından incele · map" })
            {
                entries.RemoveAll(b => (b.From == ShotName && b.To == other) || (b.From == other && b.To == ShotName));
                entries.Add(new CinemachineBlenderSettings.CustomBlend { From = ShotName, To = other, Blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0) });
                entries.Add(new CinemachineBlenderSettings.CustomBlend { From = other, To = ShotName, Blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0) });
            }
            blends.CustomBlends = entries.ToArray(); EditorUtility.SetDirty(blends); AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(flow.scene); EditorSceneManager.SaveScene(flow.scene);
        }
    }
}
