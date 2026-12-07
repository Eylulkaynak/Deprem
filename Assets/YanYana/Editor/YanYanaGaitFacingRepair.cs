// One-time Editor asset repair. No scene, mesh, controller or runtime behaviour changes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaGaitFacingRepair
    {
        const string Work = ".codex_tmp/gait_review_20261012/facing-fix-src";
        const string ReceiptPath = Work + "/repair-receipt.json";
        static readonly string[] Names = {"Arda", "Aylin", "Deniz", "Ece", "Eren", "Gul", "Kemal", "Mina", "Umut", "Zeynep"};
        [Serializable] public sealed class Entry { public string path, before, after; }
        [Serializable] public sealed class Manifest { public string authoringBefore; public Entry[] entries; }
        [Serializable] public sealed class Receipt { public string state, backup, utc, failure; public Entry[] entries; }
        sealed class Change
        {
            public Entry entry;
            public AnimationClip target, original, corrected;
        }

        static string Hash(string path)
        {
            using (var input = File.OpenRead(path))
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }

        static void SaveReceipt(Receipt receipt)
        {
            string temporary = ReceiptPath + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(receipt, true));
            if (File.Exists(ReceiptPath)) File.Replace(temporary, ReceiptPath, null);
            else File.Move(temporary, ReceiptPath);
        }

        static AnimationClip Copy(AnimationClip clip)
        {
            var copy = UnityEngine.Object.Instantiate(clip); copy.name = clip.name; return copy;
        }

        // Q(-180 about Y) * (x,y,z,w) = (-z,-w,x,y).
        // A component permutation/sign change keeps all key times, tangents and
        // weights intact, avoiding another resampling of the animation curves.
        public static void UndoKnownHalfTurn(AnimationClip temporaryClip)
        {
            if (!temporaryClip || EditorUtility.IsPersistent(temporaryClip))
                throw new InvalidOperationException("Pass a temporary clip copy, not an asset.");
            string[] names = {"RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w"};
            var bindings = names.Select(p => EditorCurveBinding.FloatCurve("", typeof(Animator), p)).ToArray();
            var curves = bindings.Select(b => AnimationUtility.GetEditorCurve(temporaryClip, b)).ToArray();
            if (curves.Any(c => c == null || c.length == 0)) throw new InvalidOperationException("Missing RootQ curves in " + temporaryClip.name);
            int[] source = {2, 3, 0, 1}; float[] sign = {-1, -1, 1, 1};
            for (int axis = 0; axis < 4; axis++)
            {
                var original = curves[source[axis]]; var keys = original.keys;
                for (int k = 0; k < keys.Length; k++)
                {
                    keys[k].value *= sign[axis];
                    keys[k].inTangent *= sign[axis]; keys[k].outTangent *= sign[axis];
                }
                var inverse = new AnimationCurve(keys) {preWrapMode = original.preWrapMode, postWrapMode = original.postWrapMode};
                AnimationUtility.SetEditorCurve(temporaryClip, bindings[axis], inverse);
            }
            var corrected = bindings.Select(b => AnimationUtility.GetEditorCurve(temporaryClip, b)).ToArray();
            for (int sample = 0; sample <= 32; sample++)
            {
                float t = temporaryClip.length * sample / 32;
                var before = new Quaternion(curves[0].Evaluate(t), curves[1].Evaluate(t), curves[2].Evaluate(t), curves[3].Evaluate(t));
                var after = new Quaternion(corrected[0].Evaluate(t), corrected[1].Evaluate(t), corrected[2].Evaluate(t), corrected[3].Evaluate(t));
                if (Quaternion.Angle(after.normalized, (new Quaternion(0, -1, 0, 0) * before).normalized) > .05f)
                    throw new InvalidOperationException("Half-turn inversion validation failed: " + temporaryClip.name);
            }
        }

        [MenuItem("Tools/Yan Yana/Art/Repair Known Gait Half Turns")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Repair only in stable Edit Mode.");
            if (File.Exists(ReceiptPath))
            {
                var previous = JsonUtility.FromJson<Receipt>(File.ReadAllText(ReceiptPath));
                if (previous.state == "applied")
                {
                    bool unchanged = previous.entries.Length == 20 && previous.entries.All(e => File.Exists(e.path) && Hash(e.path) == e.after);
                    if (unchanged) { Debug.Log("Known gait half turns were already repaired. No asset changed."); return; }
                    throw new InvalidOperationException("This repair already ran; assets changed afterwards. Never apply a second half turn. Inspect the receipt.");
                }
                if (previous.state != "rolled-back")
                    throw new InvalidOperationException("An unfinished repair receipt exists. Inspect its backups before retrying.");
            }
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Work + "/expected-before.json"));
            var expectedPaths = new HashSet<string>(Names.SelectMany(name => new[] {"Walk", "Idle"}
                .Select(kind => YanYanaGaitReview.MotionRoot + "/WalkVariants/" + name + "_" + kind + ".anim")));
            if (manifest?.entries == null || manifest.entries.Length != 20 || manifest.entries.Select(e => e.path).Distinct().Count() != 20
                || !expectedPaths.SetEquals(manifest.entries.Select(e => e.path)))
                throw new InvalidOperationException("The repair manifest must contain exactly the known20 clip paths.");
            var changes = new List<Change>(); Receipt receipt = null; bool changed = false; int undoGroup = -1;
            try
            {
                // Preflight ALL20 files and prepare ALL20 copies before touching any asset.
                foreach (var entry in manifest.entries)
                {
                    if (!File.Exists(entry.path) || Hash(entry.path) != entry.before)
                        throw new InvalidOperationException("Clip changed since the reviewed faulty version: " + entry.path);
                    var target = AssetDatabase.LoadAssetAtPath<AnimationClip>(entry.path);
                    if (!target || EditorUtility.IsDirty(target)) throw new InvalidOperationException("Missing or unsaved clip: " + entry.path);
                    var change = new Change {entry = entry, target = target, original = Copy(target), corrected = Copy(target)};
                    changes.Add(change); UndoKnownHalfTurn(change.corrected);
                }
                string backup = Work + "/backup-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
                Directory.CreateDirectory(backup);
                foreach (var change in changes)
                {
                    string path = change.entry.path;
                    File.Copy(path, backup + "/" + Path.GetFileName(path));
                    File.Copy(path + ".meta", backup + "/" + Path.GetFileName(path) + ".meta");
                }
                receipt = new Receipt {state = "applying", backup = backup, utc = DateTime.UtcNow.ToString("O"), entries = manifest.entries};
                SaveReceipt(receipt);
                Undo.IncrementCurrentGroup(); undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Repair known gait half turns");
                Undo.RegisterCompleteObjectUndo(changes.Select(c => (UnityEngine.Object)c.target).ToArray(), "Repair known gait half turns");
                changed = true;
                foreach (var change in changes)
                {
                    EditorUtility.CopySerialized(change.corrected, change.target); EditorUtility.SetDirty(change.target);
                    AssetDatabase.SaveAssetIfDirty(change.target);
                    change.entry.after = Hash(change.entry.path);
                }
                receipt.state = "applied"; SaveReceipt(receipt); Undo.CollapseUndoOperations(undoGroup);
                Debug.Log("Repaired20 walk/idle clips for10 characters. Only RootQ curves changed; native Play facing review remains required. Receipt: " + ReceiptPath);
            }
            catch (Exception error)
            {
                if (changed)
                {
                    try
                    {
                        foreach (var change in changes)
                        {
                            EditorUtility.CopySerialized(change.original, change.target); EditorUtility.SetDirty(change.target);
                            AssetDatabase.SaveAssetIfDirty(change.target);
                        }
                        receipt.state = "rolled-back"; receipt.failure = error.ToString(); SaveReceipt(receipt);
                    }
                    catch (Exception rollbackError)
                    {
                        // The persistent 'applying' receipt prevents any automatic retry.
                        Debug.LogError("Repair rollback needs inspection; backups: " + receipt?.backup + "\n" + rollbackError);
                    }
                }
                throw;
            }
            finally
            {
                foreach (var change in changes)
                {
                    if (change.original) UnityEngine.Object.DestroyImmediate(change.original);
                    if (change.corrected) UnityEngine.Object.DestroyImmediate(change.corrected);
                }
            }
        }

        [MenuItem("Tools/Yan Yana/QA/Measure Corrected Gait Contacts")]
        public static void MeasureContacts()
        {
            if (EditorApplication.isPlaying || SceneManager.GetActiveScene().path != YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Open the saved Adventure scene in Edit Mode. Measurement changes no assets.");
            var actors = YanYanaGaitReview.Actors(); var results = new List<string>();
            foreach (string name in Names)
            {
                var actor = actors.Single(a => YanYanaGaitReview.Identity(a.name) == name);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(YanYanaGaitReview.MotionRoot + "/WalkVariants/" + name + "_Walk.anim");
                try { results.Add(name + " measured=" + YanYanaGaitContactCalibration.Measure(clip, actor.name)); }
                catch (Exception e) { results.Add(name + " FAILED: " + e.Message); }
            }
            File.WriteAllLines(Work + "/corrected-contact-measurements.txt", results);
            Debug.Log(string.Join("\n", results));
        }
    }
}
