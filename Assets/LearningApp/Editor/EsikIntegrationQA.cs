using System;
using System.Collections;
using System.IO;
using System.Linq;
using AfetUyanisi.Menu;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Deprem.Learning.Editor
{
    internal static class EsikIntegrationQA
    {
        internal static IEnumerator StartChapter(string name)
        {
            if (SceneManager.GetActiveScene().path != "Assets/Esik/Scenes/MainMenu.unity")
                throw new InvalidOperationException("The original Eşik menu did not open");
            var menu=UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
            double deadline=EditorApplication.timeSinceStartup+35;
            while(!menu.InputEnabled && EditorApplication.timeSinceStartup<deadline) yield return null;
            GameObject.Find("NewGameButton").GetComponent<Button>().onClick.Invoke();
            var which=name=="EarthquakeHome"?"Earthquake":"Flood";
            var bubble=UnityEngine.Object.FindObjectsByType<DisasterBubble>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(b=>b.Chapter.ToString()==which);
            while(!bubble.IsVisible && EditorApplication.timeSinceStartup<deadline)yield return null;
            if(!bubble.IsVisible)throw new InvalidOperationException("Eşik chapter selector did not open.");
            bubble.OnPointerClick(new PointerEventData(EventSystem.current));
            GameObject.Find("StartChapterButton").GetComponent<Button>().onClick.Invoke();
            while(SceneManager.GetActiveScene().name!=name && EditorApplication.timeSinceStartup<deadline)yield return null;
            if(SceneManager.GetActiveScene().name!=name)throw new InvalidOperationException("Could not open "+name);
            double wait=EditorApplication.timeSinceStartup+1.8;
            while(EditorApplication.timeSinceStartup<wait)yield return null;
            var directory=Environment.GetEnvironmentVariable("YAN_YANA_REVIEW");
            if(!string.IsNullOrEmpty(directory))ScreenCapture.CaptureScreenshot(Path.Combine(directory,name+".png"));
            yield return null;
            if(Camera.main==null)throw new InvalidOperationException("Missing game camera in "+name);
            if(AfetUyanisi.Core.GameSceneRouter.IsGameScene(SceneManager.GetActiveScene())==false)throw new InvalidOperationException("Scene ownership missing");
            if(name=="FloodSchool")
            {
                // The full chapter route uses the same scene router from school to street and on to the ending.
                foreach(var next in new[]{"FloodEvening","GameEnd"})
                {
                    if(next=="FloodEvening") AfetUyanisi.Core.GameSceneRouter.LoadRoom(next);
                    else AfetUyanisi.Core.GameSceneRouter.LoadGameEnd();
                    double limit=EditorApplication.timeSinceStartup+30;
                    while(SceneManager.GetActiveScene().name!=next && EditorApplication.timeSinceStartup<limit)yield return null;
                    if(SceneManager.GetActiveScene().name!=next)throw new InvalidOperationException("Could not open "+next);
                    double settle=EditorApplication.timeSinceStartup+1.8;
                    while(EditorApplication.timeSinceStartup<settle)yield return null;
                    if(!string.IsNullOrEmpty(directory))ScreenCapture.CaptureScreenshot(Path.Combine(directory,next+".png"));
                    yield return null;
                }
            }
        }

        internal static void CheckClosed()
        {
            if(UnityEngine.Object.FindFirstObjectByType<AfetUyanisi.UI.PauseMenu>() ||
                UnityEngine.Object.FindFirstObjectByType<AfetUyanisi.UI.GameSettingsRuntime>() ||
                UnityEngine.Object.FindFirstObjectByType<AfetUyanisi.Core.GameAudioRuntime>())
                throw new InvalidOperationException("Eşik managers remained in the education app.");
        }
    }
}
