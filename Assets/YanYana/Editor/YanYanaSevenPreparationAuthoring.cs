// Focused scene migration. All player behavior stays in native Cinemachine and existing graphs.
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static class YanYanaSevenPreparationAuthoring
    {
        static Transform Find(string name) => UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(t => t.name == name);

        [MenuItem("Tools/Yan Yana/Art/Frame Preparation Bench")]
        public static void FrameBench()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before authoring the scene.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != YanYanaAdventureBuilder.ScenePath) throw new InvalidOperationException("Open the Adventure scene.");
            var flow = scene.GetRootGameObjects().Single(o => o.name.StartsWith("01 Akış"));
            var body = flow.GetComponents<ScriptMachine>().Single(m => m.graph.title == "Deprem etkileşimi · bedenler, kadraj ve sarsıntı");
            var room = Find("Ada ile odada gezin").GetComponent<CinemachineCamera>();
            const string shotName = "Çanta masasının yanında";
            var shot = UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).SingleOrDefault(c => c.name == shotName);
            if (!shot)
            {
                var go = new GameObject(shotName); Undo.RegisterCreatedObjectUndo(go, "Frame the preparation bench");
                go.transform.SetParent(room.transform.parent); shot = Undo.AddComponent<CinemachineCamera>(go);
            }
            Undo.RecordObjects(new UnityEngine.Object[] { shot, shot.transform }, "Keep the bag and child visible together");
            shot.transform.position = new Vector3(-.45f, 2.35f, -5.9f);
            shot.transform.LookAt(new Vector3(1.75f, 1f, -2.4f));
            shot.Lens = room.Lens; var lens = shot.Lens; lens.FieldOfView = 50; shot.Lens = lens; shot.Priority = 15;
            shot.gameObject.SetActive(false);
            if (!Variables.Object(flow).IsDefined("PreparationBenchFrameV1"))
            {
                Undo.RecordObject(body, "Use the bench shot only in its preparation area");
                var g = new YanYanaGraphAuthor(body);
                var ada = scene.GetRootGameObjects().Single(o => o.name.StartsWith("03 Karakterler")).transform.Find("Ada");
                var position = g.Get(typeof(Transform), "position", ada);
                var region = g.Binary<And>(g.Binary<Greater>(g.Get(typeof(Vector3), "x", position), .45f), g.Binary<And>(g.Binary<Less>(g.Get(typeof(Vector3), "z", position), -1.1f), g.Binary<Greater>(g.Get(typeof(Vector3), "z", position), -3.6f)));
                var ready = g.Binary<And>(g.Binary<Equal>(g.Var("Phase", flow), 0), g.Binary<Equal>(g.Var("IntroDone", flow), 1));
                var visible = g.Binary<And>(ready, g.Binary<And>(region, g.Binary<Equal>(g.Var("Workspace", flow), "")));
                g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger, shot.gameObject, visible);
                g.Initial("PreparationBenchFrameV1", true); g.Dirty();
            }
            var blends = AssetDatabase.LoadAssetAtPath<CinemachineBlenderSettings>("Assets/YanYana/Animation/ImmersionCameraBlends.asset");
            Undo.RecordObject(blends, "Use clear transitions around the preparation bench");
            var entries = blends.CustomBlends.ToList();
            foreach (string other in new[] { room.name, "Yakından incele · bag", "Yakından incele · bagfit", "Aile haritasının yanında" })
            {
                entries.RemoveAll(b => (b.From == shotName && b.To == other) || (b.From == other && b.To == shotName));
                entries.Add(new CinemachineBlenderSettings.CustomBlend { From = shotName, To = other, Blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0) });
                entries.Add(new CinemachineBlenderSettings.CustomBlend { From = other, To = shotName, Blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0) });
            }
            blends.CustomBlends = entries.ToArray(); EditorUtility.SetDirty(blends); AssetDatabase.SaveAssetIfDirty(blends);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("Tools/Yan Yana/Art/Clarify Preparation Counter")]
        public static void FrameCounter()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before authoring.");
            var scene = SceneManager.GetActiveScene();
            var flow = scene.GetRootGameObjects().Single(o => o.name.StartsWith("01 Akış"));
            var body = flow.GetComponents<ScriptMachine>().Single(m => m.graph.title == "Deprem etkileşimi · bedenler, kadraj ve sarsıntı");
            var room = Find("Ada ile odada gezin").GetComponent<CinemachineCamera>();
            const string name = "Hazırlık tezgâhının yanında";
            var shot = UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).SingleOrDefault(c => c.name == name);
            if (!shot)
            {
                var go = new GameObject(name); Undo.RegisterCreatedObjectUndo(go, "Show preparation objects beside Ada");
                go.transform.SetParent(room.transform.parent); shot = Undo.AddComponent<CinemachineCamera>(go);
            }
            Undo.RecordObjects(new UnityEngine.Object[] { shot, shot.transform }, "Frame the workbench from its open side");
            shot.transform.position = new Vector3(2.2f, 2.5f, -.5f);
            shot.transform.LookAt(new Vector3(-1.35f, 1.1f, 2.4f));
            shot.Lens = room.Lens; var lens = shot.Lens; lens.FieldOfView = 52; shot.Lens = lens; shot.Priority = 15; shot.gameObject.SetActive(false);
            if (!Variables.Object(flow).IsDefined("PreparationCounterFrameV1"))
            {
                Undo.RecordObject(body, "Activate the counter shot near its objects"); var g = new YanYanaGraphAuthor(body);
                var ada = scene.GetRootGameObjects().Single(o => o.name.StartsWith("03 Karakterler")).transform.Find("Ada");
                var position = g.Get(typeof(Transform), "position", ada);
                var region = g.Binary<And>(g.Binary<Less>(g.Get(typeof(Vector3), "x", position), .5f), g.Binary<Greater>(g.Get(typeof(Vector3), "z", position), .6f));
                var ready = g.Binary<And>(g.Binary<Equal>(g.Var("Phase", flow), 0), g.Binary<Equal>(g.Var("IntroDone", flow), 1));
                g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger, shot.gameObject, g.Binary<And>(ready, g.Binary<And>(region, g.Binary<Equal>(g.Var("Workspace", flow), ""))));
                g.Initial("PreparationCounterFrameV1", true); g.Dirty();
            }
            // The navigation proxy used to protrude above the visible wooden surface and swallow the lid's raycast.
            var collider = Find("COLLIDER_Workbench").GetComponent<BoxCollider>();
            var surface = Find("Workbench_Top").GetComponent<Renderer>().bounds.max.y;
            var bounds = collider.bounds;
            if (bounds.max.y > surface)
            {
                Undo.RecordObject(collider, "Match the workbench hit volume to its visible surface");
                var min = bounds.min; var max = bounds.max; max.y = surface;
                var local = new Bounds(collider.transform.InverseTransformPoint((min + max) * .5f), Vector3.zero);
                // The imported furniture uses a rotated, scaled FBX root: convert all corners, not just local Y.
                for (int i = 0; i < 8; i++) local.Encapsulate(collider.transform.InverseTransformPoint(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z)));
                collider.center = local.center; collider.size = local.size;
            }
            var blends = AssetDatabase.LoadAssetAtPath<CinemachineBlenderSettings>("Assets/YanYana/Animation/ImmersionCameraBlends.asset");
            Undo.RecordObject(blends, "Keep close-up camera transitions clear"); var entries = blends.CustomBlends.ToList();
            foreach (string other in new[] { room.name, "Yakından incele · flashlight", "Yakından incele · radio", "Yakından incele · supplyWater", "Yakından incele · supplyFood", "Çanta masasının yanında", "Aile haritasının yanında" })
            {
                entries.RemoveAll(b => (b.From == name && b.To == other) || (b.From == other && b.To == name));
                entries.Add(new CinemachineBlenderSettings.CustomBlend { From = name, To = other, Blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0) });
                entries.Add(new CinemachineBlenderSettings.CustomBlend { From = other, To = name, Blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0) });
            }
            blends.CustomBlends = entries.ToArray(); EditorUtility.SetDirty(blends); AssetDatabase.SaveAssetIfDirty(blends);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("Tools/Yan Yana/Art/Clarify Seven Preparation Views")]
        public static void ClarifyRemainingViews()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before authoring.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != YanYanaAdventureBuilder.ScenePath) throw new InvalidOperationException("Open the Adventure scene.");
            var flow = scene.GetRootGameObjects().Single(o => o.name.StartsWith("01 Akış"));
            var body = flow.GetComponents<ScriptMachine>().Single(m => m.graph.title == "Deprem etkileşimi · bedenler, kadraj ve sarsıntı");
            var room = Find("Ada ile odada gezin").GetComponent<CinemachineCamera>();
            const string shotName = "Kanepenin ve oyuncağın yanında";
            var shot = UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None).SingleOrDefault(c => c.name == shotName);
            if (!shot)
            {
                var go = new GameObject(shotName); Undo.RegisterCreatedObjectUndo(go, "Keep the blanket and toy visible");
                go.transform.SetParent(room.transform.parent); shot = Undo.AddComponent<CinemachineCamera>(go);
            }
            Undo.RecordObjects(new UnityEngine.Object[] { shot, shot.transform }, "Frame the sofa from its open side");
            shot.transform.position = new Vector3(-2.2f, 2.15f, -2.5f);
            shot.transform.LookAt(new Vector3(1.3f, 1f, .25f));
            shot.Lens = room.Lens; var lens = shot.Lens; lens.FieldOfView = 52; shot.Lens = lens; shot.Priority = 15; shot.gameObject.SetActive(false);
            if (!Variables.Object(flow).IsDefined("PreparationSofaFrameV1"))
            {
                Undo.RecordObject(body, "Use the sofa shot in the nearby preparation area");
                var g = new YanYanaGraphAuthor(body);
                var ada = scene.GetRootGameObjects().Single(o => o.name.StartsWith("03 Karakterler")).transform.Find("Ada");
                var position = g.Get(typeof(Transform), "position", ada);
                var region = g.Binary<And>(g.Binary<Greater>(g.Get(typeof(Vector3), "x", position), .35f), g.Binary<And>(g.Binary<GreaterOrEqual>(g.Get(typeof(Vector3), "z", position), -1.1f), g.Binary<LessOrEqual>(g.Get(typeof(Vector3), "z", position), .6f)));
                var ready = g.Binary<And>(g.Binary<Equal>(g.Var("Phase", flow), 0), g.Binary<Equal>(g.Var("IntroDone", flow), 1));
                g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger, shot.gameObject, g.Binary<And>(ready, g.Binary<And>(region, g.Binary<Equal>(g.Var("Workspace", flow), ""))));
                g.Initial("PreparationSofaFrameV1", true); g.Dirty();
            }
            var card = Find("Odada bulunacak · FamilyCard");
            Undo.RecordObject(card, "Keep the family card clear of the delivered game box");
            card.position = new Vector3(2.45f, card.position.y, -1.80f);
            // A folded blanket fits on the armrest and can be seen without looking through it.
            var blanket = Find("Odada bulunacak · Blanket");
            Undo.RecordObject(blanket, "Place the folded blanket on the visible sofa arm");
            blanket.rotation = Quaternion.Euler(0, 90, 0);
            blanket.position = new Vector3(1.47f, 1.001f, -.36f);
            var flashlightView = Find("Yakından incele · flashlight").GetComponent<CinemachineCamera>();
            Undo.RecordObjects(new UnityEngine.Object[] { flashlightView, flashlightView.transform }, "Show the flashlight lens and its illuminated test card together");
            var flashlightFocus = Find("Anchor_FlashlightWork").position + new Vector3(0, .08f, .14f);
            var flashlightAngle = Quaternion.Euler(52, 120, 0);
            flashlightView.transform.SetPositionAndRotation(flashlightFocus - flashlightAngle * Vector3.forward * 1.6f, flashlightAngle);
            lens = flashlightView.Lens; lens.FieldOfView = 54; flashlightView.Lens = lens;
            foreach (string key in new[] { "Water", "Food" })
            {
                var view = Find("Yakından incele · supply" + key).GetComponent<CinemachineCamera>();
                var center = Find("Ambalaj incelemesi · " + key).position;
                Undo.RecordObjects(new UnityEngine.Object[] { view, view.transform }, "Keep the selection mat clear of Ada's head");
                view.transform.position = center + new Vector3(0, 1.55f, -.85f);
                view.transform.LookAt(center + new Vector3(0, .08f, -.02f));
                lens = view.Lens; lens.FieldOfView = 60; view.Lens = lens;
            }
            PreparationFeedback(flow, body);
            PreparationInstructions(flow, body);
            FinalizePreparationCaptions(flow);
            var blends = AssetDatabase.LoadAssetAtPath<CinemachineBlenderSettings>("Assets/YanYana/Animation/ImmersionCameraBlends.asset");
            Undo.RecordObject(blends, "Keep preparation area transitions clear"); var entries = blends.CustomBlends.ToList();
            foreach (string other in new[] { room.name, "Hazırlık tezgâhının yanında", "Çanta masasının yanında", "Aile haritasının yanında" })
            {
                entries.RemoveAll(b => (b.From == shotName && b.To == other) || (b.From == other && b.To == shotName));
                entries.Add(new CinemachineBlenderSettings.CustomBlend { From = shotName, To = other, Blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0) });
                entries.Add(new CinemachineBlenderSettings.CustomBlend { From = other, To = shotName, Blend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0) });
            }
            blends.CustomBlends = entries.ToArray(); EditorUtility.SetDirty(blends); AssetDatabase.SaveAssetIfDirty(blends);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        }

        static void PreparationFeedback(GameObject flow, ScriptMachine body)
        {
            if (Variables.Object(flow).IsDefined("PreparationStepFeedbackV1")) return;
            Undo.RecordObject(body, "Show the current preparation action and completion");
            var g = new YanYanaGraphAuthor(body);
            var goal = Find("Tek amaç").GetComponentsInChildren<TMPro.TMP_Text>(true).Single(t => t.name == "Efe’nin yanına git");
            var gesture = Find("Hareket ipucu").GetComponentsInChildren<TMPro.TMP_Text>(true).First();
            void Caption(string workspace, object condition, string yes, string no, string hint)
            {
                var at = g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger, g.Binary<Equal>(g.Var("Workspace", flow), workspace));
                var p = g.Set(at.ifTrue, typeof(TMPro.TMP_Text), "text", gesture, hint);
                var choice = g.Branch(p, condition);
                g.Set(choice.ifTrue, typeof(TMPro.TMP_Text), "text", goal, yes);
                g.Set(choice.ifFalse, typeof(TMPro.TMP_Text), "text", goal, no);
            }
            Caption("radio", g.Binary<Equal>(g.Var("RadioReady", flow), 1), "Yayın net", "Net yayını bul", "Düğmeyi çevir");
            Caption("flashlight", g.Binary<Equal>(g.Var("FlashlightReady", flow), 1), "Fener çalışıyor", "Feneri çalıştır", "Sürükle · pili çevir");
            Caption("supplyWater", g.Binary<Equal>(g.Var("SupplyViewedWater", flow), 1), "Uygun şişeyi seç", "Şişeleri çevir", "Çevir · seçtiğini sürükle");
            Caption("supplyFood", g.Binary<Equal>(g.Var("SupplyViewedFood", flow), 1), "Sağlam paketi seç", "Paketleri çevir", "Çevir · seçtiğini sürükle");
            g.Initial("PreparationStepFeedbackV1", true); g.Dirty();
        }

        static void PreparationInstructions(GameObject flow, ScriptMachine body)
        {
            // Existing icon matching uses whole words; keep the supply names explicit.
            Undo.RecordObject(body, "Keep preparation words and pictograms consistent");
            foreach (var unit in body.graph.units.ToArray())
            {
                object MatchIcon(object value) => value as string == "Uygun suyu seç" ? "Su şişesini seç" : value as string == "Yiyeceği çevir" ? "Yiyecek paketini çevir" : value as string == "Sağlam yiyeceği seç" ? "Sağlam yiyecek seç" : value;
                if (unit is Literal literal) literal.value = MatchIcon(literal.value);
                foreach (string key in unit.defaultValues.Keys.ToArray()) unit.defaultValues[key] = MatchIcon(unit.defaultValues[key]);
            }
            EditorUtility.SetDirty(body);
            if (Variables.Object(flow).IsDefined("PreparationInstructionsV2")) return;
            Undo.RecordObject(body, "Keep concrete preparation instructions in the child interface");
            var g = new YanYanaGraphAuthor(body);
            // Retain the existing accessibility manager. Its generic gesture caption reduces
            // rotations to 'tap', so this scene supplies its own concise preparation label.
            var parent = Find("Hareket ipucu");
            var original = parent.GetComponentsInChildren<TMPro.TMP_Text>(true).Single(t => t.name == "Zemine dokun · birlikte yürü");
            var copy = UnityEngine.Object.Instantiate(original.gameObject, parent);
            copy.name = "KKTC_Preparation_action"; Undo.RegisterCreatedObjectUndo(copy, "Author preparation instruction label");
            var label = copy.GetComponent<TMPro.TMP_Text>(); label.enabled = true; label.raycastTarget = false;
            label.enableAutoSizing = true; label.fontSizeMax = 25; label.fontSizeMin = 17; label.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            var rect = label.rectTransform; rect.anchorMin = new Vector2(.04f, .05f); rect.anchorMax = new Vector2(.96f, .95f); rect.offsetMin = rect.offsetMax = Vector2.zero;
            copy.SetActive(false);
            var workspace = g.Var("Workspace", flow);
            object active = false;
            foreach (string key in new[] { "flashlight", "radio", "supplyWater", "supplyFood" }) active = g.Binary<Or>(active, g.Binary<Equal>(workspace, key));
            var inPreparation = g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger, g.Binary<Equal>(g.Var("Phase", flow), 0));
            var p = g.Active(inPreparation.ifTrue, copy, active);
            g.Active(p, original.gameObject, g.Binary<Equal>(active, false));
            g.Active(inPreparation.ifFalse, copy, false);
            void Hint(string work, string state, string yes, string no)
            {
                var at = g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger, g.Binary<Equal>(workspace, work));
                var choice = g.Branch(at.ifTrue, g.Binary<Equal>(g.Var(state, flow), 1));
                g.Set(choice.ifTrue, typeof(TMPro.TMP_Text), "text", label, yes);
                g.Set(choice.ifFalse, typeof(TMPro.TMP_Text), "text", label, no);
            }
            Hint("radio", "RadioReady", "✓ Hazır · odaya dön", "↻ Düğmeyi çevir");
            Hint("flashlight", "FlashlightReady", "✓ Hazır · odaya dön", "Kapağı sürükle · pili çevir");
            Hint("supplyWater", "SupplyViewedWater", "Seçtiğini yeşil alana sürükle", "Ortadaki düğmeyi sürükle");
            Hint("supplyFood", "SupplyViewedFood", "Seçtiğini yeşil alana sürükle", "Ortadaki düğmeyi sürükle");
            // Supply names keep the existing manager's matching water and food icons.
            foreach (var unit in body.graph.units.ToArray())
            {
                object Rename(object value) => value as string == "Şişeleri çevir" ? "Su şişelerini çevir" : value as string == "Uygun şişeyi seç" ? "Su şişesini seç" : value as string == "Paketleri çevir" ? "Yiyecek paketini çevir" : value as string == "Sağlam paketi seç" ? "Sağlam yiyecek seç" : value;
                if (unit is Literal literal) literal.value = Rename(literal.value);
                foreach (string key in unit.defaultValues.Keys.ToArray()) unit.defaultValues[key] = Rename(unit.defaultValues[key]);
            }
            g.Initial("PreparationInstructionsV2", true); g.Dirty();
            var cues = new System.Collections.Generic.Dictionary<string, string>
            {
                ["Efe: Kapağı açalım. Pilin hangi ucu nereye geliyor, bakalım."] = "Pilleri yuvaya yerleştir.",
                ["Efe: Yandı! Demek ki ilkinde pili ters takmışız."] = "Işık yandı.",
                ["Efe: Yanmadı. Pili ters takmış olabilir miyiz?"] = "Pil yönlerini değiştir.",
                ["Efe: Pil şu boş yuvaya girecek."] = "Pili boş yuvaya yerleştir.",
                ["Efe: Düğmeyi çevir. Cızırtı azalınca dur."] = "Düğmeyi yavaşça çevir.",
                ["Efe: Cızırdıyor. Düğmeyi biraz daha çevir."] = "Cızırtı var. Düğmeyi çevir.",
                ["Radyo: Resmî duyuruları takip edin. Güvenli yollardan toplanma alanına gidin."] = "Yayın artık net.",
                ["Derya: Çantaya koymadan önce tek tek bakalım. Hangisi sağlam?"] = "Ortadaki düğmeyi çevir.",
                ["Derya: Tarihine ve kapağına bak. Açılmamış şişeyi koyalım."] = "Kapağı ve tarihi karşılaştır.",
                ["Derya: Tarihine bak. Paketi yırtıksa çantaya koymayalım."] = "Paketi ve tarihi karşılaştır."
            };
            object Constant(ValueInput input) => input.hasValidConnection && input.connection.source.unit is Literal l ? l.value : input.unit.defaultValues.TryGetValue(input.key, out var value) ? value : null;
            foreach (var machine in UnityEngine.Object.FindObjectsByType<ScriptMachine>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (machine.graph == null) continue;
                var ports = machine.graph.units.Where(u => u is SetMember || u is TriggerCustomEvent e && Constant(e.name) as string == "OpenWork")
                    .SelectMany(u => u.valueInputs).Where(input => Constant(input) is string s && cues.ContainsKey(s)).ToArray();
                if (ports.Length == 0) continue;
                Undo.RecordObject(machine, "Preserve full adult lines with concise child captions"); var captionGraph = new YanYanaGraphAuthor(machine);
                foreach (var input in ports)
                {
                    string full = (string)Constant(input);
                    foreach (var connection in machine.graph.valueConnections.Where(c => c.destination == input).ToArray()) machine.graph.valueConnections.Remove(connection);
                    var select = captionGraph.Add(new SelectUnit()); captionGraph.Bind(select.condition, captionGraph.Get(typeof(Deprem.Accessibility.ReadingFree3D), "Enabled", null));
                    captionGraph.Bind(select.ifTrue, cues[full]); captionGraph.Bind(select.ifFalse, full); captionGraph.Bind(input, select.selection);
                }
                captionGraph.Dirty();
            }
        }

        static void FinalizePreparationCaptions(GameObject flow)
        {
            var wording = new System.Collections.Generic.Dictionary<string, string>
            {
                ["↻ Düğmeyi çevir"] = "Düğmeyi çevir",
                ["✓ Hazır · odaya dön"] = "Hazır · odaya dön",
                ["Düğmeyi yavaşça çevir."] = "Radyo düğmesini çevir.",
                ["Yayın artık net."] = "Radyo yayını net.",
                ["Işık yandı."] = "Fener ışığı yandı.",
                ["Ortadaki düğmeyi çevir."] = "Çantaya koymadan önce çevir.",
                ["Kapağı ve tarihi karşılaştır."] = "Su: kapağı, tarihi incele.",
                ["Paketi ve tarihi karşılaştır."] = "Yiyecek: paketi, tarihi incele."
            };
            foreach (var machine in UnityEngine.Object.FindObjectsByType<ScriptMachine>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (machine.graph == null) continue;
                bool Matches(object value) => value is string text && wording.ContainsKey(text);
                var units = machine.graph.units.Where(u => u is Literal l && Matches(l.value) || u.defaultValues.Values.Any(Matches)).ToArray();
                if (units.Length == 0) continue;
                Undo.RecordObject(machine, "Use supported text glyphs and matching supply icons");
                object Replace(object value) => value is string text && wording.TryGetValue(text, out var replacement) ? replacement : value;
                foreach (var unit in units)
                {
                    if (unit is Literal literal) literal.value = Replace(literal.value);
                    foreach (string key in unit.defaultValues.Keys.ToArray()) unit.defaultValues[key] = Replace(unit.defaultValues[key]);
                }
                EditorUtility.SetDirty(machine);
            }
            if (Variables.Object(flow).IsDefined("PreparationSpeechAliasesV1")) return;
            object Constant(ValueInput input) => input.hasValidConnection && input.connection.source.unit is Literal l ? l.value : input.unit.defaultValues.TryGetValue(input.key, out var value) ? value : null;
            var main = flow.GetComponents<ScriptMachine>().Single(m => m.graph.units.OfType<CustomEvent>().Any(e => Constant(e.name) as string == "SpeakPhysicalLine"));
            Undo.RecordObject(main, "Keep the recorded voice for abbreviated workspace captions");
            var g = new YanYanaGraphAuthor(main);
            var speech = main.graph.units.OfType<CustomEvent>().Single(e => Constant(e.name) as string == "SpeakPhysicalLine");
            var source = speech.argumentPorts[0];
            var links = main.graph.valueConnections.Where(c => c.source == source).ToArray();
            ValueOutput spoken = source;
            foreach (var pair in new[]
            {
                ("Pilleri yuvaya yerleştir.", "Efe: Kapağı açalım. Pilin hangi ucu nereye geliyor, bakalım."),
                ("Radyo düğmesini çevir.", "Efe: Düğmeyi çevir. Cızırtı azalınca dur."),
                ("Çantaya koymadan önce çevir.", "Derya: Çantaya koymadan önce tek tek bakalım. Hangisi sağlam?")
            })
            {
                var select = g.Add(new SelectUnit()); g.Bind(select.condition, g.Binary<Equal>(source, pair.Item1));
                g.Bind(select.ifTrue, pair.Item2); g.Bind(select.ifFalse, spoken); spoken = select.selection;
            }
            foreach (var link in links) { main.graph.valueConnections.Remove(link); g.Bind(link.destination, spoken); }
            g.Initial("PreparationSpeechAliasesV1", true); g.Dirty();
        }
    }
}

