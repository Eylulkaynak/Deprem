using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unity.VisualScripting;
using UnityEngine.EventSystems;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        static GameObject Package(string key,int index)=>Find("İncelenen "+key+" "+index);

        // The release point stays on the pocket when grabbing the neck or the upper half of the wrapper.
        static IEnumerable<object> DropPackage(GameObject item,Transform pocket)
        {
            var b=item.GetComponent<BoxCollider>().bounds;
            Vector2 a=Camera.main.WorldToScreenPoint(b.center+Vector3.up*b.extents.y*.50f);
            Vector2 end=Camera.main.WorldToScreenPoint(pocket.position);
            var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=a},hits);
            SevenCheck(hits.Count>0 && ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)==item,"The visible upper half of "+item.name+" receives input.");
            foreach(var f in ScreenDrag(item,end-a,.52f,a)) yield return f;
            foreach(var f in FramesFor(.32f))yield return f;
        }

        static IEnumerable<object> InspectFamilySupply(string key)
        {
            string work="supply"+key, noun=key=="Water"?"şişe":"paket";
            foreach(var f in SevenOpen("Odada bulunacak · "+key,work,"Approach_Collect_"+key))yield return f;
            var bad=Package(key,0);var good=Package(key,1);
            Transform Pocket()=>Find("Ambalaj incelemesi · "+key).transform.Find("Seçtiğin malzemenin yeri");
            Transform Face(GameObject obj)=>obj.transform.Find("Paketi çevir/Ambalaj yüzü");
            SevenVisibleText("Tek amaç",key=="Water"?"Bir şişeye dokun ve çevir":"Bir pakete dokun ve çevir");
            SevenVisibleText("Hareket ipucu","Sağlam olanı cebe sürükle");
            SevenCheck(Find("Odada bulunacak · Food").transform.Find("Kanvas · Food").GetComponent<Renderer>().forceRenderingOff,"The shelf packet cannot look like a third choice on the mat.");
            foreach(int h in new[]{1200,960})
            {
                ReviewSize(540,h);foreach(var f in FramesFor(.55f))yield return f;
                BackpackReviewHit(bad);BackpackReviewHit(good);
                var dest=Camera.main.WorldToViewportPoint(Pocket().position);
                SevenCheck(dest.z>0 && dest.x>.12f && dest.x<.88f && dest.y>.23f && dest.y<.7f,"The cloth pocket stays clear of phone controls at "+Screen.width+"x"+Screen.height);
            }
            SevenFrame("inspect-"+key+"-before");foreach(var f in FramesFor(.35f))yield return f;
            foreach(var f in DropPackage(good,Pocket()))yield return f;
            SevenCheck(ReadyIn(work) && State("Found."+key)==0 && State("SupplyViewed"+key)==0,"Dragging an uninspected package cannot collect or turn it.");
            if(key=="Water")
            {
                var home=bad.transform.position;
                var contact=(Vector2)Camera.main.WorldToScreenPoint(bad.GetComponent<Collider>().bounds.center);
                var touch=new PointerEventData(EventSystem.current){pointerId=7,position=contact,pressPosition=contact,pointerDrag=bad,pointerPress=bad};
                ExecuteEvents.Execute(bad,touch,ExecuteEvents.pointerDownHandler);
                touch.position+=new Vector2(36,-22);touch.dragging=true;ExecuteEvents.Execute(bad,touch,ExecuteEvents.dragHandler);
                SevenCheck(Vector3.Distance(home,bad.transform.position)>.008f,"The bottle follows the original grip.");
                PausePhysical();foreach(var f in FramesFor(.15f))yield return f;ResumePhysical();
                foreach(var f in WaitPhysical(()=>ReadyIn(work),"Resume a partly dragged bottle"))yield return f;
                SevenCheck(!Variables.Object(Flow).Get<bool>("Dragging") && !Variables.Object(bad).Get<bool>("Held")
                    && Vector3.Distance(bad.transform.position,home)<.001f,"Pausing returns the bottle and releases the finger.");
            }
            Click(bad);foreach(var f in FramesFor(.40f))yield return f;
            SevenVisibleText("Tek amaç","Sol "+noun+" · 09/2025");
            SevenCheck(Vector3.Dot(Face(bad).forward,Vector3.back)>.97f && Vector3.Dot(Face(good).forward,Vector3.forward)>.97f,"Only the tapped package turns its date toward the player.");
            var printed=Face(bad).Find("Basılı tarih").GetComponent<MeshRenderer>();
            var toward=Camera.main.transform.position-printed.bounds.center;
            SevenCheck(Vector3.Dot(Face(bad).forward,toward)>0 && printed.isVisible,"The printed date faces the camera on the back of the package.");
            var old=Flow;ReloadPhysical();yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=old && ReadyIn(work),"Return to the selected "+key+" label"))yield return f;
            foreach(var f in FramesFor(.5f))yield return f;
            bad=Package(key,0);good=Package(key,1);
            SevenCheck(State(key+"PackageFace0")==1 && State(key+"PackageFace1")==-1 && Quaternion.Angle(Face(bad).rotation,Face(good).rotation)>170,"Reload restores the two individual package faces.");
            foreach(var f in DropPackage(good,Pocket()))yield return f;
            SevenCheck(State("Found."+key)==0,"Inspecting the other sample does not approve the untouched package.");
            Click(good);foreach(var f in FramesFor(.4f))yield return f;
            SevenVisibleText("Tek amaç","Sağ "+noun+" · 09/2028");
            SevenFrame("dates-"+key);foreach(var f in FramesFor(.35f))yield return f;
            Click(good);foreach(var f in FramesFor(.4f))yield return f;
            SevenCheck(Vector3.Dot(Face(good).forward,Vector3.forward)>.97f && State(key+"PackageFace1")==0,"A second tap shows the front while keeping the completed inspection.");
            foreach(var f in DropPackage(bad,Pocket()))yield return f;
            SevenCheck(ReadyIn(work) && State("Found."+key)==0,"The opened or torn package returns to the table.");
            if(Deprem.Accessibility.ReadingFree3D.Enabled)
                SevenVisibleText("Kısa konuşma",key=="Water"?"Kapak açık. Yeniden seç.":"Paket yırtık. Yeniden seç.");
            SevenCheck(Find("Kısa konuşma").GetComponent<CanvasGroup>().alpha>.99f,"The rejection subtitle is visible.");
            SevenFrame("inspect-"+key);foreach(var f in FramesFor(.35f))yield return f;
            foreach(var f in DropPackage(good,Pocket()))yield return f;
            foreach(var f in WaitPhysical(()=>ReadyIn("") && State("Found."+key)==1,"Pack the sealed "+key))yield return f;
            SevenCheck(State(key+"Ready")==1 && State("SupplyChoice"+key)==1,"The inspected sealed sample goes into the family bag.");
            SevenCheck(!Find("Odada bulunacak · Food").transform.Find("Kanvas · Food").GetComponent<Renderer>().forceRenderingOff,"Room pickup visibility is restored when the workbench closes.");
        }

        // A replay intentionally rewinds the whole household. Test it after the continuous journey.
        static IEnumerable<object> LegacyPackageReplay()
        {
            string slot=YanYanaAdventureBuilder.SavePrefix+"snapshot.supplyFood.";
            SevenCheck(PlayerPrefs.GetInt(slot+"exists")==1 && State("FoodPackageFace1")==0,"The visited food checkpoint and a modern front-facing package are available.");
            foreach(string field in new[]{"FoodPackageFace0","FoodPackageFace1","LastPackageFood"})PlayerPrefs.DeleteKey(slot+field);
            PlayerPrefs.SetInt(slot+"SupplyViewedFood",1);PlayerPrefs.Save();
            var old=Flow;CustomEvent.Trigger(Flow,"ReplayPhysical","supplyFood");yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=old && ReadyIn("supplyFood"),"Open an older shared-wheel food checkpoint"))yield return f;
            SevenCheck(State("FoodPackageFace0")==1 && State("FoodPackageFace1")==1 && State("LastPackageFood")==1,"The legacy inspection restores both labels.");
        }

        static IEnumerable<object> FamilyTableSequence()
        {
            foreach(string key in new[]{"Water","Food"})foreach(var f in InspectFamilySupply(key))yield return f;
            foreach(string key in new[]{"FirstAid","Blanket","FamilyCard","Whistle","ComfortFox"})
            {
                foreach(var f in SevenOpen("Odada bulunacak · "+key,key=="Blanket"?"blanket":"","Approach_Collect_"+key))yield return f;
                if(key=="Blanket")foreach(var f in BlanketFoldInputChecks())yield return f;
                foreach(var f in WaitPhysical(()=>State("Found."+key)==1 && ReadyIn(""),"Collect "+key))yield return f;
            }
            foreach(var f in SevenOpen("Ailecek denenen resimli mahalle planı","map","Approach_FamilyMap"))yield return f;
            GameObject Token()=>Find("Haritadaki aile taşı");
            bool Marked(int i)=>Find("Plan karesi "+i).transform.Find("Kanvas · WalkHere").gameObject.activeInHierarchy;
            var origin=Find("Ailecek denenen resimli mahalle planı").transform.position;
            Vector3 At(int i)=>origin+new Vector3(i%3*.22f,.065f,i/3*.22f);
            foreach(int h in new[]{1200,960})
            {
                ReviewSize(540,h);foreach(var f in FramesFor(.45f))yield return f;
                BackpackReviewHit(Token());
                foreach(var cell in new[]{0,2,9,11})
                {
                    var p=Camera.main.WorldToViewportPoint(At(cell));
                    SevenCheck(p.z>0 && p.x>.02f && p.x<.98f && p.y>.20f && p.y<.81f,"The route corners remain inside the play area at "+Screen.height);
                }
            }
            SevenCheck(Find("Ada").GetComponentsInChildren<SkinnedMeshRenderer>(true).All(r=>r.forceRenderingOff),"Family stays clear of the tabletop camera");
            SevenCheck(Find("Safety_shelf_furniturePlate").GetComponent<Renderer>().forceRenderingOff,"The shelf hardware clears the meeting tree in the close-up.");
            SevenCheck(Marked(3) && !Marked(6),"Footprints initially mark the neighbouring street.");
            SevenFrame("map-before");foreach(var f in FramesFor(.4f))yield return f;
            foreach(var f in SevenDrag(Token(),At(1)))yield return f;
            SevenCheck(State("MapCell")==0 && State("FamilyPlan")==0,"A closed street keeps the pawn at home.");
            SevenCheck(Find("Kısa konuşma").GetComponent<CanvasGroup>().alpha>.99f,"A closed street shows the family warning.");
            SevenFrame("map-blocked");foreach(var f in FramesFor(.35f))yield return f;
            foreach(var f in SevenDrag(Token(),At(3)))yield return f;
            var previous=Flow;ReloadPhysical();yield return null;
            foreach(var f in WaitPhysical(()=>Flow!=previous && ReadyIn("map"),"Restore a partially walked family route"))yield return f;
            foreach(var f in FramesFor(.5f))yield return f;
            SevenCheck(State("MapCell")==3 && Vector3.Distance(Token().transform.position,At(3))<.005f && Marked(6),"Pawn and next footprints return to the saved street.");
            foreach(int cell in new[]{6,7,10,11})foreach(var f in SevenDrag(Token(),At(cell)))yield return f;
            SevenCheck(State("FamilyPlan")==1 && !Marked(10),"The family reaches the olive tree and the walking hints clear.");
            SevenVisibleText("Tek amaç","Buluşma yerine ulaştın");
            SevenFrame("map-complete");foreach(var f in FramesFor(.5f))yield return f;
            Back();foreach(var f in WaitPhysical(()=>ReadyIn(""),"Leave family map"))yield return f;
            SevenCheck(Find("Ada").GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(r=>!r.forceRenderingOff),"Family becomes visible again in the room");
            SevenCheck(!Find("Safety_shelf_furniturePlate").GetComponent<Renderer>().forceRenderingOff,"The shelf hardware returns to the safety activity.");
        }
    }
}
