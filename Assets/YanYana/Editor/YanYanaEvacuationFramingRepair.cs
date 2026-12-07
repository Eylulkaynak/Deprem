// Scene authoring only: keeps all four people in the support-arrival shot.
using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Unity.Cinemachine;
using Unity.VisualScripting;
namespace YanYana.Editor
{
    public static partial class YanYanaAdventureBuilder
    {
        [MenuItem("Tools/Yan Yana/Art/Repair Evacuation Support Framing")]
        public static void RepairEvacuationSupportFraming()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(EditorApplication.isPlaying||scene.path!=ScenePath)throw new InvalidOperationException("Open Adventure in Edit Mode.");
            HydrateQuakeContext();
            foreach(var old in flow.GetComponents<ScriptMachine>().Where(m=>m.graph.title=="Birlikte dışarı · destek kadrajı").ToArray())UnityEngine.Object.DestroyImmediate(old);
            foreach(var old in QuakeAll<CinemachineCamera>().Where(c=>c.name=="EVAC · birlikte destek").ToArray())UnityEngine.Object.DestroyImmediate(old.gameObject);
            var shot=EvacShot("birlikte destek",new Vector3(-7.2f,4.4f,-14.1f),new Vector3(-3f,.25f,-9.7f),60);shot.Priority=47;
            var g=new YanYanaGraphAuthor(flow,"Birlikte dışarı · destek kadrajı");
            g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,shot.gameObject,g.Var("EvacSupportInTransit",flow));g.Dirty();
            var blends=brain.CustomBlends;if(blends){var entries=blends.CustomBlends.Where(b=>b.From!=shot.name&&b.To!=shot.name).ToList();foreach(bool into in new[]{true,false})entries.Add(new CinemachineBlenderSettings.CustomBlend{From=into?"**ANY CAMERA**":shot.name,To=into?shot.name:"**ANY CAMERA**",Blend=new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut,0)});blends.CustomBlends=entries.ToArray();EditorUtility.SetDirty(blends);}
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();Debug.Log("EVAC_SUPPORT_FRAMING authored; visual gameplay review still required.");
        }
    }
}
