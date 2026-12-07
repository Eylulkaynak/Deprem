// Editor-only regression probes. Never included in a player build.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Deprem.Story;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static class YanYanaNavigationQA
    {
        const string Evidence = "ClientExports/YanYana/NavigationReview";
        static GameObject Flow => SceneManager.GetActiveScene().GetRootGameObjects().Single(r => r.name.StartsWith("01 Akış"));
        static Transform Characters => SceneManager.GetActiveScene().GetRootGameObjects().Single(r => r.name.StartsWith("03 Karakterler")).transform;
        static StoryPlayerMovement Ada => Characters.GetComponentsInChildren<StoryPlayerMovement>(true).Single(m => m.name == "Ada");
        static GameObject Efe => Characters.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Efe").gameObject;

        [MenuItem("Tools/Yan Yana/QA/Navigation Inspect")]
        public static void Inspect()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Inspect a running adventure.");
            Directory.CreateDirectory(Evidence);
            var agent = Ada.GetComponent<NavMeshAgent>();
            var lines = new List<string> { "Time=" + DateTime.UtcNow.ToString("O"), "Ada=" + Ada.transform.position.ToString("F5"), "Efe=" + Efe.transform.position.ToString("F5") };
            foreach (string key in new[] { "Phase", "IntroDone", "IntroStage", "Workspace", "Busy", "Paused", "IntroDragging" })
                lines.Add(key + "=" + Variables.Object(Flow).Get(key));
            lines.Add("NavigationEnabled=" + Ada.NavigationEnabled);
            lines.Add("MoverEnabled=" + Ada.enabled + "; AgentStopped=" + agent.isStopped + "; TimeScale=" + Time.timeScale);
            lines.Add("AdaAnimatorSpeed=" + Ada.GetComponentInChildren<Animator>().speed);
            lines.Add("HasPath=" + agent.hasPath + "; Pending=" + agent.pathPending + "; Path=" + agent.pathStatus);
            lines.Add("Destination=" + agent.destination.ToString("F5") + "; Velocity=" + agent.velocity.ToString("F5"));
            File.WriteAllLines(Evidence + "/state.txt", lines);
            Debug.Log(string.Join("\n", lines));
        }

        [MenuItem("Tools/Yan Yana/QA/Navigation Greeting Gates")]
        public static void GreetingGates()
        {
            if (!EditorApplication.isPlaying) throw new InvalidOperationException("Run a fresh adventure first.");
            var vars = Variables.Object(Flow);
            if ((int)vars.Get("IntroStage") != 0 || (int)vars.Get("Phase") != 0)
                throw new InvalidOperationException("Test before the opening greeting.");
            if (Efe.GetComponents<ScriptMachine>().Count(m => m.graph?.title == YanYanaTapNavigationAuthoring.GreetingGraph) != 1)
                throw new InvalidOperationException("Expected exactly one authored greeting graph.");

            var agent = Ada.GetComponent<NavMeshAgent>();
            var checks = new List<string>();
            var cases = new Dictionary<string, object> { { "Paused", true }, { "Busy", true }, { "Workspace", "intro" }, { "IntroStage", 1 }, { "IntroDone", 1 }, { "Phase", 1 } };
            foreach (var item in cases)
            {
                object before = vars.Get(item.Key);
                Ada.Stop();
                Vector3 destination = agent.destination;
                try
                {
                    vars.Set(item.Key, item.Value);
                    var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, pointerId = -1 };
                    ExecuteEvents.ExecuteHierarchy(Efe, pointer, ExecuteEvents.pointerClickHandler);
                    if (agent.hasPath || agent.pathPending || (agent.destination - destination).sqrMagnitude > .0001f)
                        throw new InvalidOperationException("Greeting walk escaped gate: " + item.Key);
                    checks.Add("PASS: " + item.Key + "=" + item.Value + " blocks the greeting walk.");
                }
                finally { vars.Set(item.Key, before); Ada.Stop(); }
            }
            Directory.CreateDirectory(Evidence);
            File.WriteAllLines(Evidence + "/greeting-gates.txt", checks);
            Debug.Log(string.Join("\n", checks));
        }
    }
}
