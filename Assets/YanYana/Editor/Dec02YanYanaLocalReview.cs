using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using YanYana.Editor;
using System;
using System.Linq;
public static class Dec02YanYanaLocalReview
{
    public static void Bake()
    {
        var scene=EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);
        YanYanaPreparationExit.StartAtPreparation();
        YanYanaAdventureBuilder.UpdateReunionDecision();
        YanYanaAdventureBuilder.KeepSiblingHandsTouchable();
        YanYanaAdventureBuilder.AuthorApartmentExitView();
        var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToList();
        var story=scene.GetRootGameObjects().Single(r=>r.name.StartsWith("01 Akış"));
        YanYanaAdventureBuilder.FrameAidArrival(story,all.Single(t=>t.name=="Bora" && t.GetComponent<Deprem.Story.StoryPlayerMovement>()));
        YanYanaAdventureBuilder.FrameAidTables(all.Single(t=>t.name=="Yakından incele · aid").GetComponent<Unity.Cinemachine.CinemachineCamera>(),all.Single(t=>t.name=="Street_Aid").position);
        YanYanaAdventureBuilder.GiveYusufAReunionPlace(story);
        for(int ending=1;ending<=4;ending++)
            YanYanaAdventureBuilder.FrameReunionSign(all.Single(t=>t.name=="Yakından incele · reunionRoute"+ending),all.Single(t=>t.name=="Final yol işareti "+ending).position,all.Single(t=>t.name=="Street_Aid").position+Vector3.forward*1.1f);
        if (!Environment.GetCommandLineArgs().Contains("-skipFurniture")) YanYanaAdventureBuilder.BakeApartmentFurnitureFalls();
        YanYanaTapNavigationAuthoring.ApplyFamilyGuidesAndSave();
        if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Could not save the adventure.");
        AssetDatabase.SaveAssets();
        Debug.Log("Verified authored journey changes in " + scene.path);
    }
}
