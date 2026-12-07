using System;
using System.IO;
using System.Linq;
using Deprem.Story;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Editor authoring only. All graphics, materials and UI persist in the scene.
public static partial class StoryFiretruckRunnerSceneBuilder
{
    private static readonly Color Paper = Hex("#F4F1E9"), Ink = Hex("#20343D"), Muted = Hex("#63787D");
    private static readonly Color Accent = Hex("#218976"), Amber = Hex("#EAAF43");

    [MenuItem("Tools/Deprem Story/Refresh Runner Presentation")]
    public static void RefreshRunnerPresentation()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before authoring.");
        var m = Object.FindFirstObjectByType<FiretruckRunnerManager>();
        if (m == null || m.gameObject.scene.path != ScenePath) throw new InvalidOperationException("Open the runner scene first.");
        RebuildRunnerHud(m);
        EditorUtility.SetDirty(m);
        EditorSceneManager.MarkSceneDirty(m.gameObject.scene);
        EditorSceneManager.SaveScene(m.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Runner presentation saved: portrait controls and Abdullah Hoca guide.");
    }

    private static void LoadRunnerPresentationAssets()
    {
        Directory.CreateDirectory(Art);
        var portraitImporter = (TextureImporter)AssetImporter.GetAtPath(PortraitPath);
        if (portraitImporter == null) throw new FileNotFoundException("Missing Abdullah Hoca portrait", PortraitPath);
        if (portraitImporter.textureType != TextureImporterType.Sprite || portraitImporter.spriteImportMode != SpriteImportMode.Single)
        {
            portraitImporter.textureType = TextureImporterType.Sprite;
            portraitImporter.spriteImportMode = SpriteImportMode.Single;
            portraitImporter.mipmapEnabled = false;
            portraitImporter.maxTextureSize = 512;
            portraitImporter.SaveAndReimport();
        }
        regular = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/StoryPlayful/Lexend Regular SDF.asset");
        bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/StoryPlayful/Lexend SemiBold SDF.asset");
        if (regular == null || bold == null) throw new InvalidOperationException("Runner fonts are missing.");
        rounded = MakeRoundedSprite();
        coinIcon = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Story/Collectibles/IMOCoin/IMOCoin_UI_Icon.png");
    }

    private static TMP_Text Copy(Transform parent, string name, string value, float size, Color color,
        Vector2 position, Vector2 dimensions, bool strong = false, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
    {
        var text = Text(parent, name, value, size, color, position, dimensions);
        text.font = strong ? bold : regular;
        text.alignment = alignment;
        text.overflowMode = TextOverflowModes.Ellipsis;
        return text;
    }

    private static RectTransform PaperCard(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
    {
        var card = Panel(parent, name, anchor, position, size, color);
        var shadow = card.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(.04f,.10f,.13f,.16f);
        shadow.effectDistance = new Vector2(0,-4);
        return card;
    }

    private static readonly Vector2 Center = new Vector2(.5f, .5f);
    private static readonly Vector2 Top = new Vector2(.5f, 1);
    private static readonly Vector2 Bottom = new Vector2(.5f, 0);
    private static readonly Color Night = Hex("#172F3C"), Rescue = Hex("#B43F35"), Pale = Hex("#D9E5E3");
    private const string PortraitPath = Art + "/AbdullahHoca.png";

    private static TMP_Text Label(Transform p, string name, string value, int size, Color color,
        float x, float y, float w, float h, bool heavy = false, TextAlignmentOptions align = TextAlignmentOptions.MidlineLeft)
    {
        return Copy(p, name, value, size, color, new Vector2(x, y), new Vector2(w, h), heavy, align);
    }

    private static Button ActionButton(Transform p, string name, string title, Vector2 anchor, float x, float y,
        float w, float h, Color fill, Color ink, int size, UnityEngine.Events.UnityAction action)
    {
        var button = Button(p, name, title, anchor, new Vector2(x, y), new Vector2(w, h), fill, ink, action);
        button.GetComponentInChildren<TMP_Text>().fontSize = size;
        return button;
    }

    private static void Portrait(Transform parent, float x, float diameter)
    {
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(PortraitPath);
        if (sprite == null) throw new InvalidOperationException("Missing imported Abdullah Hoca portrait: " + PortraitPath);
        var frame = Panel(parent, "PortraitWindow", Center, new Vector2(x, 0), Vector2.one * diameter, Color.white);
        frame.GetComponent<Image>().sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/PortraitDisc.png");
        frame.GetComponent<Image>().type = Image.Type.Simple;
        frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        var face = Rect(frame, "AbdullahHoca", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var image = face.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    private static RectTransform Guide(Transform parent, Vector2 anchor, float y, bool driving, string tip, out TMP_Text message)
    {
        var card = Panel(parent, "ApoGuide", anchor, new Vector2(0, y), new Vector2(552, 98), Night);
        Portrait(card, -224, 78);
        Label(card, "GuideName", "Abdullah Hoca", 20, Hex("#FFCF8E"), -18, 20, 316, 30, true);
        message = Label(card, "GuideMessage", tip, 24, Paper, driving ? -13 : 42, -15,
            driving ? 326 : 436, 49, true);
        return card;
    }

    private static void BuildHud(Transform root, FiretruckRunnerManager m)
    {
        var cv = Rect(root, "RunnerHUD", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var canvas = cv.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = cv.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(640, 1000);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        cv.gameObject.AddComponent<GraphicRaycaster>();
        var safe = Rect(cv, "SafeArea", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        safe.gameObject.AddComponent<StorySafeAreaPanel>();
        var drive = Rect(safe, "Driving", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        m.drivingHud = drive.gameObject;

        var data = PaperCard(drive, "RunTelemetry", Top, new Vector2(-47, -53), new Vector2(458, 72), Night);
        m.distanceText = Label(data, "Distance", "0 m", 32, Paper, -144, 0, 138, 58, true);
        m.healthText = Label(data, "Health", "3 can", 22, Hex("#FFC6B4"), -17, 0, 96, 48, true);
        var coin = Rect(data, "CoinIcon", Center, Center, new Vector2(64, 0), Vector2.one * 36);
        var icon = coin.gameObject.AddComponent<Image>();
        icon.sprite = coinIcon;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        m.coinCountText = Label(data, "Coins", "0", 24, Paper, 151, 0, 116, 48, true);
        var pause = ActionButton(drive, "Pause", "", Top, 238, -53, 76, 72, Night, Paper, 24, m.Pause);
        for (int side = -1; side <= 1; side += 2)
            Panel(pause.transform, "PauseBar", Center, new Vector2(side * 7, 0), new Vector2(7, 25), Paper);
        var radio = Guide(drive, Top, -152, true, "Şerit için yana kaydır.", out m.guideText);
        m.guidePanel = radio.gameObject;
        var cue = Panel(radio, "LaneCue", Center, new Vector2(220, 0), new Vector2(66, 64), Hex("#2F5260"));
        var arrow = Rect(cue, "Direction", Center, Center, Vector2.zero, new Vector2(43, 43));
        m.guideArrow = arrow.gameObject.AddComponent<Image>();
        m.guideArrow.raycastTarget = false;
        m.guideArrow.sprite = PresentationSprite("LaneArrow", 96, (x,y) =>
            new Color(1,1,1,InsidePolygon(new Vector2(x,y),LaneArrowShape) ? 1 : 0));
        m.guideArrow.color = Hex("#FFCF8E");
        m.guideTips = new[] { "Sol şeritten ilerle.", "Ortadan ilerle.", "Sağ şeritten ilerle." };

        ActionButton(drive, "Left", "‹", Bottom, -201, 66, 138, 88, Night, Paper, 58, m.MoveLeft);
        m.turboButton = ActionButton(drive, "Turbo", "Turbo", Bottom, 0, 66, 206, 88, Amber, Night, 28, m.ActivateTurbo);
        ActionButton(drive, "Right", "›", Bottom, 201, 66, 138, 88, Night, Paper, 58, m.MoveRight);
        m.powerText = Copy(drive, "Powers", "", 21, Paper, Vector2.zero, new Vector2(550, 40), true);
        m.powerText.rectTransform.anchorMin = m.powerText.rectTransform.anchorMax = Bottom;
        m.powerText.rectTransform.anchoredPosition = new Vector2(0, 141);
        m.powerText.outlineWidth = .2f;
        m.powerText.outlineColor = Night;
        m.countdownText = Copy(safe, "Countdown", "3", 86, Paper, new Vector2(0, 40), new Vector2(280, 140), true);
        m.countdownText.outlineWidth = .15f;
        m.countdownText.outlineColor = Night;

        var flash = Rect(safe, "DamageFlash", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var flashImage = flash.gameObject.AddComponent<Image>();
        flashImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "/EdgeFade.png");
        flashImage.color = new Color(.85f, .22f, .12f, .48f);
        flashImage.raycastTarget = false;
        m.hitFlash = flash.gameObject.AddComponent<CanvasGroup>();
        m.hitFlash.alpha = 0;
        m.hitFlash.blocksRaycasts = false;

        BuildGarage(safe, m);
        BuildPauseAndResults(safe, m);
        if (Object.FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        m.drivingHud.SetActive(false);
        m.completionPanel.SetActive(false);
        m.pausePanel.SetActive(false);
        m.countdownText.gameObject.SetActive(false);
    }

    private static readonly Vector2[] LaneArrowShape = {
        new Vector2(0,.84f), new Vector2(.80f,.06f), new Vector2(.52f,-.20f), new Vector2(.20f,.13f),
        new Vector2(.20f,-.76f), new Vector2(-.20f,-.76f), new Vector2(-.20f,.13f),
        new Vector2(-.52f,-.20f), new Vector2(-.80f,.06f)
    };

    private static void BuildGarage(Transform safe, FiretruckRunnerManager m)
    {
        m.garagePanel = PresentationOverlay(safe, "Garage", Vector2.zero, new Vector2(596, 730), out var garage).gameObject;
        Label(garage, "Edition", "İTFAİYE GARAJI", 19, Rescue, -139, 319, 272, 35, true);
        Label(garage, "Title", "Acil Rota", 50, Night, -113, 265, 324, 78, true);
        m.walletText = Label(garage, "Wallet", "0 İMO", 27, Night, 156, 312, 236, 45, true, TextAlignmentOptions.MidlineRight);
        m.recordText = Label(garage, "Record", "Rekor 0 m", 18, Muted, 141, 260, 266, 55, false, TextAlignmentOptions.MidlineRight);
        Guide(garage, Center, 162, false, "Şerit için yana kaydır.", out _);
        m.upgradeLabels = new TMP_Text[3];
        m.upgradeButtons = new Button[3];
        string[] names = { "Kalkan", "Mıknatıs", "Turbo" };
        string[] details = { "Bir darbeyi karşılar", "Madalyaları çeker", "Hız ve koruma verir" };
        Color[] colors = { Accent, Rescue, Hex("#896321") };
        for (int i = 0; i < names.Length; i++)
        {
            var row = Panel(garage, "Upgrade_" + names[i], Center, new Vector2(0, 52 - i * 77), new Vector2(552, 71), Hex("#E4E9E4"));
            var symbol = Rect(row, "PowerIcon", Center, Center, new Vector2(-235, 0), new Vector2(40, 40));
            var image = symbol.gameObject.AddComponent<Image>();
            image.sprite = PowerSprite(i);
            image.color = colors[i];
            image.raycastTarget = false;
            Label(row, "PowerName", names[i], 24, Ink, -70, 13, 246, 38, true);
            Label(row, "Description", details[i], 18, Muted, -68, -15, 250, 32);
            var action = i == 0 ? (UnityEngine.Events.UnityAction)m.UpgradeShield : i == 1 ? m.UpgradeMagnet : m.UpgradeTurbo;
            var button = ActionButton(row, "BuyUpgrade", "", Center, 164, 0, 208, 61, Paper, Night, 19, action);
            m.upgradeButtons[i] = button;
            m.upgradeLabels[i] = button.GetComponentInChildren<TMP_Text>();
        }
        m.garageMessage = Copy(garage, "GarageHint", "Madalyalarla ekipmanını geliştir.", 18, Muted, new Vector2(0, -164), new Vector2(548, 38));
        ActionButton(garage, "Start", "Sürüşe başla", Center, 0, -238, 552, 84, Rescue, Paper, 31, m.StartRun);
        ActionButton(garage, "Hub", "Oyunlara dön", Center, 0, -317, 552, 60, Paper, Ink, 23, m.ReturnToHub);
    }

    private static void BuildPauseAndResults(Transform safe, FiretruckRunnerManager m)
    {
        m.pausePanel = PresentationOverlay(safe, "PauseOverlay", Vector2.zero, new Vector2(596, 652), out var paused).gameObject;
        Label(paused, "PauseTitle", "Sürüş duraklatıldı", 40, Night, 0, 261, 544, 66, true);
        Guide(paused, Center, 156, false, "Turbo için yukarı kaydır.", out _);
        m.scoreText = Label(paused, "Score", "0", 33, Night, -146, 32, 242, 56, true);
        Label(paused, "ScoreCaption", "PUAN", 17, Muted, -146, 78, 242, 36, true);
        m.speedText = Label(paused, "Speed", "", 27, Night, 129, 32, 261, 55, true);
        Label(paused, "SpeedCaption", "HIZ", 17, Muted, 129, 78, 261, 36, true);
        Label(paused, "MissionCaption", "HEDEF", 17, Muted, -152, -39, 230, 35, true);
        m.missionText = Label(paused, "MissionLabel", "", 23, Ink, -98, -78, 338, 45, true);
        m.comboText = Label(paused, "Combo", "", 21, Accent, 166, -72, 193, 48, true, TextAlignmentOptions.MidlineRight);
        var track = Panel(paused, "ProgressTrack", Center, new Vector2(0,-119), new Vector2(530,8), Pale);
        m.missionFill = Panel(track, "Progress", Center, Vector2.zero, new Vector2(530,8), Accent).GetComponent<Image>();
        m.missionFill.type = Image.Type.Filled;
        m.missionFill.fillMethod = Image.FillMethod.Horizontal;
        m.missionFill.fillAmount = 0;
        ActionButton(paused, "Resume", "Devam et", Center, 0, -201, 552, 84, Rescue, Paper, 30, m.Resume);
        ActionButton(paused, "Exit", "Oyunlara dön", Center, 0, -279, 552, 60, Paper, Ink, 23, m.ReturnToHub);

        m.completionPanel = PresentationOverlay(safe, "Results", Vector2.zero, new Vector2(596, 620), out var results).gameObject;
        Label(results, "ResultTitle", "Sürüş tamamlandı", 41, Night, 0, 239, 540, 72, true);
        Panel(results, "Divider", Center, new Vector2(0,185), new Vector2(540,3), Pale);
        m.completionStats = Copy(results, "ResultStats", "", 27, Ink, new Vector2(0, 66), new Vector2(530, 220));
        ActionButton(results, "Retry", "Tekrar sür", Center, 0, -115, 552, 84, Rescue, Paper, 30, m.Restart);
        ActionButton(results, "Garage", "Garaj", Center, 0, -203, 552, 70, Pale, Ink, 25, m.ShowGarage);
        ActionButton(results, "BackToGames", "Oyunlara dön", Center, 0, -271, 552, 57, Paper, Ink, 22, m.ReturnToHub);
    }


    private static RectTransform PresentationOverlay(Transform parent,string name,Vector2 p,Vector2 size,out RectTransform card)
    {
        var canvas = parent.GetComponentInParent<Canvas>().transform;
        var root = Rect(canvas, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var dim = root.gameObject.AddComponent<Image>();
        dim.color = new Color(.035f, .075f, .10f, .60f);
        var content = Rect(root, "SafeArea", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        content.gameObject.AddComponent<StorySafeAreaPanel>();
        card = PaperCard(content, name + "Card", Center, p, size, Paper);
        return root;
    }

    private static Sprite PresentationSprite(string name,int side,Func<float,float,Color> sample)
    {
        string path=Art+"/"+name+".png";
        if(!File.Exists(path))
        {
            var tex=new Texture2D(side,side,TextureFormat.RGBA32,false);
            for(int y=0;y<side;y++)for(int x=0;x<side;x++)tex.SetPixel(x,y,sample((x+.5f)/side*2-1,(y+.5f)/side*2-1));
            tex.Apply();File.WriteAllBytes(path,tex.EncodeToPNG());Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(path);
        }
        var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.textureType=TextureImporterType.Sprite;
        importer.spriteImportMode=SpriteImportMode.Single;importer.spriteBorder=Vector4.zero;importer.alphaIsTransparency=true;
        importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static Sprite PowerSprite(int kind)
    {
        return PresentationSprite("PowerGlyph"+kind,128,(x,y)=> {
            bool inside;
            if(kind==0)
            {
                float width=y>0?.65f:Mathf.Lerp(.10f,.65f,Mathf.InverseLerp(-.82f,0,y));
                inside=y<.76f&&y>-.82f&&Mathf.Abs(x)<width;
                if(Mathf.Abs(x)<.105f&&Mathf.Abs(y-.12f)<.39f||Mathf.Abs(y-.12f)<.105f&&Mathf.Abs(x)<.36f)inside=false;
            }
            else if(kind==1)
            {
                float d=Mathf.Sqrt(x*x+y*y);
                inside=y<0?d<.70f&&d>.35f:(Mathf.Abs(x)>.35f&&Mathf.Abs(x)<.7f&&y<.73f);
            }
            else inside=InsidePolygon(new Vector2(x,y),new[]{new Vector2(.10f,.88f),new Vector2(-.62f,-.12f),new Vector2(-.06f,-.12f),new Vector2(-.18f,-.87f),new Vector2(.64f,.22f),new Vector2(.08f,.22f)});
            return new Color(1,1,1,inside?1:0);
        });
    }

    private static bool InsidePolygon(Vector2 p,Vector2[] polygon)
    {
        bool inside=false;
        for(int i=0,j=polygon.Length-1;i<polygon.Length;j=i++)
            if((polygon[i].y>p.y)!=(polygon[j].y>p.y)&&p.x<(polygon[j].x-polygon[i].x)*(p.y-polygon[i].y)/(polygon[j].y-polygon[i].y)+polygon[i].x)inside=!inside;
        return inside;
    }

    private static void ApplyRunnerPresentation(Transform root,FiretruckRunnerManager m)
    {
        BuildRibbonEffects(m);
        DressRunnerStreet(m);
        ApplyRunnerLight(root,m);
        FinishDrivingScene(m);
        m.coinAudio.volume=.075f;m.powerAudio.volume=.15f;m.hitAudio.volume=.16f;
    }

    public static void UpdateAuthoredDrivingLayout()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        try
        {
            var manager = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<FiretruckRunnerManager>(true)).Single();
            RebuildRunnerHud(manager);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the firetruck scene.");
        }
        finally { EditorSceneManager.CloseScene(scene, true); }
    }

    private static void RebuildRunnerHud(FiretruckRunnerManager m)
    {
        LoadRunnerPresentationAssets();
        var root = m.transform.root;
        var prior = root.Find("RunnerHUD");
        if (prior != null) Object.DestroyImmediate(prior.gameObject);
        BuildHud(root, m);
        FinishDrivingScene(m);
    }

    private static void FinishDrivingScene(FiretruckRunnerManager m)
    {
        // The UI uses the approved portrait of this rig, including on mobile GPUs.
        var studio = m.transform.root.Find("ApoPortraitStudio");
        if (studio != null)
        {
            var portraitCamera = studio.GetComponentInChildren<Camera>(true);
            if (portraitCamera != null) portraitCamera.enabled = false;
        }
        foreach (var light in new[] { m.redBeacon, m.blueBeacon })
        {
            var renderer = light.GetComponent<MeshRenderer>();
            if (renderer != null) Object.DestroyImmediate(renderer);
            var filter = light.GetComponent<MeshFilter>();
            if (filter != null) Object.DestroyImmediate(filter);
            var collider = light.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);
            light.transform.localScale = Vector3.one;
            light.range = 2.2f;
            light.intensity = .7f;
        }
        // Keep distant traffic distinguishable while softening the edge of the six-section loop.
        var scene = m.gameObject.scene;
        var previous = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        RenderSettings.fogStartDistance = 82;
        RenderSettings.fogEndDistance = 225;
        RenderSettings.ambientEquatorColor = Hex("#B6C6CC");
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
        EditorUtility.SetDirty(m);
    }

    private static void BuildRibbonEffects(FiretruckRunnerManager m)
    {
        if(m.shieldVisual!=null)Object.DestroyImmediate(m.shieldVisual);
        if(m.turboVisual!=null)Object.DestroyImmediate(m.turboVisual);
        var sprite=PresentationSprite("SoftRibbon",64,(x,y)=>new Color(1,1,1,Mathf.Pow(Mathf.Clamp01(1-Mathf.Abs(y)),2)));
        string path=Art+"/RibbonEffect.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));AssetDatabase.CreateAsset(mat,path);}
        mat.SetTexture("_BaseMap",sprite.texture);mat.SetColor("_BaseColor",Color.white);mat.SetFloat("_Surface",1);mat.SetFloat("_Blend",0);
        mat.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);mat.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);mat.SetFloat("_ZWrite",0);mat.SetFloat("_Cull",0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");mat.SetOverrideTag("RenderType","Transparent");mat.renderQueue=(int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        m.shieldVisual=Child(m.truck,"ShieldEffect").gameObject;
        for(int arc=0;arc<3;arc++)
        {
            var line=MakeRibbon(m.shieldVisual.transform,"ShieldArc",mat,.15f,new Color(.35f,.93f,.85f,.7f));line.positionCount=31;
            for(int i=0;i<31;i++){float a=(arc*120+12+i*3.2f)*Mathf.Deg2Rad;line.SetPosition(i,new Vector3(Mathf.Sin(a)*1.49f,.35f,Mathf.Cos(a)*3.05f));}
            line.widthCurve=AnimationCurve.Linear(0,.6f,1,.6f);
        }
        m.turboVisual=Child(m.truck,"TurboEffect").gameObject;
        for(int side=-1;side<=1;side+=2)
        {
            var glow=MakeRibbon(m.turboVisual.transform,"TurboRibbon",mat,.36f,new Color(.55f,.86f,1,.64f));glow.positionCount=4;
            glow.SetPositions(new[]{new Vector3(side*.82f,.42f,-2.0f),new Vector3(side*.88f,.42f,-2.8f),new Vector3(side*.96f,.39f,-4.0f),new Vector3(side*1.12f,.32f,-5.7f)});
            glow.widthCurve=new AnimationCurve(new Keyframe(0,.35f),new Keyframe(.2f,1),new Keyframe(1,0));
        }
        m.shieldVisual.SetActive(false);m.turboVisual.SetActive(false);
    }

    private static LineRenderer MakeRibbon(Transform root,string name,Material material,float width,Color color)
    {
        var line=Child(root,name).gameObject.AddComponent<LineRenderer>();line.useWorldSpace=false;line.sharedMaterial=material;
        line.widthMultiplier=width;line.numCapVertices=4;line.numCornerVertices=4;line.textureMode=LineTextureMode.Stretch;line.alignment=LineAlignment.View;
        line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;
        var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(color,.22f),new GradientColorKey(color,1)},
            new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(color.a,.15f),new GradientAlphaKey(color.a,.65f),new GradientAlphaKey(0,1)});line.colorGradient=gradient;
        return line;
    }

    private static void DressRunnerStreet(FiretruckRunnerManager m)
    {
        var ground=Mat("Grass","#789879");Mat("Asphalt","#3D4850");Mat("Pavement","#C6C6B8");Mat("Coral","#D88562");Mat("Mint","#4F927D");
        var paving=Mat("DressedPaving","#AFB5A7");
        for(int s=0;s<m.sections.Length;s++)
        {
            var section=m.sections[s].root;
            foreach(var child in section.Cast<Transform>().ToArray())
                if(child.name=="StreetDressing"||child.name.StartsWith("RouteGate")||child.name=="DistrictSign"||child.name=="TreeCrown"||child.name=="TreeTrunk")Object.DestroyImmediate(child.gameObject);
            var seen=new System.Collections.Generic.HashSet<Vector3>();
            foreach(var mark in section.Cast<Transform>().Where(t=>t.name=="LaneMark").ToArray())if(!seen.Add(mark.localPosition))Object.DestroyImmediate(mark.gameObject);
            var dressing=Child(section,"StreetDressing");
            for(int side=-1;side<=1;side+=2)
            {
                Box(dressing,"GroundContinuation",new Vector3(side*29,-.21f,48),new Vector3(29,.15f,96),ground);
                for(int i=0;i<3;i++)
                {
                    float z=16+i*30;
                    var tree=Asset(Town+"/SM_Env_Tree_0"+(1+(i+s)%2)+".fbx","StreetTree",dressing,dressing.position+new Vector3(side*8.2f,.13f,z),new Vector3(3.0f,5.8f,3.0f),new Vector3(0,41*i,0));
                    Box(dressing,"TreeBed",new Vector3(side*8.2f,.07f,z),new Vector3(2.8f,.12f,2.8f),paving);
                    Asset(Town+"/SM_Env_Bush_01.fbx","LowPlanting",dressing,dressing.position+new Vector3(side*7.9f,.18f,z+3.1f),new Vector3(1.9f,.9f,1.5f),new Vector3(0,side*24,0));
                }
                Asset(Town+"/SM_Prop_ParkBench_01.fbx","StreetBench",dressing,dressing.position+new Vector3(side*7.5f,.15f,29),new Vector3(1.6f,1.05f,2.1f),new Vector3(0,side*90,0));
                string[] background={"Env_ResidentBuilding_03.prefab","Env_CommercialBuilding_02.prefab","Env_ResidentBuilding_05.prefab"};
                for(int i=0;i<4;i++)
                    Asset(City+"/"+background[(s+i)%3],"NeighborhoodBackdrop",dressing,dressing.position+new Vector3(side*(23+i%2*5),.1f,7+i*24),new Vector3(11,16+(s+i)%3*4,21),new Vector3(0,-side*90,0));
            }
        }
    }

    private static void ApplyRunnerLight(Transform root,FiretruckRunnerManager m)
    {
        var sun=root.Find("Warm afternoon");
        if(sun!=null){sun.rotation=Quaternion.Euler(40,-32,0);var light=sun.GetComponent<Light>();light.intensity=1.02f;light.color=Hex("#FFF1DC");light.shadowStrength=.72f;}
        RenderSettings.ambientSkyColor=Hex("#B4CBDB");RenderSettings.ambientEquatorColor=Hex("#ABB8B8");RenderSettings.ambientGroundColor=Hex("#69766F");
        RenderSettings.fogColor=Hex("#C4D3D9");RenderSettings.fogStartDistance=60;RenderSettings.fogEndDistance=185;
        string skyPath=Art+"/RunnerSky.mat";var sky=AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if(sky==null){sky=new Material(Shader.Find("Skybox/Procedural"));AssetDatabase.CreateAsset(sky,skyPath);}
        sky.SetColor("_SkyTint",Hex("#819CB5"));sky.SetColor("_GroundColor",Hex("#C4CECA"));sky.SetFloat("_AtmosphereThickness",.65f);sky.SetFloat("_Exposure",1.1f);sky.SetFloat("_SunSize",.022f);
        RenderSettings.skybox=sky;EditorUtility.SetDirty(sky);m.runnerCamera.clearFlags=CameraClearFlags.Skybox;
        var data=m.runnerCamera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;
        data.volumeLayerMask=1<<29;
        var old=root.Find("RunnerColor");if(old!=null)Object.DestroyImmediate(old.gameObject);
        var color=Child(root,"RunnerColor");color.gameObject.layer=29;var volume=color.gameObject.AddComponent<Volume>();volume.isGlobal=true;volume.priority=5;
        string path=Art+"/RunnerColor.asset";var profile=AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if(profile==null){profile=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(profile,path);}
        if(!profile.TryGet<Tonemapping>(out var tone)){tone=profile.Add<Tonemapping>();AssetDatabase.AddObjectToAsset(tone,profile);}tone.mode.Override(TonemappingMode.Neutral);
        if(!profile.TryGet<ColorAdjustments>(out var adjust)){adjust=profile.Add<ColorAdjustments>();AssetDatabase.AddObjectToAsset(adjust,profile);}adjust.contrast.Override(6);adjust.saturation.Override(16);adjust.postExposure.Override(.06f);
        if(!profile.TryGet<Bloom>(out var bloom)){bloom=profile.Add<Bloom>();AssetDatabase.AddObjectToAsset(bloom,profile);}bloom.threshold.Override(1.3f);bloom.intensity.Override(.08f);
        if(!profile.TryGet<Vignette>(out var vignette)){vignette=profile.Add<Vignette>();AssetDatabase.AddObjectToAsset(vignette,profile);}vignette.intensity.Override(.08f);vignette.smoothness.Override(.7f);
        volume.sharedProfile=profile;foreach(var component in profile.components)EditorUtility.SetDirty(component);EditorUtility.SetDirty(profile);
    }
}
