// Editor authoring only. Appearance is saved in scenes and shared assets.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;

namespace Deprem.EditorTools
{
    public static class MobileVisualStandard
    {
        const string Fonts = "Assets/YanYana/UI/Fonts/";
        public static Color Ink => Hex("233C3C");
        public static Color Cream => Hex("FFF6DF");
        public static Color Gold => Hex("F3BC59");
        public static Color Teal => Hex("276165");
        static Color Hex(string value) { ColorUtility.TryParseHtmlString("#"+value,out var result); return result; }
        static TMP_FontAsset body, strong, display;
        static Sprite edge;
        static Color Alpha(Color color,float alpha) { color.a=alpha;return color; }
        static T[] All<T>(Scene scene) where T:Component => scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<T>(true)).ToArray();
        static bool LegacyShape(Image image)
        {
            string path=AssetDatabase.GetAssetPath(image.sprite);
            return image.type==Image.Type.Sliced && (path.Contains("CasualUILab") || path.Contains("Rounded") || path.Contains("rounded") || path.Contains("KenneyUIAdventure"));
        }
        static Color TextColor(Color old)
        {
            Color.RGBToHSV(old,out float h,out float s,out float v);
            Color color=v<.60f ? Ink : s<.25f ? Cream : h>.42f && h<.67f ? Hex("B6D6CB") : h>.06f && h<.20f ? Gold : old;
            return Alpha(color,old.a);
        }
        static Color PanelColor(Color old,string asset)
        {
            Color.RGBToHSV(old,out float h,out float s,out float v);
            Color color=asset.Contains("Yellow") ? Gold : asset.Contains("Green") ? Teal : asset.Contains("Blue") || asset.Contains("Purple") ? Teal : v<.5f ? Ink : s<.25f ? Cream : h>.42f && h<.8f ? Teal : Gold;
            return Alpha(color,old.a);
        }
        static void Load()
        {
            body=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts+"YanYanaLexend.asset");
            strong=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts+"YanYanaLexendSemibold.asset");
            display=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts+"YanYanaLilita.asset");
            edge=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/YanYana/UI/Generated/AdventureEdge12.png");
            if(!body || !strong || !display || !edge)throw new InvalidOperationException("The authored adventure typefaces and rounded surface are required.");
            foreach(var font in new[]{body,strong})if("ÇçĞğİıÖöŞşÜü".Any(c=>!font.HasCharacter(c)))throw new InvalidOperationException(font.name+" lacks Turkish characters.");
        }
        [MenuItem("Tools/Deprem App/Art/Apply Shared Visual Standard")]
        public static void ApplyAll()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play Mode before authoring.");
            for(int i=0;i<SceneManager.sceneCount;i++)if(SceneManager.GetSceneAt(i).isDirty)throw new InvalidOperationException("Save open scene changes before the visual pass.");
            Load();var setup=EditorSceneManager.GetSceneManagerSetup();var report=new List<string>();
            try
            {
                foreach(var item in EditorBuildSettings.scenes.Where(x=>x.enabled))
                {
                    var scene=EditorSceneManager.OpenScene(item.path,OpenSceneMode.Single);
                    int missing=All<Transform>(scene).Sum(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
                    if(missing!=0)throw new InvalidOperationException(item.path+" contains missing scripts: "+missing);
                    // Gameplay components and object topology remain exactly as authored.
                    var protectedComponents=All<Component>(scene).Where(c=>c && !(c is TMP_Text) && !(c is UnityEngine.UI.Graphic) && !(c is UnityEngine.UI.Shadow) && !(c is Button) && !(c is RectTransform && c.GetComponentInParent<Canvas>()) && c.GetType().FullName!="Deprem.Learning.LearningAppController").ToArray();
                    var before=protectedComponents.Select(c=>EditorJsonUtility.ToJson(c)).ToArray();
                    int count=StyleScene(scene);
                    for(int i=0;i<protectedComponents.Length;i++)if(before[i]!=EditorJsonUtility.ToJson(protectedComponents[i]))throw new InvalidOperationException("Unexpected nonvisual change: "+protectedComponents[i].name+" / "+protectedComponents[i].GetType().Name);
                    if(count>0){EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);}
                    report.Add(item.path+" | appearance edits="+count+" | missing scripts="+missing+" | gameplay and non-UI transforms unchanged");
                }
                ConfigureMobileRendering();AssetDatabase.SaveAssets();
                string directory="ClientExports/MobileStyle/Reports";Directory.CreateDirectory(directory);
                File.WriteAllLines(directory+"/visual-standard.txt",report.Concat(new[]{"Runtime C# added: 0","Typography: Lexend / Lexend Semibold / Lilita One","Ink #233C3C | Cream #FFF6DF | Gold #F3BC59 | Teal #276165","Mobile: native render scale, 2x MSAA, soft main-light shadows; device performance still requires measurement."}));
                Debug.Log("SHARED VISUAL STANDARD APPLIED: "+report.Count+" scenes");
            }
            finally { if(setup.Length>0 && setup.Any(x=>x.isLoaded && x.isActive))EditorSceneManager.RestoreSceneManagerSetup(setup); }
        }
        public static int StyleScene(Scene scene)
        {
            int count=0;
            // The adventure is the visual reference. Its carefully authored captions are preserved.
            if(scene.path.Contains("YanYana_Adventure"))return 0;
            foreach(var label in All<TextMeshProUGUI>(scene))
            {
                if(!label.font)continue;
                string name=label.font.name;
                if(name.IndexOf("Nunito",StringComparison.OrdinalIgnoreCase)<0 && name.IndexOf("Baloo",StringComparison.OrdinalIgnoreCase)<0)continue;
                Undo.RecordObject(label,"Shared visual type and color");
                label.font=name.Contains("Baloo")?display:name.Contains("Semi")||name.Contains("Bold")?strong:body;
                label.fontSharedMaterial=label.font.material;
                label.fontStyle=FontStyles.Normal;label.characterSpacing=0;label.color=TextColor(label.color);
                // Discard the old per-label font material, without editing a shared font asset.
                var serialized=new SerializedObject(label);serialized.FindProperty("m_fontMaterial").objectReferenceValue=null;
                serialized.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(label);count++;
            }
            foreach(var image in All<Image>(scene).Where(LegacyShape))
            {
                if(image.GetComponent<Button>())continue;
                Undo.RecordObject(image,"Shared visual surface");
                Color tint=PanelColor(image.color,AssetDatabase.GetAssetPath(image.sprite));
                image.sprite=edge;image.type=Image.Type.Sliced;image.color=tint;EditorUtility.SetDirty(image);count++;
                foreach(var effect in image.GetComponents<UnityEngine.UI.Shadow>())
                {
                    Undo.RecordObject(effect,"Quiet surface shadow");
                    if(effect is Outline)effect.enabled=false;
                    else {effect.effectColor=Alpha(Ink,.22f);effect.effectDistance=new Vector2(0,-3);}
                    EditorUtility.SetDirty(effect);
                }
            }
            foreach(var button in All<Button>(scene))
            {
                var image=button.GetComponent<Image>();if(!image || !LegacyShape(image))continue;
                string source=AssetDatabase.GetAssetPath(image.sprite);
                bool primary=source.Contains("Yellow") || source.Contains("Orange");
                Undo.RecordObjects(new UnityEngine.Object[]{button,image},"Shared visual button");
                image.sprite=edge;image.type=Image.Type.Sliced;image.color=primary?Gold:Ink;
                button.transition=Selectable.Transition.ColorTint;button.targetGraphic=image;
                button.spriteState=default;
                var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=Hex("FFF2CF");colors.selectedColor=colors.highlightedColor;
                colors.pressedColor=Hex("CAD9D1");colors.disabledColor=new Color(.65f,.69f,.66f,.65f);colors.colorMultiplier=1;colors.fadeDuration=.12f;button.colors=colors;
                foreach(var caption in button.GetComponentsInChildren<TextMeshProUGUI>(true))
                {caption.font=strong;caption.fontSharedMaterial=strong.material;caption.color=primary?Ink:Cream;EditorUtility.SetDirty(caption);}
                foreach(var bar in button.GetComponentsInChildren<Image>(true).Where(x=>x.name.StartsWith("PauseBar")))
                {bar.color=primary?Ink:Cream;EditorUtility.SetDirty(bar);}
                EditorUtility.SetDirty(button);EditorUtility.SetDirty(image);count++;
            }
            foreach(var controller in All<MonoBehaviour>(scene).Where(c=>c && c.GetType().FullName=="Deprem.Learning.LearningAppController"))
            {
                var so=new SerializedObject(controller);var prop=so.FindProperty("bodyFont");
                if(prop!=null){prop.objectReferenceValue=AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/StoryPlayful/Lexend-Regular.ttf");so.ApplyModifiedProperties();count++;}
            }
            foreach(var label in All<TextMeshProUGUI>(scene))
            {
                for(var parent=label.transform.parent;parent;parent=parent.parent)
                {
                    var surface=parent.GetComponent<Image>();
                    if(!surface || surface.color.a<.8f || surface.sprite!=edge)continue;
                    var local=surface.rectTransform.InverseTransformPoint(label.rectTransform.TransformPoint(label.rectTransform.rect.center));
                    if(!surface.rectTransform.rect.Contains(local))continue;
                    float a=Luminance(label.color),b=Luminance(surface.color);
                    if((Mathf.Max(a,b)+.05f)/(Mathf.Min(a,b)+.05f)<4.5f)
                    {label.color=Alpha(b>.3f?Ink:Cream,label.color.a);EditorUtility.SetDirty(label);count++;}
                    break;
                }
            }
            if(scene.name=="Story_Rebuild_MainMenu")
            {
                foreach(var rect in All<RectTransform>(scene))
                {
                    if(rect.name.EndsWith("RouteBadge") || rect.name=="ActRouteLine")
                    {var position=rect.anchoredPosition;position.y=100;rect.anchoredPosition=position;EditorUtility.SetDirty(rect);count++;}
                    else if(rect.name=="StoryRouteEyebrow")
                    {var position=rect.anchoredPosition;position.y=188;rect.anchoredPosition=position;EditorUtility.SetDirty(rect);count++;}
                }
                foreach(var caption in All<TextMeshProUGUI>(scene).Where(x=>x.name.EndsWith("RouteBadgeCaption")))
                {caption.color=Cream;EditorUtility.SetDirty(caption);}
            }
            return count;
        }
        static float Luminance(Color c)
        {var l=c.linear;return .2126f*l.r+.7152f*l.g+.0722f*l.b;}
        static void ConfigureMobileRendering()
        {
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            var renderer=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/Mobile_Renderer.asset");
            if(!pipeline || !renderer)throw new InvalidOperationException("Mobile URP assets are missing.");
            Undo.RecordObjects(new UnityEngine.Object[]{pipeline,renderer},"Consistent mobile rendering");
            pipeline.renderScale=1f;pipeline.msaaSampleCount=2;pipeline.supportsCameraDepthTexture=true;
            var serialized=new SerializedObject(pipeline);serialized.FindProperty("m_SoftShadowsSupported").boolValue=true;
            serialized.ApplyModifiedProperties();
            var rendererProperties=new SerializedObject(renderer);rendererProperties.FindProperty("m_RenderingMode").intValue=0;
            rendererProperties.ApplyModifiedProperties();
            EditorUtility.SetDirty(pipeline);EditorUtility.SetDirty(renderer);
        }
    }
}
