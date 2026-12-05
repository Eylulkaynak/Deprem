using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;

namespace Deprem.Learning.Editor
{
    // Bakes the opening into scene objects and Timeline assets. No player script is required.
    public static class LearningImoBrandSetup
    {
        public const string OpeningName = "IMO Opening";
        public const string Folder = "Assets/LearningApp/Branding";
        public const double Reveal = 1.65;
        public const double Duration = 2.2;
        public static readonly Color BrandBlue = new Color32(25, 33, 105, 255);

        public static void ApplyToAppScene()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Use the menu to apply branding in the open app scene.");
            EditorSceneManager.OpenScene(LearningAppBuilder.ScenePath);
            Apply();
        }

        [MenuItem("Tools/Deprem App/Branding/Apply IMO Opening")]
        public static void Apply()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before authoring the opening.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != LearningAppBuilder.ScenePath) throw new InvalidOperationException("Open Deprem_App first.");
            var app = scene.GetRootGameObjects().First(go => go.GetComponent<LearningAppController>() != null);
            Bake(scene, app);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[IMO Branding] Blue opening saved to Deprem_App.");
        }

        public static void Bake(Scene scene, GameObject app)
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.backgroundColor = BrandBlue;
            var previous = scene.GetRootGameObjects().FirstOrDefault(go => go.name == OpeningName);
            if (previous != null) Undo.DestroyObjectImmediate(previous);

            var host = new GameObject(OpeningName);
            SceneManager.MoveGameObjectToScene(host, scene);
            Undo.RegisterCreatedObjectUndo(host, "Create IMO opening");
            var director = host.AddComponent<PlayableDirector>();
            director.playOnAwake = true;
            director.extrapolationMode = DirectorWrapMode.None;
            director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;

            var canvasRect = Rect("Splash Canvas", host.transform, Vector2.zero);
            var canvas = canvasRect.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = canvasRect.gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(540, 960);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            canvasRect.gameObject.AddComponent<GraphicRaycaster>();
            var animator = canvasRect.gameObject.AddComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;

            var background = Rect("Brand Blue", canvasRect, Vector2.zero);
            background.anchorMin = Vector2.zero;
            background.anchorMax = Vector2.one;
            background.offsetMin = background.offsetMax = Vector2.zero;
            background.gameObject.AddComponent<Image>().color = BrandBlue;

            var lockup = Rect("Logo Lockup", canvasRect, new Vector2(420, 210));
            lockup.gameObject.AddComponent<CanvasGroup>();
            var logo = Rect("IMO Logo", lockup, new Vector2(152, 152));
            logo.anchoredPosition = new Vector2(0, 44);
            var logoImage = logo.gameObject.AddComponent<RawImage>();
            logoImage.texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LearningApp/Resources/LearningApp/Brand/imo-logo-transparent.png");
            logoImage.raycastTarget = false;
            if (logoImage.texture == null) throw new InvalidOperationException("The existing IMO logo is missing.");

            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/StoryPlayful/Lexend-Regular.ttf");
            if (font == null) throw new InvalidOperationException("The opening typeface is missing.");
            Caption(lockup, "Chamber", "KTMMOB", font, 14, -38, new Color32(205, 218, 245, 255));
            Caption(lockup, "Institution", "İnşaat Mühendisleri Odası", font, 24, -67, Color.white);

            var animation = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/IMO_Opening.anim");
            if (animation == null)
            {
                animation = new AnimationClip { frameRate = 60 };
                AssetDatabase.CreateAsset(animation, Folder + "/IMO_Opening.anim");
            }
            foreach (var binding in AnimationUtility.GetCurveBindings(animation)) AnimationUtility.SetEditorCurve(animation, binding, null);
            Curve(animation, "Logo Lockup", typeof(CanvasGroup), "m_Alpha", 0, 0, 0.2f, 1, 1.45f, 1, (float)Reveal, 0);
            Curve(animation, "Brand Blue", typeof(Image), "m_Color.a", 0, 1, (float)Reveal, 1, (float)Duration, 0);
            var settings = AnimationUtility.GetAnimationClipSettings(animation);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(animation, settings);
            EditorUtility.SetDirty(animation);

            var timeline = AssetDatabase.LoadAssetAtPath<TimelineAsset>(Folder + "/IMO_Opening.playable");
            if (timeline == null)
            {
                timeline = ScriptableObject.CreateInstance<TimelineAsset>();
                AssetDatabase.CreateAsset(timeline, Folder + "/IMO_Opening.playable");
            }
            foreach (var track in timeline.GetRootTracks().ToArray()) timeline.DeleteTrack(track);
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = Duration;
            director.playableAsset = timeline;
            var motion = timeline.CreateTrack<AnimationTrack>(null, "Logo fade");
            motion.trackOffset = TrackOffset.ApplySceneOffsets;
            var motionClip = motion.CreateClip(animation);
            motionClip.start = 0;
            motionClip.duration = Duration;
            motionClip.easeInDuration = motionClip.easeOutDuration = 0;
            director.SetGenericBinding(motion, animator);
            Activation(timeline, director, "Splash visibility", canvasRect.gameObject, 0, Duration, ActivationTrack.PostPlaybackState.Inactive);
            Activation(timeline, director, "Open application", app, Reveal, Duration - Reveal, ActivationTrack.PostPlaybackState.Active);

            // The Timeline reveals the app after the institutional mark fades.
            Undo.RecordObject(app, "Delay application until IMO opening");
            app.SetActive(false);
            foreach (var camera in scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Camera>(true)))
            {
                Undo.RecordObject(camera, "Set IMO camera background");
                camera.backgroundColor = BrandBlue;
            }
            EditorUtility.SetDirty(timeline);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer = 5;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            return rect;
        }

        private static void Caption(Transform parent, string name, string value, Font font, int fontSize, float y, Color color)
        {
            var rect = Rect(name, parent, new Vector2(440, 34));
            rect.anchoredPosition = new Vector2(0, y);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.text = value;
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = color;
            label.raycastTarget = false;
        }

        private static void Curve(AnimationClip clip, string path, Type type, string property, params float[] values)
        {
            var keys = new Keyframe[values.Length / 2];
            for (int i = 0; i < keys.Length; i++) keys[i] = new Keyframe(values[i * 2], values[i * 2 + 1], 0, 0);
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), new AnimationCurve(keys));
        }

        private static void Activation(TimelineAsset timeline, PlayableDirector director, string name, GameObject target,
            double start, double duration, ActivationTrack.PostPlaybackState finalState)
        {
            var track = timeline.CreateTrack<ActivationTrack>(null, name);
            track.postPlaybackState = finalState;
            var clip = track.CreateDefaultClip();
            clip.start = start;
            clip.duration = duration;
            director.SetGenericBinding(track, target);
        }
    }
}
