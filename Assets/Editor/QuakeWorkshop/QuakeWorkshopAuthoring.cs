using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class QuakeWorkshopAuthoring
{
    [MenuItem("Tools/Deprem Story/Minigames/Sarsıntı Atölyesi/Sahneyi kur")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var world = BuildWorld();
        var game = new GameObject("Sarsıntı Atölyesi").AddComponent<QuakeWorkshopManager>();
        game.plans = new[]
        {
            Plan("Bahçe evi", "Yeşil hafif kata dokun, sonra kuleni sına.", 1, 0, 0, 0.85f),
            Plan("Bisiklet dükkânı", "Katı koy, üstüne çıkmadan çaprazını tak.", 2, 1, 1, 1.38f),
            Plan("Mahalle kütüphanesi", "Kitaplarla dolu ağır katı nereye koyarsın?", 3, 1, 1, 1.42f),
            Plan("Mucitler kulesi", "İki ağır kat ve iki çaprazla kuleyi kur.", 3, 2, 2, 1.52f)
        };
        game.table = world.tower;
        game.lightFloors = world.floors;
        game.heavyFloors = world.heavyFloors;
        game.braces = world.braces;
        game.placement = world.placement;
        game.dust = world.dust;
        game.success = world.success;
        game.effectsSource = game.gameObject.AddComponent<AudioSource>();
        game.effectsSource.playOnAwake = false;
        game.shakeSource = game.gameObject.AddComponent<AudioSource>();
        game.shakeSource.playOnAwake = false;
        game.shakeSource.loop = true;
        game.shakeSource.clip = Clip("Assets/Story/Generated/Audio/quake_rumble.wav");
        game.pieceSound = Clip("Assets/YanYana/Audio/plan_place.wav");
        game.undoSound = Clip("Assets/LearningApp/Resources/LearningApp/Audio/click.wav");
        game.successSound = Clip("Assets/LearningApp/Resources/LearningApp/Audio/levelComplete.wav");
        game.retrySound = Clip("Assets/LearningApp/Resources/LearningApp/Audio/lesson-retry.wav");
        BuildHud(game);
        game.titleText.text = game.plans[0].title;
        game.goalText.text = "Tek katlı, hafif bir ev kur.";
        game.statusText.text = game.plans[0].firstHint;
        game.inventoryText.text = "Kat 0/1   ·   Çapraz 0/0";
        game.heavyButton.interactable = game.braceButton.interactable = false;
        game.testButton.interactable = game.undoButton.interactable = false;
        EditorUtility.SetDirty(game);
        if (!EditorSceneManager.SaveScene(scene, MinigameSceneCatalog.QuakeWorkshopPath))
            throw new System.IO.IOException("Atölye sahnesi kaydedilemedi.");
        AssetDatabase.SaveAssets();
        Debug.Log("Sarsıntı Atölyesi sahnesi kaydedildi.");
    }

    static QuakeWorkshopManager.Plan Plan(string title, string hint, int floors, int heavy, int braces, float strength)
    {
        return new QuakeWorkshopManager.Plan
        {
            title = title, firstHint = hint, floors = floors, heavyFloors = heavy,
            braceLimit = braces, shakeStrength = strength
        };
    }

    static AudioClip Clip(string path) => AssetDatabase.LoadAssetAtPath<AudioClip>(path)
        ?? throw new System.IO.FileNotFoundException("Atölye sesi bulunamadı.", path);
}
