using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaNeighborhoodPortraits
    {
        const string Sources = "ArtDirection/YanYana/Characters/Portraits";
        const string AssetsFolder = YanYanaCastAssets.Root + "/Portraits";
        static readonly string[] Residents = { "Kemal", "Eren", "Deniz" };

        [MenuItem("Tools/Yan Yana/Art/Üç karakterin portrelerini uygula")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("YanYana_Adventure sahnesini düzenleme modunda açın.");
            var root = scene.GetRootGameObjects().Single(o => o.name.StartsWith("03 Karakterler")).transform;
            ApplyToCast(root, null);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("YanYana_Adventure could not be saved.");
        }

        internal static void ApplyToCast(Transform root, string actorFilter)
        {
            foreach (string id in Residents)
            {
                if (actorFilter != null && actorFilter != id) continue;
                var actor = root.Cast<Transform>().Single(t => t.name.StartsWith("Park sakini · " + id, StringComparison.Ordinal));
                var surface = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(s =>
                    s.enabled && s.name == id + "_SculptedBody" && YanYanaCastAssets.VisibleBranch(s.transform, actor));
                string expectedPath = $"{YanYanaCastAssets.Root}/{id}/{id}_{id}_SculptedBody.asset";
                var mesh = surface.sharedMesh;
                if (AssetDatabase.GetAssetPath(mesh) != expectedPath)
                    throw new InvalidDataException($"Unexpected editable mesh on {id}.");

                using var file = new BinaryReader(File.OpenRead($"{Sources}/{id}.form"));
                if (file.ReadInt32() != 0x59595046 || file.ReadInt32() != 2)
                    throw new InvalidDataException($"Unrecognized portrait data for {id}.");
                int sourceCount = file.ReadInt32();
                var uv = mesh.uv;
                int anchors = file.ReadInt32();
                for (int i = 0; i < anchors; i++)
                {
                    int vertex = file.ReadInt32();
                    var original = new Vector2(file.ReadSingle(), file.ReadSingle());
                    if (vertex < 0 || vertex >= uv.Length || (uv[vertex] - original).sqrMagnitude > 1e-9f)
                        throw new InvalidDataException($"The UV layout of {id} differs from the {sourceCount}-vertex portrait source.");
                }

                var working = UnityEngine.Object.Instantiate(mesh);
                try
                {
                    working.name = mesh.name;
                    var vertices = working.vertices;
                    var touched = new bool[vertices.Length];
                    ReadChanges(file, vertices, touched);
                    working.vertices = vertices;
                    ApplyExpressions(file, working);

                    var normals = mesh.normals;
                    var tangents = mesh.tangents;
                    YanYanaCastAssets.RecalculatePosedNormals(working, surface, actor);
                    YanYanaCastAssets.RestoreCollapsedShapeNormals(working, surface, actor);
                    var editedNormals = working.normals;
                    var editedTangents = working.tangents;
                    for (int i = 0; i < touched.Length; i++)
                    {
                        if (touched[i]) continue;
                        editedNormals[i] = normals[i];
                        if (tangents.Length == touched.Length) editedTangents[i] = tangents[i];
                    }
                    working.normals = editedNormals;
                    working.tangents = editedTangents;
                    working.RecalculateBounds();

                    var detail = new Vector3[file.ReadInt32()];
                    for (int i = 0; i < detail.Length; i++) detail[i] = Vector(file);
                    var triangles = new int[file.ReadInt32()];
                    for (int i = 0; i < triangles.Length; i++) triangles[i] = file.ReadInt32();
                    if (file.BaseStream.Position != file.BaseStream.Length)
                        throw new InvalidDataException($"Trailing data after {id} portrait.");
                    ApplyPalette(id, surface.sharedMaterials[0]);
                    if (detail.Length > 0) AttachGlasses(actor, surface, detail, triangles);

                    Undo.RegisterCompleteObjectUndo(mesh, "Mahalle portresi");
                    mesh.vertices = working.vertices;
                    mesh.normals = working.normals;
                    mesh.tangents = working.tangents;
                    mesh.ClearBlendShapes();
                    var offsets = new Vector3[vertices.Length];
                    var normalOffsets = new Vector3[vertices.Length];
                    var tangentOffsets = new Vector3[vertices.Length];
                    for (int i = 0; i < working.blendShapeCount; i++)
                    {
                        working.GetBlendShapeFrameVertices(i, 0, offsets, normalOffsets, tangentOffsets);
                        mesh.AddBlendShapeFrame(working.GetBlendShapeName(i), working.GetBlendShapeFrameWeight(i, 0),
                            offsets, normalOffsets, tangentOffsets);
                    }
                    mesh.RecalculateBounds();
                    surface.sharedMesh = null;
                    surface.sharedMesh = mesh;
                    EditorUtility.SetDirty(surface);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(surface);
                    EditorUtility.SetDirty(mesh);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(working);
                }
            }
        }

        static Vector3 Vector(BinaryReader reader) =>
            new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        static void ReadChanges(BinaryReader reader, Vector3[] target, bool[] touched = null)
        {
            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                int vertex = reader.ReadInt32();
                target[vertex] = Vector(reader);
                if (touched != null) touched[vertex] = true;
            }
        }

        static void ApplyExpressions(BinaryReader reader, Mesh mesh)
        {
            int count = reader.ReadInt32();
            if (count != mesh.blendShapeCount) throw new InvalidDataException("Unexpected number of facial expressions.");
            var frames = new List<(string name, float weight, Vector3[] offsets, Vector3[] normals, Vector3[] tangents)>();
            for (int i = 0; i < count; i++)
            {
                string name = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
                if (mesh.GetBlendShapeName(i) != name || mesh.GetBlendShapeFrameCount(i) != 1)
                    throw new InvalidDataException($"Unexpected facial expression at {i}: {name}");
                var offsets = new Vector3[mesh.vertexCount];
                var normals = new Vector3[mesh.vertexCount];
                var tangents = new Vector3[mesh.vertexCount];
                mesh.GetBlendShapeFrameVertices(i, 0, offsets, normals, tangents);
                ReadChanges(reader, offsets);
                frames.Add((name, mesh.GetBlendShapeFrameWeight(i, 0), offsets, normals, tangents));
            }
            mesh.ClearBlendShapes();
            foreach (var frame in frames)
                mesh.AddBlendShapeFrame(frame.name, frame.weight, frame.offsets, frame.normals, frame.tangents);
        }

        static Color Colour(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var colour);
            return colour;
        }

        static void ApplyPalette(string id, Material body)
        {
            Undo.RecordObject(body, "Portre renkleri");
            if (id == "Deniz")
            {
                body.SetColor("_GreyColor", Colour("583B32"));
            }
            else
            {
                var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>($"{AssetsFolder}/{id}Face.jpg");
                if (!atlas) throw new InvalidDataException($"{id} face texture is missing.");
                body.SetTexture("_BaseMap", atlas);
                body.SetTexture("_MainTex", atlas);
            }
            EditorUtility.SetDirty(body);
        }

        static void AttachGlasses(Transform actor, SkinnedMeshRenderer body, Vector3[] points, int[] triangles)
        {
            const string title = "Kemal · gözlük";
            string path = $"{AssetsFolder}/KemalDetail.asset";
            var detail = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!detail)
            {
                detail = new Mesh { name = title };
                AssetDatabase.CreateAsset(detail, path);
            }
            else
            {
                Undo.RegisterCompleteObjectUndo(detail, "Portre ayrıntısı");
                detail.Clear();
            }
            detail.vertices = points;
            detail.triangles = triangles;
            detail.RecalculateNormals();
            detail.RecalculateBounds();
            EditorUtility.SetDirty(detail);

            string materialPath = $"{AssetsFolder}/KemalDetail.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = title };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetColor("_BaseColor", Colour("71604A"));
            material.SetFloat("_Smoothness", .28f);
            material.SetFloat("_Metallic", .20f);
            EditorUtility.SetDirty(material);

            var head = YanYanaGaitReview.AnimatorFor(actor.gameObject).GetBoneTransform(HumanBodyBones.Head);
            var child = head.Find(title);
            if (!child)
            {
                var go = new GameObject(title, typeof(MeshFilter), typeof(MeshRenderer));
                Undo.RegisterCreatedObjectUndo(go, "Portre ayrıntısı");
                child = go.transform;
                child.SetParent(head, false);
            }
            child.gameObject.layer = body.gameObject.layer;
            child.GetComponent<MeshFilter>().sharedMesh = detail;
            var renderer = child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderingLayerMask = body.renderingLayerMask;
            renderer.shadowCastingMode = body.shadowCastingMode;
            renderer.receiveShadows = body.receiveShadows;
            EditorUtility.SetDirty(child.GetComponent<MeshFilter>());
            EditorUtility.SetDirty(renderer);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
    }
}

