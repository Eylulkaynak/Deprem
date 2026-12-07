using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    internal static class YanYanaOcclusionBake
    {
        [MenuItem("Tools/Yan Yana/Performance/Bake fixed building visibility")]
        public static void Bake()
        {
            YanYanaFrameWork.Bake();
            var scene = SceneManager.GetActiveScene();
            var renderers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshRenderer>(true));
            foreach (var r in renderers)
            {
                var flags = GameObjectUtility.GetStaticEditorFlags(r.gameObject);
                // The game moves furniture and hides roofs during interactions. Only fixed
                // opaque architecture may permanently block sight lines in the baked data.
                bool architecture = r.name.StartsWith("HouseVolume_", StringComparison.Ordinal) ||
                    r.name == "Architecture_NorthWall" || r.name == "Architecture_WestWall" || r.name == "Architecture_Floor";
                var updated = architecture && r.enabled && r.gameObject.activeInHierarchy
                    ? flags | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic
                    : flags & ~StaticEditorFlags.OccluderStatic;
                if (updated != flags) GameObjectUtility.SetStaticEditorFlags(r.gameObject, updated);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            StaticOcclusionCulling.Compute();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            string data = System.IO.Path.ChangeExtension(scene.path, null) + "/OcclusionCullingData.asset";
            if (!AssetDatabase.GetDependencies(scene.path, false).Contains(data))
                throw new InvalidOperationException("The authored scene has no baked visibility reference.");
            Debug.Log("Yan Yana visibility baked into " + data);
        }
    }
}
