using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        private sealed class StandUpHints
        {
            private readonly Transform hud = Find("Hareket ipucu").transform;
            private readonly UniversalAdditionalCameraData camera = Camera.main.GetUniversalAdditionalCameraData();
            private readonly ScriptableRenderer roomInk = UniversalRenderPipeline.asset.GetRenderer(YanYanaRoomInk.Slot());
            private readonly List<TMP_Text> labels = new List<TMP_Text>();
            public bool SawRise { get; private set; }
            public bool SawHand { get; private set; }

            public void CheckFrame()
            {
                bool rising = State("Phase") == 1 && State("CoverStage") == 5;
                if (!rising && State("Phase") != 2) return;
                var workspace = (string)Variables.Object(Flow).Get("Workspace");
                if ((rising || workspace == "" || workspace == "sibling") && camera.scriptableRenderer != roomInk)
                    throw new InvalidOperationException("The indoor camera changed its outline while standing up or approaching Efe.");
                hud.GetComponentsInChildren(false, labels);
                labels.RemoveAll(t => !t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text) || t.canvasRenderer.GetInheritedAlpha() <= .05f);
                if (labels.Count > 1)
                    throw new InvalidOperationException("Overlapping gesture hints: " + string.Join(" / ", labels.Select(t => t.text)));
                if (labels.Count == 0 || labels[0].name != "KKTC_Quake_gesture") return;
                SawRise |= rising && labels[0].text.Contains("Efe");
                SawHand |= ReadyIn("sibling") && labels[0].text.Contains("sürükle");
            }
        }

        private static IEnumerable<object> CheckSiblingAfterStanding(StandUpHints hints, bool tappedWhileRising)
        {
            if (!tappedWhileRising) Click(Find("Efe"));
            foreach (var frame in WaitPhysical(() => ReadyIn("sibling"), "One tap on Efe opens the hand gesture"))
            {
                hints.CheckFrame();
                yield return frame;
            }
            foreach (var frame in TimedDrag(Find("Efe’ye uzanan el"), (Vector3)Variables.Object(Flow).Get("SiblingTarget"), 1f))
            {
                hints.CheckFrame();
                yield return frame;
            }
            foreach (var frame in WaitPhysical(() => State("SiblingChecked") == 1 && ReadyIn(""), "Hand contact returns control to the player"))
            {
                hints.CheckFrame();
                yield return frame;
            }
            QuakeAssert(hints.SawRise && hints.SawHand, "One legible gesture hint during stand-up and sibling hand contact");
            QuakeAssert(hints.SawHand, "The room outline stays active through the standing and hand-contact cameras");
        }
    }
}
