// Editor-only acceptance checks: all progress is produced by existing pointer/navigation input.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        // Used by the existing recorded playthroughs when they collect the blanket.
        static IEnumerable<object> CompleteBlanketFolding()
        {
            foreach(var f in WaitPhysical(()=>ReadyIn("blanket"),"Open blanket folding"))yield return f;
            foreach(var f in FramesFor(.65f))yield return f;
            if(State("BlanketFoldStep")==0)
            {
                var first=Find("Battaniye sol köşesi");BackpackReviewHit(first);
                foreach(var f in TimedDrag(first,Find("İki kez katlanan battaniye").transform.position+new Vector3(.325f,.030f,.14f),1.2f))yield return f;
            }
            foreach(var f in FramesFor(.2f))yield return f;
            if(State("BlanketFoldStep")==1)
            {
                var second=Find("Battaniye alt köşesi");BackpackReviewHit(second);
                foreach(var f in TimedDrag(second,Find("İki kez katlanan battaniye").transform.position+new Vector3(.18f,.030f,.285f),1.2f))yield return f;
            }
            foreach(var f in WaitPhysical(()=>State("Found.Blanket")==1&&ReadyIn(""),"Collect folded blanket"))yield return f;
        }

        [MenuItem("Tools/Yan Yana/QA/Validate All Preparation Repairs")]
        static void ValidateAllRepairs() => StartPhysicalCheck(AllRepairInputs(),"preparation-repair-acceptance");
        static IEnumerable<object> AllRepairInputs()
        {
            Physics.SyncTransforms();
            var room=Find("HomeRoom").transform;
            var top=room.Find("COLLIDER_TableTop").GetComponent<BoxCollider>().bounds;
            var legs=room.Cast<Transform>().Where(t=>t.name.StartsWith("COLLIDER_TableLeg",StringComparison.Ordinal)).ToArray();
            SevenCheck(legs.Length==4,"The family table stands on four legs");
            foreach(var leg in legs)
            {
                var b=leg.GetComponent<BoxCollider>().bounds;
                SevenCheck(Mathf.Abs(b.min.y)<.02f && Mathf.Abs(b.max.y-top.min.y)<.006f,"Family table leg reaches the floor and underside");
            }
            var origin=Find("Ailecek denenen resimli mahalle planı").transform.position;
            SevenCheck(top.Contains(new Vector3(origin.x,top.center.y,origin.z)) && Mathf.Abs(origin.y-top.max.y)<.012f,"Map rests on the family table");
            foreach(var f in SevenGuard())yield return f;
            foreach(var f in StrictGuard())yield return f;
        }
        [MenuItem("Tools/Yan Yana/QA/Validate Blanket Folding")]
        static void ValidateBlanket() => StartPhysicalCheck(BlanketOnly(),"preparation-blanket");
        static IEnumerable<object> BlanketOnly()
        {
            var previous=Flow;New();yield return null;foreach(var f in WaitPhysical(()=>Flow!=previous&&ReadyIn(""),"Fresh folding test"))yield return f;
            foreach(var f in EnterFamilyPreparation())yield return f;
            sevenFrames="ClientExports/YanYana/PreparationRepairReview/blanket-"+DateTime.Now.ToString("HHmmss");Directory.CreateDirectory(sevenFrames);sevenStart=EditorApplication.timeSinceStartup;
            foreach(string key in new[]{"Water","Food"})
            {
                foreach(var f in SevenOpen("Odada bulunacak · "+key,"supply"+key,"Approach_Collect_"+key))yield return f;
                var supply=Find("Ambalaj incelemesi · "+key).transform;var good=Find("İncelenen "+key+" 1");
                Click(Package(key,0)); Click(Package(key,1));
                foreach(var f in SevenDrag(good,supply.position+new Vector3(0,good.transform.position.y-supply.position.y,-.34f)))yield return f;
                foreach(var f in WaitPhysical(()=>ReadyIn("")&&State("Found."+key)==1,"Collect supplies before folding"))yield return f;
            }
            foreach(var f in SevenOpen("Odada bulunacak · Blanket","blanket","Approach_Collect_Blanket"))yield return f;
            foreach(var f in BlanketFoldInputChecks())yield return f;
        }
        static IEnumerable<object> BlanketFoldInputChecks()
        {
            foreach(var f in FramesFor(.7f))yield return f;
            SevenCheck(State("Found.Blanket")==0 && State("BlanketFoldStep")==0,"Blanket must be folded before it can be collected");
            foreach(var item in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(t=>t.name.StartsWith("Yerleşim · ")))
                SevenCheck(!item.gameObject.activeInHierarchy,"Packing prop stays off the folding surface: "+item.name);
            var root=Find("İki kez katlanan battaniye").transform;var center=root.position;var first=Find("Battaniye sol köşesi");
            foreach(int h in new[]{1200,960})
            {
                ReviewSize(540,h);foreach(var f in FramesFor(.40f))yield return f;
                BackpackReviewHit(first);
                var mate=Camera.main.WorldToViewportPoint(Find("Battaniye ilk kat hedefi").transform.position);
                SevenCheck(mate.z>0 && mate.x<.97f && mate.y>.21f && mate.y<.83f
                    && !Find("Battaniye ikinci kat hedefi").activeInHierarchy,"Only the first pair of fold marks is visible at "+h);
            }
            BackpackReviewHit(first);Click(first);yield return null;SevenCheck(State("BlanketFoldStep")==0,"Tapping a blanket corner does not fold it");
            SevenFrame("blanket-open");
            foreach(var f in TimedDrag(first,center+new Vector3(-.40f,.030f,.14f)))yield return f;
            SevenCheck(State("BlanketFoldStep")==0 && Quaternion.Angle(Find("Battaniye ilk kat arka").transform.localRotation,Quaternion.identity)<.1f,"Wrong-way blanket drag returns the cloth flat");
            foreach(var f in TimedDrag(first,center+new Vector3(0,.030f,.14f)))yield return f;
            SevenCheck(State("BlanketFoldStep")==0,"Half a fold does not complete the step");
            foreach(var f in TimedDrag(first,center+new Vector3(.325f,.030f,.14f),1.5f))yield return f;
            SevenCheck(State("BlanketFoldStep")==1 && State("Found.Blanket")==0,"First fold changes the cloth but does not collect it");
            SevenFrame("blanket-first-fold");foreach(var f in FramesFor(.8f))yield return f;
            var previous=Flow;ReloadPhysical();yield return null;foreach(var f in WaitPhysical(()=>Flow!=previous&&ReadyIn("blanket"),"Restore half-folded blanket"))yield return f;
            SevenCheck(State("BlanketFoldStep")==1,"Reload preserves the first fold and reopens the blanket workspace");
            SevenCheck(!Find("Battaniye ilk kat hedefi").activeInHierarchy
                && Find("Battaniye ikinci kat hedefi").transform.Find("Kanvas · FoldArrow").gameObject.activeInHierarchy,
                "The second direction appears on the folded cloth after reload.");
            SevenFrame("blanket-restored");foreach(var f in FramesFor(.6f))yield return f;
            BackpackReviewHit(Find("Battaniye alt köşesi"));
            center=Find("İki kez katlanan battaniye").transform.position;
            foreach(var f in TimedDrag(Find("Battaniye alt köşesi"),center+new Vector3(.18f,.030f,.285f),1.5f))yield return f;
            SevenFrame("blanket-second-fold");
            foreach(var f in WaitPhysical(()=>State("BlanketFoldStep")==2&&State("Found.Blanket")==1&&ReadyIn(""),"Collect actually folded blanket"))yield return f;
            SevenCheck(State("Found.Blanket")==1,"Both completed physical folds permit collection");
        }
    }
}
