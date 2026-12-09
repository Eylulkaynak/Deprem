using System;
using System.IO;
using System.Linq;
using Deprem.Learning;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace Deprem.Learning.Editor
{
    public static class LearningAppBuilder
    {
        public const string ScenePath = "Assets/LearningApp/Scenes/Deprem_App.unity";
        private const string PanelPath = "Assets/LearningApp/Resources/LearningApp/PanelSettings.asset";
        private const string FontPath = "Assets/Fonts/StoryPlayful/Lexend-Regular.ttf";

        [MenuItem("Tools/Deprem App/Create or Update Native App Scene")]
        public static void BuildScene()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Exit Play mode before creating the scene.");
            AssetDatabase.Refresh();
            Directory.CreateDirectory("Assets/LearningApp/Scenes");
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, PanelPath);
            }
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize; panel.referenceResolution = new Vector2Int(540, 960);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; panel.match = 0;
            const string themePath = "Assets/LearningApp/Resources/LearningApp/AppTheme.tss";
            if (!File.Exists(themePath)) File.WriteAllText(themePath, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(themePath); panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);
            EditorUtility.SetDirty(panel);
            // Additive authoring preserves any unrelated open and unsaved scene.
            Scene prior = SceneManager.GetActiveScene();
            bool replaceEmpty = string.IsNullOrEmpty(prior.path) && !prior.isDirty;
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, replaceEmpty ? NewSceneMode.Single : NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var cameraObject = new GameObject("App Camera"); var camera = cameraObject.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = LearningImoBrandSetup.BrandBlue; camera.cullingMask = 0; cameraObject.tag = "MainCamera";
                cameraObject.AddComponent<AudioListener>();
                var app = new GameObject("Deprem Native Learning App"); var document = app.AddComponent<UIDocument>();
                document.panelSettings = panel; document.visualTreeAsset = Resources.Load<VisualTreeAsset>("LearningApp/App");
                var controller = app.AddComponent<LearningAppController>();
                var serialized = new SerializedObject(controller); serialized.FindProperty("bodyFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(FontPath); serialized.ApplyModifiedPropertiesWithoutUndo();
                var events = new GameObject("EventSystem"); events.AddComponent<EventSystem>(); events.AddComponent<StandaloneInputModule>();
                LearningImoBrandSetup.Bake(scene, app);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            finally
            {
                if (!replaceEmpty) EditorSceneManager.CloseScene(scene, true);
                if (prior.IsValid() && prior.isLoaded) SceneManager.SetActiveScene(prior);
            }
            ConfigureBuildScenes(); AssetDatabase.SaveAssets();
            Debug.Log("[Deprem App] Native app scene created with the learning catalog and 3D scene navigation.");
        }

        [MenuItem("Tools/Deprem App/Open Native App")]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath)) BuildScene();
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tools/Deprem App/Configure Mobile Build")]
        public static void ConfigureMobile()
        {
            ConfigureBuildScenes();
            ConfigureLearningReminders();
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LearningApp/Branding/DepremAppIcon.png");
            if (icon == null) throw new BuildFailedException("Missing Deprem Kahramanlari app icon.");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Application);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
            AssetDatabase.SaveAssets(); Debug.Log("[Deprem App] App starts in portrait. Jam games support landscape.");
        }
        public static void ConfigureLearningReminders()
        {
            Unity.Notifications.NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch = false;
            Unity.Notifications.NotificationSettings.AndroidSettings.RescheduleOnDeviceRestart = true;
        }

        [MenuItem("Tools/Deprem App/Configure Build Scenes")]
        public static void ConfigureBuildScenes()
        {
            foreach (string scene in MinigameSceneCatalog.OrderedScenePaths)
                if (!File.Exists(scene)) throw new FileNotFoundException("Missing integrated scene", scene);
            MinigameSceneCatalog.PublishBuildSettings();
        }

        [MenuItem("Tools/Deprem App/Validate Native App")]
        public static void Validate()
        {
            var data = LearningCatalog.Load();
            if (data.Courses(false).Length < 63 || data.Courses(true).Length < 28 || data.Levels(false).Length != 8 || data.Levels(true).Length != 8) throw new InvalidDataException("Learning catalog is incomplete.");
            foreach (var course in data.courses)
                foreach (var exercise in course.exercises)
                    if (exercise.kind != "info" && (exercise.choices == null || exercise.choices.Count(c => c.correct) != 1)) throw new InvalidDataException("Invalid question: " + course.id);
            foreach (var art in data.art) if (Resources.Load<Texture2D>(art.resource) == null) throw new FileNotFoundException("Missing art: " + art.key);
            if (EditorBuildSettings.scenes.FirstOrDefault(s => s.enabled)?.path != ScenePath) throw new InvalidDataException("Deprem_App must be the first enabled scene.");
            if (!EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).SequenceEqual(MinigameSceneCatalog.OrderedScenePaths))
                throw new InvalidDataException("Build scenes must match MinigameSceneCatalog.OrderedScenePaths, with Deprem_App first.");
            Debug.Log($"[Deprem App] VALIDATED: {data.courses.Length} courses, 8 mini-games in both modes, all art, native startup scene.");
        }

        [MenuItem("Tools/Deprem App/Build Android APK")]
        public static void BuildAndroid()
        {
            BuildAndroid(false);
        }

        [MenuItem("Tools/Deprem App/Build Google Play Internal AAB")]
        public static void BuildGooglePlayInternal()
        {
            BuildAndroid(true);
        }

        private static void BuildAndroid(bool googlePlay)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
                throw new BuildFailedException("Install Android Build Support (SDK, NDK and OpenJDK) for Unity 6000.0.58f2 in Unity Hub first.");
            string output = Environment.GetEnvironmentVariable("DEPREM_ANDROID_BUILD_PATH");
            if (string.IsNullOrWhiteSpace(output)) output = googlePlay ? "Builds/DepremApp/Deprem-Internal.aab" : "Builds/DepremApp/DepremApp.apk";
            output = Path.GetFullPath(output);
            if (!string.Equals(Path.GetExtension(output), googlePlay ? ".aab" : ".apk", StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Build output extension does not match the selected Android format.");
            string uploadKeystore = Environment.GetEnvironmentVariable("DEPREM_ANDROID_KEYSTORE_PATH");
            string uploadPassword = Environment.GetEnvironmentVariable("DEPREM_ANDROID_KEYSTORE_PASSWORD");
            string uploadAlias = Environment.GetEnvironmentVariable("DEPREM_ANDROID_KEY_ALIAS");
            string uploadAliasPassword = Environment.GetEnvironmentVariable("DEPREM_ANDROID_KEY_PASSWORD");
            if (googlePlay && (!File.Exists(uploadKeystore) || string.IsNullOrEmpty(uploadPassword) ||
                               string.IsNullOrEmpty(uploadAlias) || string.IsNullOrEmpty(uploadAliasPassword)))
                throw new BuildFailedException("Google Play requires upload signing credentials in DEPREM_ANDROID_KEYSTORE_PATH, DEPREM_ANDROID_KEYSTORE_PASSWORD, DEPREM_ANDROID_KEY_ALIAS and DEPREM_ANDROID_KEY_PASSWORD.");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            bool appBundle = EditorUserBuildSettings.buildAppBundle;
            bool exportProject = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            MobileTextureSubtarget textureFormat = EditorUserBuildSettings.androidBuildSubtarget;
            bool expansionFiles = PlayerSettings.Android.splitApplicationBinary;
            bool customKeystore = PlayerSettings.Android.useCustomKeystore;
            string keystoreName = PlayerSettings.Android.keystoreName, keystorePassword = PlayerSettings.Android.keystorePass;
            string keyaliasName = PlayerSettings.Android.keyaliasName, keyaliasPassword = PlayerSettings.Android.keyaliasPass;
            AndroidArchitecture architectures = PlayerSettings.Android.targetArchitectures;
            AndroidSdkVersions minSdk = PlayerSettings.Android.minSdkVersion, targetSdk = PlayerSettings.Android.targetSdkVersion;
            var backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            bool defaultGraphics = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
            var graphics = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
            UIOrientation orientation = PlayerSettings.defaultInterfaceOrientation;
            bool portrait = PlayerSettings.allowedAutorotateToPortrait, upsideDown = PlayerSettings.allowedAutorotateToPortraitUpsideDown;
            bool landscapeLeft = PlayerSettings.allowedAutorotateToLandscapeLeft, landscapeRight = PlayerSettings.allowedAutorotateToLandscapeRight;
#if UNITY_ANDROID
            string sdk = UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath;
            string ndk = UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath;
            string jdk = UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath;
            string gradle = UnityEditor.Android.AndroidExternalToolsSettings.gradlePath;
#endif
            try
            {
                using var input = new MobileInputBuildScope();
#if UNITY_ANDROID
                string sdkOverride = Environment.GetEnvironmentVariable("DEPREM_ANDROID_SDK_PATH");
                string ndkOverride = Environment.GetEnvironmentVariable("DEPREM_ANDROID_NDK_PATH");
                string jdkOverride = Environment.GetEnvironmentVariable("DEPREM_ANDROID_JDK_PATH");
                string gradleOverride = Environment.GetEnvironmentVariable("DEPREM_ANDROID_GRADLE_PATH");
                if (!string.IsNullOrWhiteSpace(sdkOverride)) UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = Path.GetFullPath(sdkOverride);
                if (!string.IsNullOrWhiteSpace(ndkOverride)) UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath = Path.GetFullPath(ndkOverride);
                if (!string.IsNullOrWhiteSpace(jdkOverride)) UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath = Path.GetFullPath(jdkOverride);
                if (!string.IsNullOrWhiteSpace(gradleOverride)) UnityEditor.Android.AndroidExternalToolsSettings.gradlePath = Path.GetFullPath(gradleOverride);
#endif
                ConfigureMobile(); Validate();
                // Play receives a release AAB; Unity delivers the additional scenes as install-time assets.
                EditorUserBuildSettings.buildAppBundle = googlePlay;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ETC2;
                PlayerSettings.Android.splitApplicationBinary = googlePlay;
                PlayerSettings.Android.useCustomKeystore = googlePlay;
                if (googlePlay)
                {
                    PlayerSettings.Android.keystoreName = Path.GetFullPath(uploadKeystore);
                    PlayerSettings.Android.keystorePass = uploadPassword;
                    PlayerSettings.Android.keyaliasName = uploadAlias;
                    PlayerSettings.Android.keyaliasPass = uploadAliasPassword;
                }
                PlayerSettings.Android.targetArchitectures = googlePlay ? AndroidArchitecture.ARM64 :
                    AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
                // Google Play automatic protection requires Android 7.0 or newer.
                PlayerSettings.Android.minSdkVersion = googlePlay
                    ? AndroidSdkVersions.AndroidApiLevel24
                    : AndroidSdkVersions.AndroidApiLevel23;
                PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = scenes, locationPathName = output, target = BuildTarget.Android, options = BuildOptions.None
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Android build {report.summary.result}: {report.summary.totalErrors} errors.");
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(output), "android-build-info.txt"),
                    $"Result: {report.summary.result}\nTarget: Android {(googlePlay ? "AAB (Google Play internal)" : "APK")}\n" +
                    $"Package: {PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android)}\nVersion: {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode})\n" +
                    $"Architectures: {PlayerSettings.Android.targetArchitectures}\nMinimum API: {(int)PlayerSettings.Android.minSdkVersion}\nTarget API: {(int)PlayerSettings.Android.targetSdkVersion}\n" +
                    $"Signing: {(googlePlay ? "Upload key" : "Android debug key")}\nDevelopment build: false\n" +
                    $"Scenes: {scenes.Length}\nBytes: {new FileInfo(output).Length}\n\n" + string.Join("\n", scenes) + "\n");
                Debug.Log($"[Deprem App] ANDROID BUILD SUCCEEDED: {output}; {scenes.Length} scenes.");
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = appBundle;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = exportProject;
                EditorUserBuildSettings.androidBuildSubtarget = textureFormat;
                PlayerSettings.Android.splitApplicationBinary = expansionFiles;
                PlayerSettings.Android.useCustomKeystore = customKeystore;
                PlayerSettings.Android.keystoreName = keystoreName;
                PlayerSettings.Android.keystorePass = keystorePassword;
                PlayerSettings.Android.keyaliasName = keyaliasName;
                PlayerSettings.Android.keyaliasPass = keyaliasPassword;
                PlayerSettings.Android.targetArchitectures = architectures;
                PlayerSettings.Android.minSdkVersion = minSdk; PlayerSettings.Android.targetSdkVersion = targetSdk;
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, backend);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, graphics);
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, defaultGraphics);
                PlayerSettings.defaultInterfaceOrientation = orientation;
                PlayerSettings.allowedAutorotateToPortrait = portrait; PlayerSettings.allowedAutorotateToPortraitUpsideDown = upsideDown;
                PlayerSettings.allowedAutorotateToLandscapeLeft = landscapeLeft; PlayerSettings.allowedAutorotateToLandscapeRight = landscapeRight;
#if UNITY_ANDROID
                if (Directory.Exists(sdk)) UnityEditor.Android.AndroidExternalToolsSettings.sdkRootPath = sdk;
                if (Directory.Exists(ndk)) UnityEditor.Android.AndroidExternalToolsSettings.ndkRootPath = ndk;
                if (Directory.Exists(jdk)) UnityEditor.Android.AndroidExternalToolsSettings.jdkRootPath = jdk;
                if (Directory.Exists(gradle)) UnityEditor.Android.AndroidExternalToolsSettings.gradlePath = gradle;
#endif
            }
        }

        [MenuItem("Tools/Deprem App/Build Windows EXE")]
        public static void BuildWindows()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                throw new BuildFailedException("Windows Build Support is required.");
            ConfigureBuildScenes(); Validate();
            string output = Environment.GetEnvironmentVariable("DEPREM_WINDOWS_BUILD_PATH");
            if (string.IsNullOrWhiteSpace(output)) output = "Builds/DepremApp/Windows/DepremApp.exe";
            output = Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            foreach (string scene in scenes)
                if (!File.Exists(scene)) throw new FileNotFoundException("Missing build scene", scene);
            int width = PlayerSettings.defaultScreenWidth, height = PlayerSettings.defaultScreenHeight;
            FullScreenMode fullscreen = PlayerSettings.fullScreenMode;
            bool resizable = PlayerSettings.resizableWindow;
            try
            {
                PlayerSettings.defaultScreenWidth = 540; PlayerSettings.defaultScreenHeight = 960;
                PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = scenes, locationPathName = output,
                    target = BuildTarget.StandaloneWindows64, options = BuildOptions.Development
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"Windows build {report.summary.result}: {report.summary.totalErrors} errors.");
                File.WriteAllText(Path.Combine(Path.GetDirectoryName(output), "build-info.txt"),
                    $"Result: {report.summary.result}\nTarget: Windows x64\nScenes: {scenes.Length}\nBytes: {report.summary.totalSize}\n\n" + string.Join("\n", scenes) + "\n");
                Debug.Log($"[Deprem App] WINDOWS BUILD SUCCEEDED: {output}; {scenes.Length} scenes.");
            }
            finally
            {
                PlayerSettings.defaultScreenWidth = width; PlayerSettings.defaultScreenHeight = height;
                PlayerSettings.fullScreenMode = fullscreen; PlayerSettings.resizableWindow = resizable;
            }
        }
    }

#if UNITY_ANDROID && UNITY_EDITOR_WIN
    public sealed class LearningAndroidWindowsTrust : UnityEditor.Android.IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 10000;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (Environment.GetEnvironmentVariable("DEPREM_ANDROID_WINDOWS_TRUST") != "1") return;
            string properties = Path.Combine(Directory.GetParent(path).FullName, "gradle.properties");
            File.AppendAllText(properties,
                "\nsystemProp.javax.net.ssl.trustStoreType=Windows-ROOT\nsystemProp.javax.net.ssl.trustStore=NONE\n");
        }
    }
#endif

    public sealed class LearningArtImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            bool skin = assetPath.StartsWith("Assets/LearningApp/Resources/LearningApp/SourceSkin/", StringComparison.Ordinal);
            if (!skin && !assetPath.StartsWith("Assets/LearningApp/Resources/LearningApp/Art/", StringComparison.Ordinal)) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default; importer.alphaIsTransparency = true;
            importer.isReadable = false; importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.Compressed;
            bool wordmark = assetPath == "Assets/LearningApp/Resources/LearningApp/Art/ui-menu-logo.png";
            // These illustrations appear both as large cards and as small map or toolbar icons.
            bool scaledIllustration = wordmark || assetPath.Contains("/item-") || assetPath.Contains("/icon-");
            importer.mipmapEnabled = scaledIllustration;
            importer.filterMode = scaledIllustration ? FilterMode.Trilinear : FilterMode.Bilinear;
            if (skin || wordmark)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                if (!assetPath.Contains("/Items/"))
                {
                    importer.maxTextureSize = wordmark ? 1024 : 2048;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                }
            }
        }
        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/LearningApp/", StringComparison.Ordinal)) return;
            var importer = (AudioImporter)assetImporter; var settings = importer.defaultSampleSettings;
            if (assetPath.StartsWith("Assets/LearningApp/Resources/LearningApp/Audio/lesson-", StringComparison.Ordinal))
            {
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.compressionFormat = AudioCompressionFormat.PCM;
                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                return;
            }
            settings.loadType = AudioClipLoadType.Streaming; settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.5f; importer.defaultSampleSettings = settings;
        }
    }
}
