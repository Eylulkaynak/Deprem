using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.VisualScripting;
using TMPro;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        [MenuItem("Tools/Yan Yana/QA/Physical Supply Comparison")]
        static void SupplyComparison()=>StartPhysicalCheck(SupplyComparisonSequence(),"physical-supply-comparison");
        static IEnumerable<object> SupplyComparisonSequence()
        {
            var old=Flow;New();yield return null;foreach(var f in WaitPhysical(()=>Flow!=old&&ReadyIn(""),"Fresh supplies journey"))yield return f;
            foreach(var f in EnterFamilyPreparation())yield return f;
            sevenFrames=strictFrames=homeFrames=Path.Combine(Path.GetDirectoryName(physicalCheckReport),"supply-review");
            Directory.CreateDirectory(sevenFrames);sevenRoomProblems.Clear();
            sevenStart=UnityEditor.EditorApplication.timeSinceStartup;
            foreach(var f in PlayPreparationStations(false))yield return f;
            foreach(var f in StrictRemaining(false))yield return f;
            if(State("WaterReady")!=1 || State("FoodReady")!=1 || State("BagClosed")!=1)
                throw new InvalidOperationException("The tested supplies must be in the closed family bag.");
            // Migrated saves can contain an opened bottle picked by the first version of this game.
            // Exercise that aid-table fallback independently of the current package acceptance rules.
            Unity.VisualScripting.Variables.Object(Flow).Set("WaterReady",0);
            Unity.VisualScripting.Variables.Object(Flow).Set("SupplyChoiceWater",0);
            AidFixture();foreach(var f in WaitPhysical(()=>ReadyIn("aid"),"Isolated aid consequence fixture"))yield return f;AidTest();foreach(var f in WaitPhysical(()=>ReadyIn("relief"),"Visitors arrive before relief"))yield return f;Capture();
            yield return null;yield return null;
            if(Find("Malzeme kaynağı · Water").GetComponent<TMP_Text>().text!="MASADAN"||Find("Malzeme kaynağı · Food").GetComponent<TMP_Text>().text!="ÇANTADAN")throw new InvalidOperationException("Wrong supply sources at relief.");
            foreach(var f in TimedDrag(Find("Efe’ye verilecek su"),Find("Dinlenme su hedefi").transform.position))yield return f;
            if(State("ReliefWaterGiven")!=1||State("ReliefFoodGiven")!=0||State("AidStage")!=1)throw new InvalidOperationException("Relief skipped the food interaction.");
            old=Flow;ReloadPhysical();yield return null;foreach(var f in WaitPhysical(()=>Flow!=old&&ReadyIn("relief"),"Resume completed water only"))yield return f;
            if(Find("Efe’ye verilecek su").activeSelf||!Find("Efe’ye verilecek yiyecek").activeSelf)throw new InvalidOperationException("Relief resume did not keep the completed water action.");
            foreach(var f in TimedDrag(Find("Efe’ye verilecek yiyecek"),Find("Efe’nin yiyecek tabağı").transform.position))yield return f;
            foreach(var f in WaitPhysical(()=>ReadyIn("broadcast")&&State("ReliefGiven")==1,"Both supplies delivered"))yield return f;
            File.AppendAllText(physicalCheckReport,"PASS opened packed water replaced from aid table; intact packed food from bag; separate water/food gestures; completed water persists across reload. Household preparation used real inputs; aid entry used a legacy opened-water save fixture.\n");
        }
    }
}
