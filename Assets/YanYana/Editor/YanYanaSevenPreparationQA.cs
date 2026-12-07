// Editor-only end-to-end review. Drives existing input and navigation; never assigns game outcomes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        static string sevenFrames;
        static double sevenStart;
        static readonly List<string> sevenRoomProblems = new List<string>();
        [MenuItem("Tools/Yan Yana/QA/Record Seven Preparation Activities")]
        static void RecordSevenPreparation() => StartPhysicalCheck(SevenGuard(), "physical-seven-preparation");
        static IEnumerable<object> SevenGuard()
        {
            sevenFrames = ".codex_tmp/preparation_seven_resume_20261012/frames-" + DateTime.Now.ToString("HHmmss");
            Directory.CreateDirectory(sevenFrames);
            sevenRoomProblems.Clear();
            try { foreach(var frame in SevenSequence()) yield return frame; }
            finally { YanYanaDeliveryTools.StopRecording(); }
        }
        static void SevenBeginRecording()
        {
            YanYanaDeliveryTools.StartRecording(1080, 1920);
            sevenStart=EditorApplication.timeSinceStartup;
        }
        static void SevenCheck(bool condition, string description)
        {
            File.AppendAllText(physicalCheckReport, (condition ? "PASS " : "FAIL ") + description + "\n");
            if(!condition) throw new InvalidOperationException(description);
        }
        static void SevenFrame(string name)
        {
            File.AppendAllText(physicalCheckReport, $"{EditorApplication.timeSinceStartup-sevenStart:F2}s {name}\n");
            ScreenCapture.CaptureScreenshot(sevenFrames+"/"+name+".png");
        }
        static void SevenVisibleText(string panel, string expected)
        {
            SevenCheck(Find(panel).GetComponentsInChildren<TMPro.TMP_Text>(true).Any(t => t.enabled && t.gameObject.activeInHierarchy && t.text == expected), "Visible instruction: " + expected);
        }
        static IEnumerable<object> SevenOpen(string name, string workspace, string approach)
        {
            var target = Find(name);
            if (StreetTouch(target)==null)
                foreach (var f in HomeWalkTo(Find(approach).transform.position,()=>StreetTouch(target)!=null)) yield return f;
            foreach (var f in WaitPhysical(()=>StreetTouch(target)!=null,"Reach "+name+" from the room")) yield return f;
            SevenFrame("approach-"+approach);
            if(workspace=="radio")
            {
                var face=Find("Radyo kasası ve kadran").transform;
                var point=Camera.main.WorldToScreenPoint(face.TransformPoint(new Vector3(-.041f,.060f,-.017f)));
                var results=new List<UnityEngine.EventSystems.RaycastResult>(); var input=UnityEngine.EventSystems.EventSystem.current;
                input.RaycastAll(new UnityEngine.EventSystems.PointerEventData(input){position=point},results);
                SevenCheck(results.Count>0 && UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(results[0].gameObject)==Find(name),
                    "A tap on the visible radio case opens the station");
            }
            StreetClick(target);
            foreach(var f in WaitPhysical(()=>ReadyIn(workspace),"Open "+name)) yield return f;
            foreach(var f in FramesFor(.8f)) yield return f;
        }
        static IEnumerable<object> SevenDrag(GameObject target, Vector3 destination)
        {
            try { BackpackReviewHit(target); }
            catch(InvalidOperationException e) { sevenRoomProblems.Add(e.Message); SevenFrame("input-defect-" + sevenRoomProblems.Count); File.AppendAllText(physicalCheckReport,"INPUT DEFECT: "+e.Message+"; diagnostic continuation only.\n"); }
            foreach(var f in TimedDrag(target, destination, 1f)) yield return f;
            foreach(var f in FramesFor(.35f)) yield return f;
        }
        static void SevenRotate()
        {
            var button = Find("RotateItem").GetComponent<UnityEngine.UI.Button>();
            SevenCheck(button.isActiveAndEnabled && button.interactable, "The rotate button is visible and enabled");
            var rect = (RectTransform)button.transform; var canvas = button.GetComponentInParent<Canvas>().rootCanvas;
            var point = RectTransformUtility.WorldToScreenPoint(canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, rect.TransformPoint(rect.rect.center));
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            UnityEngine.EventSystems.EventSystem.current.RaycastAll(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = point }, hits);
            SevenCheck(hits.Count > 0 && UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(hits[0].gameObject) == button.gameObject, "The visible rotate button receives pointer input");
            button.onClick.Invoke();
        }

        static IEnumerable<object> CheckPackingPreview(GameObject item, Vector3 destination, bool fits)
        {
            var preview=Find("Sürüklenen eşyanın astardaki izi");
            var expected=preview.transform.Find(fits?"Kanvas · FreeCells":"Kanvas · BusyCells");
            bool seen=false;
            foreach(var frame in SevenDrag(item,destination))
            {
                var states=Variables.Object(Flow);
                if(!seen && expected.gameObject.activeInHierarchy && (int)states.Get("PackingHoverX")==0 && (int)states.Get("PackingHoverY")==0)
                {
                    seen=true;SevenFrame(fits?"packing-free":"packing-occupied");
                }
                yield return frame;
            }
            SevenCheck(seen && !preview.activeInHierarchy, "The "+(fits?"free":"occupied")+" footprint appears under the held item and clears on release");
        }
        static IEnumerable<object> SevenSequence()
        {
            var previous = Flow; New(); yield return null;
            foreach (var f in WaitPhysical(() => Flow != previous && ReadyIn(""), "New preparation")) yield return f;
            foreach (var f in EnterFamilyPreparation()) yield return f;
            foreach (var f in WaitPhysical(() => State("IntroDone") == 1 && ReadyIn(""), "Opening completed")) yield return f;
            SevenBeginRecording();
            foreach (var f in PlayPreparationStations(true)) yield return f;
        }

        static IEnumerable<object> PlayFamilyFlashlight()
        {
            int InkSlot()=>new SerializedObject(Camera.main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>())
                .FindProperty("m_RendererIndex").intValue;
            int roomInk=InkSlot();
            foreach (var f in SevenOpen("Pilli fener", "flashlight", "Approach_Flashlight")) yield return f; foreach (var f in WaitPhysical(() => ReadyIn("flashlight"), "Inspect unpowered flashlight")) yield return f;
            int benchInk=InkSlot();
            SevenCheck(benchInk!=roomInk,"The workbench has its own contour width.");
            Back(); foreach (var f in WaitPhysical(() => ReadyIn(""), "Leave unpowered flashlight")) yield return f;
            SevenCheck(InkSlot()==roomInk,"Leaving the flashlight restores the room ink.");
            SevenCheck(State("Found.Flashlight") == 0, "Leaving an untested flashlight does not collect it");
            foreach (var f in SevenOpen("Pilli fener", "flashlight", "Approach_Flashlight")) yield return f; foreach (var f in WaitPhysical(() => ReadyIn("flashlight"), "Return to flashlight")) yield return f;
            foreach (var f in FramesFor(.6f)) yield return f;
            foreach (string name in new[]{"Kaydırılabilir pil kapağı", "AA pil 1", "AA pil 2", "Gerçek açma anahtarı"}) BackpackReviewHit(Find(name));
            SevenVisibleText("Tek amaç","Kapağı sağa kaydır");
            SevenVisibleText("Hareket ipucu","Üstündeki oku izle");
            SevenFrame("flashlight-before"); foreach(var f in FramesFor(.7f)) yield return f;
            var c = Find("Anchor_FlashlightWork").transform.position + Vector3.up * .04f;
            var cover=Find("Kaydırılabilir pil kapağı");
            var closed=cover.transform.position;
            foreach(var f in ScreenDrag(cover,Vector2.left*Screen.width*.32f))yield return f;
            SevenCheck(cover.transform.position==closed && State("FCoverOpen")==0,"Dragging the closed hatch left keeps it on its rail stop.");
            foreach(var f in ScreenDrag(cover,Vector2.up*Screen.height*.15f))yield return f;
            SevenCheck(cover.transform.position==closed && State("FCoverOpen")==0,"A vertical gesture does not detach the hatch.");
            foreach (var f in SevenDrag(Find("Kaydırılabilir pil kapağı"), c + new Vector3(.21f, .068f, -.04f))) yield return f;
            SevenCheck(State("FCoverOpen")==1 && cover.transform.Find("Kanvas · SlideLeft").gameObject.activeInHierarchy
                && !cover.transform.Find("Kanvas · SlideRight").gameObject.activeInHierarchy,"The detached lid shows the return arrow.");
            SevenVisibleText("Tek amaç","Çıkıntılı ucu + ile eşleştir");
            SevenVisibleText("Hareket ipucu","Düz uç yaya dayanır");
            foreach(int height in new[]{960,1200})
            {
                ReviewSize(540,height);foreach(var f in FramesFor(.6f))yield return f;
                foreach(string name in new[]{"Kaydırılabilir pil kapağı","AA pil 1","AA pil 2","Gerçek açma anahtarı"})
                    BackpackReviewHit(Find(name));
                SevenFrame("flashlight-open-"+height);foreach(var f in FramesFor(.4f))yield return f;
            }
            ReviewSize(540,960);foreach(var f in FramesFor(.6f))yield return f;
            foreach (var f in SevenDrag(Find("AA pil 1"), c + new Vector3(-.031f, .035f, -.028f))) yield return f;
            var previous=Flow;ReloadPhysical();yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=previous && ReadyIn("flashlight"),"Restore flashlight with one cell fitted"))yield return f;
            foreach(var f in FramesFor(.8f))yield return f;
            SevenCheck(State("FSlotAOwner")==1 && State("FSlotBOwner")==0 && State("FCoverOpen")==1 && InkSlot()==benchInk
                && Find("Kaydırılabilir pil kapağı").transform.Find("Kanvas · SlideLeft").gameObject.activeInHierarchy,
                "Reload restores the battery, open hatch, arrow and station ink.");
            foreach (var f in SevenDrag(Find("AA pil 2"), c + new Vector3(.031f, .035f, -.028f))) yield return f;
            SevenVisibleText("Tek amaç","Kapağı sola kaydır");
            Click(Find("AA pil 1")); SevenRotate();
            foreach(var f in FramesFor(.25f))yield return f;
            SevenVisibleText("Tek amaç","Ters pili seç ve çevir");
            SevenCheck(Find("AA pil 1").transform.Find("Kanvas · TurnCell").gameObject.activeInHierarchy
                && !Find("AA pil 2").transform.Find("Kanvas · TurnCell").gameObject.activeInHierarchy,"The turn symbol sits on the reversed cell only.");
            SevenFrame("flashlight-reversed");foreach(var f in FramesFor(.3f))yield return f;
            foreach (var f in SevenDrag(Find("Kaydırılabilir pil kapağı"), c + new Vector3(0, .068f, -.018f))) yield return f;
            Click(Find("Gerçek açma anahtarı")); SevenCheck(State("FlashlightReady") == 0, "Reversed battery prevents flashlight power");
            foreach (var f in SevenDrag(Find("Kaydırılabilir pil kapağı"), c + new Vector3(.21f, .068f, -.04f))) yield return f;
            Click(Find("AA pil 1")); SevenRotate();
            Click(Find("Gerçek açma anahtarı"));
            foreach (var f in SevenDrag(Find("Kaydırılabilir pil kapağı"), c + new Vector3(0, .068f, -.018f))) yield return f;
            SevenVisibleText("Tek amaç","Turuncu düğmeye dokun");
            SevenCheck(State("FlashlightReady")==0 && !Find("Fener ışığı").GetComponent<Light>().enabled,"Fitting the batteries still requires testing the switch.");
            Click(Find("Gerçek açma anahtarı"));
            foreach(var f in FramesFor(.3f))yield return f;
            SevenCheck(State("FlashlightReady") == 1, "Correct polarity, closed cover and switch produce light");
            SevenCheck(Find("Fener ışığı").GetComponent<Light>().enabled && Find("Merceğin yanan yüzü").activeInHierarchy, "The actual flashlight beam and glowing lens are enabled");
            var cardView = Camera.main.WorldToViewportPoint(Find("Işığı görme kartı").GetComponent<Renderer>().bounds.center);
            SevenCheck(cardView.z > 0 && cardView.x > .08f && cardView.x < .92f && cardView.y > .23f && cardView.y < .80f, "The light test card is visible inside the unobstructed play area: " + cardView);
            SevenVisibleText("Tek amaç", "Fener çalışıyor"); SevenVisibleText("Hareket ipucu", "Hazır · odaya dön"); SevenFrame("flashlight"); foreach (var f in FramesFor(1.2f)) yield return f;
            Back(); foreach (var f in WaitPhysical(() => ReadyIn(""), "Collect tested flashlight")) yield return f;
            SevenCheck(State("Found.Flashlight")==1 && InkSlot()==roomInk,"Working flashlight transfers to the preparation cloth and restores room ink.");
        }

        static Vector3 RadioDragDestination(GameObject dial,int desired=120)
        {
            var camera=Camera.main;
            var point=camera.WorldToScreenPoint(dial.transform.position);
            point.x+=(desired-State("RadioDial"))*camera.pixelWidth/YanYanaRadioBench.DegreesPerScreen;
            return camera.ScreenToWorldPoint(point);
        }

        static IEnumerable<object> PlayFamilyRadio()
        {
            const string radio="Ayarlanabilir radyo", workspace="radio", approach="Approach_Radio";
            foreach(var frame in SevenOpen(radio,workspace,approach)) yield return frame;
            Back();
            foreach(var frame in WaitPhysical(()=>ReadyIn(""),"Leave untuned radio")) yield return frame;
            SevenCheck(State("Found.Radio")==0,"An untuned radio stays on the workbench.");
            foreach(var frame in SevenOpen(radio,workspace,approach)) yield return frame;
            var dial=Find("Frekans düğmesi");
            var voice=Find("Kısa Türkçe konuşmalar").GetComponent<AudioSource>();
            var noise=Find("Radyonun gerçek frekans sesi").GetComponent<AudioSource>();
            SevenCheck(voice.clip && voice.clip.name=="physical_712194780ade" && voice.isPlaying,"Entering the station plays Efe's recorded tuning instruction.");
            SevenCheck(noise.isPlaying,"An untuned receiver plays static.");
            SevenVisibleText("Tek amaç","İbreyi işaretli aralığa getir");
            SevenVisibleText("Hareket ipucu","Düğmeyi çevir");
            var loud=noise.volume;
            foreach(int height in new[]{1200,960})
            {
                ReviewSize(540,height);
                foreach(var f in FramesFor(.7f)) yield return f;
                BackpackReviewHit(dial);
                var box=Find("Kanvas · FamilyReceiver").GetComponent<Renderer>();
                var pointer=Camera.main.WorldToViewportPoint(Find("Frekans göstergesi").transform.position);
                var mount=box.transform.parent;
                foreach(var local in new[]{new Vector3(-.141f,.0457f,.151f),new Vector3(.120f,.057f,-.073f)})
                {
                    var p=Camera.main.WorldToViewportPoint(mount.TransformPoint(local));
                    SevenCheck(p.z>0 && p.x>.015f && p.x<.985f && p.y>.20f && p.y<.85f,
                        "Antenna and case fit inside the reachable play area at "+Screen.width+"x"+Screen.height+" "+p);
                }
                SevenCheck(pointer.x>.04f && pointer.x<.92f && !Find("Anchor_RadioWork").activeInHierarchy &&
                    !Find("On saniyede dikkat, yirmi beşte hareket").activeInHierarchy,"The printed scale is inside the view and the knob is clear for the first touch.");
                SevenFrame("radio-"+height);
                foreach(var f in FramesFor(.3f)) yield return f;
            }
            SevenFrame("radio-static"); foreach(var f in FramesFor(.35f)) yield return f;
            var before=State("RadioDial");
            Click(dial);
            SevenCheck(State("RadioDial")==before && !Variables.Object(dial).Get<bool>("Held"),"A tap releases the knob without moving the frequency.");
            var muted=AudioListener.volume;
            try
            {
                AudioListener.volume=0;
                foreach(var f in SevenDrag(dial,RadioDragDestination(dial,-15))) yield return f;
                SevenCheck(State("RadioDial")==0 && !Find("Kanvas · FirstSignalBar").activeInHierarchy,"The low end stops at the first frequency without wrapping.");
                foreach(var f in SevenDrag(dial,RadioDragDestination(dial,105))) yield return f;
                SevenVisibleText("Tek amaç","Biraz sağa çevir");
                var one=Find("Kanvas · FirstSignalBar"); var two=Find("Kanvas · SecondSignalBar");
                SevenCheck(one.activeInHierarchy && two.activeInHierarchy && !Find("Yayın netleşti").activeInHierarchy
                    && State("RadioReady")==0 && noise.volume<loud,"The receiver gains two signal bars and less static before locking.");
                SevenFrame("radio-near"); foreach(var f in FramesFor(.3f)) yield return f;
                var last=State("RadioDial"); var pointer=Find("Frekans göstergesi").transform.localPosition;
                var previous=Flow; ReloadPhysical(); yield return null;
                foreach(var f in WaitPhysical(()=>Flow!=previous && ReadyIn(workspace),"Resume tuning from a checkpoint")) yield return f;
                foreach(var f in FramesFor(.5f)) yield return f;
                dial=Find("Frekans düğmesi");
                SevenCheck(State("RadioDial")==last && Vector3.Distance(pointer,Find("Frekans göstergesi").transform.localPosition)<.0002f
                    && Find("Kanvas · SecondSignalBar").activeInHierarchy,"Reload restores the frequency, visible needle and two-bar signal.");
                foreach(var f in SevenDrag(dial,RadioDragDestination(dial,195))) yield return f;
                SevenCheck(State("RadioDial")==180 && State("RadioReady")==0,"The high end stops at the last frequency without wrapping.");
                foreach(var f in SevenDrag(dial,RadioDragDestination(dial,139))) yield return f;
                SevenVisibleText("Tek amaç","Biraz sola çevir");
                SevenCheck(State("RadioReady")==0,"Turning past the station loses reception.");
                // Grab the visible rim with one finger; a second contact cannot steal it.
                var center=(Vector2)Camera.main.WorldToScreenPoint(dial.transform.position);
                float radius=Camera.main.pixelWidth*.060f;
                Vector2 Rim(float a)=>center+new Vector2(Mathf.Sin(a*Mathf.Deg2Rad),Mathf.Cos(a*Mathf.Deg2Rad))*radius;
                PointerEventData Touch(int id,Vector2 at)=>new PointerEventData(EventSystem.current){pointerId=id,position=at,pressPosition=at,pointerPress=dial,pointerDrag=dial};
                var primary=Touch(7,Rim(2)); var secondary=Touch(8,Rim(-50));
                var hits=new List<RaycastResult>(); EventSystem.current.RaycastAll(primary,hits);
                SevenCheck(hits.Count>0 && ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)==dial,"The textured rim receives a real pointer press.");
                ExecuteEvents.Execute(dial,primary,ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(dial,secondary,ExecuteEvents.pointerDownHandler);
                secondary.position=Rim(80); ExecuteEvents.Execute(dial,secondary,ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(dial,secondary,ExecuteEvents.pointerUpHandler);
                SevenCheck(State("RadioDial")==139 && Variables.Object(dial).Get<bool>("Held"),"A second finger cannot change or release the first finger's tuning.");
                primary.position=center; ExecuteEvents.Execute(dial,primary,ExecuteEvents.dragHandler);
                primary.position=Rim(2); ExecuteEvents.Execute(dial,primary,ExecuteEvents.dragHandler);
                SevenCheck(State("RadioDial")==139,"Crossing the wheel's centre does not jump to a different frequency.");
                primary.position=Rim(-17); ExecuteEvents.Execute(dial,primary,ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(dial,primary,ExecuteEvents.pointerUpHandler);
                foreach(var f in FramesFor(.4f)) yield return f;
                SevenCheck(State("RadioDial")==120 && State("RadioReady")==1 && Find("Yayın netleşti").activeInHierarchy
                    && !Find("Radyonun gerçek frekans sesi").GetComponent<AudioSource>().isPlaying,"A 19-degree rim turn locks the broadcast, lights the check, and silences static.");
                SevenVisibleText("Tek amaç","Yayın net");
                SevenVisibleText("Hareket ipucu","Hazır · odaya dön");
                SevenVisibleText("Kısa konuşma",YanYanaRadioBench.Broadcast);
                voice=Find("Kısa Türkçe konuşmalar").GetComponent<AudioSource>();
                SevenCheck(voice.clip && voice.clip.name=="physical_2ea4754b5a60" && voice.isPlaying,"The tuning window plays the recorded official announcement.");
                SevenFrame("radio"); foreach(var f in FramesFor(.7f)) yield return f;
                Back(); foreach(var f in WaitPhysical(()=>ReadyIn(""),"Bring the tuned radio back to the bag")) yield return f;
                SevenCheck(State("Found.Radio")==1 && Find("Anchor_RadioWork").activeInHierarchy,"The tuned radio transfers to the bag and the shared room anchor returns.");
            }
            finally { AudioListener.volume=muted; }
        }

        static IEnumerable<object> PlayPreparationStations(bool recording)
        {
            SevenFrame("room"); foreach (var f in FramesFor(1.2f)) yield return f;
            foreach (var f in SevenOpen("Aile çantası", "bag", "Approach_Bag")) yield return f; foreach (var f in WaitPhysical(() => ReadyIn("bag"), "Empty bag")) yield return f;
            SevenVisibleText("Tek amaç","Çanta · 0 / 9");
            SevenVisibleText("Hareket ipucu","Geri dön · odadan eşya topla");
            SevenCheck(Find("Odada bulunacak · FamilyCard").transform.Find("Kanvas · FamilyCard").GetComponent<Renderer>().forceRenderingOff
                && !Find("On saniyede dikkat, yirmi beşte hareket").activeInHierarchy,"Empty workbench only shows collection silhouettes");
            var pictureHand=UnityEngine.Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                .FirstOrDefault(t=>t.name=="Gesture hand" && t.parent && t.parent.name=="Immediate picture guide");
            SevenCheck(!Find("Anchor_BagWork").activeInHierarchy && (!pictureHand || !pictureHand.gameObject.activeInHierarchy),
                "Reading-free overlay does not point at an empty bag");
            Click(Find("Çantayı kapatma tokası")); yield return null;
            SevenCheck(ReadyIn("bag") && State("BagClosed") == 0 && State("BagReady") == 0, "Empty bag cannot enter zipper trial or become ready");
            Back(); foreach (var f in WaitPhysical(() => ReadyIn(""), "Leave empty bag")) yield return f;
            foreach(var f in PlayFamilyFlashlight()) yield return f;
            foreach(var f in PlayFamilyRadio()) yield return f;
            foreach(var f in FamilyTableSequence()) yield return f;
            foreach (var f in SevenOpen("Aile çantası", "bag", "Approach_Bag")) yield return f; foreach (var f in WaitPhysical(() => ReadyIn("bag"), "Pack inspected supplies")) yield return f;
            foreach (string key in new[]{"Water", "Radio", "Flashlight", "FirstAid", "Blanket", "Food", "FamilyCard", "Whistle", "ComfortFox"}) BackpackReviewHit(Find("Yerleşim · " + key));
            SevenCheck(Equals(Variables.Object(Flow).Get("WorkshopTarget"),Find("Yerleşim · Water")),"Packing hint follows an available item");
            BackpackReviewHit(Find("Çantayı kapatma tokası"));
            SevenFrame("cloth"); foreach (var f in FramesFor(1.2f)) yield return f;
            var origin = Find("Anchor_BagWork").transform.position + new Vector3(-.2375f, .083f, -.13f);
            var water = Find("Yerleşim · Water"); var radio = Find("Yerleşim · Radio");
            Click(water); SevenCheck(State("Pack.Water.X") == -1 && !(bool)Variables.Object(Flow).Get("Dragging"), "Clicking an item neither packs it nor leaves input held");
            foreach (var f in CheckPackingPreview(water, origin + new Vector3(.0475f, 0, .1425f),true)) yield return f;
            foreach (var f in CheckPackingPreview(radio, origin + new Vector3(.1425f, 0, .095f),false)) yield return f;
            SevenCheck(State("Pack.Water.X") == 0 && State("Pack.Radio.X") == -1, "Overlapping placement rejected");
            Click(radio); SevenRotate();
            foreach (var f in SevenDrag(radio, origin + new Vector3(.19f, 0, .1425f))) yield return f;
            SevenCheck(State("Pack.Radio.X") == 1 && State("Pack.Radio.Rot") == 1, "Rotated radio fits beside the water bottle");
            foreach (var f in SevenDrag(water, origin + new Vector3(-.35f, 0, -.40f))) yield return f;
            foreach (var f in SevenDrag(radio, origin + new Vector3(-.35f, 0, -.40f))) yield return f;
            SevenCheck(State("Pack.Water.X") == -1 && State("BagCell0") == 0, "Unpacking releases occupied space");
            Click(radio); SevenRotate();
            foreach (var item in new[]{("Radio",0,0,3,2),("FirstAid",3,0,2,2),("Blanket",0,2,2,2),("Water",2,2,1,3),("Flashlight",3,2,1,2),("Food",0,4,2,1),("ComfortFox",4,2,1,2),("FamilyCard",0,5,1,1)})
            {
                foreach (var f in SevenDrag(Find("Yerleşim · " + item.Item1), origin + new Vector3((item.Item2 + item.Item4 * .5f) * .095f, 0, (item.Item3 + item.Item5 * .5f) * .095f))) yield return f;
                SevenCheck(State("Pack." + item.Item1 + ".X") == item.Item2 && State("Pack." + item.Item1 + ".Y") == item.Item3, "Physical packing " + item.Item1);
            }
            Click(Find("Çantayı kapatma tokası")); yield return null;
            SevenCheck(ReadyIn("bag") && State("BagClosed") == 0, "Missing essential item blocks closure and remains repairable");
            foreach (var f in SevenDrag(Find("Yerleşim · Whistle"), origin + new Vector3(1.5f * .095f, 0, 5.5f * .095f))) yield return f;
            foreach (var f in FramesFor(.35f)) yield return f;
            SevenVisibleText("Hareket ipucu","Tokaya dokun · çantayı kapat");
            SevenCheck(Equals(Variables.Object(Flow).Get("WorkshopTarget"),Find("Çantayı kapatma tokası")),"Full-bag hint follows the visible clasp");
            SevenFrame("packed"); foreach (var f in FramesFor(1.2f)) yield return f;
            var fox=Find("Yerleşim · ComfortFox");
            foreach(var f in SevenDrag(fox,origin+new Vector3(-.35f,0,-.40f)))yield return f;
            SevenVisibleText("Tek amaç","Tilkiyi ekle veya çantayı kapat");
            SevenVisibleText("Hareket ipucu","Tilki isteğe bağlı · toka hazır");
            foreach(var f in SevenDrag(fox,origin+new Vector3(4.5f*.095f,0,3f*.095f)))yield return f;
            var previous = Flow; ReloadPhysical(); yield return null;
            foreach (var f in WaitPhysical(() => Flow != previous && ReadyIn("bag"), "Restore completed packing")) yield return f;
            SevenCheck(State("Pack.Whistle.X") == 1 && State("WaterReady") == 1 && State("RadioReady") == 1, "Reload preserves inspected and physically packed supplies");
            SevenFrame("restored-complete"); foreach(var f in FramesFor(2)) yield return f;
            if (recording) YanYanaDeliveryTools.StopRecording();
            foreach (int height in new[] { 960, 1170, 1200 })
            {
                ReviewSize(540, height); foreach(var f in FramesFor(.8f)) yield return f;
                foreach(string key in new[] { "Water", "Radio", "Flashlight", "FirstAid", "Blanket", "Food", "FamilyCard", "Whistle", "ComfortFox" }) BackpackReviewHit(Find("Yerleşim · " + key));
                BackpackReviewHit(Find("Çantayı kapatma tokası"));
                SevenFrame("portrait-540x" + height); foreach(var f in FramesFor(.25f)) yield return f;
            }
            ReviewSize(540,960);
            SevenCheck(sevenRoomProblems.Count == 0, "All room targets visible and reachable: " + string.Join("; ", sevenRoomProblems));
        }
    }
}



