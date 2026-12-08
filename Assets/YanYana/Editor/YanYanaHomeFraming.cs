// Scene authoring and Editor-only evidence for the portrait preparation cameras.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace YanYana.Editor
{
    public static class YanYanaHomeFraming
    {
        public const string Evidence = "ClientExports/YanYana/HomeFramingReview";
        internal static T[] All<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        internal static Transform Find(string name) => All<Transform>().Single(t => t.name == name);
        internal static GameObject Flow => SceneManager.GetActiveScene().GetRootGameObjects().Single(o => o.name.StartsWith("01 Akış"));

        [MenuItem("Tools/Yan Yana/Art/Open Home Preparation Framing")]
        public static void Author()
        {
            if (EditorApplication.isPlaying || SceneManager.GetActiveScene().path != YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Open Adventure in Edit mode before authoring.");
            var scene = SceneManager.GetActiveScene();
            const string name = "Ev hazırlığı · açık oyun alanı";
            var view = All<CinemachineCamera>().SingleOrDefault(c => c.name == name);
            if (!view)
            {
                var go = new GameObject(name); Undo.RegisterCreatedObjectUndo(go, "Keep the home playable in portrait");
                go.transform.SetParent(Find("Ada ile odada gezin").parent); view = Undo.AddComponent<CinemachineCamera>(go);
            }
            Undo.RecordObjects(new UnityEngine.Object[]{view, view.transform}, "Open the preparation view");
            view.transform.SetPositionAndRotation(new Vector3(1.75f, 5.6f, -4.2f), Quaternion.Euler(60, 0, 0));
            var lens = view.Lens; lens.ModeOverride = LensSettings.OverrideModes.Perspective; lens.FieldOfView = 42;
            lens.NearClipPlane = .06f; lens.FarClipPlane = 70; view.Lens = lens; view.Priority = 18; view.gameObject.SetActive(false);

            // Keep the whole cloth and the open bag in the central touch area.
            SetShot("bag", new Vector3(2.58f, .73f, -2.57f), 73, 180, 2.5f, 56);
            var bagView = Find("Yakından incele · bag"); bagView.position -= bagView.up * .22f;
            SetShot("bagfit", new Vector3(2.58f, .87f, -2.25f), 65, 180, 2.15f, 48);
            SetShot("radio", new Vector3(-1.87f, .91f, 2.46f), 65, 0, 1.05f, 52);
            // The original picking box still described a standing backpack, although the
            // visible preparation bag lies flat. It intercepted the card behind it.
            var bag = Find("Aile çantası"); var bagHit = bag.GetComponent<BoxCollider>();
            Undo.RecordObject(bagHit, "Match bag picking to its horizontal surface");
            bagHit.center = bag.InverseTransformPoint(new Vector3(2.58f, .78f, -2.105f));
            bagHit.size = new Vector3(.55f, .22f, .68f);
            var card = Find("Odada bulunacak · FamilyCard"); Undo.RecordObject(card, "Separate the card from the bag and whistle");
            card.position = new Vector3(2.03f, card.position.y, -1.82f);

            const string graphTitle = "Ev hazırlığı · açık kadraj ve dokunma alanı";
            var existing = Flow.GetComponents<ScriptMachine>().SingleOrDefault(m => m.graph.title == graphTitle);
            if (existing) Undo.DestroyObjectImmediate(existing);
            var g = new YanYanaGraphAuthor(Flow, graphTitle);
            var preparing = g.Binary<And>(g.Binary<Equal>(g.Var("Phase", Flow), 0), g.Binary<Equal>(g.Var("IntroDone", Flow), 1));
            var exploring = g.Binary<And>(preparing, g.Binary<Equal>(g.Var("Workspace", Flow), ""));
            exploring=g.Binary<And>(exploring,g.Binary<Equal>(g.Var("BagCarryActive",Flow),0));
            var path = g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger, view.gameObject, exploring);
            // Reserve an actual camera viewport between the interface docks. The camera
            // does not render exterior geometry beneath transparent interface margins.
            var cameraRect=g.Add(new SelectUnit());g.Bind(cameraRect.condition,exploring);
            g.Bind(cameraRect.ifTrue,new Rect(0,.205f,1,.65f));g.Bind(cameraRect.ifFalse,new Rect(0,0,1,1));
            path=g.Set(path,typeof(Camera),"rect",Camera.main,cameraRect.selection);
            var canvas=Find("Kısa konuşma").GetComponentInParent<Canvas>().rootCanvas;
            foreach(var band in new[]{("Ev üst bilgi zemini",.855f,1f,new Color(.125f,.247f,.235f)),("Ev alt kontrol zemini",0f,.205f,new Color(1f,.962f,.867f))})
            {
                var existingBand=canvas.transform.Find(band.Item1);if(existingBand)Undo.DestroyObjectImmediate(existingBand.gameObject);
                var go=new GameObject(band.Item1,typeof(RectTransform),typeof(Image));Undo.RegisterCreatedObjectUndo(go,"Frame the playable room between the controls");
                var rect=(RectTransform)go.transform;rect.SetParent(canvas.transform,false);rect.SetAsFirstSibling();rect.anchorMin=new Vector2(0,band.Item2);rect.anchorMax=new Vector2(1,band.Item3);rect.offsetMin=rect.offsetMax=Vector2.zero;
                var image=go.GetComponent<Image>();image.color=band.Item4;image.raycastTarget=false;go.SetActive(false);path=g.Active(path,go,exploring);
            }
            // The near floor edge is constrained using the current phone's lens angle.
            var actor = All<Deprem.Story.StoryPlayerMovement>().Single(m => m.name == "Ada").transform;
            var actorPosition = g.Get(typeof(Transform), "position", actor);
            var x = g.Call(typeof(Mathf), "Clamp", null, new[]{typeof(float),typeof(float),typeof(float)},
                g.Binary<ScalarSubtract>(g.Get(typeof(Vector3), "x", actorPosition), -.6f), -2.35f, 2.35f).result;
            var halfFov=g.Binary<ScalarMultiply>(g.Get(typeof(LensSettings),"FieldOfView",g.Get(typeof(CinemachineCamera),"Lens",view)),.5f);
            var bottomAngle=g.Binary<ScalarMultiply>(g.Binary<ScalarSubtract>(halfFov,-60f),Mathf.Deg2Rad);
            var floorDepth=g.Binary<ScalarDivide>(5.6f,g.Call(typeof(Mathf),"Tan",null,new[]{typeof(float)},bottomAngle).result);
            var minZ=g.Binary<ScalarSubtract>(-3.78f,floorDepth);
            var z = g.Call(typeof(Mathf), "Clamp", null, new[]{typeof(float),typeof(float),typeof(float)},
                g.Binary<ScalarSubtract>(g.Get(typeof(Vector3), "z", actorPosition), 1.4f), minZ, -.9f).result;
            var horizontal = g.Call(typeof(Vector3), "op_Multiply", null, new[]{typeof(Vector3),typeof(float)}, Vector3.right, x).result;
            var depth = g.Call(typeof(Vector3), "op_Multiply", null, new[]{typeof(Vector3),typeof(float)}, Vector3.forward, z).result;
            var cameraTarget = g.Call(typeof(Vector3), "op_Addition", null, new[]{typeof(Vector3),typeof(Vector3)}, horizontal,
                g.Call(typeof(Vector3), "op_Addition", null, new[]{typeof(Vector3),typeof(Vector3)}, depth, Vector3.up*5.6f).result).result;
            var eased = g.Call(typeof(Vector3), "Lerp", null, new[]{typeof(Vector3),typeof(Vector3),typeof(float)},
                g.Get(typeof(Transform), "position", view.transform), cameraTarget,
                g.Binary<ScalarMultiply>(g.Get(typeof(Time), "deltaTime"), 4f)).result;
            path = g.Set(path, typeof(Transform), "position", view.transform, eased);
            var aspect = g.Call(typeof(Mathf), "Max", null, new[]{typeof(float), typeof(float)}, 1f,
                g.Binary<ScalarMultiply>(g.Binary<ScalarDivide>(g.Get(typeof(Screen), "height"), g.Get(typeof(Screen), "width")), 9f/16f)).result;
            foreach (var shot in new[]{view})
            {
                var set = g.Add(new SetMember(new Member(typeof(LensSettings), "FieldOfView")){chainable = true});
                g.Bind(set.target, g.Get(typeof(CinemachineCamera), "Lens", shot));
                g.Bind(set.input, g.Binary<ScalarMultiply>(g.Call(typeof(Mathf), "Atan", null, new[]{typeof(float)},
                    g.Binary<ScalarMultiply>(Mathf.Tan(shot.Lens.FieldOfView * .5f * Mathf.Deg2Rad), aspect)).result, 2f * Mathf.Rad2Deg));
                g.Link(path, set.assign); path = g.Set(set.assigned, typeof(CinemachineCamera), "Lens", shot, set.targetOutput);
            }
            // All preparation controls share a shallow bottom dock. Other chapters retain their layout.
            void Layout(string target, Vector2 low, Vector2 high)
            {
                var rect = (RectTransform)Find(target);
                object Select(Vector2 a, Vector2 b) { var choice = g.Add(new SelectUnit()); g.Bind(choice.condition, preparing); g.Bind(choice.ifTrue, a); g.Bind(choice.ifFalse, b); return choice.selection; }
                path = g.Set(path, typeof(RectTransform), "offsetMin", rect, Select(low, rect.offsetMin));
                path = g.Set(path, typeof(RectTransform), "offsetMax", rect, Select(high, rect.offsetMax));
            }
            Layout("Kısa konuşma", new Vector2(20, 76), new Vector2(-20, 139));
            Layout("Hareket ipucu", new Vector2(20, 148), new Vector2(-20, 188));
            Layout("PreparationDone", new Vector2(-182, 12), new Vector2(-20, 66));
            var done = Find("PreparationDone").GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Visual caption");
            Undo.RecordObjects(new UnityEngine.Object[]{done, done.rectTransform}, "Name the preparation exit action");
            done.text = "Hazırlığı bitir"; done.fontSizeMax = 19; done.fontSizeMin = 16;
            done.rectTransform.offsetMin = new Vector2(-43, -16); done.rectTransform.offsetMax = new Vector2(72, 16);
            var icon = Find("PreparationDone").Find("AD · caption icon") as RectTransform;
            if (icon) { Undo.RecordObject(icon, "Keep completion icon inside the dock"); icon.offsetMin = new Vector2(-72, -12); icon.offsetMax = new Vector2(-48, 12); }
            // Extend the existing scene-owned hints; ReadingFree3D already preserves KKTC labels.
            var body = Flow.GetComponents<ScriptMachine>().Single(m => m.graph.title == "Deprem etkileşimi · bedenler, kadraj ve sarsıntı");
            ConfigureGestureHints(body);
            var label = Find("KKTC_Preparation_action").GetComponent<TMP_Text>();
            foreach (var pair in new[]{("", YanYanaTapNavigationAuthoring.PreparationHint), ("bag", "Eşyayı çantaya sürükle"), ("bagfit", "Fermuarı iz boyunca sürükle"), ("map", "Aile taşını açık yoldan sürükle")})
            {
                var branch = g.Branch(path, g.Binary<And>(preparing, g.Binary<Equal>(g.Var("Workspace", Flow), pair.Item1)));
                g.Set(branch.ifTrue, typeof(TMP_Text), "text", label, pair.Item2);
                path = branch.ifFalse;
            }
            g.Dirty();
            var blends = Camera.main.GetComponent<CinemachineBrain>().CustomBlends;
            YanYanaMapPresentationAuthoring.ShowReturnAfterMap(Flow);
            Undo.RecordObject(blends, "Keep room transitions out of walls");
            blends.CustomBlends = blends.CustomBlends.Where(b => b.From != name && b.To != name).Concat(new[]{
                new CinemachineBlenderSettings.CustomBlend{From=name,To="**ANY CAMERA**",Blend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0)},
                new CinemachineBlenderSettings.CustomBlend{From="**ANY CAMERA**",To=name,Blend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0)}
            }).ToArray();
            EditorUtility.SetDirty(blends); AssetDatabase.SaveAssetIfDirty(blends);
            ConfineOverview();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Inspect();
        }

        [MenuItem("Tools/Yan Yana/Art/Keep Ada Inside The Home Frame")]
        static void RepairFollowEdges()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Open Adventure in Edit mode before authoring.");
            ConfineOverview();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
        }

        internal static void ConfigureGestureHints(ScriptMachine body)
        {
            var g = new YanYanaGraphAuthor(body);
            if (g.Graph.variables.IsDefined("ExclusiveGestureHints")) return;
            Undo.RecordObject(body, "Give each activity one gesture hint");
            var switches = g.Graph.units.OfType<InvokeMember>().Where(u => u.member.name == "SetActive").ToArray();
            var preparation = Find("KKTC_Preparation_action").gameObject;
            var generic = Find("Zemine dokun · birlikte yürü").gameObject;
            var quake = Find("KKTC_Quake_gesture").gameObject;
            bool Targets(InvokeMember unit, GameObject target) => Equals(YanYanaActivityPresentation.Constant(unit.target), target);
            var quakeOwnsHint = switches.Single(u => Targets(u, quake)).inputParameters[0].connection.source;
            var prepSwitch = switches.Single(u => Targets(u, preparation) && u.inputParameters[0].hasValidConnection);
            var workspace = g.Var("Workspace");
            object prepWorkspace = false;
            foreach (string name in new[] { "", "bag", "bagfit", "map", "flashlight", "radio", "supplyWater", "supplyFood" })
                prepWorkspace = g.Binary<Or>(prepWorkspace, g.Binary<Equal>(workspace, name));
            var preparing = g.Binary<And>(g.Binary<Equal>(g.Var("Phase"), 0), g.Binary<Equal>(g.Var("IntroDone"), 1));
            var prepOwnsHint = g.Binary<And>(preparing, prepWorkspace);
            g.Replace(prepSwitch.inputParameters[0], prepOwnsHint);
            // The generic label also owns the accessibility caption nested under it.
            var showGeneric = g.Negate(g.Binary<Or>(quakeOwnsHint, prepOwnsHint));
            foreach (var unit in switches.Where(u => Targets(u, generic) && u.inputParameters[0].hasValidConnection))
                g.Replace(unit.inputParameters[0], showGeneric);
            g.Graph.variables.Set("ExclusiveGestureHints", true);
            g.Dirty();
        }

        static void ConfineOverview()
        {
            var machine = Flow.GetComponents<ScriptMachine>().Single(m => m.graph.title == "Ev hazırlığı · açık kadraj ve dokunma alanı");
            if (machine.graph.variables.IsDefined("HomeOrthoOverviewV2")) return;
            var view = Find("Ev hazırlığı · açık oyun alanı").GetComponent<CinemachineCamera>();
            var brain = Camera.main.GetComponent<CinemachineBrain>();
            Undo.RecordObjects(new UnityEngine.Object[]{machine, view, view.transform, brain}, "Confine the whole room view to the apartment floor");
            var lens = view.Lens; lens.ModeOverride = LensSettings.OverrideModes.Orthographic; lens.OrthographicSize = 2.5f; view.Lens = lens;
            var overrideMode = brain.LensModeOverride; overrideMode.Enabled = true; overrideMode.DefaultMode = LensSettings.OverrideModes.Perspective; brain.LensModeOverride = overrideMode;
            var g = new YanYanaGraphAuthor(machine);
            object Value(ValueInput p) => p.hasValidConnection && p.connection.source.unit is Literal l ? l.value : p.unit.defaultValues.TryGetValue(p.key, out var v) ? v : null;
            void Rebind(ValueInput p, object value) { if (p.hasValidConnection) machine.graph.valueConnections.Remove(p.connection); g.Bind(p, value); }
            if (machine.graph.variables.IsDefined("HomeOrthoOverviewV1"))
            {
                var limit = machine.graph.units.OfType<ScalarSubtract>().Single(u =>
                    Value(u.valueInputs.ElementAt(0)) is float bound && Mathf.Approximately(bound,3.78f) &&
                    u.valueInputs.ElementAt(1).hasValidConnection && u.valueInputs.ElementAt(1).connection.source.unit is ScalarDivide depth &&
                    Value(depth.valueInputs.ElementAt(1)) is float sine && Mathf.Approximately(sine,Mathf.Sin(60f*Mathf.Deg2Rad)));
                Rebind(limit.valueInputs.ElementAt(0),5.25f);
                machine.graph.variables.Set("HomeOrthoOverviewV2",true);g.Dirty();return;
            }
            object Add(object a, object b) => g.Binary<ScalarSubtract>(a,g.Binary<ScalarMultiply>(b,-1f));
            object Clamp(object value, object low, object high) => g.Call(typeof(Mathf), "Clamp", null, new[]{typeof(float),typeof(float),typeof(float)}, value, low, high).result;
            var screenRatio = g.Binary<ScalarDivide>(g.Get(typeof(Screen), "height"), g.Get(typeof(Screen), "width"));
            var aspectFactor = g.Call(typeof(Mathf), "Max", null, new[]{typeof(float),typeof(float)}, 1f, g.Binary<ScalarMultiply>(screenRatio,9f/16f)).result;
            var size = g.Binary<ScalarMultiply>(2.5f,aspectFactor);
            var halfWidth = g.Binary<ScalarDivide>(size,g.Binary<ScalarMultiply>(screenRatio,.65f));
            var halfDepth = g.Binary<ScalarDivide>(size,Mathf.Sin(60f*Mathf.Deg2Rad));
            var actor = All<Deprem.Story.StoryPlayerMovement>().Single(m => m.name == "Ada").transform;
            var position = g.Get(typeof(Transform),"position",actor);
            var x = Clamp(Add(g.Get(typeof(Vector3),"x",position),.6f), Add(-3.78f,halfWidth),g.Binary<ScalarSubtract>(3.78f,halfWidth));
            // The north wall closes the room up to 3 m high. Include shelf-height
            // objects above the floor's projected edge without looking over that wall.
            var centerZ = Clamp(Add(g.Get(typeof(Vector3),"z",position),.6f),Add(-3.78f,halfDepth),g.Binary<ScalarSubtract>(5.25f,halfDepth));
            var z = g.Binary<ScalarSubtract>(centerZ,5.6f/Mathf.Tan(60f*Mathf.Deg2Rad));
            var target = g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},
                g.Call(typeof(Vector3),"op_Multiply",null,new[]{typeof(Vector3),typeof(float)},Vector3.right,x).result,
                g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},Vector3.up*5.6f,
                    g.Call(typeof(Vector3),"op_Multiply",null,new[]{typeof(Vector3),typeof(float)},Vector3.forward,z).result).result).result;
            var positionSetter = machine.graph.units.OfType<SetMember>().Single(s=>s.member.name=="position" && Value(s.target) as Transform==view.transform);
            // Actor navigation already moves smoothly; using the confined target directly
            // also keeps the first frame of an aspect change inside the floor boundary.
            Rebind(positionSetter.input,target);
            var previousLens = machine.graph.units.OfType<SetMember>().Single(s=>s.member.name=="FieldOfView");
            var ortho = g.Add(new SetMember(new Member(typeof(LensSettings),"OrthographicSize")){chainable=true});
            g.Bind(ortho.target,g.Get(typeof(CinemachineCamera),"Lens",view));g.Bind(ortho.input,size);
            foreach (var connection in machine.graph.controlConnections.Where(c=>c.source.unit==previousLens || c.destination.unit==previousLens).ToArray())
            {
                machine.graph.controlConnections.Remove(connection);
                g.Link(connection.source.unit==previousLens ? ortho.assigned : connection.source, connection.destination.unit==previousLens ? ortho.assign : connection.destination);
            }
            foreach (var connection in machine.graph.valueConnections.Where(c=>c.source==previousLens.targetOutput).ToArray()) Rebind(connection.destination,ortho.targetOutput);
            foreach (var connection in machine.graph.valueConnections.Where(c=>c.source.unit==previousLens || c.destination.unit==previousLens).ToArray()) machine.graph.valueConnections.Remove(connection);
            machine.graph.units.Remove(previousLens);
            view.transform.SetPositionAndRotation(new Vector3(1.6165f,5.6f,-4.126f),Quaternion.Euler(60,0,0));
            machine.graph.variables.Set("HomeOrthoOverviewV1",true);machine.graph.variables.Set("HomeOrthoOverviewV2",true);g.Dirty();EditorUtility.SetDirty(view);EditorUtility.SetDirty(brain);
        }

        [MenuItem("Tools/Yan Yana/QA/Probe The Home Exit Frame")]
        static void ProbeExitFrame()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Probe in Edit mode.");
            var go = new GameObject("Temporary home boundary probe") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>(); camera.enabled = false;
            var lines = new List<string>();
            try
            {
                foreach (int height in new[]{960,1170,1200})
                foreach (var sample in new[]{("door",new Vector3(-2.036f,0,-2.991f)),("shelf",new Vector3(2.55f,0,2.65f)),("west",new Vector3(-3.2f,0,0)),("south",new Vector3(0,0,-3.2f))})
                {
                    float aspectFactor = (float)height / 960;
                    camera.aspect = 540f / (height * .65f);
                    camera.orthographic = true; camera.orthographicSize = 2.5f * aspectFactor;
                    float halfWidth = camera.orthographicSize * camera.aspect, halfDepth = camera.orthographicSize / Mathf.Sin(60f*Mathf.Deg2Rad);
                    float cameraX = Mathf.Clamp(sample.Item2.x+.6f,-3.78f+halfWidth,3.78f-halfWidth);
                    float centerZ = Mathf.Clamp(sample.Item2.z+.6f,-3.78f+halfDepth,5.25f-halfDepth);
                    camera.transform.SetPositionAndRotation(new Vector3(cameraX,5.6f,centerZ-5.6f/Mathf.Tan(60f*Mathf.Deg2Rad)),Quaternion.Euler(60,0,0));
                    lines.Add("VIEW " + sample.Item1 + " 540x" + height + " pos=" + camera.transform.position + " orthographicSize=" + camera.orthographicSize);
                    if (sample.Item1=="shelf") lines.Add("FIRST AID viewport="+camera.WorldToViewportPoint(Find("Odada bulunacak · FirstAid").GetComponent<Collider>().bounds.center).ToString("F3"));
                    for (int y = 0; y <= 8; y++) for (int x = 0; x <= 8; x++)
                    {
                        var ray = camera.ViewportPointToRay(new Vector3(.01f + .98f*x/8, .01f + .98f*y/8, 0));
                        var hits = Physics.RaycastAll(ray,70).OrderBy(h=>h.distance).ToArray();
                        if (hits.Length == 0 || Mathf.Abs(hits[0].point.x)>3.98f || Mathf.Abs(hits[0].point.z)>3.98f)
                            lines.Add("EDGE " + x + "," + y + " " + string.Join(" | ", hits.Take(3).Select(h=>h.collider.name + " " + h.point.ToString("F4") + " trigger=" + h.collider.isTrigger)));
                    }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
            File.WriteAllLines(Evidence + "/exit-boundary-probe.txt", lines);
        }

        static void SetShot(string key, Vector3 focus, float pitch, float yaw, float distance, float fov)
        {
            var camera = Find("Yakından incele · " + key).GetComponent<CinemachineCamera>();
            Undo.RecordObjects(new UnityEngine.Object[]{camera, camera.transform}, "Keep the whole work surface clear");
            var angle = Quaternion.Euler(pitch, yaw, 0);
            camera.transform.SetPositionAndRotation(focus - angle * Vector3.forward * distance, angle);
            var lens = camera.Lens; lens.FieldOfView = fov; camera.Lens = lens;
            foreach (var machine in Flow.GetComponents<ScriptMachine>().Where(m => m.graph.title == "Çentik ve sistem çubuklarından uzak arayüz"))
            {
                var graph = machine.graph;
                object Input(ValueInput port) => port.hasValidConnection ? port.connection.source.unit is Literal l ? l.value : (object)port.connection.source : port.unit.defaultValues.TryGetValue(port.key, out var value) ? value : null;
                var setter = graph.units.OfType<SetMember>().Single(u => u.member.name == "Lens" && Input(u.target) as UnityEngine.Object == camera);
                var dependencies = new HashSet<IUnit>();
                void Visit(IUnit unit) { foreach (var link in graph.valueConnections.Where(c => c.destination.unit == unit)) if (dependencies.Add(link.source.unit)) Visit(link.source.unit); }
                Visit(setter); Undo.RecordObject(machine, "Preserve the task framing on taller phones");
                foreach (var multiply in dependencies.OfType<ScalarMultiply>()) foreach (string portKey in multiply.defaultValues.Keys.ToArray())
                    if (multiply.defaultValues[portKey] is float v && v > .25f && v < .8f && Mathf.Abs(v-9f/16f) > .001f) multiply.defaultValues[portKey] = Mathf.Tan(fov*.5f*Mathf.Deg2Rad);
                foreach (var literal in dependencies.OfType<Literal>())
                    if (literal.value is float v && v > .25f && v < .8f && Mathf.Abs(v-9f/16f) > .001f) literal.value = Mathf.Tan(fov*.5f*Mathf.Deg2Rad);
                EditorUtility.SetDirty(machine);
            }
        }

        [MenuItem("Tools/Yan Yana/QA/Finalize Home Framing Review")]
        static void FinalizeReview()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Finish the review first.");
            // Reflection-based collider inspection invokes Collider.material and creates an
            // instance. These two colliders originally used Unity's default material.
            foreach (string name in new[]{"Aile çantası", "Odada bulunacak · FamilyCard"})
            {
                var collider = Find(name).GetComponent<Collider>(); var material = collider.sharedMaterial;
                if (material && material.name == "" && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(material)))
                {
                    Undo.RecordObject(collider, "Remove inspection-created physics material");
                    collider.sharedMaterial = null; Undo.DestroyObjectImmediate(material);
                }
            }
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene()); Inspect();
        }

        [MenuItem("Tools/Yan Yana/QA/Inspect Home Framing")]
        public static void Inspect()
        {
            Directory.CreateDirectory(Evidence);
            var lines = new List<string> { "Play=" + EditorApplication.isPlaying + " Screen=" + Screen.width + "x" + Screen.height };
            foreach (var v in Variables.Object(Flow).Where(v => new[]{"Phase", "Workspace", "Busy", "Paused", "IntroDone"}.Contains(v.name))) lines.Add(v.name + "=" + v.value);
            var camera = Camera.main;
            var brain = camera.GetComponent<CinemachineBrain>();
            lines.Add("LIVE " + brain.ActiveVirtualCamera?.Name + " pos=" + camera.transform.position + " angles=" + camera.transform.eulerAngles + " fov=" + camera.fieldOfView);
            foreach (var c in All<CinemachineCamera>().Where(c => c.name.Contains("yanında") || c.name.Contains("gezin") || new[]{"bag", "bagfit", "flashlight", "radio", "map", "supplyWater", "supplyFood"}.Any(k => c.name == "Yakından incele · " + k)))
                lines.Add("CAM " + c.name + " active=" + c.gameObject.activeSelf + " pos=" + c.transform.position.ToString("F3") + " euler=" + c.transform.eulerAngles.ToString("F3") + " fov=" + c.Lens.FieldOfView + " mode=" + c.Lens.ModeOverride + " follow=" + c.Follow + " aim=" + c.LookAt);
            foreach (var t in All<Transform>().Where(t => t.name.StartsWith("Anchor_") || t.name.StartsWith("Approach_") || new[]{"Ada", "Efe", "Derya", "Emre", "Aile çantası", "Pilli fener", "Workbench_Top", "PackingBench_Pad", "Düzenleme bezi", "Hazırlanabilir raf", "Hazırlanabilir dolap", "Ailece denenen resimli mahalle planı"}.Contains(t.name)))
                lines.Add("OBJECT " + t.name + " position=" + t.position.ToString("F3") + " scale=" + t.lossyScale.ToString("F3"));
            foreach (var t in All<RectTransform>().Where(t => new[]{"ActivityBack", "PreparationDone", "RotateItem", "Tek amaç", "Hareket ipucu", "Kısa konuşma", "Hint"}.Contains(t.name)))
            {
                var corners = new Vector3[4]; t.GetWorldCorners(corners);
                lines.Add("UI " + t.name + " active=" + t.gameObject.activeSelf + " anchors=" + t.anchorMin + "/" + t.anchorMax + " offsets=" + t.offsetMin + "/" + t.offsetMax + " corners=" + string.Join("/", corners.Select(p => p.ToString("F1"))));
                foreach (var label in t.GetComponentsInChildren<TMP_Text>(true)) lines.Add("  label " + label.name + "=" + label.text + " enabled=" + label.enabled + " active=" + label.gameObject.activeSelf);
            }
            File.WriteAllLines(Evidence + "/state.txt", lines);
        }
    }

    public static partial class YanYanaPhysicalQA
    {
        static string homeFrames;
        [MenuItem("Tools/Yan Yana/QA/Review Home Framing From Edit Mode")]
        static void BeginHomeFramingReview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start in Edit mode.");
            BackupSafetyPreferences(); YanYanaQA.SetGameView(540, 960); SessionState.SetBool("HomeFraming.Auto", true); EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] static void HomeFramingReviewRegistration()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool("HomeFraming.Auto", false))
                    EditorApplication.delayCall += () => StartPhysicalCheck(HomeFramingJourney(), "home-framing-review");
                if (state == PlayModeStateChange.EnteredEditMode) SessionState.SetBool("HomeFraming.Auto", false);
            };
        }
        static void HomeFrame(string name)
        {
            YanYanaHomeFraming.Inspect();
            File.Copy(YanYanaHomeFraming.Evidence + "/state.txt", homeFrames + "/" + name + ".txt", true);
            ScreenCapture.CaptureScreenshot(homeFrames + "/" + name + ".png");
            File.AppendAllText(physicalCheckReport, "FRAME " + name + "\n");
        }
        static void HomeCheck(bool ok, string message)
        {
            File.AppendAllText(physicalCheckReport, (ok ? "PASS " : "FAIL ") + message + "\n");
            if (!ok) { HomeFrame("failure"); throw new InvalidOperationException(message); }
        }
        static PointerEventData HomeHit(GameObject target)
        {
            Vector3 point;
            var rect = target.transform as RectTransform;
            if (rect) point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            else point = Camera.main.WorldToScreenPoint(target.GetComponent<Collider>() ? target.GetComponent<Collider>().bounds.center : target.transform.position);
            var data = new PointerEventData(EventSystem.current) { position = point, pressPosition = point, pointerId = -1, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(data, hits);
            var first = hits.FirstOrDefault();
            bool reachable = first.gameObject && (ExecuteEvents.GetEventHandler<IPointerClickHandler>(first.gameObject) == target || ExecuteEvents.GetEventHandler<IPointerDownHandler>(first.gameObject) == target || ExecuteEvents.GetEventHandler<IDragHandler>(first.gameObject) == target);
            HomeCheck(point.x > 8 && point.x < Screen.width - 8 && point.y > 8 && point.y < Screen.height - 8 && reachable,
                "Visible pointer target " + target.name + " at " + point + " first=" + (first.gameObject ? first.gameObject.name : "none") + " screen=" + Screen.width + "x" + Screen.height);
            data.pointerCurrentRaycast = data.pointerPressRaycast = first; data.pointerPress = target; data.pointerDrag = target;
            return data;
        }
        static void HomeClick(string name)
        {
            var target = Find(name); var data = HomeHit(target);
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
        }
        static IEnumerable<object> HomeDrag(GameObject target, Vector3 destination, float duration = .65f, PointerEventData press = null)
        {
            var data = press ?? HomeHit(target); var start = data.position; var end = (Vector2)Camera.main.WorldToScreenPoint(destination);
            ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler); ExecuteEvents.Execute(target, data, ExecuteEvents.initializePotentialDrag);
            ExecuteEvents.Execute(target, data, ExecuteEvents.beginDragHandler);
            double began = EditorApplication.timeSinceStartup;
            while (EditorApplication.timeSinceStartup - began < duration)
            {
                var next = Vector2.Lerp(start, end, (float)(EditorApplication.timeSinceStartup - began) / duration);
                data.delta = next - data.position; data.position = next; ExecuteEvents.Execute(target, data, ExecuteEvents.dragHandler); yield return null;
            }
            data.delta = end - data.position; data.position = end; ExecuteEvents.Execute(target, data, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(target, data, ExecuteEvents.endDragHandler); ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
            foreach (var f in FramesFor(.3f)) yield return f;
        }
        static void HomeFloorSpace()
        {
            int available = 0, total = 0;
            var firstHits = new Dictionary<string,int>();
            for (int y = 3; y <= 8; y++) for (int x = 1; x <= 9; x++)
            {
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = new Vector2(Screen.width*x/10f, Screen.height*y/10f) }, hits);
                var handler = hits.Count == 0 ? null : ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject);
                if (handler && handler.name.StartsWith("COLLIDER_Floor")) available++; total++;
                string name = hits.Count > 0 ? hits[0].gameObject.name : "(outside)";
                firstHits.TryGetValue(name,out var count); firstHits[name]=count+1;
            }
            File.AppendAllText(physicalCheckReport,"Floor input sample: "+string.Join(", ",firstHits.Select(p=>p.Key+"="+p.Value))+"\n");
            HomeCheck(available >= 8, "Open walking space " + available + "/" + total + " screen samples");
        }
        static IEnumerable<object> HomeOpen(string name, string workspace)
        {
            foreach(var f in HomeWalkNear(name)) yield return f;
            HomeClick(name);
            foreach (var f in WaitPhysical(() => ReadyIn(workspace), "Walk and open " + name)) yield return f;
            foreach (var f in FramesFor(.8f)) yield return f;
            HomeFrame(workspace + "-open"); foreach (var f in FramesFor(.4f)) yield return f;
        }
        static IEnumerable<object> HomeLeave()
        {
            HomeClick("ActivityBack");
            foreach (var f in WaitPhysical(() => ReadyIn(""), "Return to the open room")) yield return f;
            foreach (var f in FramesFor(.6f)) yield return f;
            HomeWalkingView();
        }
        static IEnumerable<object> HomeWalkNear(string name)
        {
            var targetObject=Find(name);
            bool CanTouch()
            {
                var at=Camera.main.WorldToScreenPoint(targetObject.GetComponent<Collider>()?targetObject.GetComponent<Collider>().bounds.center:targetObject.transform.position);
                if(at.x<10||at.x>Screen.width-10||at.y<Screen.height*.21f||at.y>Screen.height*.85f)return false;
                var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=at},hits);
                return hits.Count>0&&(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject)==targetObject||ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)==targetObject);
            }
            if(CanTouch())yield break;
            string anchor=name=="Aile çantası"?"Approach_Bag":name=="Pilli fener"?"Approach_Flashlight":name=="Ayarlanabilir radyo"?"Approach_Radio":name=="Ailecek denenen resimli mahalle planı"?"Approach_FamilyMap":name.StartsWith("Odada bulunacak · ")?"Approach_Collect_"+name.Substring("Odada bulunacak · ".Length):null;
            if(anchor==null) yield break;
            foreach(var f in HomeWalkTo(Find(anchor).transform.position,CanTouch)) yield return f;
        }
        static IEnumerable<object> HomeWalkTo(Vector3 goal,Func<bool> targetVisible=null,Func<GameObject,bool> walkable=null)
        {
            var actor=Find("Ada").GetComponent<UnityEngine.AI.NavMeshAgent>();
            float Cost(Vector3 from,Vector3 to)
            {
                var path=new UnityEngine.AI.NavMeshPath();
                if(!UnityEngine.AI.NavMesh.CalculatePath(from,to,UnityEngine.AI.NavMesh.AllAreas,path)||path.status!=UnityEngine.AI.NavMeshPathStatus.PathComplete)return float.PositiveInfinity;
                float sum=0;for(int i=1;i<path.corners.Length;i++)sum+=Vector3.Distance(path.corners[i-1],path.corners[i]);return sum;
            }
            for(int step=0;step<20 && Vector3.Distance(actor.transform.position,goal)>.42f;step++)
            {
                if(targetVisible?.Invoke()==true)yield break;
                PointerEventData chosen=null;RaycastResult selected=default;float best=Cost(actor.transform.position,goal)-.15f;
                var points=new List<Vector2>{Camera.main.WorldToScreenPoint(goal)};
                // Sample the actual path as well as the screen. A coarse screen grid can
                // miss the visible floor strip between the sofa and the coffee table.
                var route = new UnityEngine.AI.NavMeshPath();
                if (UnityEngine.AI.NavMesh.CalculatePath(actor.transform.position, goal, UnityEngine.AI.NavMesh.AllAreas, route))
                    for (int segment = 1; segment < route.corners.Length; segment++)
                    {
                        int samples = Mathf.CeilToInt(Vector3.Distance(route.corners[segment - 1], route.corners[segment]) / .15f);
                        for (int s = 1; s <= samples; s++) points.Add(Camera.main.WorldToScreenPoint(Vector3.Lerp(route.corners[segment - 1], route.corners[segment], (float)s / samples)));
                    }
                for(int y=9;y<=33;y++)for(int x=1;x<=23;x++)points.Add(new Vector2(Screen.width*x/24f,Screen.height*y/40f));
                foreach(var point in points)
                {
                    if(point.x<1||point.x>=Screen.width-1||point.y<1||point.y>=Screen.height-1)continue;
                    if(walkable==null&&(point.x<12||point.x>Screen.width-12||point.y<Screen.height*.22f||point.y>Screen.height*.83f))continue;
                    var data=new PointerEventData(EventSystem.current){position=point,pressPosition=point,pointerId=-1,button=PointerEventData.InputButton.Left};
                    var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(data,hits);if(hits.Count==0)continue;
                    var hit=hits[0];if(!(walkable?.Invoke(hit.gameObject)??hit.gameObject.name=="COLLIDER_Floor"))continue;
                    if(!UnityEngine.AI.NavMesh.SamplePosition(hit.worldPosition,out var nav,.12f,UnityEngine.AI.NavMesh.AllAreas))continue;
                    float remaining=Cost(nav.position,goal);if(remaining>=best||float.IsInfinity(Cost(actor.transform.position,nav.position)))continue;
                    best=remaining;chosen=data;selected=hit;
                }
                HomeCheck(chosen!=null,"Visible floor route toward "+goal);
                chosen.pointerCurrentRaycast=chosen.pointerPressRaycast=selected;
                ExecuteEvents.Execute(selected.gameObject,chosen,ExecuteEvents.pointerDownHandler);
                var destination=selected.worldPosition;destination.y=actor.transform.position.y;
                foreach(var f in WaitPhysical(()=>Vector3.Distance(actor.transform.position,destination)<.40f,"Walk using the visible floor",18))yield return f;
                foreach(var f in FramesFor(.65f))yield return f;
            }
            HomeCheck(targetVisible?.Invoke()==true||Vector3.Distance(actor.transform.position,goal)<.5f,"Interior walk reached the visible target near "+goal);
        }
        static void HomeWalkingView()
        {
            CheckPerspective(24);
            var camera = Camera.main;
            var navigator = Find("Ada").GetComponentInChildren<Animator>();
            var head = camera.WorldToViewportPoint(navigator.GetBoneTransform(HumanBodyBones.Head).position);
            HomeCheck(head.z > 0 && head.x > .06f && head.x < .94f && head.y > .24f && head.y < .83f,
                "Ada is inside the walking frame at " + head.ToString("F3"));
            HomeFloorSpace();
        }
        static void HomeActorFrame()
        {
            var actor = YanYanaHomeFraming.All<Deprem.Story.StoryPlayerMovement>().Single(m => m.name == "Ada").transform;
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            int points = 0;
            void Project(Vector3 world)
            {
                var p = Camera.main.WorldToViewportPoint(world);
                min = Vector2.Min(min, p); max = Vector2.Max(max, p); points++;
            }
            void Include(Transform t, Mesh mesh)
            {
                foreach (var vertex in mesh.vertices)
                    Project(t.TransformPoint(vertex));
            }
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s => s.enabled))
            {
                // Use bind matrices directly: imported rig scale makes BakeMesh's local
                // space ambiguous for these authored character assets.
                var mesh = skin.sharedMesh; var vertices = mesh.vertices; var weights = mesh.boneWeights;
                var matrices = skin.bones.Select((bone,i) => bone.localToWorldMatrix * mesh.bindposes[i]).ToArray();
                for (int i = 0; i < vertices.Length; i++)
                {
                    var w = weights[i]; var p = vertices[i];
                    Project(matrices[w.boneIndex0].MultiplyPoint3x4(p)*w.weight0 + matrices[w.boneIndex1].MultiplyPoint3x4(p)*w.weight1 + matrices[w.boneIndex2].MultiplyPoint3x4(p)*w.weight2 + matrices[w.boneIndex3].MultiplyPoint3x4(p)*w.weight3);
                }
            }
                foreach (var filter in actor.GetComponentsInChildren<MeshFilter>())
                {
                    var renderer = filter.GetComponent<MeshRenderer>();
                    if (!renderer || !renderer.enabled || !filter.sharedMesh) continue;
                    if (filter.sharedMesh.isReadable) Include(filter.transform, filter.sharedMesh);
                    else
                    {
                        var b = renderer.bounds;
                        for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) for (int z = -1; z <= 1; z += 2)
                            Project(b.center + Vector3.Scale(b.extents, new Vector3(x, y, z)));
                    }
                }
            HomeCheck(points > 0 && max.x-min.x > .03f && max.y-min.y > .07f && min.x >= .005f && max.x <= .995f && min.y >= .005f && max.y <= .995f,
                "Ada's visible geometry fits the playable viewport: " + min.ToString("F3") + " to " + max.ToString("F3") + "; vertices=" + points);
        }
        static IEnumerable<object> HomeFramingJourney()
        {
            homeFrames = YanYanaHomeFraming.Evidence + "/run-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"); Directory.CreateDirectory(homeFrames);
            try
            {
                var previous = Flow; New(); yield return null;
                foreach (var f in WaitPhysical(() => Flow != previous && ReadyIn(""), "New preparation")) yield return f;
                foreach (var f in EnterFamilyPreparation()) yield return f;
                foreach (var f in WaitPhysical(() => State("IntroDone") == 1 && ReadyIn(""), "Opening completed")) yield return f;
                foreach(var f in FramesFor(.25f))yield return f;
                HomeCheck(!Find("Efe’nin minder geçidi").activeSelf,"Finished carrying course is cleared from the room");
                foreach (int height in new[]{960,1170,1200})
                {
                    YanYanaQA.SetGameView(540, height); foreach (var f in FramesFor(.9f)) yield return f;
                    HomeFrame("room-540x" + height); HomeFloorSpace();
                    HomeWalkingView();
                    foreach (var f in FramesFor(.4f)) yield return f;
                }
                YanYanaDeliveryTools.StartRecording(720, 1280); foreach (var f in FramesFor(1)) yield return f;
                HomeFrame("room"); HomeFloorSpace(); foreach (var f in FramesFor(1)) yield return f;
                foreach (var f in HomeOpen("Aile çantası", "bag")) yield return f;
                HomeHit(Find("Çantayı kapatma tokası")); foreach (var f in HomeLeave()) yield return f;
                foreach (var f in HomeOpen("Pilli fener", "flashlight")) yield return f;
                var c = Find("Anchor_FlashlightWork").transform.position + Vector3.up * .04f;
                foreach (var f in HomeDrag(Find("Kaydırılabilir pil kapağı"), c + new Vector3(.21f, .068f, -.04f))) yield return f;
                foreach (var f in HomeDrag(Find("AA pil 1"), c + new Vector3(-.031f, .035f, -.028f))) yield return f;
                foreach (var f in HomeDrag(Find("AA pil 2"), c + new Vector3(.031f, .035f, -.028f))) yield return f;
                foreach (var f in HomeDrag(Find("Kaydırılabilir pil kapağı"), c + new Vector3(0, .068f, -.018f))) yield return f;
                HomeClick("Gerçek açma anahtarı"); HomeCheck(State("FlashlightReady") == 1, "Flashlight is powered through visible controls"); HomeFrame("flashlight-ready");
                foreach (var f in HomeLeave()) yield return f;
                foreach (var f in HomeOpen("Ayarlanabilir radyo", "radio")) yield return f;
                var dial = Find("Frekans düğmesi"); foreach (var f in HomeDrag(dial, RadioDragDestination(dial))) yield return f;
                HomeCheck(State("RadioReady") == 1, "Radio tuned through the visible dial"); HomeFrame("radio-ready"); foreach (var f in HomeLeave()) yield return f;
                foreach (string key in new[]{"Water", "Food"})
                {
                    foreach (var f in HomeOpen("Odada bulunacak · " + key, "supply" + key)) yield return f;
                    var root = Find("Ambalaj incelemesi · " + key).transform;
                    Click(Package(key,1));
                    var good = Find("İncelenen " + key + " 1");
                    foreach (var f in HomeDrag(good, root.position + new Vector3(0, good.transform.position.y - root.position.y, -.34f))) yield return f;
                    foreach (var f in WaitPhysical(() => ReadyIn("") && State("Found." + key) == 1, "Select " + key)) yield return f;
                    foreach (var f in FramesFor(.6f)) yield return f;
                }
                foreach (string key in new[]{"FirstAid", "Blanket", "FamilyCard", "Whistle", "ComfortFox"})
                {
                    foreach(var f in HomeWalkNear("Odada bulunacak · " + key))yield return f;
                    HomeClick("Odada bulunacak · " + key);
                    if(key=="Blanket")foreach(var f in CompleteBlanketFolding())yield return f;
                    foreach (var f in WaitPhysical(() => State("Found." + key) == 1 && ReadyIn(""), "Collect " + key)) yield return f;
                    foreach (var f in FramesFor(.5f)) yield return f;
                }
                foreach (var f in HomeOpen("Ailecek denenen resimli mahalle planı", "map")) yield return f;
                var map = Find("Ailecek denenen resimli mahalle planı").transform.position;
                foreach (int cell in new[]{3, 6, 7, 10, 11}) foreach (var f in HomeDrag(Find("Haritadaki aile taşı"), map + new Vector3(cell % 3 * .22f, .065f, cell / 3 * .22f))) yield return f;
                HomeCheck(State("FamilyPlan") == 1, "The whole family map remains usable"); foreach (var f in HomeLeave()) yield return f;
                foreach (var f in HomeOpen("Aile çantası", "bag")) yield return f;
                var origin = Find("Anchor_BagWork").transform.position + new Vector3(-.2375f, .083f, -.13f);
                foreach (var item in new[]{("Radio",0,0,3,2),("FirstAid",3,0,2,2),("Blanket",0,2,2,2),("Water",2,2,1,3),("Flashlight",3,2,1,2),("Food",0,4,2,1),("ComfortFox",4,2,1,2),("FamilyCard",0,5,1,1),("Whistle",1,5,1,1)})
                {
                    foreach (var f in HomeDrag(Find("Yerleşim · " + item.Item1), origin + new Vector3((item.Item2 + item.Item4*.5f)*.095f, 0, (item.Item3 + item.Item5*.5f)*.095f))) yield return f;
                    HomeCheck(State("Pack." + item.Item1 + ".X") == item.Item2, "Pack " + item.Item1);
                }
                HomeFrame("bag-packed");foreach(var f in FramesFor(.5f))yield return f; HomeClick("Çantayı kapatma tokası");
                foreach (var f in WaitPhysical(() => ReadyIn("bagfit"), "Fitting view")) yield return f;
                foreach (var f in FramesFor(1)) yield return f; HomeFrame("bagfit-open");
                foreach (var f in CompleteBackpackFitting()) yield return f;
                HomeCheck(State("BagReady") == 1, "Bag zips, fits and carries successfully");
                foreach (var f in FramesFor(.8f)) yield return f;
                HomeFrame("carried-room"); HomeActorFrame(); HomeWalkingView();
                foreach (int height in new[]{960,1170,1200})
                {
                    YanYanaQA.SetGameView(540, height); foreach (var f in FramesFor(.6f)) yield return f;
                    HomeActorFrame(); HomeWalkingView(); HomeFrame("carried-540x" + height);
                    foreach (var f in FramesFor(.3f)) yield return f;
                }
                YanYanaDeliveryTools.StopRecording();
            }
            finally
            {
                YanYanaDeliveryTools.StopRecording();
                string folder = homeFrames;
                EditorApplication.delayCall += () => { File.Copy(physicalCheckReport, folder + "/test-log.txt", true); if (SessionState.GetBool("HomeFraming.Auto", false)) EditorApplication.isPlaying = false; };
            }
        }
    }
}
