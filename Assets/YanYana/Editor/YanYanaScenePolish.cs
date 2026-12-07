using System;
using System.Linq;
using TMPro;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace YanYana.Editor
{
    public static class YanYanaScenePolish
    {
        static readonly Color Navy = new Color32(28, 54, 75, 255);
        static readonly Color Blue = new Color32(33, 94, 148, 255);
        static readonly Color Paper = new Color32(249, 248, 243, 255);
        static readonly Color Mist = new Color32(229, 239, 244, 255);
        const string Family = "Assets/Story/Art/Esik/ApprovedFamily";

        public static void ApplyBatch()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use the menu with the adventure open.");
            EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);
            ApplyAndSave();
        }

        [MenuItem("Tools/Yan Yana/Art/Polish Adventure Presentation")]
        static void ApplyAndSave()
        {
            Apply();
            if (!EditorSceneManager.SaveScene(SceneManager.GetActiveScene())) throw new InvalidOperationException("Could not save Yan Yana.");
            AssetDatabase.SaveAssets();
        }

        internal static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != YanYanaAdventureBuilder.ScenePath) throw new InvalidOperationException("Open Yan Yana in Edit mode.");
            var hierarchy = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).ToLookup(t => t.name);
            Transform Find(string name) => hierarchy[name].Single();
            var camera = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Camera>(true)).Single(c => c.CompareTag("MainCamera"));
            var data = camera.GetUniversalAdditionalCameraData();
            Undo.RecordObject(data, "Ink the adventure camera");
            data.SetRenderer(YanYanaActivityPresentation.ConfigureDaylight(camera));
            data.antialiasing = AntialiasingMode.None;
            YanYanaMotionPresentationAuthoring.FrameIntroCameras();
            var flow = scene.GetRootGameObjects().Single(root => root.name.StartsWith("01 Akış"));
            var shell = new[]{Find("Kapalı kapı"),Find("Dairenin kesit duvarı"),Find("Kapı yan duvarı"),Find("Sallanan tavan lambası")};
            CutAwayIntroForeground(flow,shell.SelectMany(t => t.GetComponentsInChildren<MeshRenderer>(true)).ToArray());
            OpenPreparationFloor(flow,new[]{shell[1].GetComponent<MeshRenderer>(),shell[2].GetComponent<MeshRenderer>()});
            ClearPickupStand(Find("HomeRoom"));
            StyleControls(Find);
            YanYanaActivityPresentation.DressActivities(flow, Find);
            foreach (var machine in flow.GetComponents<ScriptMachine>())
            {
                foreach (var set in machine.graph.units.OfType<SetMember>().Where(u => u.member.name == "text"))
                {
                    if (!set.defaultValues.TryGetValue(set.input.key,out var caption)) continue;
                    string revised = caption switch
                    {
                        "Komşuları uygun masalara yönlendir" => "Komşuları masalara yönlendir",
                        "Yürü · kutuyu yana sürükleyerek çevir" => "Yere dokun",
                        _ => null
                    };
                    if (revised == null) continue;
                    set.defaultValues[set.input.key] = revised;
                    EditorUtility.SetDirty(machine);
                }
            }
            foreach (string who in new[]{"Ada","Efe"})
                MatchOpeningCostume(hierarchy[who].Single(t => t.GetComponent<UnityEngine.AI.NavMeshAgent>()), Find("AD · "+who+" açılış"));
            PlaceParkChild(Find("Mahalle Parkı · buluşma ve dayanışma"));
            EditorSceneManager.MarkSceneDirty(scene);
        }

        internal static int InkSlot()
        {
            var ink = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(YanYanaActivityPresentation.RendererPath);
            if (!ink || !ink.rendererFeatures.Any(f => f && f.isActive && f.name == "Contour Ink"))
                throw new InvalidOperationException("The Yan Yana outline renderer is unavailable.");
            var slots = new[]{"Mobile_RPAsset","PC_RPAsset"}.Select(name =>
            {
                var profile = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/"+name+".asset");
                var renderers = new SerializedObject(profile).FindProperty("m_RendererDataList");
                return Enumerable.Range(0,renderers.arraySize).Single(i => renderers.GetArrayElementAtIndex(i).objectReferenceValue == ink);
            }).Distinct().ToArray();
            return slots.Single();
        }

        static void CutAwayIntroForeground(GameObject flow, MeshRenderer[] shell)
        {
            const string title = "Açılış · oda kesiti";
            var existing = flow.GetComponents<ScriptMachine>().SingleOrDefault(m => m.graph?.title == title);
            var graph = existing ? new YanYanaGraphAuthor(existing) : new YanYanaGraphAuthor(flow,title);
            ControlOutput path;
            ValueOutput intro;
            if (existing)
            {
                var setters = graph.Graph.units.OfType<SetMember>().Where(u => u.member.name == "shadowCastingMode").ToArray();
                var assigned = setters.Select(s =>
                    graph.Graph.valueConnections.FirstOrDefault(c => c.destination == s.target)?.source.unit is Literal l ? l.value :
                    s.defaultValues.TryGetValue(s.target.key,out var value) ? value : null).OfType<MeshRenderer>().ToArray();
                shell = shell.Except(assigned).ToArray();
                if (shell.Length == 0) return;
                path = setters.Single(s => !graph.Graph.controlConnections.Any(c => c.source == s.assigned)).assigned;
                intro = graph.Graph.units.OfType<And>().Single().valueOutputs.First();
            }
            else
            {
                const string apply = "FrameIntroShell";
                foreach (var transition in new[]{"RestoreIntro","Explore","CommitCheckpoint"})
                    graph.Send(graph.Event(transition).trigger,flow,apply);
                path = graph.Event(apply).trigger;
                intro = graph.Binary<And>(graph.Binary<Equal>(graph.Var("Phase"),0),graph.Binary<Equal>(graph.Var("IntroDone"),0));
            }
            foreach (var mesh in shell)
            {
                var mode = graph.Add(new SelectUnit()); graph.Bind(mode.condition,intro);
                graph.Bind(mode.ifTrue,ShadowCastingMode.ShadowsOnly); graph.Bind(mode.ifFalse,mesh.shadowCastingMode);
                path = graph.Set(path,typeof(Renderer),"shadowCastingMode",mesh,mode.selection);
            }
            graph.Dirty();
        }

        static void OpenPreparationFloor(GameObject flow,MeshRenderer[] frontWall)
        {
            var presenter=flow.GetComponents<ScriptMachine>().Single(m=>m.graph?.title=="Açılış · oda kesiti");
            if(presenter.graph.variables.IsDefined("PreparationFloor")) return;
            var g=new YanYanaGraphAuthor(presenter);
            var inside=g.Binary<Equal>(g.Var("Phase",flow),0);
            foreach(var change in g.Graph.units.OfType<SetMember>().Where(s=>s.member.name=="shadowCastingMode").ToArray())
            {
                var target=change.target.hasValidConnection ? (change.target.connection.source.unit as Literal)?.value :
                    change.defaultValues.TryGetValue(change.target.key,out var value) ? value : null;
                if(!(target is MeshRenderer wall) || !frontWall.Contains(wall)) continue;
                var mode=(SelectUnit)change.input.connection.source.unit;
                g.Graph.valueConnections.Remove(mode.condition.connection);g.Bind(mode.condition,inside);
                // Keep the half wall solid and its shadow in the room. The scene raycaster
                // can now see the floor through this cut face while the camera is outside it.
                var layer=g.Add(new SelectUnit());g.Bind(layer.condition,inside);
                g.Bind(layer.ifTrue,LayerMask.NameToLayer("Ignore Raycast"));g.Bind(layer.ifFalse,wall.gameObject.layer);
                var after=g.Graph.controlConnections.SingleOrDefault(c=>c.source==change.assigned);
                if(after!=null)g.Graph.controlConnections.Remove(after);
                var path=g.Set(change.assigned,typeof(GameObject),"layer",wall.gameObject,layer.selection);
                if(after!=null)g.Link(path,after.destination);
            }
            g.Graph.variables.Set("PreparationFloor",true);g.Dirty();
        }

        static void ClearPickupStand(Transform room)
        {
            var meshes = room.GetComponentsInChildren<MeshRenderer>(true);
            var pot = meshes.Single(r => r.name == "CeramicPlantPot.002");
            var origin = pot.bounds.center;
            var shift = new Vector3(-3.43f-origin.x,0,-.55f-origin.z);
            // The FBX stores the pot, seven stems and seven leaves as sibling meshes.
            foreach (var mesh in meshes.Where(r => r == pot || (r.name.StartsWith("Basil") && Vector2.Distance(
                         new Vector2(r.bounds.center.x,r.bounds.center.z),new Vector2(origin.x,origin.z)) < .52f)).ToArray())
            {
                Undo.RecordObject(mesh.transform,"Move the plant clear of the toy stand");
                mesh.transform.position += shift;
                PrefabUtility.RecordPrefabInstancePropertyModifications(mesh.transform);
            }
        }

        static void StyleControls(Func<string,Transform> find)
        {
            var title = find("Yan Yana · başlangıç");
            YanYanaInterfaceArtDirection.AdventureTitle(title);
            void Tint(Graphic graphic, Color color)
            {
                if (!graphic) return;
                Undo.RecordObject(graphic, "Set adventure interface colours");
                graphic.color = color;
            }
            void Surface(string name, Color color) => Tint(find(name).GetComponent<Image>(), color);
            YanYanaInterfaceArtDirection.ExtendTitleScrim(title,true,new Color(.94f,.98f,1f,.94f));
            YanYanaInterfaceArtDirection.ExtendTitleScrim(title,false,new Color(.96f,.98f,.99f,.64f));
            foreach (var label in title.GetComponentsInChildren<TMP_Text>(true).Where(t => t.name.StartsWith("KKTC_YanYana"))) Tint(label,Navy);
            Surface("Tek amaç",new Color32(246,251,253,252));
            Surface("Karakter geçişi",Navy);
            var safe = find("Güvenli ekran alanı");
            var canvas = safe.GetComponentInParent<Canvas>().rootCanvas;
            foreach (var image in canvas.GetComponentsInChildren<Image>(true))
            {
                if (image.name == "Ev üst bilgi zemini") Tint(image,new Color32(221,239,248,255));
                if (image.name == "Ev alt kontrol zemini") Tint(image,Paper);
            }
            Surface("Kısa konuşma",Paper);
            Surface("Hareket ipucu",new Color32(224,242,249,250));
            Surface("Duraklatma",Navy);
            Surface("İsteğe bağlı destek",Mist);
            Surface("Senin yolun · neden ve sonuç",Paper);
            Surface("Dönüp deneyebileceğin kararlar",Paper);
            Tint(find("Kısa konuşma").Find("AD · speech accent").GetComponent<Image>(),Blue);
            foreach (var label in find("Kısa konuşma").GetComponentsInChildren<TMP_Text>(true)) Tint(label,Navy);
            var line = find("Kısa konuşma").GetComponentsInChildren<TMP_Text>(true)
                .Single(t => t.name == "Visual caption" || !t.name.StartsWith("KKTC_"));
            line.name = "Visual caption"; line.enabled = true;
            line.enableAutoSizing = true; line.fontSizeMin = 16; line.fontSizeMax = 23;
            line.alignment = TextAlignmentOptions.MidlineLeft;
            line.rectTransform.offsetMin = new Vector2(24,4); line.rectTransform.offsetMax = new Vector2(-64,-4);
            foreach (var label in find("Tek amaç").GetComponentsInChildren<TMP_Text>(true)) Tint(label,Navy);
            foreach (var label in find("Hareket ipucu").GetComponentsInChildren<TMP_Text>(true)) Tint(label,Navy);
            foreach (var label in find("İsteğe bağlı destek").GetComponentsInChildren<TMP_Text>(true)) Tint(label,Navy);
            foreach (var card in find("Senin yolun · neden ve sonuç").Cast<Transform>().Where(c => c.name.StartsWith("Neden–sonuç")))
            {
                Tint(card.GetComponent<Image>(),Mist);
                var result = card.GetComponentInChildren<TMP_Text>(true);
                result.name = "Visual caption"; result.enabled = true; result.color = Navy;
                result.enableAutoSizing = true; result.fontSizeMin = 17; result.fontSizeMax = 23;
                result.alignment = TextAlignmentOptions.MidlineLeft;
            }
            foreach (var button in safe.GetComponentsInChildren<Button>(true))
            {
                var face = button.transform.Find("AD · button face")?.GetComponent<Image>();
                if (!face) continue;
                bool primary = new[]{"Continue","Resume","PreparationDone","ReplayPlan"}.Contains(button.name);
                Tint(face,primary ? Blue : new Color32(226,239,246,255));
                Tint(button.GetComponent<Image>(),face.color);
                Tint(button.transform.Find("AD · button depth")?.GetComponent<Image>(),Navy);
                foreach (var label in button.GetComponentsInChildren<TMP_Text>(true)) Tint(label,primary ? Color.white : Navy);
                foreach (var mark in button.GetComponentsInChildren<Image>(true).Where(i => i.name.StartsWith("Check ") || i.name == "AD · caption icon")) Tint(mark,primary ? Color.white : Navy);
                if(button.name=="Pause")
                    foreach(var bar in button.GetComponentsInChildren<Image>(true).Where(i=>i.name.StartsWith("AD · pause"))) Tint(bar,Navy);
                var colors=button.colors; colors.highlightedColor = new Color(.92f,.97f,1); colors.pressedColor = new Color(.78f,.87f,.93f); button.colors=colors;
            }
            foreach (var mark in title.GetComponentsInChildren<Image>(true).Where(i => i.name.StartsWith("AD · arrow"))) Tint(mark,Color.white);
            foreach (var label in title.Find("New").GetComponentsInChildren<TMP_Text>(true)) Tint(label,Navy);
            StartChoice(title);
            // Keep the dock's action clear of the app's separate bottom-right home control.
            var done = (RectTransform)find("PreparationDone");
            Undo.RecordObject(done, "Clear the return-to-app control");
            done.anchorMin = new Vector2(.79f,done.anchorMin.y); done.anchorMax = new Vector2(.79f,done.anchorMax.y);
            done.GetComponentInChildren<TMP_Text>(true).text = "Hazırlığı bitir";
            foreach (string name in new[]{"ReplayPlan","ReplayBag"})
            {
                bool all = name == "ReplayPlan";
                var control = (RectTransform)find(name);
                control.anchorMin = new Vector2(all ? .07f : .62f,.092f); control.anchorMax = new Vector2(all ? .59f : .93f,.178f);
                control.offsetMin = control.offsetMax = Vector2.zero;
                var label = control.GetComponentInChildren<TMP_Text>(true);
                label.name = "Visual caption"; label.enabled = true; label.text = all ? "Kararlarıma dön" : "Feneri dene";
                label.alignment = TextAlignmentOptions.Center; label.fontSizeMin = 17; label.fontSizeMax = 22;
            }
        }

        static void StartChoice(Transform title)
        {
            var button = title.Find("Continue");
            var label = button.GetComponentInChildren<TMP_Text>(true);
            label.name = "Visual caption"; label.text = "Başla"; label.enabled = true;
            label.alignment = TextAlignmentOptions.MidlineLeft; label.fontSize = 26; label.fontSizeMax = 26;
            label.rectTransform.offsetMin = new Vector2(26,6); label.rectTransform.offsetMax = new Vector2(-66,-6);
            var fresh = title.Find("New");
            var underline = fresh.Find("AD · new underline");
            if (underline) underline.gameObject.SetActive(false);
            const string rule = "Başlangıç · kayıt varsa yeniden başlat";
            const string checkpoint = YanYanaAdventureBuilder.SavePrefix+"physical.Phase";
            // Phase is present in checkpoints from before the toy-box opening was added.
            var existing = title.GetComponents<ScriptMachine>().SingleOrDefault(m => m.graph?.title == rule);
            if (existing)
            {
                var lookup = existing.graph.units.OfType<InvokeMember>().Single(m => m.member.name == "HasKey");
                lookup.defaultValues[lookup.inputParameters[0].key] = checkpoint;
                EditorUtility.SetDirty(existing);
                return;
            }
            var graph = new YanYanaGraphAuthor(title.gameObject,rule);
            var enter = graph.Add(new Unity.VisualScripting.OnEnable());
            var saved = graph.Call(typeof(PlayerPrefs),"HasKey",null,new[]{typeof(string)},checkpoint).result;
            var caption = graph.Add(new SelectUnit()); graph.Bind(caption.condition,saved); graph.Bind(caption.ifTrue,"Devam et"); graph.Bind(caption.ifFalse,"Başla");
            var path = graph.Set(enter.trigger,typeof(TMP_Text),"text",label,caption.selection);
            graph.Active(path,fresh.gameObject,saved);
            graph.Dirty();
        }

        static void MatchOpeningCostume(Transform actor, Transform opening)
        {
            SkinnedMeshRenderer Body(Transform owner) => owner.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(r => r.enabled && r.sharedMesh && YanYanaCastAssets.VisibleBranch(r.transform,owner))
                .OrderByDescending(r => r.sharedMesh.vertexCount).First();
            var from = Body(actor); var to = Body(opening);
            if (!from.bones.Select(b => b.name).SequenceEqual(to.bones.Select(b => b.name))) throw new InvalidOperationException("Opening rig differs for "+actor.name);
            Undo.RecordObject(to,"Match the opening to the playable character");
            to.sharedMesh = from.sharedMesh; to.sharedMaterials = from.sharedMaterials; to.localBounds = from.localBounds;
            PrefabUtility.RecordPrefabInstancePropertyModifications(to);
        }

        static void PlaceParkChild(Transform park)
        {
            const string role = "Ege · parkta ailesiyle";
            if (park.Find(role)) return;
            var group = new GameObject(role).transform;
            Undo.RegisterCreatedObjectUndo(group.gameObject,"Place Ege with the family in the park");
            group.SetParent(park,false); group.position = new Vector3(6.85f,-.48f,-29.55f); group.rotation = Quaternion.Euler(0,-49,0);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Family+"/Prefabs/Ege.prefab");
            var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab,group);
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Family+"/Animations/Ege_Idle.anim");
            const string path = "Assets/YanYana/Animation/EgePark.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (!controller) controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(path,idle);
            var animator = body.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.CullCompletely;
            idle.SampleAnimation(body,0);
            var tr = body.transform; tr.localPosition = Vector3.zero; tr.localRotation = Quaternion.identity; tr.localScale = Vector3.one;
            var skin = (SkinnedMeshRenderer)body.GetComponent<LODGroup>().GetLODs()[0].renderers[0];
            var points = YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(group.InverseTransformPoint).ToArray();
            var bounds = new Bounds(points[0],Vector3.zero); foreach (var point in points) bounds.Encapsulate(point);
            float scale = 1.24f/bounds.size.y;
            tr.localScale = Vector3.one*scale; tr.localPosition = -new Vector3(bounds.center.x,bounds.min.y,bounds.center.z)*scale;
            PrefabUtility.RecordPrefabInstancePropertyModifications(tr);
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        }
    }
}
