using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        static string ReviewFolder => Environment.GetEnvironmentVariable("YAN_YANA_REVIEW") ?? ".codex_tmp/yanyana-sahne-inceleme/son";

        public static void BeginSceneReview()
        {
            BackupSafetyPreferences();
            foreach (var key in QuakePreferenceKeys()) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }

        public static void LoadPreparationCheckpoint() =>
            RestoreSafetyPreferences(File.ReadAllText(YanYanaHomeSafetyReview.Evidence + "/intro-checkpoint.json"));

        public static IEnumerable<object> ReviewStations()
        {
            Directory.CreateDirectory(ReviewFolder);
            sevenFrames = strictFrames = homeFrames = ReviewFolder;
            physicalCheckReport = Path.Combine(ReviewFolder,"activities.txt");
            File.WriteAllText(physicalCheckReport,"");
            sevenRoomProblems.Clear();
            sevenStart = EditorApplication.timeSinceStartup;
            ReviewSize(540,960);
            foreach (var f in FramesFor(1.2f)) yield return f;
            if (Find("Yan Yana · başlangıç").activeInHierarchy) EvacButton("Continue");
            foreach (var f in WaitPhysical(() => ReadyIn("") && State("IntroDone") == 1,"Enter the preparation checkpoint")) yield return f;
            foreach(var f in FramesFor(.8f)) yield return f;
            foreach(var f in ReviewFrame("open-room")) yield return f;
            if(Environment.GetCommandLineArgs().Contains("-homeExitReview"))
            {
                FinishPreparation();
                foreach(var f in WaitPhysical(()=>State("Phase")==1 && ReadyIn(""),"Go straight from preparation to the quake"))yield return f;
                SevenCheck(!Find("Efe’nin küçük köprü oyunu").activeInHierarchy,"The retired toy board stays hidden");
                foreach(var f in ReviewFrame("quake-from-preparation"))yield return f;
                var ada=Find("Ada");
                QuakePress(ada,QuakeScreen(ada.transform.position+Vector3.up*.8f));
                QuakeRelease();
                LoadPreparationCheckpoint();
                PlayerPrefs.SetString(YanYanaAdventureBuilder.SavePrefix+"workspace","bridge");
                PlayerPrefs.SetInt(YanYanaAdventureBuilder.SavePrefix+"autoContinue",1);PlayerPrefs.Save();
                var previous=Flow;
                UnityEngine.SceneManagement.SceneManager.LoadScene(YanYanaAdventureBuilder.ScenePath);yield return null;
                foreach(var f in WaitPhysical(()=>Flow!=previous && State("Phase")==1 && ReadyIn(""),"Resume a retired bridge save at the quake"))yield return f;
                foreach(var f in ReviewFrame("quake-from-save"))yield return f;
                var previousCapture=quakeCaptureFolder;
                quakeCaptureFolder=ReviewFolder;
                try { foreach(var f in InteractiveCoverSequence())yield return f; }
                finally { quakeCaptureFolder=previousCapture; }
                yield break;
            }
            foreach(var f in FramesFor(.3f)) yield return f;
            if(Environment.GetCommandLineArgs().Contains("-flashlightBench"))
            {
                foreach(var f in PlayFamilyFlashlight())yield return f;
                SevenCheck(sevenRoomProblems.Count==0,string.Join("\n",sevenRoomProblems.Prepend("All flashlight touch targets are reachable.")));
                yield break;
            }
            if(Environment.GetCommandLineArgs().Contains("-radioBench"))
            {
                foreach(var f in PlayFamilyRadio()) yield return f;
                SevenCheck(sevenRoomProblems.Count==0,string.Join("\n",sevenRoomProblems.Prepend("All radio touch targets are reachable.")));
                yield break;
            }
            if(Environment.GetCommandLineArgs().Contains("-familyTables"))
            {
                foreach(var f in FamilyTableSequence())yield return f;
                foreach(var f in LegacyPackageReplay())yield return f;
                SevenCheck(sevenRoomProblems.Count==0,string.Join("\n",sevenRoomProblems.Prepend("All four family tables are reachable.")));
                yield break;
            }
            if (Environment.GetCommandLineArgs().Contains("-stationPhotos"))
            {
                foreach (var station in new[]{("Pilli fener","flashlight"),("Ayarlanabilir radyo","radio"),("Odada bulunacak · Water","supplyWater"),
                    ("Odada bulunacak · Food","supplyFood"),("Odada bulunacak · Blanket","blanket"),("Ailecek denenen resimli mahalle planı","map"),("Aile çantası","bag")})
                {
                    Click(Find(station.Item1));
                    foreach (var f in WaitPhysical(() => ReadyIn(station.Item2),"Visit "+station.Item2)) yield return f;
                    foreach (var f in FramesFor(.9f)) yield return f;
                    if(Environment.GetCommandLineArgs().Contains("-eyeLevel")) CheckPerspective(34);
                    if(Find("Sahnede karakter ve görev").activeInHierarchy || !Find("KKTC_Tezgâh amacı").activeInHierarchy)
                        throw new InvalidOperationException("Overlapping station card at "+station.Item2);
                    SevenFrame("open-"+station.Item2);
                    foreach (var f in FramesFor(.35f)) yield return f;
                    Back();
                    foreach (var f in WaitPhysical(() => ReadyIn(""),"Leave "+station.Item2)) yield return f;
                    if(!Find("Sahnede karakter ve görev").activeInHierarchy || Find("KKTC_Tezgâh amacı").activeInHierarchy)
                        throw new InvalidOperationException("The room card did not return after "+station.Item2);
                }
                if (!Environment.GetCommandLineArgs().Contains("-stationAcceptance")) yield break;
            }
            foreach (var f in PlayPreparationStations(false)) yield return f;
            foreach (var f in StrictRemaining(false)) yield return f;
            foreach (var f in LegacyPackageReplay()) yield return f;
        }

        static void ReviewSize(int width, int height) => typeof(MobilePortraitGameView)
            .GetMethod("ConfigureAndSelect",BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null,new object[]{width,height,"Yan Yana "+width+"x"+height,false});

        public static void FinishSceneReview()
        {
            var snapshot = SessionState.GetString(SafetyBackupKey, "");
            if (snapshot.Length == 0) return;
            RestoreSafetyPreferences(snapshot);
            // The game commits on quit. The EnteredEditMode hook restores the snapshot again after that commit.
            if(!EditorApplication.isPlayingOrWillChangePlaymode)SessionState.EraseString(SafetyBackupKey);
        }

        public static IEnumerable<object> ReviewScenePresentation()
        {
            Directory.CreateDirectory(ReviewFolder);
            physicalCheckReport = Path.Combine(ReviewFolder, "route.txt");
            homeFrames = ReviewFolder;
            File.WriteAllText(physicalCheckReport, "");
            ReviewSize(540,960);
            foreach (var f in FramesFor(1.2f)) yield return f;
            var cameras = UnityEngine.Object.FindObjectsByType<CinemachineCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            File.WriteAllLines(Path.Combine(ReviewFolder, "cameras.txt"), cameras.OrderBy(c => c.name)
                .Select(c => $"{c.name} | {c.transform.position:F2} | {c.transform.eulerAngles:F1} | {c.Lens.ModeOverride} {c.Lens.OrthographicSize} / {c.Lens.FieldOfView} | {c.Follow}"));
            if (Find("Yan Yana · başlangıç").activeInHierarchy)
            {
                foreach (var f in ReviewFrame("01-menu")) yield return f;
                if (Find("New").activeInHierarchy || Find("Continue").GetComponentInChildren<TMPro.TMP_Text>().text != "Başla")
                    throw new InvalidOperationException("Fresh game does not present a single start action.");
                EvacButton("Continue");
            }
            foreach (var f in WaitPhysical(() => !Find("Yan Yana · başlangıç").activeInHierarchy && ReadyIn(""), "Start fresh game")) yield return f;
            foreach (var f in ReviewFrame("02-oda")) yield return f;
            foreach (var f in EnterFamilyPreparation()) yield return f;
            if (Environment.GetCommandLineArgs().Contains("-familyPlanReview"))
                foreach (var frame in PlayFamilyGuides()) yield return frame;
            if (!Find("Kapalı kapı").GetComponent<Collider>().enabled)
                throw new InvalidOperationException("The physical apartment exit lost its collider.");
            var cameraData = Camera.main.GetUniversalAdditionalCameraData();
            if (new SerializedObject(cameraData).FindProperty("m_RendererIndex").intValue != YanYanaRoomInk.Slot())
                throw new InvalidOperationException("Adventure camera lost its contour renderer.");
            foreach (var f in ReviewFrame("06-hazirlik")) yield return f;
            foreach (var f in HomeWalkNear("Aile çantası")) yield return f;
            HomeClick("Aile çantası");
            foreach (var f in WaitPhysical(() => ReadyIn("bag"), "Open family bag")) yield return f;
            foreach (var f in ReviewFrame("07-canta")) yield return f;
            foreach (var f in HomeLeave()) yield return f;
            ReviewSize(540,1200);
            foreach (var f in ReviewFrame("08-uzun-ekran")) yield return f;
            if (Screen.width != 540 || Screen.height != 1200) throw new InvalidOperationException("Tall device viewport was not selected.");
            HomeWalkingView();
        }

        static void CheckPerspective(float maximumPitch)
        {
            var cam=Camera.main;
            float pitch=Mathf.Asin(Mathf.Clamp(-cam.transform.forward.y,-1f,1f))*Mathf.Rad2Deg;
            if(cam.orthographic || pitch>maximumPitch) throw new InvalidOperationException("Unexpected overhead camera: "+pitch);
            File.AppendAllText(physicalCheckReport,"PASS Perspective camera at "+pitch.ToString("F1")+" degrees\n");
        }

        public static IEnumerable<object> ReviewRemainingChapters()
        {
            ReviewSize(540,960);
            foreach (var f in FramesFor(.9f)) yield return f;
            if (Find("Yan Yana · başlangıç").activeInHierarchy)
            {
                var primary = Find("Continue").GetComponent<UnityEngine.UI.Button>();
                if (!Find("New").activeInHierarchy || primary.GetComponentInChildren<TMPro.TMP_Text>().text != "Devam et")
                    throw new InvalidOperationException("Checkpoint did not expose resume and new game.");
                EvacButton("Continue");
            }
            foreach (var f in WaitPhysical(() => State("IntroDone") == 1 && ReadyIn(""),"Resume family preparation")) yield return f;
            if (Find("Sallanan tavan lambası").GetComponentsInChildren<MeshRenderer>(true).Any(r => r.shadowCastingMode == ShadowCastingMode.ShadowsOnly))
                throw new InvalidOperationException("The earthquake lamp did not return after the opening.");
            if (Find("Kapalı kapı").GetComponent<MeshRenderer>().shadowCastingMode == ShadowCastingMode.ShadowsOnly)
                throw new InvalidOperationException("The exit did not return after the opening.");
            foreach (var f in FramesFor(.8f)) yield return f;
            var args = Environment.GetCommandLineArgs();
            if (args.Contains("-preparedReview"))
            {
                homeFrames = sevenFrames = strictFrames = ReviewFolder;
                sevenRoomProblems.Clear();
                sevenStart = EditorApplication.timeSinceStartup;
                foreach (var f in PlayPreparationStations(false)) yield return f;
                foreach (var f in StrictRemaining(false)) yield return f;
                SevenCheck(sevenRoomProblems.Count == 0,string.Join("\n",sevenRoomProblems));
            }
            foreach (var f in PlayToReunion(args.Contains("-neighborReview"), args.Contains("-teamFireReview"))) yield return f;
            if (args.Contains("-preparedReview"))
                HomeCheck(State("BagCarried")==1 && State("BroadcastSource")==1 && State("EfeContributed")==1,
                    "The fitted bag, tested radio and meeting plan all carry through the reunion");
        }

        static IEnumerable<object> PlayToReunion(bool helpYusuf, bool teamSupport)
        {
            EvacButton("PreparationDone");
            foreach (var f in WaitPhysical(() => State("CoverStage")==1 && ReadyIn(""),"Start indoor quake")) yield return f;
            foreach (var f in ReviewFrame("09-deprem")) yield return f;
            quakeCaptureFolder = ReviewFolder;
            try { foreach (var f in InteractiveCoverSequence()) yield return f; }
            finally { quakeCaptureFolder = null; }

            bool CanTouch(string workspace) => ReadyIn(workspace) &&
                !Find("Kamera geçişinde dokunmayı beklet").GetComponent<UnityEngine.UI.Image>().raycastTarget;
            foreach (var f in WaitPhysical(() => CanTouch(""), "Return control to Ada after sheltering")) yield return f;
            foreach (var f in ReviewFrame("09b-efe")) yield return f;
            HomeClick("Efe");
            foreach (var f in WaitPhysical(() => CanTouch("sibling"), "Listen to Efe after the quake")) yield return f;
            foreach (var f in HomeDrag(Find("Efe’ye uzanan el"), (Vector3)Unity.VisualScripting.Variables.Object(Flow).Get("SiblingTarget"))) yield return f;
            foreach (var f in WaitPhysical(() => State("SiblingChecked")==1 && CanTouch(""), "Efe is ready to leave")) yield return f;
            var door = Find("Kapalı kapı");
            var lamp = Find("Erişilebilir acil aydınlatma");
            foreach (var f in WaitPhysical(() => Camera.main.GetComponent<CinemachineBrain>().ActiveVirtualCamera?.Name == "Daire çıkışı · ışık ve kapı" && CanTouch(""), "Frame the exit from inside the apartment")) yield return f;
            foreach (var f in ReviewFrame("09c-cikis")) yield return f;
            if (State("LightFound")==0) HomeClick(lamp.name);
            HomeClick(door.name);
            foreach (var f in WaitPhysical(() => State("Phase")==3 && State("ExitOpened")==1 && ReadyIn(""), "Open the apartment door")) yield return f;
            foreach (var f in WaitPhysical(() => State("Phase")==31 && !EvacBool("Busy"),"Meet on the landing")) yield return f;
            foreach (var f in ReviewFrame("10-merdiven")) yield return f;
            EvacPress(Find(teamSupport ? "Efe" : "Ada"));
            EvacMove(evacPointer.pressPosition + Vector2.down*Screen.height*.12f);
            foreach (var f in WaitPhysical(() => State("AftershockDone")==1 && ReadyIn(""),"Stay protected through the aftershock")) yield return f;
            EvacRelease();
            EvacFloor(Find("Street_StairsEnd").transform.position);
            foreach (var f in WaitPhysical(() => Find("Ada").transform.position.z < -7.1f && ReadyIn(""),"Descend the stairs")) yield return f;
            foreach (var f in FramesFor(1.1f)) yield return f;
            EvacClick(Find("Yusuf"));
            foreach (var f in WaitPhysical(() => State("NeighborAsked")==1,"Ask Yusuf")) yield return f;
            if (helpYusuf)
            {
                EvacButton("NeighborWalk");
                foreach (var f in WaitPhysical(() => State("YusufPlanStage")==1 && CanTouch("") && Camera.main.GetComponent<CinemachineBrain>().ActiveVirtualCamera?.Name=="EVAC · Yusuf geçiş planı", "Choose where to park the box")) yield return f;
                EvacClick(Find("Kutuyu geçişin dışına koy"));
                foreach (var f in WaitPhysical(() => EvacBool("EvacBoxReady") && CanTouch(""), "Approach the box")) yield return f;
                foreach (var f in EvacDrag(Find("Yusuf’un önündeki hafif boş kutu"),new Vector3(-.4f,-.465f,-9.1f),1.8f)) yield return f;
                foreach (var f in WaitPhysical(() => State("YusufPlanStage")==3 && CanTouch(""), "Open the passage for Yusuf")) yield return f;
                EvacClick(Find("Yusuf"));
                foreach (var f in WaitPhysical(() => State("NeighborTogether")==1 && ReadyIn(""), "Yusuf crosses the passage")) yield return f;
            }
            else EvacButton("NeighborTeam");
            foreach (var f in WaitPhysical(() => Find("EVAC · avlu çıkışı").activeInHierarchy,"Courtyard exit")) yield return f;
            foreach (var f in FramesFor(.35f)) yield return f;
            EvacClick(Find("EVAC · avlu çıkışı"));
            foreach (var f in WaitPhysical(() => State("Phase")==4 && ReadyIn(""),"Reach the street")) yield return f;
            foreach (var f in FramesFor(.8f)) yield return f;
            EvacClick(Find("Cephedeki tehlikeyi güvenli taraftan gör"));
            foreach (var f in WaitPhysical(() => State("EvacFacadeNoticed")==1 && ReadyIn(""),"See the wall")) yield return f;
            EvacClick(Find("Park sakini · Eren · sokak güvenlik görevlisi"));
            foreach (var f in WaitPhysical(() => State("FacadeReported")==1 && ReadyIn(""),"Staff open the passage",45)) yield return f;
            EvacClick(Find("Duvarın açığındaki güvenli adım"));
            foreach (var f in WaitPhysical(() => State("EvacSafeRoute")==1 && ReadyIn(""),"Take the safe route")) yield return f;
            foreach (var f in ApproachStreetResident("Idil","Street_Idil",.8f)) yield return f;
            foreach (var f in WaitPhysical(() => CanTouch("hose"),"İdil takes over")) yield return f;
            var coupling = Find("İdil’in hortum bağlantısı").transform.position;
            foreach (var f in StreetDrag(Find("Hortumun kavrama ucu"),coupling+new Vector3(0,.02f,.026f))) yield return f;
            var valve = Find("Su vanası");
            foreach (var f in StreetDrag(valve,valve.transform.position+Vector3.forward*.25f)) yield return f;
            foreach (var f in WaitPhysical(() => ReadyIn("fire1"),"First fire station")) yield return f;
            foreach (var f in ReviewFrame("11-itfaiye")) yield return f;
            if (teamSupport) EvacButton("FireHelp");
            else foreach(var frame in ReviewFireStages()) yield return frame;
            foreach (var f in WaitPhysical(() => State("Phase")==6 && CanTouch("") && Camera.main.GetComponent<CinemachineBrain>().ActiveVirtualCamera?.Name=="Bora ve yardım noktası","Find Bora after the fire team")) yield return f;
            foreach (var f in ReviewFrame("11b-bora")) yield return f;
            StreetClick(Find("Bora"));
            foreach (var f in WaitPhysical(() => CanTouch("aid"),"Bora at the aid station")) yield return f;
            foreach (var f in ReviewFrame("12-yardim")) yield return f;
            ReviewParkChild();
            foreach (var f in HelpAtStreetTables()) yield return f;
            foreach (var f in WaitPhysical(() => CanTouch("relief"),"Help reaches the family")) yield return f;
            foreach (var f in StreetDrag(Find("Efe’ye verilecek su"),Find("Dinlenme su hedefi").transform.position)) yield return f;
            foreach (var f in StreetDrag(Find("Efe’ye verilecek yiyecek"),Find("Efe’nin yiyecek tabağı").transform.position)) yield return f;
            foreach (var f in WaitPhysical(() => CanTouch("broadcast") && State("ReliefGiven")==1,"Open the official receiver after supplying Efe")) yield return f;
            foreach (var f in TuneStreetRadio()) yield return f;
            foreach (var f in WaitPhysical(() => CanTouch("family") && State("BroadcastHeard")==1,"Listen to the family announcement")) yield return f;
            foreach (var f in ReviewFrame("12b-aile-kaydi")) yield return f;
            HomeClick("Aile bilgisine başvur");
            bool efeKnowsPlace = State("SiblingSupported")==1 && State("FamilyPlan")==1;
            foreach (var f in WaitPhysical(() => State("EvidenceOpen")==1 && CanTouch("family"),"Open the evidence cards")) yield return f;
            if (efeKnowsPlace)
                foreach (var f in WaitPhysical(() => State("EfeContributed")==1 && CanTouch("family"),"Efe places the meeting point he learned at home")) yield return f;
            var table = Find("Görevlinin aile doğrulama masası").transform.position;
            foreach (var f in HomeDrag(Find("Bilgi parçası 0 0"),table+new Vector3(-.27f,.06f,.03f))) yield return f;
            if (!efeKnowsPlace)
                foreach (var f in HomeDrag(Find("Bilgi parçası 1 0"),table+new Vector3(.27f,.06f,.03f))) yield return f;
            int ending = teamSupport ? 1 : State("FamilyPlan")==1 ? 2 : State("NeighborTogether")==1 ? 3 : 4;
            foreach (var f in WaitPhysical(() => State("Ending")==ending && State("InfoVerified")==1 && ReadyIn(""),"Reach the reunion from the verified evidence")) yield return f;
            foreach (var f in PlayReunionGesture(Find("Final yol işareti "+ending),0)) yield return f;
            foreach (var f in WaitPhysical(() => State("FinalStep")==1 && ReadyIn(""),"Walk to the family")) yield return f;
            foreach (var f in PlayReunionGesture(Find("Aileye kavuşma hedefi "+ending),1)) yield return f;
            foreach (var f in WaitPhysical(() => State("FinalStep")==2 && ReadyIn(""),"Family together")) yield return f;
            foreach (var f in ReviewFrame("13-bulusma")) yield return f;
            foreach (var f in PlayReunionGesture(Find("Ada"),2)) yield return f;
            foreach (var f in WaitPhysical(() => State("Phase")==8 && State("Reunited")==1,"Reunion complete")) yield return f;
            foreach (var f in ReviewFrame("14-sonuc")) yield return f;
            File.AppendAllText(physicalCheckReport, $"COMPLETE Ending={ending} Reunited={State("Reunited")} BroadcastHeard={State("BroadcastHeard")} InfoVerified={State("InfoVerified")}\n");
        }

        static IEnumerable<object> ReviewFireStages()
        {
            for(int stage=1;stage<=3;stage++)
            {
                int fireCount=Find("Gerçek müdahale alanı "+stage).GetComponent<Deprem.Minigames.FirefighterExtinguishManager>().FireCount;
                sprayStage=stage; sprayTarget=0; spraySurface=Find("Hortumu yönlendir "+stage);
                foreach(var frame in WaitPhysical(()=>ReadyIn("fire"+stage) && spraySurface.activeInHierarchy,"Aim at station "+stage)) yield return frame;
                AimSprayPointer(true);
                var input=Unity.VisualScripting.Variables.Object(spraySurface);
                if(!(bool)input.Get("Holding")) throw new InvalidOperationException("Hose did not capture the first press at station "+stage);
                try
                {
                    double deadline=EditorApplication.timeSinceStartup+85;
                    while(State("Phase")==5 && State("FireStage")==stage && EditorApplication.timeSinceStartup<deadline)
                    {
                        if(sprayTarget+1<fireCount && !Find("Alev odağı "+stage+" "+sprayTarget).GetComponent<Collider>().enabled) sprayTarget++;
                        AimSprayPointer(false); yield return null;
                    }
                }
                finally { ExecuteEvents.Execute(spraySurface,sprayPointer,ExecuteEvents.pointerUpHandler); }
                if(State("FireStage")<=stage) throw new InvalidOperationException("Water did not extinguish station "+stage+" target "+sprayTarget+" aimed at "+input.Get("Target"));
                File.AppendAllText(physicalCheckReport,"PASS Extinguished "+fireCount+" targets at station "+stage+" by holding and aiming the hose\n");
            }
        }

        static void ReviewParkChild()
        {
            var role = Find("Ege · parkta ailesiyle");
            var visual = role.GetComponentInChildren<LODGroup>(true);
            var animator = visual.GetComponent<Animator>();
            if (!role.activeInHierarchy || !animator.runtimeAnimatorController || visual.lodCount != 2 || role.GetComponentInChildren<Collider>(true))
                throw new InvalidOperationException("Park family model, idle animation or walking clearance changed.");
            var skin = (SkinnedMeshRenderer)visual.GetLODs()[0].renderers[0];
            var points = YanYanaEditableCharacterExport.EvaluateSurface(skin);
            var bounds = new Bounds(points[0],Vector3.zero); foreach (var point in points) bounds.Encapsulate(point);
            if (Mathf.Abs(bounds.min.y-role.transform.position.y)>.08f || Mathf.Abs(bounds.size.y-1.24f)>.09f)
                throw new InvalidOperationException("Park child is off the ground or out of scale: "+bounds);
            var shot = new GameObject("Park cast review").AddComponent<Camera>();
            try
            {
                shot.CopyFrom(Camera.main); shot.enabled=false; shot.rect = new Rect(0,0,1,1); shot.orthographic=false; shot.fieldOfView=39;
                var data = shot.GetUniversalAdditionalCameraData();
                data.renderPostProcessing=true; data.requiresColorTexture=true; data.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
                data.SetRenderer(YanYanaScenePolish.InkSlot());
                shot.transform.position = bounds.center+role.transform.forward*2.85f+Vector3.up*.49f;
                shot.transform.LookAt(bounds.center+Vector3.up*.10f);
                YanYanaResidentWorkshopQA.Capture(shot,540,720,Path.Combine(ReviewFolder,"ege-park.png"));
            }
            finally { UnityEngine.Object.Destroy(shot.gameObject); }
        }

        static IEnumerable<object> ReviewFrame(string name, GameObject touch = null)
        {
            foreach (var f in FramesFor(.55f)) yield return f;
            var cam = Camera.main;
            var brain = cam.GetComponent<CinemachineBrain>();
            var renderer = cam.GetUniversalAdditionalCameraData().scriptableRenderer;
            File.AppendAllText(physicalCheckReport, $"\n{name} | {brain.ActiveVirtualCamera?.Name} | {cam.pixelWidth}x{cam.pixelHeight} | {cam.transform.position:F2} | {renderer?.GetType().Name}\n");
            bool checkEyeLevel=Environment.GetCommandLineArgs().Contains("-eyeLevel");
            bool walking=name is "open-room" or "02-oda" or "04-tasi" or "04-tasi-masa-arkasi" or "06-hazirlik" or "08-uzun-ekran";
            if(checkEyeLevel && name!="01-menu" && name!="14-sonuc")
                CheckPerspective(walking ? 24 : 34);
            string obscured=null;
            if (touch)
            {
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = cam.WorldToScreenPoint(touch.transform.position) }, hits);
                if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject) != touch)
                    throw new InvalidOperationException($"{name}: touch on {touch.name} intercepted by {hits.FirstOrDefault().gameObject}");
            }
            var intersect = typeof(HandleUtility).GetMethod("IntersectRayMesh", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null, new[] {typeof(Ray), typeof(Mesh), typeof(Matrix4x4), typeof(RaycastHit).MakeByRefType()}, null);
            var props = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);
            foreach (string actor in new[]{"Ada", "Efe"})
            {
                var rig = Find(actor).GetComponentInChildren<Animator>();
                if (!rig) continue;
                var head = rig.GetBoneTransform(HumanBodyBones.Head);
                var chest = rig.GetBoneTransform(HumanBodyBones.Chest);
                foreach (var bone in new[]{head, chest})
                {
                    if (!bone) continue;
                    var vp = cam.WorldToViewportPoint(bone.position);
                    if (vp.z <= 0 || vp.x < 0 || vp.x > 1 || vp.y < 0 || vp.y > 1) continue;
                    var ray = cam.ViewportPointToRay(vp);
                    var target = Vector3.Distance(ray.origin, bone.position);
                    var blockers = new List<string>();
                    foreach (var prop in props)
                    {
                        if (!prop.sharedMesh || prop.transform.IsChildOf(rig.transform.root) || !prop.TryGetComponent<MeshRenderer>(out var mr) ||
                            !mr.enabled || mr.shadowCastingMode == ShadowCastingMode.ShadowsOnly || (cam.cullingMask & (1 << prop.gameObject.layer)) == 0 ||
                            !mr.bounds.IntersectRay(ray, out float distance) || distance >= target) continue;
                        // IntersectRayMesh reports back faces as well. A portal wall drawn only from the room
                        // cannot obscure the player when the shoulder camera is looking through its outside.
                        if (prop.sharedMesh.name == "Quad" && mr.sharedMaterial && mr.sharedMaterial.HasProperty("_Cull") &&
                            mr.sharedMaterial.GetFloat("_Cull") == (float)CullMode.Back &&
                            Vector3.Dot(prop.transform.forward, ray.direction) < 0) continue;
                        var args = new object[] { ray, prop.sharedMesh, prop.transform.localToWorldMatrix, default(RaycastHit) };
                        if (intersect != null && (bool)intersect.Invoke(null,args) && ((RaycastHit)args[3]).distance < target - .08f)
                            blockers.Add(AnimationUtility.CalculateTransformPath(prop.transform, null));
                    }
                    File.AppendAllText(physicalCheckReport, $"{actor} {bone.name} {vp:F3} | {string.Join(", ",blockers)}\n");
                    if(checkEyeLevel && walking && actor=="Ada" && bone==head && blockers.Count!=0)
                        obscured="Ada is behind "+string.Join(", ",blockers)+" in "+name;
                }
            }
            ScreenCapture.CaptureScreenshot(Path.Combine(ReviewFolder,name+".png"));
            foreach (var f in FramesFor(.4f)) yield return f;
            if(obscured!=null) throw new InvalidOperationException(obscured);
        }
    }
}
