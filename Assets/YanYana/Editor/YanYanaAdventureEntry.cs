using System;
using System.Linq;
using Deprem.Accessibility;
using Deprem.Learning;
using TMPro;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace YanYana.Editor
{
    internal sealed class YanYanaAdventureEntry : IProcessSceneWithReport
    {
        const string Cover = "Assets/LearningApp/Resources/LearningApp/AdventureCover.jpg";
        const string Choice = "Opening menu selection";
        public int callbackOrder => 11;

        [MenuItem("Tools/Yan Yana/Presentation/Bake adventure entry")]
        public static void Bake()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != YanYanaAdventureBuilder.ScenePath)
            {
                if (scene.isDirty) throw new InvalidOperationException("Save the open scene before baking the adventure.");
                scene = EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);
            }
            Apply(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (scene.path == YanYanaAdventureBuilder.ScenePath) Apply(scene);
        }

        static void Apply(Scene scene)
        {
            var nodes = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            var flow = scene.GetRootGameObjects().Single(o => o.name.StartsWith("01 Akış", StringComparison.Ordinal));
            var menu = nodes.Single(t => t.name == "Yan Yana · başlangıç");
            BindLaunch(flow, menu.Find("New").GetComponent<Button>());
            StyleSceneMenu(menu);

            var host = scene.GetRootGameObjects().SingleOrDefault(o => o.GetComponent<ReadingFree3D>());
            if (!host)
            {
                host = new GameObject("Reading-free 3D presentation");
                SceneManager.MoveGameObjectToScene(host, scene);
                host.SetActive(false);
                host.AddComponent<ReadingFree3D>();
                host.AddComponent<ReadingFreeYanYanaGuide>();
            }
            var reading = new SerializedObject(host.GetComponent<ReadingFree3D>());
            var labels = nodes.Select(t => t.GetComponent<TMP_Text>()).Where(t => t && t.name != "Visual caption" && !t.name.StartsWith("KKTC_")).ToArray();
            var list = reading.FindProperty("sceneLabels");
            list.arraySize = labels.Length;
            for (int i = 0; i < labels.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = labels[i];
            reading.ApplyModifiedPropertiesWithoutUndo();
            var guide = new SerializedObject(host.GetComponent<ReadingFreeYanYanaGuide>());
            guide.FindProperty("flow").objectReferenceValue = flow;
            guide.FindProperty("authoredCue").objectReferenceValue = nodes.Single(t => t.name == "On saniyede dikkat, yirmi beşte hareket");
            guide.FindProperty("boxHandle").objectReferenceValue = nodes.Single(t => t.name == "Kutuyu kavrama noktası");
            guide.FindProperty("gesture").objectReferenceValue = nodes.Single(t => t.name == "Hareket ipucu").GetComponentInChildren<TMP_Text>(true);
            guide.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BindLaunch(GameObject flow, Button newGame)
        {
            var machine = flow.GetComponents<ScriptMachine>().Single(m => m.graph?.units.OfType<BoltUnityEvent>()
                .Any(e => Equals(YanYanaActivityPresentation.Constant(e.name), "ContinuePhysical")) == true);
            if (machine.graph.variables.IsDefined(Choice)) return;
            var g = new YanYanaGraphAuthor(machine);
            var boot = g.Graph.units.OfType<SetMember>().Single(s => s.member.name == "targetFrameRate");
            var start = boot.assign.validConnections.Single().source;
            g.Graph.controlConnections.Remove(start.connection);
            g.Initial(Choice, 0);
            var take = g.Call(typeof(LearningGameBridge), nameof(LearningGameBridge.TakeAdventureChoice), null, Type.EmptyTypes);
            var set = g.SetVar(start, Choice, take.result);
            var fresh = g.Branch(set, g.Binary<Equal>(g.Var(Choice), 2));
            // Invoke the very same reset listeners as the scene button, before restoring checkpoints.
            var reset = g.Do(fresh.ifTrue, typeof(UnityEngine.Events.UnityEvent), "Invoke", g.Get(typeof(Button),"onClick",newGame), Type.EmptyTypes);
            var fromHub = g.Branch(fresh.ifFalse, g.Binary<NotEqual>(g.Var(Choice), 0));
            g.Link(reset, fromHub.enter);
            var resume = g.Do(fromHub.ifTrue, typeof(PlayerPrefs), "SetInt", null, new[]{typeof(string),typeof(int)},
                LearningGameBridge.AdventureSavePrefix + "autoContinue", 1);
            g.Link(g.SetVar(resume, Choice, 0), boot.assign);
            g.Link(fromHub.ifFalse, boot.assign);

            // A restart inside a running scene still reloads. A reset during its first Start
            // is already on fresh scene objects, so restoring the reset checkpoint is sufficient.
            var reloads = g.Graph.units.OfType<InvokeMember>().Where(u => u.member.targetType == typeof(SceneManager) && u.member.name == "LoadScene").ToArray();
            if (reloads.Length == 0) throw new BuildFailedException("The adventure reset no longer reloads its scene.");
            foreach (var reload in reloads)
            {
                var previous = reload.enter.validConnections.Single().source;
                g.Graph.controlConnections.Remove(previous.connection);
                g.Link(g.Branch(previous, g.Binary<NotEqual>(g.Var(Choice), 2)).ifTrue, reload.enter);
            }
            g.Graph.variables.Set(Choice, true);
            g.Dirty();
        }

        static void StyleSceneMenu(Transform menu)
        {
            if (menu.Find("KKTC_YanYanaSubtitle") is Transform subtitle) subtitle.gameObject.SetActive(false);
            var art = menu.Find("Mahalle haritası · kapak") as RectTransform;
            if (!art)
            {
                art = (RectTransform)new GameObject("Mahalle haritası · kapak", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).transform;
                art.SetParent(menu, false);
                art.SetAsFirstSibling();
            }
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Cover);
            var image = art.GetComponent<RawImage>();
            image.texture = texture; image.raycastTarget = false;
            var fitter = art.GetComponent<AspectRatioFitter>();
            fitter.aspectRatio = (float)texture.width / texture.height;
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            foreach (Transform child in menu)
                if (child.name.Contains("scrim") || child.name.Contains("overscan")) child.gameObject.SetActive(false);
            foreach (var text in menu.GetComponentsInChildren<TMP_Text>(true).Where(t => t.name.StartsWith("KKTC_YanYana")))
                text.color = new Color32(21,58,61,255);
            var primary = menu.Find("Continue");
            foreach (var face in primary.GetComponentsInChildren<Image>(true).Where(i => i.transform == primary || i.name == "AD · button face"))
                face.color = new Color32(25,65,65,255);
        }
    }
}
