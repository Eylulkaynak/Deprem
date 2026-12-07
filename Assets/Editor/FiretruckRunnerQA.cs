using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Deprem.Story;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>Editor-only acceptance checks and image capture; preserves the player's garage save.</summary>
[InitializeOnLoad]
public static class FiretruckRunnerQA
{
    private static string Out => Environment.GetEnvironmentVariable("DEPREM_RUNNER_QA_OUTPUT") ?? "ClientExports/InfiniteRunner";
    private const string Key = "Deprem.FiretruckRunner.Garage.v2";
    private const string Pending = "RunnerQA.Active";
    private static readonly BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;
    private static double readyAt;
    private static bool tested;
    static FiretruckRunnerQA()
    {
        EditorApplication.playModeStateChanged += OnPlayState;
        EditorApplication.update += Tick;
    }
    [MenuItem("Tools/Deprem Story/Runner QA/Run acceptance")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play mode before QA.");
        Directory.CreateDirectory(Out);
        SessionState.SetBool(Pending,true);
        SessionState.SetBool("RunnerQA.HadSave",PlayerPrefs.HasKey(Key));
        SessionState.SetString("RunnerQA.Save",PlayerPrefs.GetString(Key,""));
        File.WriteAllText(Out+"/garage-before-qa.json",PlayerPrefs.GetString(Key,"{}"));
        PlayerPrefs.SetString(Key,"{\"wallet\":500,\"shield\":0,\"magnet\":0,\"turbo\":0,\"bestScore\":0,\"bestDistance\":0}");
        PlayerPrefs.Save();
        EditorSceneManager.OpenScene(StoryFiretruckRunnerSceneBuilder.ScenePath);
        tested=false;
        EditorApplication.isPlaying=true;
    }
    private static void OnPlayState(PlayModeStateChange state)
    {
        if(!SessionState.GetBool(Pending,false))return;
        if(state==PlayModeStateChange.EnteredPlayMode){readyAt=EditorApplication.timeSinceStartup+3;tested=false;}
        if(state==PlayModeStateChange.EnteredEditMode)
        {
            if(SessionState.GetBool("RunnerQA.HadSave",false))PlayerPrefs.SetString(Key,SessionState.GetString("RunnerQA.Save",""));
            else PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();SessionState.SetBool(Pending,false);
            File.AppendAllText(Out+"/acceptance.txt","\nPlayer garage save restored after Play mode.\n");
            if (Application.isBatchMode)
                EditorApplication.Exit(File.ReadLines(Out+"/acceptance.txt").Any(line => line.StartsWith("FAIL:")) ? 1 : 0);
        }
    }
    private static void Tick()
    {
        if(!EditorApplication.isPlaying || !SessionState.GetBool(Pending,false) || tested || EditorApplication.timeSinceStartup<readyAt)return;
        tested=true;
        var report=new List<string>();
        try { Check(Object.FindFirstObjectByType<FiretruckRunnerManager>(),report); }
        catch(Exception e){report.Add("FAIL: "+e);Debug.LogException(e);}
        File.WriteAllLines(Out+"/acceptance.txt",report);
        EditorApplication.isPlaying=false;
    }
    private static void Need(bool condition,string label,List<string> report)
    {
        report.Add((condition?"PASS: ":"FAIL: ")+label);
        if(!condition)throw new InvalidOperationException(label);
    }
    private static void Set(FiretruckRunnerManager m,string name,object value)=>typeof(FiretruckRunnerManager).GetField(name,Flags).SetValue(m,value);
    private static T Get<T>(FiretruckRunnerManager m,string name)=>(T)typeof(FiretruckRunnerManager).GetField(name,Flags).GetValue(m);
    private static void Call(FiretruckRunnerManager m,string name,params object[] args)=>typeof(FiretruckRunnerManager).GetMethod(name,Flags).Invoke(m,args);
    private static void Check(FiretruckRunnerManager m,List<string> r)
    {
        Need(m!=null,"Scene contains existing runner manager",r);
        // Keep test runs out of the shared minigame profile.
        m.resultReporter=null;
        var garageGuide = m.garagePanel.transform.Find("SafeArea/GarageCard/ApoGuide");
        Need(garageGuide != null && garageGuide.gameObject.activeInHierarchy &&
            garageGuide.Find("GuideMessage").GetComponent<TMP_Text>().text.Contains("kaydır"), "Garage teaches the steering gesture",r);
        Need(new[] {m.redBeacon, m.blueBeacon}.All(light => light != null && light.GetComponent<Renderer>() == null
            && light.GetComponent<MeshFilter>() == null && light.GetComponent<Collider>() == null),"Both roof lamps are light sources without bead geometry",r);
        Need(m.missionText.transform.IsChildOf(m.pausePanel.transform) && m.scoreText.transform.IsChildOf(m.pausePanel.transform),
            "Score and mission details belong to the pause panel",r);
        Need(m.missionFill.sprite!=null,"Mission progress has an imported sprite",r);
        Need(m.guidePanel.transform.Find("GuideName").GetComponent<TMP_Text>().text == "Abdullah Hoca" &&
            m.guidePanel.transform.Find("PortraitWindow/AbdullahHoca").GetComponent<Image>().sprite != null,"Driving guide has a named, imported Android portrait",r);
        Need(m.guidePanel.GetComponentInChildren<UnityEngine.UI.Mask>(true)!=null,"3D guide portrait is clipped to its frame",r);
        Need(m.shieldVisual.GetComponentsInChildren<LineRenderer>(true).Length==3&&m.turboVisual.GetComponentsInChildren<LineRenderer>(true).Length==2,"Shield and turbo use authored transparent ribbons",r);
        Capture("garage",1920,1080);
        Capture("garage-portrait",1080,1920);
        Need(m.sections.Length==6 && m.sections.All(s=>s.root!=null),"Six authored track sections",r);
        Need(m.sections.Sum(s=>s.coins.Length)==90,"90 reusable coins",r);
        Need(m.guideAnimator!=null && m.guideAnimator.GetComponentInChildren<SkinnedMeshRenderer>()!=null,"Apo is a rigged 3D mesh",r);
        var skin=m.guideAnimator.GetComponentInChildren<SkinnedMeshRenderer>();
        Need(skin.sharedMesh.GetBlendShapeIndex("Blink")>=0,"Apo blink shape imported",r);
        Need(skin.sharedMaterial.GetTexture("_BaseMap")!=null,"Apo reference atlas is assigned",r);
        Need(skin.sharedMaterial.GetTexture("_BumpMap")!=null&&skin.sharedMaterial.IsKeywordEnabled("_NORMALMAP"),"Apo normal detail map is active",r);
        Need(skin.sharedMaterial.GetTexture("_MetallicGlossMap")!=null&&skin.sharedMaterial.IsKeywordEnabled("_METALLICSPECGLOSSMAP"),"Apo cloth, eye and metal response map is active",r);
        foreach(var clip in m.guideAnimator.runtimeAnimatorController.animationClips)
            Need(UnityEditor.AnimationUtility.GetCurveBindings(clip).All(b=>m.guideAnimator.transform.Find(b.path)!=null),clip.name+" binds to the current Apo rig",r);
        foreach(var button in m.GetComponentsInParent<Transform>().First().root.GetComponentsInChildren<Button>(true))
            Need(button.onClick.GetPersistentEventCount()>0,button.name+" has a persistent callback",r);
        Need(m.Wallet==500,"Isolated test garage loaded",r);
        m.upgradeButtons[0].onClick.Invoke();
        Need(m.Wallet==455,"Shield upgrade charges 45 once",r);
        m.UpgradeMagnet();m.UpgradeTurbo();
        Need(m.Wallet==365,"Three upgrade purchases saved",r);
        string saved=PlayerPrefs.GetString(Key);
        Need(saved.Contains("\"shield\":1")&&saved.Contains("\"magnet\":1")&&saved.Contains("\"turbo\":1"),"Upgrade levels persisted to storage",r);
        m.StartRun();
        Need(m.guidePanel.activeInHierarchy && m.guideText.text.Contains("kaydır"),"Guide visible during countdown",r);
        Call(m,"SetState",FiretruckRunnerManager.RunState.Driving);
        var blocked = m.sections[0].hazards[0];
        var hazardBefore = blocked.root.position;
        blocked.root.position = m.truck.position + new Vector3(0,0,12);
        Call(m,"UpdateGuide");
        Need(m.guideText.text == m.guideTips[0] && Mathf.Abs(m.guideArrow.rectTransform.localEulerAngles.z - 90) < 1,
            "Blocked center prompts the open left lane",r);
        blocked.root.position = hazardBefore;
        m.MoveRight();Call(m,"MoveTruck",1f);
        Need(Mathf.Abs(m.truck.position.x-3.1f)<.01f,"Right control reaches right lane",r);
        m.MoveLeft();m.MoveLeft();Call(m,"MoveTruck",1f);
        Need(Mathf.Abs(m.truck.position.x+3.1f)<.01f,"Left control reaches left lane",r);
        foreach (int direction in new[] { 1, -1 })
        {
            Set(m,"lane",-direction);
            Vector2 step = Vector2.right * direction * Mathf.Max(35f, Screen.width * .06f);
            Call(m,"BeginSwipe",Vector2.zero);
            Call(m,"TrackSwipe",step);
            Need(Get<int>(m,"lane")==0,"First swipe crosses one lane, direction " + direction,r);
            Call(m,"TrackSwipe",step*3); Call(m,"TrackSwipe",-step);
            Need(Get<int>(m,"lane")==0,"Holding or reversing the same swipe cannot cross again",r);
            Call(m,"BeginSwipe",Vector2.zero); Call(m,"TrackSwipe",step);
            Need(Get<int>(m,"lane")==direction,"A fresh contact can take the next lane",r);
        }
        Set(m,"lane",-1);
        float clock=Get<float>(m,"clock");
        m.Pause();float before=m.Distance;
        Call(m,"Update");
        Need(m.State==FiretruckRunnerManager.RunState.Paused&&m.Distance==before&&Get<float>(m,"clock")==clock,"Pause freezes distance and power clock",r);
        m.Resume();Need(m.State==FiretruckRunnerManager.RunState.Driving,"Resume returns to driving",r);
        m.ActivateTurbo();Need(m.TurboActive,"Turbo button grants turbo",r);
        float until=Get<float>(m,"turboUntil");m.ActivateTurbo();
        Need(Get<float>(m,"turboUntil")==until,"Manual turbo usable only once per run",r);
        Set(m,"turboUntil",0f);
        Call(m,"ApplyPower",FiretruckRunnerManager.PowerKind.Shield);
        Need(Mathf.Abs(Get<float>(m,"shieldUntil")-clock-10f)<.01f,"Shield level increases duration to 10s",r);
        var hazard=m.sections[0].hazards[0];Vector3 original=hazard.root.position;
        hazard.root.position=m.truck.position;hazard.passed=false;Set(m,"previousTruckX",m.truck.position.x);
        Call(m,"DetectHazards",.1f,.016f);
        Need(m.Health==3&&!m.ShieldActive,"Shield absorbs a real hazard overlap",r);
        hazard.root.gameObject.SetActive(true);hazard.passed=false;Set(m,"invulnerableUntil",0f);
        Call(m,"DetectHazards",.1f,.016f);
        Need(m.Health==2&&m.CollisionCount==1,"Unprotected overlap removes one life",r);
        hazard.passed=false;Call(m,"DetectHazards",.1f,.016f);
        Need(m.Health==2,"Grace period prevents stacked damage",r);
        hazard.root.position=original;
        var coin=m.sections[0].coins[0];coin.position=m.truck.position+Vector3.up;int count=m.CollectedCoinCount;
        Call(m,"DetectPickups",.1f,.016f);Call(m,"DetectPickups",.1f,.016f);
        Need(m.CollectedCoinCount==count+1,"Coin collected once",r);
        Call(m,"ApplyPower",FiretruckRunnerManager.PowerKind.Magnet);
        coin=m.sections[0].coins[1];coin.gameObject.SetActive(true);coin.position=m.truck.position+new Vector3(3,1,8);float d=Vector3.Distance(coin.position,m.truck.position);
        Call(m,"DetectPickups",.1f,.1f);
        Need(Vector3.Distance(coin.position,m.truck.position)<d,"Magnet attracts off-lane coins",r);
        int wallet=m.Wallet;
        Set(m,"distance",310f);Call(m,"UpdateChallenge");
        Need(m.Wallet>=wallet+15,"Distance challenge awards garage currency",r);
        int objects=m.transform.root.GetComponentsInChildren<Transform>(true).Length;
        for(int i=0;i<2500;i++)Call(m,"MoveTrack",8f);
        Need(m.RecycledSections>190,"20 km pool recycle simulation completed",r);
        Need(m.transform.root.GetComponentsInChildren<Transform>(true).Length==objects,"Object count stays constant after 20 km",r);
        var zs=m.sections.Select(s=>s.root.position.z).OrderBy(z=>z).ToArray();
        Need(zs.Zip(zs.Skip(1),(a,b)=>Mathf.Abs(b-a-96)<.02f).All(x=>x),"No gaps between recycled sections",r);
        Need(zs.Last()<600&&zs.First()>-125,"Floating coordinates remain bounded",r);
        Set(m,"clock",clock+1000);Need(!m.ShieldActive&&!m.MagnetActive&&!m.TurboActive,"Powers expire on the gameplay clock",r);
        Set(m,"health",1);Set(m,"invulnerableUntil",0f);Call(m,"RegisterHit");
        Need(m.State==FiretruckRunnerManager.RunState.Results,"Last life opens result panel",r);
        int banked=m.Wallet;Call(m,"BankRun");Call(m,"BankRun");
        Need(m.Wallet==banked,"Results cannot double-bank rewards",r);
        m.Restart();Need(m.Health==3&&m.Distance==0&&m.CollectedCoinCount==0,"Retry resets gameplay state",r);
        Need(m.missionFill.fillAmount==0,"Retry resets mission progress display",r);
        Need(m.sections.All(s=>s.coins.All(c=>c.gameObject.activeSelf)),"Retry restores every collectible",r);
        Call(m,"SetState",FiretruckRunnerManager.RunState.Driving);
        Set(m,"distance",220f);Set(m,"score",760);Set(m,"coinCount",24);
        Call(m,"MoveTrack",32f);Call(m,"UpdateChallenge");Call(m,"UpdateHud");
        Capture("gameplay",1920,1080);Capture("gameplay-portrait",1080,1920);
        Call(m,"ApplyPower",FiretruckRunnerManager.PowerKind.Shield);
        Call(m,"ApplyPower",FiretruckRunnerManager.PowerKind.Turbo);
        Call(m,"AnimateScene",.016f);
        Capture("power-effects",1920,1080);Capture("power-effects-portrait",1080,1920);
        Set(m,"clock",Get<float>(m,"clock")+3f);Call(m,"Update");
        Need(m.guidePanel.activeInHierarchy && m.guidePanel.transform.IsChildOf(m.drivingHud.transform),
            "Abdullah Hoca stays on the driving HUD after pickups",r);
        m.Pause();
        Need(m.pausePanel.transform.Find("SafeArea/PauseOverlayCard/ApoGuide/PortraitWindow/AbdullahHoca").GetComponent<Image>().sprite != null && !m.drivingHud.activeInHierarchy,
            "Pause shows Apo and clears the driving controls",r);
        Capture("pause",1920,1080);Capture("pause-portrait",1080,1920);
        r.Add("QA completed; screenshots exported in "+Out);
    }

    [MenuItem("Tools/Deprem Story/Runner QA/Capture current")]
    public static void CaptureCurrent(){Capture("current",1920,1080);Capture("current-portrait",1080,1920);}
    [MenuItem("Tools/Deprem Story/Runner QA/Inspect Apo")]
    public static void InspectApo()
    {
        var m=Object.FindFirstObjectByType<FiretruckRunnerManager>();
        var skin=m.guideAnimator.GetComponentInChildren<SkinnedMeshRenderer>();
        var camera=GameObject.Find("ApoPortraitCamera").GetComponent<Camera>();
        var report=new List<string>();
        report.Add("Skin: "+skin.name+" vertices="+skin.sharedMesh.vertexCount);
        for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)report.Add(skin.sharedMesh.GetBlendShapeName(i)+"="+skin.GetBlendShapeWeight(i));
        for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)skin.SetBlendShapeWeight(i,0);
        foreach(var material in skin.sharedMaterials)report.Add("Material="+material.name+" color="+material.color);
        var previous=RenderTexture.active;var target=RenderTexture.GetTemporary(768,768,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);var prior=camera.targetTexture;
        camera.targetTexture=target;camera.Render();RenderTexture.active=target;
        var tex=new Texture2D(768,768,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,768,768),0,0);tex.Apply();
        File.WriteAllBytes(Out+"/apo-unity.png",tex.EncodeToPNG());Object.DestroyImmediate(tex);
        camera.targetTexture=prior;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);
        File.WriteAllLines(Out+"/apo-import.txt",report);
    }

    [MenuItem("Tools/Deprem Story/Runner QA/Diagnose Apo Surface")]
    public static void DiagnoseApoSurface()
    {
        var m=Object.FindFirstObjectByType<FiretruckRunnerManager>();
        var mat=m.guideAnimator.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial;
        bool normal=mat.IsKeywordEnabled("_NORMALMAP");
        var albedo=mat.GetTexture("_BaseMap");
        try
        {
            mat.DisableKeyword("_NORMALMAP");InspectApo();
            File.Copy(Out+"/apo-unity.png",Out+"/apo-no-normal.png",true);
            mat.SetTexture("_BaseMap",null);InspectApo();
            File.Copy(Out+"/apo-unity.png",Out+"/apo-clay.png",true);
        }
        finally
        {
            mat.SetTexture("_BaseMap",albedo);if(normal)mat.EnableKeyword("_NORMALMAP");
            InspectApo();
        }
    }
    public static void Capture(string name,int width,int height)
    {
        Directory.CreateDirectory(Out);
        var camera=Camera.main;
        var canvases=Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(c=>c.isRootCanvas).ToArray();
        var modes=canvases.Select(c=>c.renderMode).ToArray();
        var cameras=canvases.Select(c=>c.worldCamera).ToArray();
        var distances=canvases.Select(c=>c.planeDistance).ToArray();
        var previous=RenderTexture.active;var prior=camera.targetTexture;
        var uiObjects=canvases.SelectMany(c=>c.GetComponentsInChildren<Transform>(true)).Distinct().ToArray();
        var originalLayers=uiObjects.Select(t=>t.gameObject.layer).ToArray();
        var originalMask=camera.cullingMask;
        Camera uiCamera=null;
        var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
        try
        {
            camera.targetTexture=target;
            // Match the live Overlay UI: render it after world grading, with no post-processing of text or panels.
            uiCamera=new GameObject("Runner QA overlay camera").AddComponent<Camera>();
            uiCamera.CopyFrom(camera);uiCamera.targetTexture=target;uiCamera.cullingMask=1<<5;
            uiCamera.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);
            var uiData=uiCamera.GetUniversalAdditionalCameraData();uiData.renderType=CameraRenderType.Overlay;uiData.renderPostProcessing=false;uiData.renderShadows=false;
            camera.GetUniversalAdditionalCameraData().cameraStack.Add(uiCamera);
            camera.cullingMask&=~(1<<5);
            foreach(var t in uiObjects)t.gameObject.layer=5;
            foreach(var canvas in canvases){canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=uiCamera;canvas.planeDistance=1;}
            foreach(var button in canvases.SelectMany(c=>c.GetComponentsInChildren<Button>(true)))
                button.targetGraphic.CrossFadeColor((button.IsInteractable()?button.colors.normalColor:button.colors.disabledColor)*button.colors.colorMultiplier,0,true,true);
            Canvas.ForceUpdateCanvases();
            foreach(var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))if(c!=camera&&c.targetTexture!=null)c.Render();
            UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,new UnityEngine.Rendering.RenderPipeline.StandardRequest { destination=target });RenderTexture.active=target;
            var tex=new Texture2D(width,height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,width,height),0,0);tex.Apply();
            File.WriteAllBytes(Out+"/"+name+".png",tex.EncodeToPNG());Object.DestroyImmediate(tex);
        }
        finally
        {
            RenderTexture.active=previous;
            if(uiCamera!=null){uiCamera.targetTexture=null;camera.GetUniversalAdditionalCameraData().cameraStack.Remove(uiCamera);Object.DestroyImmediate(uiCamera.gameObject);}
            camera.cullingMask=originalMask;
            for(int i=0;i<uiObjects.Length;i++)if(uiObjects[i]!=null)uiObjects[i].gameObject.layer=originalLayers[i];
            camera.targetTexture=prior;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);
            for(int i=0;i<canvases.Length;i++){canvases[i].renderMode=modes[i];canvases[i].worldCamera=cameras[i];canvases[i].planeDistance=distances[i];}
            Canvas.ForceUpdateCanvases();
        }
    }
}
