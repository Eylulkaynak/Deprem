// Editor-only integration harness. Every decision uses production pointer handlers.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        static IEnumerator<object> recordedRoute;
        static bool recordedRouteRunning;
        static string RouteReport="ClientExports/YanYana/Reports/physical-recorded-prepared-route.txt";
        static int routeExpected=2;
        static bool routePreparation=true,routeNeighbor,routeAssistance;
        static int State(string key)=>(int)Variables.Object(Flow).Get(key);
        static bool ReadyIn(string work)=>(string)Variables.Object(Flow).Get("Workspace")==work&&!(bool)Variables.Object(Flow).Get("Busy")&&!(bool)Variables.Object(Flow).Get("Paused")&&!Camera.main.GetComponent<Unity.Cinemachine.CinemachineBrain>().IsBlending;
        static IEnumerable<object> TimedDrag(GameObject obj,Vector3 destination,float seconds=.65f,Vector3? pressPoint=null)
        {
            var contact=pressPoint??obj.transform.position;
            var a=(Vector2)Camera.main.WorldToScreenPoint(contact);
            if (pressPoint.HasValue)
            {
                var ray=Camera.main.ScreenPointToRay(a);
                if (!new Plane(Vector3.up,obj.transform.position).Raycast(ray,out var distance))
                    throw new InvalidOperationException("Handle press missed its work surface.");
                destination+=ray.GetPoint(distance)-obj.transform.position;
                var hits=new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=a},hits);
                if (hits.Count==0 || ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)!=obj)
                    throw new InvalidOperationException("The bag handle cannot receive the first touch.");
            }
            var b=(Vector2)Camera.main.WorldToScreenPoint(destination);
            var data=new PointerEventData(EventSystem.current){position=a,pressPosition=a,pointerId=-1,button=PointerEventData.InputButton.Left,pointerDrag=obj,pointerPress=obj,pointerCurrentRaycast=new RaycastResult{gameObject=obj,worldPosition=contact}};
            ExecuteEvents.Execute(obj,data,ExecuteEvents.pointerDownHandler);ExecuteEvents.Execute(obj,data,ExecuteEvents.initializePotentialDrag);ExecuteEvents.Execute(obj,data,ExecuteEvents.beginDragHandler);data.dragging=true;
            double start=EditorApplication.timeSinceStartup;
            while(EditorApplication.timeSinceStartup-start<seconds)
            {
                var next=Vector2.Lerp(a,b,Mathf.Clamp01((float)(EditorApplication.timeSinceStartup-start)/seconds));data.delta=next-data.position;data.position=next;ExecuteEvents.Execute(obj,data,ExecuteEvents.dragHandler);yield return null;
            }
            data.delta=b-data.position;data.position=b;ExecuteEvents.Execute(obj,data,ExecuteEvents.dragHandler);ExecuteEvents.Execute(obj,data,ExecuteEvents.pointerUpHandler);ExecuteEvents.Execute(obj,data,ExecuteEvents.endDragHandler);data.dragging=false;
        }
        [MenuItem("Tools/Yan Yana/QA/Record Full Prepared Route")]
        static void RecordPreparedRoute()=>ConfigureRecordedRoute(2,true,false,false);
        [MenuItem("Tools/Yan Yana/QA/Record Full Neighbor Route")]
        static void RecordNeighborRoute()=>ConfigureRecordedRoute(3,false,true,false);
        [MenuItem("Tools/Yan Yana/QA/Record Full Official Help Route")]
        static void RecordOfficialRoute()=>ConfigureRecordedRoute(4,false,false,false);
        [MenuItem("Tools/Yan Yana/QA/Record Full Alternative Route")]
        static void RecordAlternativeRoute()=>ConfigureRecordedRoute(1,false,false,true);
        static void ConfigureRecordedRoute(int ending,bool preparation,bool neighbor,bool assistance)
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
            if(physicalCheckRunning||recordedRouteRunning)throw new InvalidOperationException("Finish or stop the active integration run before starting another.");recordedRouteRunning=true;
            routeExpected=ending;routePreparation=preparation;routeNeighbor=neighbor;routeAssistance=assistance;RouteReport="ClientExports/YanYana/Reports/physical-recorded-route-"+ending+".txt";
            File.WriteAllText(RouteReport,"Technical full route, not a child session. Normal-time walking, timed EventSystem drags, no decision/inventory/health assignment or actor warps. Walking-only destinations use the existing player movement component.\n");
            recordedRoute=PreparedRoute().GetEnumerator();EditorApplication.update-=RecordedRouteTick;EditorApplication.update+=RecordedRouteTick;
        }
        static void RecordedRouteTick()
        {
            if(!EditorApplication.isPlaying){EditorApplication.update-=RecordedRouteTick;recordedRouteRunning=false;return;}
            try{if(!recordedRoute.MoveNext()){EditorApplication.update-=RecordedRouteTick;recordedRouteRunning=false;YanYanaDeliveryTools.StopRecording();Inspect();}}
            catch(Exception e){EditorApplication.update-=RecordedRouteTick;recordedRouteRunning=false;YanYanaDeliveryTools.StopRecording();File.AppendAllText(RouteReport,"FAIL "+e+"\n");Inspect();Debug.LogException(e);}
        }
        static IEnumerable<object> PreparedRoute()
        {
            Directory.CreateDirectory(ReviewFolder);
            homeFrames = sevenFrames = strictFrames = ReviewFolder;
            physicalCheckReport = RouteReport;
            sevenRoomProblems.Clear();
            sevenStart = EditorApplication.timeSinceStartup;
            ReviewSize(540,960);
            foreach (var f in EnterFamilyPreparation(true)) yield return f;
            YanYanaDeliveryTools.StartRecording();
            if (routePreparation)
            {
                foreach (var f in PlayPreparationStations(false)) yield return f;
                foreach (var f in StrictRemaining(false)) yield return f;
            }
            foreach (var f in PlayToReunion(routeNeighbor, routeAssistance)) yield return f;
            if (State("Ending") != routeExpected || State("Reunited") != 1)
                throw new InvalidOperationException("The recorded choices did not lead to the expected reunion.");
        }
    }
}
