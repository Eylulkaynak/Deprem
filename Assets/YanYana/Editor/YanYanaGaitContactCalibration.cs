// Editor-only clip calibration. Forward is +Z; contact speed never changes facing.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaGaitContactCalibration
    {
        const int Samples = 160;

        // Normalize only the outer actor for a +Z measurement. Its complete visual
        // hierarchy keeps the authored local positions, rotations and scales.
        public static GameObject CloneActor(string name, Scene scene, out Animator animator)
        {
            var source = YanYanaGaitReview.Actor(name);
            var actor = UnityEngine.Object.Instantiate(source);
            SceneManager.MoveGameObjectToScene(actor, scene);
            actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            actor.transform.localScale = source.transform.lossyScale;
            animator = YanYanaGaitReview.AnimatorFor(actor);
            if (!animator) throw new InvalidOperationException(name + ": visible humanoid missing.");
            foreach (var behaviour in actor.GetComponentsInChildren<Behaviour>(true))
                behaviour.enabled = behaviour == animator;
            foreach (var collider in actor.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            actor.SetActive(true);
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.stabilizeFeet = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return actor;
        }

        // GetHumanPose reports normalized world body data; SetHumanPose consumes
        // normalized root-local data. Convert the pose instead of rotating/scaling
        // the visible character to identity. Unity 6000.0 Get/SetHumanPose docs.
        public static void ToRootLocal(ref HumanPose pose, Animator animator)
        {
            float scale = animator.humanScale;
            if (scale <= 0) throw new InvalidOperationException("Invalid humanoid scale.");
            pose.bodyPosition = animator.transform.InverseTransformPoint(pose.bodyPosition * scale) / scale;
            pose.bodyRotation = Quaternion.Inverse(animator.transform.rotation) * pose.bodyRotation;
        }

        sealed class SoleSkin
        {
            public SkinnedMeshRenderer renderer;
            public Vector3[] vertices;
            public BoneWeight[] weights;
            public Matrix4x4[] bindposes;
            public int[][] indices;
            public Vector3[][] Evaluate()
            {
                var bones = renderer.bones;
                var matrices = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++) matrices[i] = bones[i].localToWorldMatrix * bindposes[i];
                var points = new[] {new Vector3[indices[0].Length], new Vector3[indices[1].Length]};
                for (int side = 0; side < 2; side++)
                    for (int k = 0; k < indices[side].Length; k++)
                    {
                        int i = indices[side][k]; var p = vertices[i]; var w = weights[i];
                        points[side][k] = matrices[w.boneIndex0].MultiplyPoint3x4(p) * w.weight0
                            + matrices[w.boneIndex1].MultiplyPoint3x4(p) * w.weight1
                            + matrices[w.boneIndex2].MultiplyPoint3x4(p) * w.weight2
                            + matrices[w.boneIndex3].MultiplyPoint3x4(p) * w.weight3;
                    }
                return points;
            }
        }

        static SoleSkin[] Soles(GameObject actor, Animator animator)
        {
            var feet = new[] {animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot)};
            if (feet.Any(f => !f)) throw new InvalidOperationException(actor.name + ": foot bones missing.");
            return actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(s => s.enabled && YanYanaCastAssets.VisibleBranch(s.transform, actor.transform))
                .Select(s =>
                {
                    var mesh = s.sharedMesh; var bones = s.bones; var weights = mesh.boneWeights;
                    // Unreferenced old footwear vertices must not influence contact.
                    var used = mesh.triangles.Distinct().ToArray();
                    var indices = feet.Select(foot =>
                    {
                        var matching = new HashSet<int>(Enumerable.Range(0, bones.Length)
                            .Where(i => bones[i] && (bones[i] == foot || bones[i].IsChildOf(foot))));
                        return used.Where(i =>
                        {
                            var w = weights[i];
                            float amount = (matching.Contains(w.boneIndex0) ? w.weight0 : 0)
                                + (matching.Contains(w.boneIndex1) ? w.weight1 : 0)
                                + (matching.Contains(w.boneIndex2) ? w.weight2 : 0)
                                + (matching.Contains(w.boneIndex3) ? w.weight3 : 0);
                            return amount >= .5f;
                        }).ToArray();
                    }).ToArray();
                    return new SoleSkin {renderer = s, vertices = mesh.vertices, weights = weights, bindposes = mesh.bindposes, indices = indices};
                }).Where(s => s.indices[0].Length + s.indices[1].Length > 0).ToArray();
        }

        // Returns the longest circular low-sole phase, including a phase that
        // crosses the clip seam. No phase or sign is assumed from a fixed time.
        static int[] ContactPhase(float[] height, float[] other, float band)
        {
            int n = height.Length; float floor = height.Min();
            var low = Enumerable.Range(0, n).Select(i => height[i] <= floor + band && height[i] <= other[i] + band).ToArray();
            int outside = Array.FindIndex(low, b => !b);
            if (outside < 0) throw new InvalidOperationException("Sole never leaves its lowest band; contact phase is ambiguous.");
            int bestStart = 0, bestLength = 0, length = 0;
            for (int step = 1; step <= n; step++)
            {
                int index = (outside + step) % n;
                length = low[index] ? length + 1 : 0;
                if (length > bestLength) { bestLength = length; bestStart = (index - length + 1 + n) % n; }
            }
            if (bestLength < n / 10 || bestLength > n * .8f)
                throw new InvalidOperationException("Lowest sole phase has implausible duration: " + bestLength + "/" + n);
            int trim = Math.Max(1, bestLength * 15 / 100);
            return Enumerable.Range(trim, bestLength - 2 * trim).Select(i => (bestStart + i) % n).ToArray();
        }

        static float Median(IEnumerable<float> source)
        {
            var values = source.OrderBy(v => v).ToArray();
            if (values.Length == 0) throw new InvalidOperationException("No grounded contact displacement samples.");
            return (values[(values.Length - 1) / 2] + values[values.Length / 2]) * .5f;
        }

        public static float Measure(AnimationClip clip, string actorName)
        {
            if (!clip || clip.length <= 0) throw new ArgumentException("A nonempty walk clip is required.");
            var scene = EditorSceneManager.NewPreviewScene();
            var graph = PlayableGraph.Create("Full-cycle sole contact measurement");
            string reportPath = YanYanaGaitReview.ReviewRoot + "/contacts-" + YanYanaGaitReview.Identity(actorName) + ".txt";
            var report = new List<string> {"Expected visual forward = +Z. No automatic orientation change.", "clip=" + clip.name};
            try
            {
                var actor = CloneActor(actorName, scene, out var animator);
                var soles = Soles(actor, animator);
                for (int s = 0; s < 2; s++)
                    if (soles.Sum(m => m.indices[s].Length) < 3) throw new InvalidOperationException(actorName + ": visible sole vertices missing on side " + s);
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var motion = AnimationClipPlayable.Create(graph, clip); motion.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(graph, "Sole contacts", animator).SetSourcePlayable(motion); graph.Play();
                var points = new Vector3[2][][] {new Vector3[Samples][], new Vector3[Samples][]};
                var heights = new[] {new float[Samples], new float[Samples]};
                float dt = clip.length / Samples;
                for (int frame = 0; frame < Samples; frame++)
                {
                    motion.SetTime(frame * dt); graph.Evaluate(0);
                    var evaluated = soles.Select(s => s.Evaluate()).ToArray();
                    for (int side = 0; side < 2; side++)
                    {
                        points[side][frame] = evaluated.SelectMany(p => p[side]).ToArray();
                        heights[side][frame] = points[side][frame].Min(p => p.y);
                    }
                }
                var speeds = new float[2];
                var csv = new List<string> {"side,frame,time,soleMinY,contactBand,groundedVertices,signedBackwardSpeed"};
                for (int side = 0; side < 2; side++)
                {
                    float minimum = heights[side].Min();
                    float band = Mathf.Clamp((heights[side].Max() - minimum) * .12f, .0025f, .008f);
                    var phase = ContactPhase(heights[side], heights[1 - side], band);
                    var velocity = new List<float>();
                    for (int k = 0; k < phase.Length - 1; k++)
                    {
                        int i = phase[k], j = phase[k + 1]; var perVertex = new List<float>();
                        for (int v = 0; v < points[side][i].Length; v++)
                        {
                            var a = points[side][i][v]; var b = points[side][j][v];
                            // Track the SAME visible sole vertex while grounded at both
                            // times; changing the minimum vertex would mix toe/heel roll.
                            if (a.y <= minimum + band && b.y <= minimum + band)
                                perVertex.Add((a.z - b.z) / dt);
                        }
                        if (perVertex.Count < 3) continue;
                        float value = Median(perVertex); velocity.Add(value);
                        csv.Add(string.Join(",", side, i, (i * dt).ToString("R", CultureInfo.InvariantCulture),
                            heights[side][i].ToString("R", CultureInfo.InvariantCulture), band.ToString("R", CultureInfo.InvariantCulture),
                            perVertex.Count, value.ToString("R", CultureInfo.InvariantCulture)));
                    }
                    if (velocity.Count < 5) throw new InvalidOperationException("Too few grounded intervals on side " + side);
                    speeds[side] = Median(velocity);
                    report.Add(FormattableString.Invariant($"side={side} contactStart={phase[0]}/{Samples} interiorFrames={phase.Length} intervals={velocity.Count} speed={speeds[side]:F6}"));
                }
                Directory.CreateDirectory(YanYanaGaitReview.ReviewRoot);
                File.WriteAllLines(Path.ChangeExtension(reportPath, ".csv"), csv);
                // Keep the sign: a negative speed is failed calibration evidence,
                // never permission to rotate a character or to take Abs(speed).
                if (speeds.Any(s => float.IsNaN(s) || float.IsInfinity(s) || s < .1f || s > 1.8f))
                    throw new InvalidOperationException("Unexpected signed contact speed for +Z walking; inspect the native animation. No facing change was made.");
                float speed = (speeds[0] + speeds[1]) * .5f;
                if (Mathf.Abs(speeds[0] - speeds[1]) / speed > .35f)
                    throw new InvalidOperationException("Left/right contact speeds disagree by over35%; inspect the clip before retiming.");
                report.Add("MEASURED contact speed=" + speed.ToString("R", CultureInfo.InvariantCulture));
                return speed;
            }
            catch (Exception e) { report.Add("FAILED: " + e.Message); throw; }
            finally
            {
                graph.Destroy(); EditorSceneManager.ClosePreviewScene(scene);
                Directory.CreateDirectory(YanYanaGaitReview.ReviewRoot); File.WriteAllLines(reportPath, report);
            }
        }
    }
}
