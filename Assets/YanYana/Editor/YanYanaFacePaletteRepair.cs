// Editor-only diagnostic and asset repair. No component is added to the game.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaFacePaletteRepair
    {
        const string Repair=".codex_tmp/face_palette_20261012";
        static Transform[] Actors()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Open Adventure in Edit Mode.");
            return SceneManager.GetActiveScene().GetRootGameObjects().Single(g=>g.name.StartsWith("03 Karakterler")).transform.Cast<Transform>()
                .Where(a=>a.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s=>s.enabled&&s.sharedMesh&&YanYanaCastAssets.VisibleBranch(s.transform,a))).ToArray();
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Preview Face Palette Masks")]
        public static void Preview()
        {
            foreach(var actor in Actors().Where(a=>new[]{"Ada","Derya","Efe","Eren"}.Contains(YanYanaResidentWorkshop.Identity(a.name))))
            {
                var skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&s.sharedMesh&&YanYanaCastAssets.VisibleBranch(s.transform,actor)).ToArray();
                var originals=skins.Select(s=>s.sharedMaterials).ToArray();var temporary=originals.Select(ms=>ms.Select(m=>new Material(m)).ToArray()).ToArray();
                var textures=new System.Collections.Generic.List<Texture2D>();
                try
                {
                    for(int i=0;i<skins.Length;i++)
                    {
                        skins[i].sharedMaterials=temporary[i];
                        foreach(var m in temporary[i])
                        {
                            if(!m.HasProperty("_WardrobeRegions"))continue;
                            var old=m.GetTexture("_WardrobeRegions");if(!old)continue;
                            string path=Repair+"/candidates/"+Path.GetFileName(AssetDatabase.GetAssetPath(old));if(!File.Exists(path))continue;
                            var texture=new Texture2D(2,2,TextureFormat.RGBA32,true,true);texture.LoadImage(File.ReadAllBytes(path));texture.filterMode=FilterMode.Trilinear;
                            textures.Add(texture);m.SetTexture("_WardrobeRegions",texture);
                        }
                    }
                    YanYanaFaceSeamRepair.Capture(actor,"palette-preview");
                }
                finally
                {
                    for(int i=0;i<skins.Length;i++)skins[i].sharedMaterials=originals[i];
                    foreach(var ms in temporary)foreach(var m in ms)UnityEngine.Object.DestroyImmediate(m);
                    foreach(var texture in textures)UnityEngine.Object.DestroyImmediate(texture);
                }
            }
            Debug.Log("FACE_PALETTE_PREVIEW_COMPLETE");
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Apply Face Palette Masks")]
        public static void Apply()
        {
            var actors=Actors();if(actors.Length!=32)throw new InvalidOperationException("Expected 32 saved actors.");
            foreach(string family in new[]{"Ada","Derya","Efe","Emre"})
            {
                string file=family+"_SemanticRegions.png",destination=YanYanaCastAssets.Root+"/RegionMasks/"+file;
                if(!File.Exists(Repair+"/backup/"+file)||!File.Exists(Repair+"/candidates/"+file))throw new InvalidOperationException("Mask candidate/backup missing: "+family);
                File.Copy(Repair+"/candidates/"+file,destination,true);AssetDatabase.ImportAsset(destination,ImportAssetOptions.ForceUpdate);
            }
            Debug.Log("FACE_PALETTE_MASKS_SAVED");
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Capture Corrected Face Palettes")]
        public static void CaptureCorrected()
        {
            var rows=new System.Collections.Generic.List<string>();
            foreach(var actor in Actors())
            {
                YanYanaFaceSeamRepair.Capture(actor,"palette-fixed");
                foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&s.sharedMesh&&YanYanaCastAssets.VisibleBranch(s.transform,actor)))
                    foreach(var m in skin.sharedMaterials.Where(m=>m&&m.HasProperty("_WardrobeRegions")))
                        rows.Add(actor.name+" | "+AssetDatabase.GetAssetPath(m)+" | "+AssetDatabase.GetAssetPath(m.GetTexture("_WardrobeRegions")));
            }
            File.WriteAllLines(Repair+"/material-inventory.txt",rows);Debug.Log("FACE_PALETTE_FIXED_CAPTURE_COMPLETE");
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Diagnose Face Palette")]
        public static void Diagnose()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Open Adventure in Edit Mode.");
            var root=SceneManager.GetActiveScene().GetRootGameObjects().Single(g=>g.name.StartsWith("03 Karakterler")).transform;
            foreach(var actor in root.Cast<Transform>().Where(a=>new[]{"Ada","Derya","Efe","Eren"}.Contains(YanYanaResidentWorkshop.Identity(a.name))))
            {
                var skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&s.sharedMesh&&YanYanaCastAssets.VisibleBranch(s.transform,actor)).ToArray();
                var originals=skins.Select(s=>s.sharedMaterials).ToArray();var temporary=originals.Select(ms=>ms.Select(m=>new Material(m)).ToArray()).ToArray();
                try
                {
                    YanYanaFaceSeamRepair.Capture(actor,"palette-before");
                    for(int i=0;i<skins.Length;i++){skins[i].sharedMaterials=temporary[i];foreach(var m in temporary[i])if(m.HasProperty("_GreyAmount"))m.SetFloat("_GreyAmount",0);}
                    YanYanaFaceSeamRepair.Capture(actor,"palette-hair-off");
                    foreach(var ms in temporary)foreach(var m in ms)if(m.HasProperty("_WardrobeRegions"))m.SetTexture("_WardrobeRegions",Texture2D.blackTexture);
                    YanYanaFaceSeamRepair.Capture(actor,"palette-all-off");
                }
                finally
                {
                    for(int i=0;i<skins.Length;i++)skins[i].sharedMaterials=originals[i];foreach(var ms in temporary)foreach(var m in ms)UnityEngine.Object.DestroyImmediate(m);
                }
            }
            Debug.Log("FACE_PALETTE_DIAGNOSIS_COMPLETE");
        }
    }
}
