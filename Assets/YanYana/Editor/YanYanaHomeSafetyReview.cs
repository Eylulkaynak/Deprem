// Editor-only, isolated scene inspection and input-driven regression review.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Unity.VisualScripting;
using Unity.Cinemachine;

namespace YanYana.Editor
{
    public static class YanYanaHomeSafetyReview
    {
        public const string Evidence = "ClientExports/YanYana/HomeSafetyReview";
        public const string ScenePath = "Assets/YanYana/Scenes/YanYana_Adventure.unity";
        public static T[] All<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        public static GameObject Find(string name) => All<Transform>().First(t => t.name == name && t.gameObject.scene == SceneManager.GetActiveScene()).gameObject;
        public static GameObject Flow => SceneManager.GetActiveScene().GetRootGameObjects().Single(o => o.name.StartsWith("01 Akış"));
        public static Bounds Bounds(GameObject item)
        {
            var renderers = item.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(item.transform.position, Vector3.zero);
            var b = renderers[0].bounds; foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds); return b;
        }
        [MenuItem("Tools/Yan Yana/QA/Home Safety Inspect")]
        public static void Inspect()
        {
            Directory.CreateDirectory(Evidence);
            var lines = new List<string> { "PLAY=" + EditorApplication.isPlaying };
            foreach (var t in All<Transform>().Where(t => t.gameObject.scene == SceneManager.GetActiveScene() &&
                (new[]{"Ada","Derya","Efe","Hazırlanabilir raf","Hazırlanabilir dolap","Çıkış önündeki hafif oyuncak kutusu","Kutunun güvenli köşesi","Kapalı kapı"}.Contains(t.name) || t.name.StartsWith("Safety_") || t.name.StartsWith("COLLIDER_") || t.name.Contains("SafetyStrap"))))
            {
                lines.Add(t.name + " p=" + t.position.ToString("F4") + " r=" + t.eulerAngles.ToString("F2") + " bounds=" + Bounds(t.gameObject));
                foreach (var c in t.GetComponents<BoxCollider>()) lines.Add("  collider " + c.bounds);
                foreach (var v in t.GetComponents<Variables>()) foreach (var d in v.declarations) lines.Add("  " + d.name + "=" + d.value);
            }
            if (EditorApplication.isPlaying) foreach (var d in Variables.Object(Flow)) if (new[]{"Workspace","Role","Busy","Paused","Phase","ShelfSecured","WardrobeSecured","ExitBoxMoved","ExitCleared","AdultWorking","IntroDone"}.Contains(d.name)) lines.Add(d.name + "=" + d.value);
            File.WriteAllLines(Evidence + "/state.txt", lines);
            Render("current");
        }
        public static void Render(string name)
        {
            Directory.CreateDirectory(Evidence);
            var cam = Camera.main; if (!cam) return;
            var prior = cam.targetTexture; var active = RenderTexture.active;
            var texture = RenderTexture.GetTemporary(540, 960, 24, RenderTextureFormat.ARGB32);
            var canvases = All<Canvas>().Where(c => c.isRootCanvas && (c.renderMode == RenderMode.ScreenSpaceOverlay || c.renderMode == RenderMode.ScreenSpaceCamera && c.worldCamera == cam)).ToArray();
            var cameras = canvases.Select(c => c.worldCamera).ToArray();
            var modes = canvases.Select(c => c.renderMode).ToArray();var planes=canvases.Select(c=>c.planeDistance).ToArray();
            try
            {
                cam.targetTexture = texture;
                foreach (var canvas in canvases) { canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = Mathf.Max(.06f,cam.nearClipPlane+.02f); }
                Canvas.ForceUpdateCanvases(); cam.Render(); RenderTexture.active = texture;
                var png = new Texture2D(540, 960, TextureFormat.RGB24, false); png.ReadPixels(new Rect(0, 0, 540, 960), 0, 0); png.Apply();
                File.WriteAllBytes(Evidence + "/" + name + ".png", png.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(png);
            }
            finally
            {
                for (int i = 0; i < canvases.Length; i++) { canvases[i].renderMode = modes[i]; canvases[i].worldCamera = cameras[i]; canvases[i].planeDistance=planes[i]; }
                cam.targetTexture = prior; RenderTexture.active = active; RenderTexture.ReleaseTemporary(texture);
            }
        }
    }
}
