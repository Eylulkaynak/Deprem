// Editor-only sampling and authoring; no player behaviour is added.
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaGaitReview
    {
        public const string ReviewRoot = ".codex_tmp/gait_review_20261012";
        public const string MotionRoot = "Assets/YanYana/Animation/CharacterMotion";
        public static GameObject[] Actors() => SceneManager.GetActiveScene().GetRootGameObjects().Single(r=>r.name.StartsWith("03 ")).transform.Cast<Transform>()
            .Select(t=>t.gameObject).Where(o=>AnimatorFor(o)!=null).ToArray();
        public static GameObject Actor(string name) => Actors().Single(a=>a.name==name);
        public static Animator AnimatorFor(GameObject actor) => actor.GetComponentsInChildren<Animator>(true)
            .FirstOrDefault(a=>a.avatar&&a.avatar.isHuman&&YanYanaCastAssets.VisibleBranch(a.transform,actor.transform));
        public static string Identity(string name) => string.Concat((name.StartsWith("Yardım")?name:YanYanaResidentWorkshop.Identity(name)).Select(c=>char.IsLetterOrDigit(c)?c:'_'));
        public static Vector3[] VisibleSurface(SkinnedMeshRenderer skin)
        {
            var points=YanYanaEditableCharacterExport.EvaluateSurface(skin,includeBlendShapes:true);
            return skin.sharedMesh.triangles.Distinct().Select(i=>points[i]).ToArray();
        }

        [MenuItem("Tools/Yan Yana/QA/Inspect Gait Sources")]
        public static void InspectSources()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before sampling assets.");
            Directory.CreateDirectory(ReviewRoot);
            var current = AssetDatabase.LoadAssetAtPath<AnimationClip>(MotionRoot + "/Ada_GroundedWalk.anim");
            Preview(current, "before-Ada", "Ada"); Preview(current, "before-Efe", "Efe");
            Preview(AssetDatabase.LoadAssetAtPath<AnimationClip>(MotionRoot + "/Adult_GroundedWalk.anim"), "before-Derya", "Derya");
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath("Assets/Story/Animations/ThirdParty/KayKit/Rig_Medium_MovementBasic.fbx").OfType<AnimationClip>().Where(c => c.name == "Walking_A"))
            {
                var copy = UnityEngine.Object.Instantiate(clip);
                try { RotateRoot(copy, 180); Preview(copy, "candidate-" + clip.name, "Ada"); }
                finally { UnityEngine.Object.DestroyImmediate(copy); }
            }
            var other = AssetDatabase.LoadAllAssetsAtPath("Assets/Story/Animations/ThirdParty/Quaternius/UAL1_Standard.fbx").OfType<AnimationClip>().Single(c => c.name == "Armature|Walk_Loop");
            Preview(other, "candidate-Quaternius", "Ada");
            File.WriteAllText(ReviewRoot + "/inspection-complete.txt", DateTime.Now.ToString("O"));
        }

        public static void RotateRoot(AnimationClip clip, float angle)
        {
            var names = new[] { "RootQ.x", "RootQ.y", "RootQ.z", "RootQ.w" };
            var curves = names.Select(p => AnimationUtility.GetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), p))).ToArray();
            var output = names.Select(_ => new AnimationCurve()).ToArray(); Quaternion prior = Quaternion.identity;
            for (int i = 0; i <= 64; i++)
            {
                float t = clip.length * i / 64; var q = Quaternion.Euler(0, angle, 0) * new Quaternion(curves[0].Evaluate(t), curves[1].Evaluate(t), curves[2].Evaluate(t), curves[3].Evaluate(t));
                if (i > 0 && Quaternion.Dot(prior, q) < 0) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                prior = q; for (int k = 0; k < 4; k++) output[k].AddKey(t, q[k]);
            }
            for (int k = 0; k < 4; k++) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), names[k]), output[k]);
        }

        public static void Preview(AnimationClip clip, string label, string actorName)
        {
            var scene = EditorSceneManager.NewPreviewScene(); var graph = PlayableGraph.Create("Gait diagnostic sampling");
            try
            {
                var actor = UnityEngine.Object.Instantiate(Actor(actorName)); SceneManager.MoveGameObjectToScene(actor, scene);
                actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                actor.SetActive(true); var a = AnimatorFor(actor); a.runtimeAnimatorController = null; a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual); var motion = AnimationClipPlayable.Create(graph, clip); motion.SetApplyFootIK(false);
                AnimationPlayableOutput.Create(graph, "Gait", a).SetSourcePlayable(motion); graph.Play();
                var cam = new GameObject("Gait diagnostic camera").AddComponent<Camera>(); SceneManager.MoveGameObjectToScene(cam.gameObject, scene); cam.scene = scene; cam.cameraType = CameraType.Preview;
                cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.45f,.48f,.45f); cam.nearClipPlane = .02f; cam.farClipPlane = 20;
                cam.transform.position = new Vector3(2.2f,.95f,3.0f); cam.transform.LookAt(new Vector3(0,.46f,0)); cam.fieldOfView = 24;
                var light = new GameObject("Gait diagnostic light").AddComponent<Light>(); SceneManager.MoveGameObjectToScene(light.gameObject, scene); light.type = LightType.Directional; light.intensity = 1.2f; light.transform.rotation = Quaternion.Euler(35,-25,0);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); SceneManager.MoveGameObjectToScene(floor, scene); floor.transform.position = new Vector3(0,-.025f,0); floor.transform.localScale = new Vector3(1.4f,.05f,1.4f);
                var rows = new StringBuilder("time,leftX,leftY,leftZ,rightX,rightY,rightZ,leftToeY,rightToeY\n");
                var left = a.GetBoneTransform(HumanBodyBones.LeftFoot); var right = a.GetBoneTransform(HumanBodyBones.RightFoot);
                var lt = a.GetBoneTransform(HumanBodyBones.LeftToes); var rt = a.GetBoneTransform(HumanBodyBones.RightToes);
                for (int i = 0; i <= 64; i++)
                {
                    float t = clip.length * i / 64; motion.SetTime(t); graph.Evaluate(0);
                    var l = actor.transform.InverseTransformPoint(left.position); var r = actor.transform.InverseTransformPoint(right.position);
                    rows.AppendLine(FormattableString.Invariant($"{t:F5},{l.x:F5},{l.y:F5},{l.z:F5},{r.x:F5},{r.y:F5},{r.z:F5},{lt.position.y:F5},{rt.position.y:F5}"));
                    if (i % 8 != 0 || i == 64) continue;
                    var skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
                    var frozen = new GameObject[skins.Length]; var meshes = new Mesh[skins.Length];
                    for (int k = 0; k < skins.Length; k++)
                    {
                        meshes[k] = UnityEngine.Object.Instantiate(skins[k].sharedMesh);
                        meshes[k].vertices = YanYanaEditableCharacterExport.EvaluateSurface(skins[k]);
                        meshes[k].RecalculateBounds(); meshes[k].RecalculateNormals();
                        frozen[k] = new GameObject("CPU sampled skin"); SceneManager.MoveGameObjectToScene(frozen[k], scene);
                        frozen[k].AddComponent<MeshFilter>().sharedMesh = meshes[k];
                        frozen[k].AddComponent<MeshRenderer>().sharedMaterials = skins[k].sharedMaterials;
                        skins[k].enabled = false;
                    }
                    Render(cam, ReviewRoot + "/" + label + "-" + (i/8) + ".png", 400, 500);
                    for (int k = 0; k < skins.Length; k++) { skins[k].enabled = true; UnityEngine.Object.DestroyImmediate(frozen[k]); UnityEngine.Object.DestroyImmediate(meshes[k]); }
                }
                File.WriteAllText(ReviewRoot + "/" + label + "-feet.csv", rows.ToString());
            }
            finally { graph.Destroy(); EditorSceneManager.ClosePreviewScene(scene); }
        }

        public static void Render(Camera camera, string path, int width, int height)
        {
            var target = RenderTexture.GetTemporary(width,height,24); var previous = RenderTexture.active; var texture = new Texture2D(width,height,TextureFormat.RGB24,false);
            try { camera.targetTexture=target; camera.aspect=(float)width/height; camera.ResetProjectionMatrix(); camera.Render(); RenderTexture.active=target; texture.ReadPixels(new Rect(0,0,width,height),0,0); texture.Apply(); File.WriteAllBytes(path,texture.EncodeToPNG()); }
            finally { camera.targetTexture=null; RenderTexture.active=previous; RenderTexture.ReleaseTemporary(target); UnityEngine.Object.DestroyImmediate(texture); }
        }
    }
}
