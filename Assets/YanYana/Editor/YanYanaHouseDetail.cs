using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    internal static class YanYanaHouseDetail
    {
        const string Folder = "Assets/YanYana/Art/Models/Distance/";
        const string Distant = "Uzak görünüm";

        internal static bool Bake(Scene scene)
        {
            var houses = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Where(t => t.name.StartsWith("Hacimli KKTC evi ", StringComparison.Ordinal)).ToArray();
            if (houses.Length == 0) return false;
            var paint = HousePaint();
            bool changed = false;
            foreach (var house in houses)
            {
                var group = house.GetComponent<LODGroup>();
                var current = house.Find(Distant);
                var levels = group ? group.GetLODs() : Array.Empty<LOD>();
                if (levels.Length == 2 && levels[1].renderers.Length == 1 &&
                    levels[1].renderers[0] && levels[1].renderers[0].sharedMaterial == paint) continue;

                var high = house.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => !current || !r.transform.IsChildOf(current)).ToArray();
                var source = high[0].GetComponent<MeshFilter>().sharedMesh;
                string file = Path.GetFileName(AssetDatabase.GetAssetPath(source));
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + file);
                if (!model) throw new FileNotFoundException("Missing distant model", file);

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, house);
                var low = instance.GetComponentsInChildren<MeshRenderer>(true).Single();
                if (low.sharedMaterials.Length != 1) throw new InvalidOperationException("Expected one paint palette on " + file);
                low.sharedMaterial = paint;
                PrefabUtility.RecordPrefabInstancePropertyModifications(low);
                GameObjectUtility.SetStaticEditorFlags(low.gameObject, StaticEditorFlags.OccludeeStatic);

                var highBounds = BoundsOf(high);
                // One mesh has a tighter world AABB than the union of rotated tile and trim bounds.
                    if (Vector3.Distance(highBounds.min, low.bounds.min) > .22f || Vector3.Distance(highBounds.max, low.bounds.max) > .22f)
                    throw new InvalidOperationException($"House bounds differ on {file}: {highBounds} / {low.bounds}");
                if (current) UnityEngine.Object.DestroyImmediate(current.gameObject);
                instance.name = Distant;
                if (!group) group = house.gameObject.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(.8f, high), new LOD(0f, new Renderer[] { low }) });
                group.RecalculateBounds();
                changed = true;
            }
            return changed;
        }

        static Material HousePaint()
        {
            string path = Folder + "HousePaint.mat";
            var paint = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (paint) return paint;
            string image = Folder + "HousePaint.tga";
            var importer = (TextureImporter)AssetImporter.GetAtPath(image);
            importer.sRGBTexture = true;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            paint = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            paint.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(image));
            paint.SetColor("_BaseColor", Color.white);
            paint.SetFloat("_Smoothness", .19f);
            AssetDatabase.CreateAsset(paint, path);
            return paint;
        }

        static Bounds BoundsOf(IReadOnlyList<MeshRenderer> renderers)
        {
            var bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Count; i++) bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }
    }
}
