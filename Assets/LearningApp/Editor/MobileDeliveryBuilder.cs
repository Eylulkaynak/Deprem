using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Deprem.Learning.Editor
{
    /// <summary>Editor-only iOS export, using the same integrated scenes as Android.</summary>
    public static class MobileDeliveryBuilder
    {
#if UNITY_IOS
        [UnityEditor.Callbacks.PostProcessBuild]
        static void ConfigureJamGames(BuildTarget target, string output)
        {
            if (target != BuildTarget.iOS) return;
            string path = Path.Combine(output, "Info.plist");
            var plist = new UnityEditor.iOS.Xcode.PlistDocument();
            plist.ReadFromFile(path);
            if (PlayerSettings.insecureHttpOption == InsecureHttpOption.NotAllowed)
                plist.root.values.Remove("NSAppTransportSecurity");
            foreach (string key in new[] { "UISupportedInterfaceOrientations", "UISupportedInterfaceOrientations~ipad" })
            {
                var orientations = plist.root.CreateArray(key);
                orientations.AddString("UIInterfaceOrientationPortrait");
                orientations.AddString("UIInterfaceOrientationLandscapeLeft");
                orientations.AddString("UIInterfaceOrientationLandscapeRight");
            }
            plist.WriteToFile(path);
            string projectPath = UnityEditor.iOS.Xcode.PBXProject.GetPBXProjectPath(output);
            var project = new UnityEditor.iOS.Xcode.PBXProject();
            project.ReadFromFile(projectPath);
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "WebKit.framework", false);
            project.WriteToFile(projectPath);
        }
#endif
        [MenuItem("Tools/Deprem App/Build iOS Xcode Project")]
        public static void BuildIOS() => ExportIOS(iOSSdkVersion.DeviceSDK);

        public static void BuildIOSSimulator() => ExportIOS(iOSSdkVersion.SimulatorSDK);

        private static void ExportIOS(iOSSdkVersion sdkVersion)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
                throw new BuildFailedException("iOS Build Support is required for Unity 6000.0.58f2.");
            string output = Environment.GetEnvironmentVariable("DEPREM_IOS_BUILD_PATH");
            if (string.IsNullOrWhiteSpace(output)) output = "Builds/DepremApp/iOS";
            output = Path.GetFullPath(output);
            Directory.CreateDirectory(output);
            var backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.iOS);
            var sdk = PlayerSettings.iOS.sdkVersion;
            var simulatorArchitecture = PlayerSettings.iOS.simulatorSdkArchitecture;
            var http = PlayerSettings.insecureHttpOption;
            bool fullScreen = PlayerSettings.iOS.requiresFullScreen;
            string buildNumber = PlayerSettings.iOS.buildNumber;
            bool simulator = sdkVersion == iOSSdkVersion.SimulatorSDK;
            var mobilePipeline = simulator
                ? AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset")
                : null;
            int msaaSamples = mobilePipeline == null ? 1 : mobilePipeline.msaaSampleCount;
            try
            {
                using var input = new MobileInputBuildScope();
                LearningAppBuilder.ConfigureMobile();
                LearningAppBuilder.Validate();
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, ScriptingImplementation.IL2CPP);
                PlayerSettings.iOS.sdkVersion = sdkVersion;
                if (simulator)
                {
                    PlayerSettings.iOS.simulatorSdkArchitecture = RuntimeInformation.ProcessArchitecture == Architecture.Arm64
                        ? AppleMobileArchitectureSimulator.ARM64
                        : AppleMobileArchitectureSimulator.X86_64;
                    // The simulator's single-sample back buffer rejects URP's multisample render pass.
                    if (mobilePipeline != null && msaaSamples > 1)
                    {
                        mobilePipeline.msaaSampleCount = 1;
                        EditorUtility.SetDirty(mobilePipeline);
                        AssetDatabase.SaveAssetIfDirty(mobilePipeline);
                    }
                }
                PlayerSettings.insecureHttpOption = InsecureHttpOption.NotAllowed;
                PlayerSettings.iOS.requiresFullScreen = true;
                if (string.IsNullOrEmpty(buildNumber) || buildNumber == "0") PlayerSettings.iOS.buildNumber = "1";
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                    scenes = scenes, locationPathName = output, target = BuildTarget.iOS,
                    options = BuildOptions.CompressWithLz4HC
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"iOS export {report.summary.result}: {report.summary.totalErrors} errors.");
                RemoveUnusedWindowsSymbolToolPath(output);
                File.WriteAllText(Path.Combine(output, "ios-build-info.txt"),
                    $"Result: {report.summary.result}\nTarget: iOS Xcode project ({sdkVersion})\nUnity: {Application.unityVersion}\n" +
                    $"Version: {PlayerSettings.bundleVersion} ({PlayerSettings.iOS.buildNumber})\n" +
                    $"Bundle identifier: {PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS)}\n" +
                    $"Scenes: {scenes.Length}\nSigning and device installation: pending on Mac/Xcode\n\n" + string.Join("\n", scenes) + "\n");
                Debug.Log("[Deprem App] IOS XCODE EXPORT SUCCEEDED: " + output);
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.iOS, backend);
                PlayerSettings.iOS.sdkVersion = sdk;
                if (simulator)
                    PlayerSettings.iOS.simulatorSdkArchitecture = simulatorArchitecture;
                PlayerSettings.insecureHttpOption = http;
                PlayerSettings.iOS.requiresFullScreen = fullScreen;
                PlayerSettings.iOS.buildNumber = buildNumber;
                if (mobilePipeline != null && mobilePipeline.msaaSampleCount != msaaSamples)
                {
                    mobilePipeline.msaaSampleCount = msaaSamples;
                    EditorUtility.SetDirty(mobilePipeline);
                    AssetDatabase.SaveAssetIfDirty(mobilePipeline);
                }
            }
        }

        static void RemoveUnusedWindowsSymbolToolPath(string output)
        {
            if (Application.platform != RuntimePlatform.WindowsEditor) return;
            var path = Path.Combine(output, "Unity-iPhone.xcodeproj/project.pbxproj");
            var text = File.ReadAllText(path);
            // iOS compilation does not request .usym generation. Unity's Windows exporter
            // still writes its host-only exe path into the otherwise portable Xcode script.
            if (text.Contains("--generate-usym-file"))
                throw new BuildFailedException("Xcode symbol generation needs a Mac usym tool; inspect the generated project.");
            const string option = "--usymtool-path=\\\"";
            int start = text.IndexOf(option, StringComparison.Ordinal);
            if (start < 0) return;
            int valueStart = start + option.Length;
            int end = text.IndexOf("\\\"", valueStart, StringComparison.Ordinal);
            if (end < 0) throw new BuildFailedException("Unexpected Xcode usym argument quoting.");
            var value = text.Substring(valueStart, end - valueStart);
            if (value.Length < 3 || !char.IsLetter(value[0]) || value[1] != ':') return;
            text = text.Remove(start, end + 2 - start);
            File.WriteAllText(path, text);
            Debug.Log("[Deprem App] Removed unused Windows symbol-tool path from the portable Xcode project.");
        }
    }
}
