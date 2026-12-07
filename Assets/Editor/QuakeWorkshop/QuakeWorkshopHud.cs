using Deprem.Story;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

static partial class QuakeWorkshopAuthoring
{
    internal static void BuildHud(QuakeWorkshopManager game)
    {
        new WorkshopHud().Build(game);
    }

    sealed class WorkshopHud
    {
        const string Art = "Assets/Story/UI/Minigames/QuakeWorkshop/";
        const string Fonts = "Assets/Fonts/StoryPlayful/";
        readonly Color ink = new Color32(36, 60, 65, 255);
        readonly Color pine = new Color32(42, 77, 76, 255);
        readonly Color paper = new Color32(255, 247, 221, 255);
        readonly Color note = new Color32(242, 231, 198, 255);
        readonly Color mint = new Color32(187, 229, 209, 255);
        readonly Color honey = new Color32(255, 193, 94, 255);
        readonly Color shade = new Color32(31, 48, 50, 68);
        readonly Sprite panelSprite = AssetDatabase.LoadAssetAtPath<Sprite>(DepremUITheme.RoundedSpritePath);
        readonly TMP_FontAsset display = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + "Baloo 2 ExtraBold SDF.asset");
        readonly TMP_FontAsset body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + "Lexend SemiBold SDF.asset");

        internal void Build(QuakeWorkshopManager game)
        {
            var canvas = new GameObject("Atölye arayüzü", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var safe = Node(canvas.transform, "Güvenli alan");
            safe.anchorMin = Vector2.zero;
            safe.anchorMax = Vector2.one;
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            safe.gameObject.AddComponent<StorySafeAreaPanel>();
            if (!System.Array.Exists(game.gameObject.scene.GetRootGameObjects(),
                    root => root.GetComponentInChildren<EventSystem>(true) != null))
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            // Fixed envelopes on the shorter screen axis keep the construction site open on tablets and phones.
            var plan = Corner(safe, "Proje levhası", new Vector2(0, 1), 18, -14, 532, 116);
            Panel(plan, "Düşen gölge", 1, -4, 532, 116, shade, 2.4f);
            Panel(plan, "Koyu kontur", 0, 0, 532, 116, ink, 2.4f);
            Panel(plan, "Emaye", 2, 3, 528, 111, pine, 2.4f);
            Panel(plan, "Flama yuvası", 10, 48, 62, 59, mint, 2.7f);
            Icon(plan, "Proje flaması", "flag", 12, 49, 59, 59);
            game.levelText = Label(plan, "Bölüm", "Bölüm 1 / 4", 84, 83, 135, 25, 17, honey, body);
            game.inventoryText = Label(plan, "Parça sayacı", "Kat 0/1   ·   Çapraz 0/1",
                211, 83, 306, 25, 16, paper, body, TextAlignmentOptions.MidlineRight);
            game.titleText = Label(plan, "Yapının adı", "Mahalle evi", 82, 42, 437, 45, 36, paper, display);
            Panel(plan, "Plan şeridi", 5, 5, 522, 35, paper, 3.7f);
            Panel(plan, "Plan işareti", 14, 13, 5, 18, honey, 5);
            game.goalText = Label(plan, "Görev", "1 kat kur", 27, 6, 489, 34, 20, ink, body);

            var exitArea = Corner(safe, "Çıkış", new Vector2(1, 1), -18, -14, 106, 55);
            var exit = Key(exitArea, "Oyunlara dön", 0, 0, 106, 55, paper, game.ExitWorkshop);
            Icon(exit.transform, "Kapı", "exit", 8, 5, 44, 44);
            Label(exit.transform, "Etiket", "Çık", 48, 7, 51, 41, 23, ink, display);

            var shelf = Corner(safe, "Alet çekmecesi", new Vector2(.5f, 0), 0, 14, 672, 173);
            Panel(shelf, "Düşen gölge", 1, -5, 672, 173, shade, 2.1f);
            Panel(shelf, "Metal kasa", 0, 0, 672, 173, ink, 2.1f);
            Panel(shelf, "Çekmece", 2, 4, 668, 167, note, 2.1f);
            Panel(shelf, "Bilgi şeridi", 9, 112, 654, 51, paper, 3.1f);
            Panel(shelf, "Şerit işareti", 17, 122, 5, 30, new Color32(67, 135, 125, 255), 5);
            game.statusText = Label(shelf, "Ustanın notu", "İlk katını seç.", 32, 113, 620, 49,
                21, ink, body, TextAlignmentOptions.MidlineLeft, true);

            game.lightButton = Tool(shelf, 12, 114, "Hafif kat", "light", new Color32(210, 236, 219, 255), game.AddLight);
            game.heavyButton = Tool(shelf, 134, 114, "Ağır kat", "heavy", new Color32(255, 222, 165, 255), game.AddHeavy);
            game.braceButton = Tool(shelf, 256, 112, "Çapraz", "brace", new Color32(250, 226, 185, 255), game.AddBrace);
            game.undoButton = Tool(shelf, 376, 81, "Geri al", "undo", paper, game.Undo, 56);
            game.testButton = Key(shelf, "Sarsıntı testi", 465, 12, 195, 92, honey, game.PrimaryAction);
            Icon(game.testButton.transform, "Sismograf", "test", 7, 12, 69, 69);
            game.testLabel = Label(game.testButton.transform, "Test eylemi", "Sına", 75, 8, 111, 75,
                27, ink, display, TextAlignmentOptions.Center, true);
        }

        Button Tool(RectTransform parent, int x, int width, string title, string icon, Color color,
            UnityAction action, int artSize = 69)
        {
            var key = Key(parent, title, x, 12, width, 92, color, action);
            Icon(key.transform, "Parça resmi", icon, (width - artSize) / 2f, 26 + (69 - artSize) / 2f, artSize, artSize);
            Label(key.transform, "Etiket", title, 3, 3, width - 6, 33, 21, ink, display, TextAlignmentOptions.Center);
            return key;
        }

        Button Key(Transform parent, string name, float x, float y, float w, float h, Color color, UnityAction action)
        {
            var key = Box(parent, name, x, y, w, h);
            Panel(key, "Kenar", 0, -1, w, h, ink, 2.7f);
            var face = Panel(key, "Basma yüzü", 2, 3, w - 4, h - 5, color, 2.7f);
            face.raycastTarget = true;
            var button = key.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.highlightedColor = new Color(.96f, 1f, .98f);
            colors.pressedColor = new Color(.72f, .83f, .78f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(.61f, .62f, .62f);
            colors.fadeDuration = .08f;
            button.colors = colors;
            UnityEventTools.AddPersistentListener(button.onClick, action);
            return button;
        }

        TextMeshProUGUI Label(Transform parent, string name, string caption, float x, float y, float w, float h,
            float size, Color color, TMP_FontAsset font, TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft,
            bool wrap = false)
        {
            var label = Box(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            label.text = caption;
            label.font = font;
            label.color = color;
            label.alignment = alignment;
            label.fontSize = size;
            label.enableAutoSizing = true;
            label.fontSizeMax = size;
            label.fontSizeMin = size * .76f;
            label.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            return label;
        }

        Image Panel(Transform parent, string name, float x, float y, float w, float h, Color color, float pixelsPerUnit)
        {
            var image = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = panelSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = pixelsPerUnit;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void Icon(Transform parent, string name, string file, float x, float y, float w, float h)
        {
            var image = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + file + ".png");
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        static RectTransform Node(Transform parent, string name)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            return Corner(parent, name, Vector2.zero, x, y, w, h);
        }

        static RectTransform Corner(Transform parent, string name, Vector2 anchor, float x, float y, float w, float h)
        {
            var rect = Node(parent, name);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }
    }
}
