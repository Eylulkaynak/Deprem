using System;
using System.Linq;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    // Bake ordinary Visual Scripting nodes. The player uses the existing scene graphs.
    internal sealed class YanYanaFrameWork : IProcessSceneWithReport
    {
        const string Applied = "Frame work scoped to visible interactions";
        public int callbackOrder => 10;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (scene.path == YanYanaAdventureBuilder.ScenePath) Apply(scene);
        }

        [MenuItem("Tools/Yan Yana/Performance/Bake presentation updates")]
        public static void Bake()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != YanYanaAdventureBuilder.ScenePath)
            {
                if (scene.isDirty) throw new InvalidOperationException("Save the open scene before baking Yan Yana.");
                scene = EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);
            }
            if (Apply(scene)) EditorSceneManager.SaveScene(scene);
        }

        static bool Apply(Scene scene)
        {
            bool changed = YanYanaHouseDetail.Bake(scene);
            foreach (var machine in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ScriptMachine>(true)))
            {
                if (machine.graph == null || machine.graph.variables.IsDefined(Applied)) continue;
                var g = new YanYanaGraphAuthor(machine);
                switch (g.Graph.title)
                {
                    case YanYanaResidentWorkshop.FaceGraph:
                        var face = YanYanaResidentWorkshop.Face(machine.gameObject);
                        if (!face) throw new InvalidOperationException("Missing face renderer on " + machine.name);
                        Guard(g, g.Graph.units.OfType<Unity.VisualScripting.LateUpdate>().Single().trigger,
                            g.Get(typeof(Renderer), "isVisible", face));
                        break;
                    case "Yusuf’un bastonu · yere basış ve elde taşıma":
                        // The tip's raycast and hand solve only drive the visible prop. Navigation stays active.
                        var cane = machine.GetComponentsInChildren<MeshRenderer>(true).OrderByDescending(r => r.bounds.size.y).First();
                        var visible = g.Get(typeof(Renderer), "isVisible", cane);
                        Guard(g, g.Graph.units.OfType<Unity.VisualScripting.Update>().Single().trigger, visible);
                        Guard(g, g.Graph.units.OfType<Unity.VisualScripting.LateUpdate>().Single().trigger, visible);
                        break;
                    case "Efe öğrendiği işareti yürüyerek ve kendi eliyle eşleştirir":
                        // PrepareFamilyInput can still request an immediate evaluation when entering the desk.
                        var evaluate = g.Graph.units.OfType<Unity.VisualScripting.Update>().Single(t =>
                            t.trigger.connection?.destination.unit is TriggerCustomEvent ev &&
                            Equals(YanYanaActivityPresentation.Constant(ev.name), "EvaluateEfeHelp"));
                        Guard(g, evaluate.trigger, g.Binary<Equal>(g.Var("Workspace"), "family"));
                        break;
                    case "Mahalle tasarımı · yardım gölgeliklerinde açık yakın kadraj":
                    case "Aile belgesinin yakın kadrajında önü açık tut":
                        UpdateOnWorkspaceChange(g);
                        break;
                    case "Masayı incelerken yalnız çadır çatısını saydamlaştır":
                        // The redesigned square retired the old roofs and their renderers in the authored scene.
                        var roofs = g.Graph.units.OfType<SetMember>().Where(s => s.member.name == "enabled")
                            .Select(s => YanYanaActivityPresentation.Constant(s.target) as Renderer).ToArray();
                        if (roofs.Length == 0 || !roofs.All(r => r && !r.gameObject.activeSelf)) continue;
                        machine.enabled = false;
                        break;
                    case "Deprem etkileşimi · bedenler, kadraj ve sarsıntı":
                        CacheGuideHost(g);
                        break;
                    default:
                        continue;
                }
                g.Graph.variables.Set(Applied, true);
                g.Dirty();
                changed = true;
            }
            return changed;
        }

        static void Guard(YanYanaGraphAuthor g, ControlOutput source, ValueOutput condition)
        {
            var link = source.connection;
            var destination = link.destination;
            g.Graph.controlConnections.Remove(link);
            g.Link(g.Branch(source, condition).ifTrue, destination);
        }

        static void UpdateOnWorkspaceChange(YanYanaGraphAuthor g)
        {
            const string key = "Last rendered workspace";
            // Graph-local state keeps the two independent visual groups from sharing a cache.
            g.Graph.variables.Set(key, null);
            var tick = g.Graph.units.OfType<Unity.VisualScripting.Update>().Single().trigger;
            var destination = tick.connection.destination;
            g.Graph.controlConnections.Remove(tick.connection);
            var workspace = g.Var("Workspace");
            var read = g.Add(new GetVariable { kind = VariableKind.Graph });
            g.Bind(read.name, key);
            var changed = g.Branch(tick, g.Binary<NotEqual>(read.value, workspace));
            var store = g.Add(new SetVariable { kind = VariableKind.Graph });
            g.Bind(store.name, key);
            g.Bind(store.input, workspace);
            g.Link(changed.ifTrue, store.assign);
            g.Link(store.assigned, destination);
        }

        static void CacheGuideHost(YanYanaGraphAuthor g)
        {
            // ReadingFree3D installs its optional host on sceneLoaded, ahead of Start.
            // In adult mode the host remains absent for the lifetime of this scene.
            var find = g.Graph.units.OfType<InvokeMember>().Single(u => u.member.targetType == typeof(GameObject)
                && u.member.name == "Find" && Equals(YanYanaActivityPresentation.Constant(u.inputParameters[0]), "Reading-free 3D presentation"));
            var consumers = find.result.validConnections.Select(c => c.destination).ToArray();
            const string key = "Picture guide host";
            g.Initial(key, null);
            g.SetVar(g.Add(new Unity.VisualScripting.Start()).trigger, key, find.result);
            var host = g.Var(key);
            foreach (var port in consumers) g.Replace(port, host);
        }
    }
}
