using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Deprem.Learning.Editor
{
    /// <summary>Validate input backends before compiling a mobile player.</summary>
    internal sealed class MobileInputBuildScope : IDisposable
    {
        const int Both = 2;
        internal static bool Active { get; private set; }

        public MobileInputBuildScope()
        {
            if (Active || BuildProfile.GetActiveBuildProfile() != null)
                throw new BuildFailedException("Use the built-in mobile target without a profile override.");
            var field = typeof(BuildProfile).GetField("s_GlobalPlayerSettings", BindingFlags.Static | BindingFlags.NonPublic);
            var instance = field?.GetValue(null) as PlayerSettings;
            if (!instance) throw new BuildFailedException("Cannot resolve the global PlayerSettings input backend.");
            using var settings = new SerializedObject(instance);
            var property = settings.FindProperty("activeInputHandler");
            if (property == null) throw new BuildFailedException("Cannot configure the mobile input backend.");
            if (property.intValue != Both)
                throw new BuildFailedException("Select Tools/Deprem App/Prepare Mobile Input, restart Unity, then build again.");
#if ENABLE_LEGACY_INPUT_MANAGER && ENABLE_INPUT_SYSTEM
            Active = true;
#else
            throw new BuildFailedException("Restart Unity after enabling both the legacy input manager and the input system.");
#endif
        }

        [MenuItem("Tools/Deprem App/Prepare Mobile Input")]
        internal static void PrepareForNextLaunch()
        {
            var field = typeof(BuildProfile).GetField("s_GlobalPlayerSettings", BindingFlags.Static | BindingFlags.NonPublic);
            var instance = field?.GetValue(null) as PlayerSettings;
            if (!instance) throw new BuildFailedException("Cannot resolve global PlayerSettings.");
            using var serialized = new SerializedObject(instance);
            var property = serialized.FindProperty("activeInputHandler");
            if (property == null) throw new BuildFailedException("Cannot resolve active input handling.");
            property.intValue = Both;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            Debug.Log("[Deprem App] Mobile input prepared. Restart Unity before building.");
        }

        public void Dispose()
        {
            Active = false;
        }
    }

    /// <summary>Use one UI input module per EventSystem in the built scenes.</summary>
    internal sealed class MobileInputSceneProcessor : IProcessSceneWithReport
    {
        public int callbackOrder => 100;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (!MobileInputBuildScope.Active || report == null) return;
            bool keepInputSystem = AfetUyanisi.Core.GameSceneRouter.IsGameScene(scene) ||
                                   scene.path.StartsWith("Assets/JamGames/", StringComparison.Ordinal);
            foreach (var root in scene.GetRootGameObjects())
            foreach (var module in root.GetComponentsInChildren<InputSystemUIInputModule>(true))
            {
                var owner = module.gameObject;
                var legacy = owner.GetComponent<StandaloneInputModule>();
                if (keepInputSystem)
                {
                    if (legacy) UnityEngine.Object.DestroyImmediate(legacy);
                    continue;
                }
                UnityEngine.Object.DestroyImmediate(module);
                if (!legacy) owner.AddComponent<StandaloneInputModule>();
            }
        }
    }
}
