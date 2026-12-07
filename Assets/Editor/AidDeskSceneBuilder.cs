using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Deprem.EditorTools;
using Deprem.Minigames;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Editor-only authoring. Gameplay is serialized into the existing session manager.</summary>
public static class AidDeskSceneBuilder
{
    public const string ScenePath = "Assets/Scenes/Minigame_AidDesk.unity";
    const string Art = "Assets/Story/Generated/AidDesk";
    const string Cast = "Assets/Story/Art/Esik/ApprovedFamily";
    const string DeskArt = "Assets/Story/Art/AidDesk";
    const string Garden = "Assets/Story/Art/Esik/Garden/";
    static Color Ink => MobileVisualStandard.Ink;
    static Color Cream => MobileVisualStandard.Cream;
    static Color Gold => MobileVisualStandard.Gold;
    static readonly string[] ItemIds = { "water", "food", "blanket", "powerbank" };
    static readonly string[] ItemLabels = { "Su", "Gıda", "Battaniye", "Powerbank" };
    static readonly string[] ItemModels = { "Water", "Food", "Blanket", "PocketCharger" };
    const string AdventureArt = "Assets/YanYana/Art";
    static TMP_FontAsset font, emphasis;
    static Sprite rounded;
    static AnimationClip attentive, grateful;
    static Material ivory, teal, wood, paper, deskPaint;
    const float Counter = 1.65f, QueueFront = 3.60f, QueueSpacing = 1.32f;
    const float StepFront = 1.26f, StepHeight = .32f, GroundY = .045f;
    const float ApproachSeconds = 1.1f;
    const float DeskFov = 37.5f;
    static Camera camera;

    sealed class Visitor
    {
        public string name, visitKey, request, detail, thanks;
        public int[] needs;
        public bool usesStep;
        public Visitor(string name, string visitKey, string request, string detail, string thanks, params int[] needs)
        { this.name = name; this.visitKey = visitKey; this.request = request; this.detail = detail; this.thanks = thanks; this.needs = needs; }
    }

    static readonly Visitor[] Visitors =
    {
        new Visitor("Aylin", "Aylin", "Çadırımız hazır! Akşam biraz serinledi. Uyurken üstüme ne örtebilirim?",
            "Yemeğim de suyum da var. Beni sıcak tutacak yumuşak bir şey arıyorum.", "Bu gece sıcacık uyuyacağım. Sağ ol!", 2),
        new Visitor("Ali", "Deniz", "Yürüyüşten geldim. Mataramı salladım, içinde bir yudum bile kalmamış!",
            "Sandviçimi yedim ama hâlâ çok susadım.", "Oh, serinledim! Teşekkür ederim.", 0) { usesStep = true },
        new Visitor("Kemal", "Kemal", "Aileme iyi olduğumu bildireceğim ama telefonumun şarjı bitti. Burada priz de yok.",
            "Kablom yanımda. Telefonumu burada neye takıp doldurabilirim?", "Telefon açıldı! Şimdi ailemi arayabilirim.", 3),
        new Visitor("Meral", "Gul", "Komşularla çadırı kurduk. Şimdi karnım gurulduyor. Atıştıracak bir şey var mı?",
            "Suyum var. Pişirmeden yiyebileceğim bir şey arıyorum.", "Elmalıymış, en sevdiğim! Eline sağlık!", 1),
        new Visitor("Ege", "Eren", "Karnım gurulduyor! Bir de baktım, mataram bomboş. İkisi için de yardım eder misin?",
            "Oturup bir şeyler yemek, üstüne de birkaç yudum içmek istiyorum.", "İkisini de buldun! Çok sağ ol.", 0, 1) { usesStep = true },
        new Visitor("Nermin", "Zeynep", "Akşam burada kalacağım. Üstüme örtecek bir şeyim yok. Telefonum da kapandı, evdekilere haber veremedim.",
            "Yemeğim ve suyum var. Bir örtüyle telefonumu dolduracak bir şey arıyorum.", "Örtüm sıcacık. Şimdi torunumu arayabilirim!", 2, 3)
    };

    [MenuItem("Tools/Deprem Story/Minigames/Aid Desk/Build")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play Mode before building.");
        var previous = EditorSceneManager.GetActiveScene();
        if (previous.isDirty) throw new InvalidOperationException("Save the current scene before building the aid desk.");
        Directory.CreateDirectory(Art);
        AssetDatabase.Refresh();
        font = Required<TMP_FontAsset>("Assets/YanYana/UI/Fonts/YanYanaLexend.asset");
        emphasis = Required<TMP_FontAsset>("Assets/YanYana/UI/Fonts/YanYanaLexendSemibold.asset");
        rounded = Required<Sprite>("Assets/YanYana/UI/Generated/AdventureEdge12.png");
        ivory = Mat("CanvasIvory", "F0E5CD"); teal = Mat("AidTeal", "49867F");
        wood = Mat("WarmWood", "AD825D");
        paper = Mat("LabelPaper", "FBECCA");
        BindDeskPaint();
        int inkRenderer = ConfigureInk();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Transform environment = Node(null, "Environment · Yardım çadırı");
        Transform gameplay = Node(null, "Gameplay · Inspector üzerinden altı ziyaretçi");
        Transform cameras = Node(null, "Cameras");
        camera = Node(cameras, "Main Camera").gameObject.AddComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.position = new Vector3(-1.45f, 3.60f, -7.55f);
        camera.transform.LookAt(new Vector3(-.02f, 1.32f, .72f));
        camera.nearClipPlane = .1f; camera.farClipPlane = 78;
        camera.usePhysicalProperties = true; camera.sensorSize = new Vector2(36, 64);
        camera.gateFit = Camera.GateFitMode.Horizontal; camera.fieldOfView = DeskFov;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Hex("C1DCDE");
        camera.gameObject.AddComponent<AudioListener>();
        var cameraData = camera.GetUniversalAdditionalCameraData();
        cameraData.SetRenderer(inkRenderer);
        cameraData.renderPostProcessing = true;
        cameraData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        cameraData.antialiasingQuality = AntialiasingQuality.High;
        var volume = Node(null, "Lighting · Renk düzeni").gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = Required<VolumeProfile>("Assets/Story/Art/Esik/Rendering/NeighborhoodDay.asset");
        var sun = Node(null, "Lighting · Öğleden sonra").gameObject.AddComponent<Light>();
        sun.type = LightType.Directional; sun.intensity = 1.14f; sun.color = Hex("FFF0D5");
        sun.transform.rotation = Quaternion.Euler(48, -31, 0); sun.shadows = LightShadows.Soft; sun.shadowStrength = .62f;
        sun.shadowBias = .016f; sun.shadowNormalBias = .047f;
        sun.GetUniversalAdditionalLightData().softShadowQuality = SoftShadowQuality.High;
        RenderSettings.sun = sun;
        var fill = Node(null, "Lighting · Gökyüzü dolgusu").gameObject.AddComponent<Light>();
        fill.type = LightType.Directional; fill.transform.rotation = Quaternion.Euler(25, 145, 0);
        fill.intensity = .24f; fill.color = Hex("D7EBF5"); fill.shadows = LightShadows.None;
        var bounce = Node(null, "Lighting · Tezgâhtan yansıyan ışık").gameObject.AddComponent<Light>();
        bounce.type = LightType.Point;
        bounce.transform.position = new Vector3(-.35f, 2.45f, -.15f);
        bounce.color = Hex("FFF4E7"); bounce.intensity = 2.1f; bounce.range = 5f;
        bounce.cullingMask = 1 << Required<GameObject>(Cast + "/Prefabs/Aylin.prefab").layer;
        bounce.shadows = LightShadows.None;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("C6DCE6"); RenderSettings.ambientEquatorColor = Hex("BBBAA7");
        RenderSettings.ambientGroundColor = Hex("A1A789");
        RenderSettings.fog = true; RenderSettings.fogColor = camera.backgroundColor;
        RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 24; RenderSettings.fogEndDistance = 66;
        BuildEnvironment(environment);
        var session = Node(gameplay, "MinigameSessionManager · Yardım Masası").gameObject.AddComponent<MinigameSessionManager>();
        var progress = session.gameObject.AddComponent<MinigameProgressManager>();
        Set(session, "minigameId", "aid-desk"); Set(session, "displayName", "Yardım çadırı");
        Set(session, "hubSceneName", "Deprem_App"); Set(session, "worldCamera", camera);
        Set(session, "progressManager", progress); Set(session, "stageTransitionSeconds", 2.1f);
        Set(session, "dropRadiusPixels", 90f);
        var sfx = session.gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false;
        Set(session, "sfxSource", sfx);
        BuildUI(session, out Transform visitorUi);
        var pose = Node(cameras, "AidDeskCameraPose"); pose.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
        var stages = new MinigameStageDefinition[Visitors.Length];
        var line = Node(gameplay, "Tek sıra").gameObject.AddComponent<Animation>();
        line.playAutomatically = false;
        line.cullingType = AnimationCullingType.AlwaysAnimate;
        var counterPose = MovementClip("AtCounter", Vector3.zero, Vector3.zero, .05f);
        counterPose.SetCurve("", typeof(Transform), "localEulerAnglesRaw.y", AnimationCurve.Constant(0, .05f, 0));
        counterPose.wrapMode = WrapMode.ClampForever;
        attentive = ExpressionClip("Attentive", AnimationCurve.EaseInOut(0, 17, 3, 20));
        grateful = ExpressionClip("Thanks", new AnimationCurve(new Keyframe(0, 17),
            new Keyframe(.24f, 56), new Keyframe(.88f, 49), new Keyframe(1.28f, 20)));
        var animators = new Animator[Visitors.Length];
        var departures = new Animation[Visitors.Length];
        for (int index = 0; index < Visitors.Length; index++)
            animators[index] = PlaceVisitor(line.transform, index, counterPose, out departures[index]);
        for (int index = 0; index < Visitors.Length; index++)
            stages[index] = BuildVisit(index, gameplay, visitorUi, pose, line, animators, departures[index]);
        Set(session, "stages", stages);
        EditorUtility.SetDirty(session);
        if (!session.ValidateConfiguration(out string error)) throw new InvalidOperationException(error);
        // ValidateConfiguration hides accepted visuals; stage 1 remains a complete edit-mode preview.
        for (int index = 0; index < stages.Length; index++) stages[index].stageRoot.SetActive(index == 0);
        visitorUi.parent.Find("Feedback").gameObject.SetActive(false);
        SetPreviewText(session, stages[0]);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        // Append in place, preserving any extra scenes configured by the user.
        var buildScenes = EditorBuildSettings.scenes.ToList();
        var existing = buildScenes.Find(s => s.path == ScenePath);
        if (existing == null || !existing.enabled)
        {
            if (existing == null) buildScenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            else existing.enabled = true;
            EditorBuildSettings.scenes = buildScenes.ToArray();
        }
        Selection.activeGameObject = session.gameObject;
        SceneView.lastActiveSceneView?.LookAt(new Vector3(0, 1.4f, 1), Quaternion.Euler(25, 0, 0), 11);
        Debug.Log("AID_DESK_BUILT: 6 visitors, 4 supply types, 8 deliveries. Existing managers and scene UnityEvents only.");
    }

    static void BuildEnvironment(Transform parent)
    {
        var yard = Node(parent, "Mahalle avlusu");
        Ground(yard, "Çayır", "Meadow", new Vector3(0, -.026f, 8), new Vector2(50, 56), 3.4f);
        Ground(yard, "Kireçtaşı yürüyüş yolu", "Limestone", new Vector3(.15f, 0, 4.4f), new Vector2(4.7f, 24), 2.65f);
        var paint = Required<Material>(Garden + "IslandPaint.mat");
        void Place(string model, float x, float z, float height, float yaw)
        {
            var mesh = Required<Mesh>(Garden + "Island_" + model + ".asset");
            var item = Node(yard, model);
            item.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            item.gameObject.AddComponent<MeshRenderer>().sharedMaterial = paint;
            float scale = height / mesh.bounds.size.y;
            item.localRotation = Quaternion.Euler(0, yaw, 0);
            item.localScale = Vector3.one * scale;
            var foot = new Vector3(mesh.bounds.center.x, mesh.bounds.min.y, mesh.bounds.center.z);
            item.localPosition = new Vector3(x, 0, z) - item.localRotation * (foot * scale);
        }
        Place("LemonCottage", 4.35f, 13.3f, 3.8f, -17);
        Place("ApricotHouse", -3.6f, 15.6f, 3.9f, 17);
        Place("DistantRose", 2.4f, 26, 4.9f, -9);
        Place("OliveTree", -3.8f, 7.7f, 3.95f, 42);
        Place("LemonTree", 5.25f, 9.8f, 3.3f, -25);
        Place("OliveTree", -.95f, 19.5f, 3.55f, -51);
        Place("LemonTree", 8, 19, 4.3f, 80);
        Place("LowCoursedWall", -2.95f, 8.65f, .52f, 82);
        Place("LowCoursedWall", 3.25f, 9.64f, .48f, 98);
        Place("Bench", 2.9f, 7.55f, 1.00f, -30);
        Place("FlowerUrn", 2.23f, 6.55f, .68f, 55);
        Place("FlowerUrn", -2.12f, 5.0f, .58f, -22);
        Place("DaisyPatch", -2.54f, 6.35f, .27f, 112);
        Place("DaisyPatch", 2.68f, 9.15f, .25f, 17);

        var tent = Node(parent, "Mahalle yardım çadırı");
        PaintedModel(tent, "CurtainPair", new Vector3(0, .015f, 2.20f), 0, 4.48f);
        PaintedModel(tent, "CottonGable", new Vector3(0, 3.09f, 2.19f), 0, 4.72f);
        foreach (float side in new[] { -1f, 1f })
        {
            foreach (float z in new[] { 2.23f, 5.75f })
                Box(tent, "Ahşap direk", new Vector3(side * 2.19f, 1.59f, z), new Vector3(.075f, 3.18f, .075f), wood);
            var roof = Box(tent, "Dokuma tente", new Vector3(side * 1.10f, 3.51f, 3.97f), new Vector3(2.36f, .055f, 3.60f), ivory);
            roof.transform.rotation = Quaternion.Euler(0, 0, side * -14);
            roof.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box(tent, "Kumaşın yan kenarı", new Vector3(side * 2.23f, 3.19f, 3.97f), new Vector3(.04f, .11f, 3.60f), teal);
        }

        var desk = Node(parent, "Mahalle yardım tezgâhı");
        PaintedModel(desk, "BeechTabletop", new Vector3(0, 1.103f, -.11f), 0, 3.70f);
        var step = Node(desk, "Çocuklar için ahşap basamak");
        Box(step, "Alt basamak", new Vector3(0, StepHeight * .25f, 1.27f),
            new Vector3(.92f, StepHeight * .5f, .60f), wood);
        Box(step, "Üst basamak", new Vector3(0, StepHeight * .75f, 1.19f),
            new Vector3(.90f, StepHeight * .5f, .45f), wood);
        PaintedModel(desk, "CounterApron", new Vector3(0, .425f, -1.283f), 0, 3.60f);
        foreach (float side in new[] { -1f, 1f })
            foreach (float z in new[] { -.99f, .76f })
                Box(desk, "Tezgâh ayağı", new Vector3(side * 1.49f, .50f, z), new Vector3(.095f, 1, .095f), wood);
        PaintedModel(desk, "EnamelTray", new Vector3(0, 1.103f, .34f), 0, .98f);
        TableLabel(desk, "Teslim", 0, -.215f, .50f);
        for (int i = 0; i < ItemIds.Length; i++)
        {
            var pos = SupplyPosition(i);
            TableLabel(desk, ItemLabels[i], pos.x, pos.z - (i < 2 ? .27f : .34f), i < 2 ? .47f : .60f);
        }
        // Sealed stock is on the low shelf beside the tent, away from the four touch targets.
        var stock = Node(tent, "Yedek malzeme rafı");
        Box(stock, "Raf", new Vector3(2.0f, .38f, 3.84f), new Vector3(.77f, .09f, 1.56f), wood);
        for (int i = 0; i < 2; i++)
        {
            Vector3 box = new Vector3(2.0f, .61f, 3.50f + i * .66f);
            Box(stock, "Yardım kolisi", box, new Vector3(.55f, .37f, .54f), wood);
            Box(stock, "Keten bant", box + Vector3.up * .19f, new Vector3(.11f, .012f, .54f), paper);
        }
    }

    static void Ground(Transform parent, string label, string tile, Vector3 location, Vector2 size, float metresPerTile)
    {
        var prop = GameObject.CreatePrimitive(PrimitiveType.Plane);
        prop.name = label;
        prop.transform.SetParent(parent, false);
        prop.transform.localPosition = location;
        prop.transform.localScale = new Vector3(size.x * .1f, 1, size.y * .1f);
        Object.DestroyImmediate(prop.GetComponent<Collider>());
        var mat = Mat("Courtyard" + tile, "FFFFFF");
        mat.SetTexture("_BaseMap", Required<Texture2D>(Garden + tile + ".png"));
        mat.SetTextureScale("_BaseMap", size / metresPerTile);
        prop.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    static void TableLabel(Transform desk, string label, float x, float z, float width)
    {
        var card = Node(desk, "Tezgâh etiketi · " + label);
        card.localPosition = new Vector3(x, 1.104f, z);
        var face = Box(card, "Katlanmış kart", new Vector3(0, .057f, 0), new Vector3(width, .14f, .014f), paper);
        face.transform.localRotation = Quaternion.Euler(30, 0, 0);
        var back = Box(card, "Arka kat", new Vector3(0, .057f, .071f), new Vector3(width, .14f, .012f), paper);
        back.transform.localRotation = Quaternion.Euler(-30, 0, 0);
        SurfaceText(card, "Baskı", label, new Vector3(0, .061f, -.010f), width * .94f, .13f, .115f, Ink, new Vector3(30, 0, 0));
    }

    static MinigameStageDefinition BuildVisit(int index, Transform gameplay, Transform ui, Transform pose,
        Animation line, Animator[] actors, Animation departure)
    {
        Visitor visitor = Visitors[index];
        var stageRoot = Node(gameplay, "Visit_" + (index + 1).ToString("00") + "_" + visitor.name);
        AnimationClip arrival = ArrivalClip(index);
        line.AddClip(arrival, arrival.name);
        // Buttons and responses are serialized UnityEvents; each visit owns its visible UI group.
        var visitUi = Panel(ui, "Dialogue_" + visitor.name, Color.clear, new Vector2(0, 0), new Vector2(1, 1), false);
        Portrait(visitUi, visitor.name, new Vector2(.068f,.234f), 101);
        GameObject feedback = ui.parent.Find("Feedback").gameObject;
        var count = Text(visitUi, "Sıra", (index + 1) + " / " + Visitors.Length, 32, Hex("496B68"), .76f, .208f, .91f, .255f);
        count.font = emphasis; count.alignment = TextAlignmentOptions.MidlineRight;
        var question = Button(visitUi, "Ask_" + visitor.name, "Biraz daha anlatır mısın?", .071f, .043f, .67f, .097f, Gold, Ink, 32);
        var detail = Panel(visitUi, "Clarification", Cream, new Vector2(.068f, .103f), new Vector2(.929f, .209f));
        Text(detail, "Detail", visitor.detail, 40, Ink, .008f, 0, .992f, 1);
        UnityEventTools.AddBoolPersistentListener(question.onClick, detail.gameObject.SetActive, true);
        UnityEventTools.AddBoolPersistentListener(question.onClick, question.gameObject.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(question.onClick, feedback.SetActive, false);
        var thanks = Panel(visitUi, "Thanks", Cream, new Vector2(.068f, .103f), new Vector2(.929f, .209f));
        Text(thanks, "ThanksText", visitor.thanks, 40, Ink, .008f, 0, .992f, 1);
        var stage = new MinigameStageDefinition
        {
            stageId = "visitor-" + (index + 1), objective = visitor.name,
            subtitle = visitor.request,
            gesture = MinigameGesture.DragToTarget,
            gestureInstruction = "İhtiyaç duyduğu malzemeyi teslim tepsisine sürükle.",
            requiredSuccesses = visitor.needs.Length, showGuidesOnEnter = false, hintDelaySeconds = 0,
            mistakePenalty = 60, hintOrResetPenalty = 0, stageTimeLimitSeconds = 0,
            stageRoot = stageRoot.gameObject, cameraPose = pose, cameraFieldOfView = DeskFov, cameraTransitionSeconds = 1.15f,
            actions = new MinigameActionDefinition[4],
            enterAnimatorTriggers = actors.Skip(index).Select(animator =>
                new MinigameAnimatorTrigger { animator = animator, triggerName = "Arrive" }).ToArray(),
            successAnimatorTriggers = new[] { new MinigameAnimatorTrigger { animator = actors[index], triggerName = "Leave" },
                new MinigameAnimatorTrigger { animator = actors[index], triggerName = "Thank" } },
            playOnSuccess = new[] { departure }
        };
        if (index > 0)
            UnityEventTools.AddBoolPersistentListener(stage.onEnter, line.transform.Find(Visitors[index - 1].name).gameObject.SetActive, false);
        UnityEventTools.AddStringPersistentListener(stage.onEnter, line.CrossFade, arrival.name);
        for (int other = 0; other <= index; other++)
        {
            Transform group = ui.Find("Dialogue_" + Visitors[other].name);
            UnityEventTools.AddBoolPersistentListener(stage.onEnter, group.gameObject.SetActive, other == index);
        }
        UnityEventTools.AddBoolPersistentListener(stage.onEnter, detail.gameObject.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(stage.onEnter, thanks.gameObject.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(stage.onEnter, question.gameObject.SetActive, true);
        UnityEventTools.AddBoolPersistentListener(stage.onEnter, feedback.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(stage.onSuccess, thanks.gameObject.SetActive, true);
        UnityEventTools.AddBoolPersistentListener(stage.onSuccess, detail.gameObject.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(stage.onSuccess, question.gameObject.SetActive, false);
        UnityEventTools.AddStringPersistentListener(stage.onReset, departure.CrossFade, "AtCounter");
        UnityEventTools.AddStringPersistentListener(stage.onReset, actors[index].Play, "Listen");
        UnityEventTools.AddStringPersistentListener(stage.onReset, actors[index].Play, "Expression.Attentive");
        UnityEventTools.AddBoolPersistentListener(stage.onReset, thanks.gameObject.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(stage.onReset, detail.gameObject.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(stage.onReset, question.gameObject.SetActive, true);
        detail.gameObject.SetActive(false); thanks.gameObject.SetActive(false); visitUi.gameObject.SetActive(index == 0);
        for (int item = 0; item < 4; item++)
        {
            Transform supply = BuildSupply(stageRoot, item);
            var collider = supply.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0, .19f, 0); collider.size = new Vector3(.80f, .61f, .67f);
            var target = Node(stageRoot, "DeliveryTarget_" + ItemIds[item]);
            int slot = Array.IndexOf(visitor.needs, item);
            target.localPosition = new Vector3(visitor.needs.Length == 1 || slot < 0 ? 0 : (slot == 0 ? -.22f : .22f), 1.15f, .36f);
            stage.actions[item] = new MinigameActionDefinition
            {
                actionId = ItemIds[item], actionLabel = ItemLabels[item], targetCollider = collider,
                isCorrect = visitor.needs.Contains(item), dragTarget = target, authoredMoveSeconds = .28f,
                rejectionFeedback = visitor.name + ": " + Rejection(item),
                // Leave highlights unbound so the existing manager never gives away the answer.
                hideTargetAfterAccept = false
            };
            // The NPC's authored reply replaces the manager's generic success toast.
            UnityEventTools.AddBoolPersistentListener(stage.actions[item].onAccepted, feedback.SetActive, false);
            UnityEventTools.AddBoolPersistentListener(stage.actions[item].onRejected, feedback.SetActive, true);
        }
        stageRoot.gameObject.SetActive(index == 0);
        return stage;
    }

    static string Rejection(int item)
    {
        string[] reasons = { "Şu an suya ihtiyacım yok.", "Şu an yiyeceğe ihtiyacım yok.", "Şu an örtüye ihtiyacım yok.", "Şu an telefonumu şarj etmem gerekmiyor." };
        return reasons[item] + " Anlattıklarımı bir daha düşünür müsün?";
    }

    static readonly Vector3[] SupplyPositions = { new Vector3(-1.12f, 1.105f, .55f), new Vector3(.99f, 1.105f, .54f),
        new Vector3(-.69f, 1.105f, -.75f), new Vector3(.62f, 1.105f, -.75f) };
    static Vector3 SupplyPosition(int item) => SupplyPositions[item];

    static Transform BuildSupply(Transform parent, int item)
    {
        var root = Node(parent, "Supply_" + ItemIds[item]); root.localPosition = SupplyPosition(item);
        float[] sizes = { .53f, .47f, .74f, .56f };
        float[] angles = { 164, 12, 195, 157 };
        if (item == 3) PaintedModel(root, ItemModels[item], Vector3.zero, angles[item], sizes[item]);
        else AdventureSupply(root, ItemModels[item], angles[item], sizes[item]);
        return root;
    }

    static void BuildUI(MinigameSessionManager session, out Transform visitorUi)
    {
        var canvas = Node(null, "UI · Yardım Masası").gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = .5f;
        canvas.gameObject.AddComponent<GraphicRaycaster>();
        var safe = Panel(canvas.transform, "SafeArea", Color.clear, Vector2.zero, Vector2.one, false);
        Set(session, "safeAreaRect", safe);
        var header = Card(safe, "Header", Ink, new Vector2(.032f, .906f), new Vector2(.739f, .982f));
        var heading = Text(header, "Title", "Yardım çadırı", 45, Cream, .062f, .43f, .96f, .92f);
        heading.font = emphasis;
        Set(session, "titleText", heading);
        Text(header, "Instruction", "Malzemeyi tepsiye sürükle.", 28, Hex("F3C67A"), .065f, .10f, .97f, .45f);
        var exit = Button(safe, "Exit", "Menü", .787f, .925f, .966f, .979f, Cream, Ink, 33);
        UnityEventTools.AddPersistentListener(exit.onClick, session.ReturnToHub);
        Card(safe, "DialogueShadow", new Color(.08f,.17f,.17f,.31f), new Vector2(.032f, .017f), new Vector2(.969f, .264f));
        Card(safe, "RequestCard", Cream, new Vector2(.032f, .023f), new Vector2(.969f, .271f));
        var name = Text(safe, "Visitor", Visitors[0].name, 47, Ink, .191f, .207f, .72f, .258f);
        name.font = emphasis;
        Set(session, "objectiveText", name);
        Set(session, "subtitleText", Text(safe, "Request", Visitors[0].request, 40, Ink, .075f, .105f, .926f, .207f));
        visitorUi = Panel(safe, "VisitorUI", Color.clear, Vector2.zero, Vector2.one, false);
        // Feedback shares the dialogue region rather than covering the visitor or the supplies.
        var feedback = Card(safe, "Feedback", Hex("F4E1BC"), new Vector2(.065f, .103f), new Vector2(.935f, .209f));
        Set(session, "feedbackText", Text(feedback, "FeedbackText", "", 37, Ink, .026f, .03f, .974f, .97f));
        var feedbackGroup = feedback.gameObject.AddComponent<CanvasGroup>(); feedbackGroup.alpha = 0; feedbackGroup.blocksRaycasts = false;
        Set(session, "feedbackGroup", feedbackGroup);
        var score = Text(safe, "Score", "1000 PUAN", 27, Hex("486865"), .69f, .049f, .929f, .091f);
        score.alignment = TextAlignmentOptions.MidlineRight;
        Set(session, "scoreText", score);
        var result = Panel(safe, "Result", new Color(.07f, .16f, .16f, .76f), Vector2.zero, Vector2.one, true);
        Set(session, "resultPanel", result.gameObject);
        Card(result, "Vardiya kartı", Cream, new Vector2(.065f,.115f), new Vector2(.935f,.863f));
        Text(result, "ShiftComplete", "Yardım çadırı", 32, Hex("50776B"), .13f, .78f, .87f, .835f);
        var farewell = Text(result, "ResultTitle", "Teşekkürler, komşu!", 54, Ink, .13f, .705f, .87f, .78f);
        farewell.font = emphasis;
        for (int i = 0; i < Visitors.Length; i++)
            Portrait(result, Visitors[i].name, new Vector2(.13f + i * .124f, .659f), 92);
        Text(result, "Summary", "Altı komşunu dinledin ve ihtiyaçlarını karşılamalarına yardım ettin.", 38, Ink, .13f, .535f, .87f, .623f);
        Set(session, "resultDetailText", Text(result, "ResultDetails", "", 29, Ink, .13f, .46f, .87f, .54f));
        Set(session, "resultStarsText", Text(result, "Stars", "", 38, Hex("95622F"), .13f, .40f, .87f, .46f));
        Set(session, "resultCoinsText", Text(result, "Coins", "", 31, Ink, .13f, .345f, .87f, .40f));
        var retry = Button(result, "Retry", "Yeniden oyna", .13f, .252f, .87f, .316f, Gold, Ink, 36);
        UnityEventTools.AddPersistentListener(retry.onClick, session.RetryScene);
        var back = Button(result, "Return", "Ana menüye dön", .13f, .164f, .87f, .228f, Ink, Cream, 34);
        UnityEventTools.AddPersistentListener(back.onClick, session.ReturnToHub);
        result.gameObject.SetActive(false);
        var eventSystem = Node(null, "EventSystem").gameObject.AddComponent<EventSystem>();
        eventSystem.gameObject.AddComponent<StandaloneInputModule>();
    }

    static void Portrait(Transform parent, string name, Vector2 anchor, float size)
    {
        string path = DeskArt + "/Portraits/" + name + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer.textureType != TextureImporterType.Sprite || importer.maxTextureSize != 256)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 256;
            importer.SaveAndReimport();
        }
        var circle = Required<Sprite>("Assets/YanYana/UI/Generated/TouchCircle.png");
        var frame = Panel(parent, "Portre · " + name, Gold, anchor, anchor);
        frame.pivot = new Vector2(0,.5f); frame.sizeDelta = new Vector2(size,size);
        frame.GetComponent<Image>().sprite = circle;
        var mask = Panel(frame, "Çerçeve", Color.white, new Vector2(.035f,.035f), new Vector2(.965f,.965f));
        mask.GetComponent<Image>().sprite = circle;
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var photo = Panel(mask, "Portre", Color.white, new Vector2(-.06f,-.06f), new Vector2(1.06f,1.06f)).GetComponent<Image>();
        photo.sprite = Required<Sprite>(path);
        photo.preserveAspect = true;
    }

    static AnimationClip LegacyClip(string name)
    {
        string path = Art + "/" + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (!clip) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.ClearCurves(); clip.legacy = true; clip.wrapMode = WrapMode.Once;
        EditorUtility.SetDirty(clip); return clip;
    }

    static AnimationClip MovementClip(string name, Vector3 from, Vector3 to, float seconds)
    {
        var clip = LegacyClip(name);
        for (int axis = 0; axis < 3; axis++)
            clip.SetCurve("", typeof(Transform), "localPosition." + "xyz"[axis], AnimationCurve.EaseInOut(0, from[axis], seconds, to[axis]));
        return clip;
    }

    static float LinePosition(int stage, int actor)
    {
        if (stage == actor) return Visitors[actor].usesStep ? StepFront : Counter;
        return QueueFront + (actor - stage - 1) * QueueSpacing;
    }

    static AnimationClip ArrivalClip(int stage)
    {
        var clip = LegacyClip("Arrival_" + Visitors[stage].visitKey);
        clip.wrapMode = WrapMode.ClampForever;
        for (int actor = stage; actor < Visitors.Length; actor++)
        {
            clip.SetCurve(Visitors[actor].name, typeof(Transform), "localPosition.z",
                AnimationCurve.EaseInOut(0, LinePosition(stage - 1, actor), ApproachSeconds, LinePosition(stage, actor)));
            AnimationCurve height = actor == stage && Visitors[actor].usesStep
                ? new AnimationCurve(
                    new Keyframe(0, GroundY), new Keyframe(.76f, GroundY),
                    new Keyframe(.93f, GroundY + StepHeight * .5f), new Keyframe(ApproachSeconds, GroundY + StepHeight))
                : AnimationCurve.Constant(0, ApproachSeconds, GroundY);
            clip.SetCurve(Visitors[actor].name, typeof(Transform), "localPosition.y", height);
        }
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static void SetPreviewText(MinigameSessionManager session, MinigameStageDefinition stage)
    {
        ((TMP_Text)Get(session, "objectiveText")).text = stage.objective;
        ((TMP_Text)Get(session, "subtitleText")).text = stage.subtitle;
    }

    static AnimationClip ExpressionClip(string name, AnimationCurve smile)
    {
        string path = Art + "/" + name + ".anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (!clip) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        foreach (string body in new[] { "Body", "Body_LOD1" })
            AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve(body, typeof(SkinnedMeshRenderer), "blendShape.Smile"), smile);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static void ConfigureExpression(AnimatorController controller)
    {
        if (!controller.parameters.Any(p => p.name == "Thank"))
            controller.AddParameter("Thank", AnimatorControllerParameterType.Trigger);
        if (!controller.layers.Any(l => l.name == "Expression")) controller.AddLayer("Expression");
        var layers = controller.layers;
        var face = layers.Single(l => l.name == "Expression");
        face.defaultWeight = 1;
        controller.layers = layers;
        var machine = face.stateMachine;
        AnimatorState State(string name, Motion motion)
        {
            var state = machine.states.Select(s => s.state).SingleOrDefault(s => s.name == name) ?? machine.AddState(name);
            state.motion = motion; state.writeDefaultValues = false; EditorUtility.SetDirty(state);
            return state;
        }
        var rest = State("Attentive", attentive);
        var thanks = State("Grateful", grateful);
        machine.defaultState = rest;
        if (!rest.transitions.Any(t => t.destinationState == thanks))
        {
            var accepting = rest.AddTransition(thanks);
            accepting.hasExitTime = false; accepting.duration = .04f;
            accepting.AddCondition(AnimatorConditionMode.If, 0, "Thank");
        }
        if (!thanks.transitions.Any(t => t.destinationState == rest))
        {
            var relaxed = thanks.AddTransition(rest);
            relaxed.hasExitTime = true; relaxed.exitTime = .96f; relaxed.duration = .08f;
        }
        EditorUtility.SetDirty(machine);
        EditorUtility.SetDirty(controller);
    }

    static Animator PlaceVisitor(Transform line, int index, AnimationClip counterPose, out Animation departure)
    {
        var visitor = Visitors[index];
        var socket = Node(line, visitor.name);
        socket.localPosition = new Vector3(0, GroundY, LinePosition(0, index));
        var travel = Node(socket, "DepartureMotion");
        departure = travel.gameObject.AddComponent<Animation>();
        var leave = MovementClip("Departure_" + visitor.visitKey, Vector3.zero, new Vector3(3.8f, 0, -1.12f), 1.98f);
        leave.SetCurve("", typeof(Transform), "localPosition.x", new AnimationCurve(
            new Keyframe(0, 0), new Keyframe(.52f, 0), new Keyframe(1.98f, 3.8f)));
        leave.SetCurve("", typeof(Transform), "localPosition.z", new AnimationCurve(
            new Keyframe(0, 0), new Keyframe(1.22f, -.07f, -.15f, -.15f), new Keyframe(1.98f, -1.12f)));
        leave.SetCurve("", typeof(Transform), "localEulerAnglesRaw.y", new AnimationCurve(
            new Keyframe(0, 0), new Keyframe(.48f, 0), new Keyframe(.88f, -86), new Keyframe(1.98f, -66)));
        if (visitor.usesStep)
            leave.SetCurve("", typeof(Transform), "localPosition.y", new AnimationCurve(
                new Keyframe(0, 0), new Keyframe(.78f, 0), new Keyframe(1.00f, -StepHeight)));
        departure.AddClip(counterPose, counterPose.name);
        leave.wrapMode = WrapMode.ClampForever;
        departure.AddClip(leave, leave.name);
        departure.clip = leave;
        departure.playAutomatically = false;
        departure.cullingType = AnimationCullingType.AlwaysAnimate;

        var prefab = Required<GameObject>(Cast + "/Prefabs/" + visitor.name + ".prefab");
        var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab, travel);
        var idle = Required<AnimationClip>(Cast + "/Animations/" + visitor.name + "_Idle.anim");
        var walk = Required<AnimationClip>(Cast + "/Animations/" + visitor.name + "_Walk.anim");
        idle.SampleAnimation(body, .2f + index * .27f);
        var transform = body.transform;
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.Euler(0, 188, 0);
        transform.localScale = Vector3.one;
        var lod = body.GetComponent<LODGroup>();
        var levels = lod.GetLODs();
        var skin = (SkinnedMeshRenderer)levels[0].renderers[0];
        if (!skin.sharedMesh) throw new InvalidDataException("Missing character mesh for " + visitor.name);
        // The approved FBX rigs carry a centimetre conversion on the armature. Skin once in
        // world space, as in the Eşik source, to measure the actual shoes and head in metres.
        Mesh mesh = skin.sharedMesh;
        var vertices = mesh.vertices;
        var weights = mesh.boneWeights;
        var bindposes = mesh.bindposes;
        var matrices = skin.bones.Select((bone, i) => bone.localToWorldMatrix * bindposes[i]).ToArray();
        Bounds bounds = default;
        for (int i = 0; i < vertices.Length; i++)
        {
            var w = weights[i];
            var v = vertices[i];
            var point = matrices[w.boneIndex0].MultiplyPoint3x4(v) * w.weight0
                + matrices[w.boneIndex1].MultiplyPoint3x4(v) * w.weight1
                + matrices[w.boneIndex2].MultiplyPoint3x4(v) * w.weight2
                + matrices[w.boneIndex3].MultiplyPoint3x4(v) * w.weight3;
            if (i == 0) bounds = new Bounds(point, Vector3.zero);
            else bounds.Encapsulate(point);
        }
        // One world scale preserves the original children's and adults' relative heights.
        const float scale = 1.52f;
        transform.localScale = Vector3.one * scale;
        transform.localPosition = (travel.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z)) * scale;
        PrefabUtility.RecordPrefabInstancePropertyModifications(transform);
        // Use the supplied lighter body in the distant part of this portrait shot.
        levels[0].screenRelativeTransitionHeight = .23f;
        lod.SetLODs(levels);
        PrefabUtility.RecordPrefabInstancePropertyModifications(lod);
        var controller = Required<AnimatorController>(Art + "/" + visitor.visitKey + ".controller");
        var machine = controller.layers[0].stateMachine;
        var receive = machine.states.Select(child => child.state).SingleOrDefault(state => state.name == "Receive")
            ?? machine.AddState("Receive");
        receive.motion = Required<AnimationClip>(Cast + "/Animations/" + visitor.name + "_PickUp.anim");
        receive.speed = 1.8f;
        var walkingOut = machine.states.Single(child => child.state.name == "Leave").state;
        var resumeWalk = receive.transitions.FirstOrDefault(t => t.destinationState == walkingOut) ?? receive.AddTransition(walkingOut);
        resumeWalk.hasExitTime = true; resumeWalk.exitTime = .79f; resumeWalk.duration = .10f;
        var onDelivery = machine.anyStateTransitions.Single(t => t.conditions.Any(c => c.parameter == "Leave"));
        onDelivery.destinationState = receive;
        foreach (var child in machine.states)
        {
            var state = child.state;
            if (state == receive) continue;
            state.motion = state.name == "Listen" ? idle : walk;
            if (state.name == "Listen") state.cycleOffset = index * .085f;
            EditorUtility.SetDirty(state);
            if (state.name != "Approach") continue;
            foreach (var transition in state.transitions)
            {
                transition.exitTime = (ApproachSeconds - .1f) / walk.length;
                EditorUtility.SetDirty(transition);
            }
        }
        ConfigureExpression(controller);
        EditorUtility.SetDirty(receive); EditorUtility.SetDirty(resumeWalk); EditorUtility.SetDirty(onDelivery);
        var animator = body.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        return animator;
    }

    [MenuItem("Tools/Deprem Story/Minigames/Aid Desk/Run Play Mode QA")]
    public static void RunPlayModeQa()
    {
        var runner = ScriptableObject.CreateInstance<TestRunnerApi>();
        runner.Execute(new ExecutionSettings(new Filter
        {
            testMode = TestMode.PlayMode,
            testNames = new[]
            {
                "MinigamePackagePlayModeTests.AidDesk_SixVisitorsWithRealInputCorrectionAndTwoItemRequests",
                "MinigamePackagePlayModeTests.AidDesk_MenuRouteAndReturnAreAvailable"
            }
        }));
    }

    [MenuItem("Tools/Deprem Story/Minigames/Aid Desk/Capture")]
    public static void Capture()
    {
        if (EditorSceneManager.GetActiveScene().path != ScenePath) throw new InvalidOperationException("Open the aid desk first.");
        if (EditorApplication.isPlaying)
        {
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(".codex_tmp/aid-desk/aid-desk-live.png"));
            return;
        }
        string output = ".codex_tmp/aid-desk/aid-desk-portrait.png";
        var capture = typeof(MinigamePolishedSceneBuilder).GetMethod("CaptureCurrentCamera", BindingFlags.Static | BindingFlags.NonPublic);
        capture.Invoke(null, new object[] { Camera.main, output, 1080, 1920, false, true });
        Debug.Log("AID_DESK_CAPTURED: " + output);
    }

    [MenuItem("Tools/Deprem Story/Minigames/Aid Desk/Capture Tall")]
    public static void CaptureTall()
    {
        if (EditorSceneManager.GetActiveScene().path != ScenePath) throw new InvalidOperationException("Open the aid desk first.");
        if (EditorApplication.isPlaying)
        {
            ScreenCapture.CaptureScreenshot(Path.GetFullPath(".codex_tmp/aid-desk/aid-desk-live-tall.png"));
            return;
        }
        var capture = typeof(MinigamePolishedSceneBuilder).GetMethod("CaptureCurrentCamera", BindingFlags.Static | BindingFlags.NonPublic);
        capture.Invoke(null, new object[] { Camera.main, ".codex_tmp/aid-desk/aid-desk-tall.png", 1080, 2340, false, true });
    }

    static Transform Node(Transform parent, string name)
    { var go = new GameObject(name); go.transform.SetParent(parent, false); return go.transform; }
    static GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name;
        go.transform.SetParent(parent, false); go.transform.localPosition = position; go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material; Object.DestroyImmediate(go.GetComponent<Collider>()); return go;
    }
    static void PaintedModel(Transform parent, string name, Vector3 position, float yaw, float longestSide)
    {
        var pivot = Node(parent, name);
        pivot.localPosition = position;
        var prefab = Required<GameObject>(DeskArt + "/" + name + ".fbx");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pivot);
        var renderer = model.GetComponentsInChildren<MeshRenderer>().Single();
        if (renderer.sharedMaterial != deskPaint) throw new InvalidDataException("Missing paint on " + name);
        Vector3 size = renderer.bounds.size;
        model.transform.localScale *= longestSide / Mathf.Max(size.x, size.y, size.z);
        Bounds bounds = renderer.bounds;
        float restingY = name == "BeechTabletop" ? bounds.max.y : bounds.min.y;
        model.transform.position += pivot.position - new Vector3(bounds.center.x, restingY, bounds.center.z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
        pivot.localRotation = Quaternion.Euler(0, yaw, 0);
    }

    static void AdventureSupply(Transform root, string name, float yaw, float size)
    {
        var art = Node(root, name);
        var original = Required<GameObject>(AdventureArt + "/Models/" + name + ".fbx");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(original, art);
        var parts = model.GetComponentsInChildren<MeshRenderer>();
        var bounds = parts[0].bounds;
        foreach (var part in parts)
        {
            bounds.Encapsulate(part.bounds);
            // Blender appends numbered suffixes to repeated uses of the same palette material.
            part.sharedMaterials = part.sharedMaterials.Select(material =>
                Required<Material>(AdventureArt + "/Materials/" + material.name.Split('.')[0] + ".mat")).ToArray();
            PrefabUtility.RecordPrefabInstancePropertyModifications(part);
        }
        PrefabUtility.InstantiatePrefab(Required<GameObject>(DeskArt + "/" + name + "Print.fbx"), art);

        float scale = size / Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
        Vector3 sole = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        art.localPosition = (root.position - sole) * scale;
        art.localScale = Vector3.one * scale;
        root.localRotation = Quaternion.Euler(0, yaw, 0);
    }

    static void BindDeskPaint()
    {
        deskPaint = Mat("DeskPaint", "FFFFFF");
        deskPaint.SetTexture("_BaseMap", Required<Texture2D>(DeskArt + "/DeskPaint.png"));
        AssetDatabase.SaveAssetIfDirty(deskPaint);
        var source = new AssetImporter.SourceAssetIdentifier(typeof(Material), "DeskPaint");
        foreach (string name in new[] { "PocketCharger", "WaterPrint", "FoodPrint", "BlanketPrint", "EnamelTray", "BeechTabletop", "CottonGable", "CurtainPair", "CounterApron" })
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(DeskArt + "/" + name + ".fbx");
            if (!importer) throw new FileNotFoundException("Missing aid desk model: " + name);
            if (!importer.importAnimation && importer.GetExternalObjectMap().TryGetValue(source, out var existing) && existing == deskPaint)
                continue;
            importer.importAnimation = false;
            importer.AddRemap(source, deskPaint);
            importer.SaveAndReimport();
        }
    }

    static T Required<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        return asset ? asset : throw new FileNotFoundException("Missing aid desk asset: " + path);
    }

    static int ConfigureInk()
    {
        var material = Required<Material>("Assets/Story/Art/Esik/Rendering/ContourInk.mat");
        if (!material.shader || ShaderUtil.ShaderHasError(material.shader))
            throw new InvalidDataException("Eşik Contour Ink shader failed to import.");
        string path = Art + "/AidDeskInkRenderer.asset";
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
        if (!renderer)
        {
            if (!AssetDatabase.CopyAsset("Assets/Settings/Mobile_Renderer.asset", path))
                throw new IOException("Could not create the aid desk renderer.");
            renderer = Required<UniversalRendererData>(path);
        }
        var feature = renderer.rendererFeatures.OfType<FullScreenPassRendererFeature>()
            .SingleOrDefault(f => f.name == "Contour Ink");
        if (!feature)
        {
            feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            feature.name = "Contour Ink";
            feature.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(feature, renderer);
            renderer.rendererFeatures.Add(feature);
        }
        var ambient = renderer.rendererFeatures.FirstOrDefault(f => f && f.GetType().Name == "ScreenSpaceAmbientOcclusion");
        if (!ambient)
        {
            var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion", true);
            ambient = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
            ambient.name = "Courtyard contact shadows"; ambient.hideFlags = HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(ambient, renderer);
            renderer.rendererFeatures.Insert(0, ambient);
        }
        var ao = new SerializedObject(ambient);
        var settings = ao.FindProperty("m_Settings");
        settings.FindPropertyRelative("AOMethod").intValue = 0;
        settings.FindPropertyRelative("Downsample").boolValue = true;
        settings.FindPropertyRelative("Source").intValue = 1;
        settings.FindPropertyRelative("Intensity").floatValue = .85f;
        settings.FindPropertyRelative("DirectLightingStrength").floatValue = .12f;
        settings.FindPropertyRelative("Radius").floatValue = .16f;
        settings.FindPropertyRelative("Samples").intValue = 1;
        settings.FindPropertyRelative("BlurQuality").intValue = 0;
        ao.ApplyModifiedPropertiesWithoutUndo();
        ambient.SetActive(true);
        ambient.Create();
        EditorUtility.SetDirty(ambient);

        var configuration = new SerializedObject(renderer);
        var map = configuration.FindProperty("m_RendererFeatureMap");
        map.arraySize = renderer.rendererFeatures.Count;
        for (int i = 0; i < map.arraySize; i++)
        {
            if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(renderer.rendererFeatures[i], out string _, out long id))
                throw new InvalidDataException("Missing renderer feature identifier.");
            map.GetArrayElementAtIndex(i).longValue = id;
        }
        configuration.ApplyModifiedPropertiesWithoutUndo();
        feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
        feature.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
        feature.fetchColorBuffer = false;
        feature.bindDepthStencilAttachment = false;
        feature.passMaterial = material;
        feature.passIndex = 0;
        feature.SetActive(true);
        feature.Create();
        renderer.SetDirty();
        EditorUtility.SetDirty(feature);
        EditorUtility.SetDirty(renderer);

        // Cameras select their renderer by index. Reserve the same secondary slot on both quality profiles.
        var profiles = new[] { "Mobile_RPAsset", "PC_RPAsset" }.Select(name => new SerializedObject(
            Required<UniversalRenderPipelineAsset>("Assets/Settings/" + name + ".asset"))).ToArray();
        var lists = profiles.Select(profile => profile.FindProperty("m_RendererDataList")).ToArray();
        int slot = 1;
        while (lists.Any(list => slot < list.arraySize && list.GetArrayElementAtIndex(slot).objectReferenceValue &&
            list.GetArrayElementAtIndex(slot).objectReferenceValue != renderer)) slot++;
        foreach (var list in lists)
        {
            while (list.arraySize <= slot)
            {
                int next = list.arraySize++;
                list.GetArrayElementAtIndex(next).objectReferenceValue = null;
            }
            list.GetArrayElementAtIndex(slot).objectReferenceValue = renderer;
            list.serializedObject.ApplyModifiedPropertiesWithoutUndo();
        }
        return slot;
    }


    static void SurfaceText(Transform parent, string name, string value, Vector3 position, float width, float height, float size, Color color, Vector3 rotation)
    {
        var go = Node(parent, name); go.localPosition = position;
        go.localRotation = Quaternion.Euler(rotation);
        var text = go.gameObject.AddComponent<TextMeshPro>(); text.font = emphasis; text.text = value; text.fontSize = size * 10;
        text.color = color; text.alignment = TextAlignmentOptions.Center; text.rectTransform.sizeDelta = new Vector2(width, height);
        text.enableAutoSizing = true; text.fontSizeMin = size * 7; text.fontSizeMax = size * 10;
        text.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }
    static RectTransform Panel(Transform parent, string name, Color color, Vector2 min, Vector2 max, bool blocks = false)
    {
        var go = new GameObject(name, typeof(RectTransform)); var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false); rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        if (color.a > 0) { var image = go.AddComponent<Image>(); image.color = color; image.raycastTarget = blocks; }
        return rect;
    }
    static RectTransform Card(Transform parent, string name, Color color, Vector2 min, Vector2 max, bool blocks = false)
    {
        var rect = Panel(parent, name, color, min, max, blocks);
        var image = rect.GetComponent<Image>();
        image.sprite = rounded;
        image.type = Image.Type.Sliced;
        return rect;
    }
    static TMP_Text Text(Transform parent, string name, string value, float size, Color color, float x0, float y0, float x1, float y1)
    {
        var rect = Panel(parent, name, Color.clear, new Vector2(x0, y0), new Vector2(x1, y1));
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>(); text.font = font; text.text = value; text.fontSize = size;
        text.color = color; text.alignment = TextAlignmentOptions.MidlineLeft; text.raycastTarget = false;
        text.enableAutoSizing = true; text.fontSizeMin = size * .83f; text.fontSizeMax = size; text.overflowMode = TextOverflowModes.Overflow;
        return text;
    }
    static Button Button(Transform parent, string name, string label, float x0, float y0, float x1, float y1, Color background, Color foreground, float size)
    {
        var rect = Card(parent, name, background, new Vector2(x0, y0), new Vector2(x1, y1), true);
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = rect.GetComponent<Image>();
        var text = Text(rect, "Label", label, size, foreground, .045f, .04f, .955f, .96f);
        text.font = emphasis; text.alignment = TextAlignmentOptions.Center;
        return button;
    }
    static Material Mat(string name, string hex)
    {
        string path = Art + "/" + name + ".mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
        mat.color = Hex(hex); if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .15f); EditorUtility.SetDirty(mat); return mat;
    }
    static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out Color color); return color; }
    static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    static object Get(object target, string name) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
}
