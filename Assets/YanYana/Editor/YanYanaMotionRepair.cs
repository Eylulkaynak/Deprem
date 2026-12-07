using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Unity.VisualScripting;
using Object = UnityEngine.Object;

namespace YanYana.Editor
{
    public static class YanYanaMotionRepair
    {
        const string Folder = "Assets/YanYana/Animation/CharacterMotion/";
        const string WalkSource = "Assets/Story/Characters/MeshyFamily/Deniz/Deniz_Walking.fbx";
        const string PoleMarker = "NaturalSideElbows";

        [MenuItem("Tools/Yan Yana/Art/Repair the household walk and protection poses")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != YanYanaAdventureBuilder.ScenePath || EditorApplication.isPlaying)
                throw new InvalidOperationException("Open the Yan Yana adventure in Edit Mode.");
            YanYanaGaitAuthoring.SetWalkCadence();
            var people = YanYanaGaitReview.Actors();
            var baseWalk = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Ada_Walk.anim");
            foreach (var actor in people.Where(a => a.name == "Ada" || a.name == "Efe" || a.name == "Bora" || a.name == "Idil"))
                SetWalk(actor, baseWalk);
            foreach (var actor in people.Where(a => a.name == "Ada" || a.name == "Efe" || a.name == "Derya" || a.name == "Emre"))
                SetProtection(actor);
            var transforms = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToLookup(t => t.name);
            var story = scene.GetRootGameObjects().Single(r => r.name.StartsWith("01 "));
            GuideHand(transforms["Başını koruyan el"].Single(), transforms["Başta güvenli avuç teması · Ada"].Single(), story, "Right");
            GuideHand(transforms["Masaya tutunan el"].Single(), transforms["Anchor_HoldAda"].Single(), story, "Left");
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
        }

        static AnimationCurve Curve(AnimationClip clip, string muscle) =>
            AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle));

        static void SetWalk(GameObject actor, AnimationClip baseWalk)
        {
            var animator = YanYanaGaitReview.AnimatorFor(actor);
            var current = animator.runtimeAnimatorController;
            var inherited = current as AnimatorOverrideController;
            var path = Folder + actor.name + "_RoomWalk.anim";
            var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!walk)
            {
                var original = actor.name == "Ada" ? baseWalk : inherited[baseWalk];
                walk = BakeWalk(original, actor.name);
                walk.name = actor.name + "_RoomWalk";
                AssetDatabase.CreateAsset(walk, path);
            }
            var overridePath = Folder + actor.name + "_RoomMotion.overrideController";
            var variant = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(overridePath);
            if (!variant)
            {
                variant = inherited ? Object.Instantiate(inherited) : new AnimatorOverrideController(current);
                variant.name = actor.name + "_RoomMotion";
                AssetDatabase.CreateAsset(variant, overridePath);
            }
            variant[baseWalk] = walk;
            if (actor.name == "Ada")
            {
                var sharedCover = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/YanYana/Animation/YanYana_Cover.anim");
                var fittedCover = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "Ada_MasaAltinda.anim");
                if (sharedCover && fittedCover) variant[sharedCover] = fittedCover;
            }
            animator.runtimeAnimatorController = variant;
            var agent = actor.GetComponent<NavMeshAgent>();
            agent.speed = actor.name == "Ada" ? .53f : actor.name == "Efe" ? .55f : .74f;
            agent.acceleration = Mathf.Min(agent.acceleration, 2f);
            foreach (var component in new Component[]{animator, agent})
            {
                EditorUtility.SetDirty(component);
                PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
            EditorUtility.SetDirty(variant);
            Debug.Log($"[Yan Yana motion] {actor.name} cycle {walk.length:F2}s at clip speed, navigation {agent.speed:F2} m/s.");
        }

        static AnimationClip BakeWalk(AnimationClip fitted, string actor)
        {
            // Use the recorded gait's swing, knee release and counter-rotation, retaining the rig's
            // facing, grounded support and relaxed shoulders. Phase-match the two left hip cycles.
            var source = AssetDatabase.LoadAllAssetsAtPath(WalkSource).OfType<AnimationClip>()
                .Single(c => c.humanMotion && !c.name.StartsWith("__preview__"));
            var clip = Object.Instantiate(fitted);
            const int frames = 48;
            float Peak(AnimationClip c)
            {
                var hip = Curve(c, "Left Upper Leg Front-Back");
                return Enumerable.Range(0, frames).OrderByDescending(i => hip.Evaluate(c.length * i / frames)).First() / (float)frames;
            }
            float offset = Peak(source) - Peak(fitted);
            foreach (var b in AnimationUtility.GetCurveBindings(fitted))
            {
                string p = b.propertyName;
                bool knee = p.EndsWith("Lower Leg Stretch");
                bool hip = p.EndsWith("Upper Leg Front-Back");
                bool swing = p.EndsWith("Arm Front-Back") || p.EndsWith("Forearm Stretch");
                bool torso = p == "Spine Twist Left-Right" || p == "Chest Twist Left-Right";
                if (!(knee || hip || swing || torso)) continue;
                var motion = AnimationUtility.GetEditorCurve(source, b);
                var calibrated = AnimationUtility.GetEditorCurve(fitted, b);
                if (motion == null) continue;
                float average = Enumerable.Range(0, frames).Average(i => motion.Evaluate(source.length * i / frames));
                float rest = Enumerable.Range(0, frames).Average(i => calibrated.Evaluate(fitted.length * i / frames));
                var keys = new Keyframe[frames + 1];
                for (int i = 0; i <= frames; i++)
                {
                    float phase = (i % frames) / (float)frames;
                    float recorded = motion.Evaluate(Mathf.Repeat(phase + offset, 1) * source.length);
                    float old = calibrated.Evaluate(phase * fitted.length);
                    float value = swing || torso ? rest + (recorded - average) * (torso ? .58f : .78f)
                        : Mathf.Lerp(old, recorded, knee ? .55f : .42f);
                    keys[i] = new Keyframe(i * fitted.length / frames, value);
                }
                var curve = new AnimationCurve(keys);
                for (int i = 0; i <= frames; i++) curve.SmoothTangents(i, 0);
                AnimationUtility.SetEditorCurve(clip, b, curve);
            }
            System.IO.Directory.CreateDirectory(YanYanaGaitReview.ReviewRoot);
            YanYanaGaitAuthoring.CalibrateCopy(clip, actor);
            return clip;
        }

        static void SetProtection(GameObject actor)
        {
            var machine = actor.GetComponentsInChildren<ScriptMachine>(true).Single(m => m.graph.title == "Başını koruyan el ve gerçek tutunma teması");
            var g = new YanYanaGraphAuthor(machine);
            if (g.Graph.variables.IsDefined(PoleMarker)) return;
            var rig = YanYanaGaitReview.AnimatorFor(actor);
            var rightShoulder = rig.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var leftShoulder = rig.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var head = rig.GetBoneTransform(HumanBodyBones.Head);
            bool child = actor.name == "Ada" || actor.name == "Efe";
            object Constant(ValueInput p) => YanYanaActivityPresentation.Constant(p);
            foreach (var call in g.Graph.units.OfType<InvokeMember>().Where(u => u.member.name == "SolveArm").ToArray())
            {
                var upper = (Transform)Constant(call.inputParameters[0]);
                bool right = upper == rightShoulder;
                if (!right && upper != leftShoulder) throw new InvalidOperationException("Unexpected arm on " + actor.name);
                Vector3 outward = new Vector3(right ? .95f : -.95f, .2f, -.12f);
                var pole = g.Call(typeof(Transform), "TransformDirection", actor.transform, new[]{typeof(Vector3)}, outward).result;
                g.Replace(call.inputParameters[4], pole);
                if (!child)
                {
                    // Each hand approaches its own temple. Keep the elbows outside the shoulders.
                    var offset = new Vector3(right ? .105f : -.105f, .115f, -.015f);
                    var delta = g.Call(typeof(Transform), "TransformDirection", actor.transform, new[]{typeof(Vector3)}, offset).result;
                    var goal = g.Call(typeof(Vector3), "op_Addition", null, new[]{typeof(Vector3),typeof(Vector3)}, g.Get(typeof(Transform), "position", head), delta).result;
                    var oldGoal = call.inputParameters[3].connection.source;
                    // Keep the original per-hand contact readout measuring the new anatomical target.
                    foreach (var error in g.Graph.units.OfType<InvokeMember>().Where(u => u.member.name == "Distance" &&
                        u.inputParameters[1].connection?.source == oldGoal).ToArray())
                    {
                        if (error.inputParameters[0].connection?.source.unit is GetMember hand &&
                            Equals(Constant(hand.target), rig.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand)))
                            g.Replace(error.inputParameters[1], goal);
                    }
                    g.Replace(call.inputParameters[3], goal);
                }
            }
            g.Graph.variables.Set(PoleMarker, true);
            g.Dirty();
        }

        static void GuideHand(Transform handle, Transform destination, GameObject story, string side)
        {
            var machine = handle.GetComponents<ScriptMachine>().Single(m => m.graph.title.Contains("eli sürükle ve temasını koru"));
            var g = new YanYanaGraphAuthor(machine);
            const string marker = "HandFollowsContactSegment";
            if (g.Graph.variables.IsDefined(marker)) return;
            var set = g.Graph.units.OfType<SetVariable>().Single(v =>
                Equals(YanYanaActivityPresentation.Constant(v.name), "QHandTarget" + side) &&
                v.input.connection?.source.unit is InvokeMember call && call.member.name == "ScreenToWorldPoint");
            // A finger can overshoot the small screen target. Follow its progress on the body's
            // own hand-to-contact segment, retaining a reachable wrist throughout the drag.
            var pointer = set.input.connection.source;
            var from = g.Var("Cover" + side + "Rest", story);
            var to = g.Get(typeof(Transform), "position", destination);
            var pair = new[] {typeof(Vector3), typeof(Vector3)};
            var axis = g.Call(typeof(Vector3), "op_Subtraction", null, pair, to, from).result;
            var delta = g.Call(typeof(Vector3), "op_Subtraction", null, pair, pointer, from).result;
            var along = g.Call(typeof(Vector3), "Dot", null, pair, delta, axis).result;
            var length = g.Call(typeof(Mathf), "Max", null, new[]{typeof(float),typeof(float)}, .0001f, g.Get(typeof(Vector3), "sqrMagnitude", axis)).result;
            var progress = g.Binary<ScalarDivide>(along, length);
            g.Replace(set.input, g.Call(typeof(Vector3), "Lerp", null, new[]{typeof(Vector3),typeof(Vector3),typeof(float)}, from, to, progress).result);
            g.Graph.variables.Set(marker, true);
            g.Dirty();
        }
    }
}
