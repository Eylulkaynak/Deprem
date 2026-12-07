using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaPhysicalQA
    {
        // Sample the visible portion of the actual collider. A sleeve can cover the centre of a
        // control even though a perfectly ordinary tap on the other half will pick it up.
        static PointerEventData StreetTouch(GameObject target)
        {
            var collider=target.GetComponent<Collider>();
            if(!collider || !collider.enabled || !target.activeInHierarchy)return null;
            var camera=Camera.main;
            var box=collider.bounds;
            var center=camera.WorldToScreenPoint(box.center);
            if(center.z<=0)return null;
            var low=new Vector2(float.PositiveInfinity,float.PositiveInfinity);
            var high=new Vector2(float.NegativeInfinity,float.NegativeInfinity);
            for(int i=0;i<8;i++)
            {
                var corner=box.center+Vector3.Scale(box.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                var screen=camera.WorldToScreenPoint(corner);
                low=Vector2.Min(low,screen); high=Vector2.Max(high,screen);
            }
            low=Vector2.Max(low,Vector2.one);high=Vector2.Min(high,new Vector2(Screen.width-1,Screen.height-1));
            if(low.x>=high.x || low.y>=high.y)return null;
            var hits=new List<RaycastResult>();
            PointerEventData Pick(Vector2 p)
            {
                if(p.x<low.x||p.y<low.y||p.x>high.x||p.y>high.y)return null;
                var press=new PointerEventData(EventSystem.current){position=p,pressPosition=p,pointerId=-1,button=PointerEventData.InputButton.Left};
                hits.Clear();EventSystem.current.RaycastAll(press,hits);if(hits.Count==0)return null;
                var first=hits[0];
                if(ExecuteEvents.GetEventHandler<IPointerClickHandler>(first.gameObject)!=target &&
                    ExecuteEvents.GetEventHandler<IPointerDownHandler>(first.gameObject)!=target &&
                    ExecuteEvents.GetEventHandler<IDragHandler>(first.gameObject)!=target)return null;
                press.pointerCurrentRaycast=press.pointerPressRaycast=first;press.pointerPress=press.pointerDrag=target;
                return press;
            }
            var point=Pick(center);if(point!=null)return point;
            for(int y=0;y<9;y++)for(int x=0;x<9;x++)
            {
                point=Pick(new Vector2(Mathf.Lerp(low.x,high.x,(x+.5f)/9),Mathf.Lerp(low.y,high.y,(y+.5f)/9)));
                if(point!=null)return point;
            }
            return null;
        }

        static PointerEventData RequireStreetTouch(GameObject target)
        {
            var data=StreetTouch(target);
            string view=Camera.main.WorldToScreenPoint(target.transform.position).ToString("F0");
            HomeCheck(data!=null,"Pick "+target.name+" on screen at "+(data==null?view:data.position.ToString("F0")));
            return data;
        }

        static void StreetClick(GameObject target)
        {
            var press=RequireStreetTouch(target);
            ExecuteEvents.Execute(target,press,ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(target,press,ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(target,press,ExecuteEvents.pointerClickHandler);
        }

        static IEnumerable<object> StreetDrag(GameObject target,Vector3 destination)
        {
            var end=Camera.main.WorldToScreenPoint(destination);
            HomeCheck(end.z>0 && end.x>=0 && end.x<Screen.width && end.y>=0 && end.y<Screen.height,
                "Drop "+target.name+" inside the viewport at "+end.ToString("F0"));
            foreach(var frame in HomeDrag(target,destination,.65f,RequireStreetTouch(target)))yield return frame;
        }

        static IEnumerable<object> ApproachStreetResident(string person, string station, float offset)
        {
            var who=Find(person);
            if(StreetTouch(who)==null)
            {
                bool Floor(GameObject hit)=>hit.name.StartsWith("COLLIDER_") &&
                    hit.GetComponents<ScriptMachine>().Any(m=>m.graph?.title=="Serbest ve kesintisiz yürüme");
                var destination=Find(station).transform.position+Vector3.forward*offset;
                foreach(var frame in HomeWalkTo(destination,()=>StreetTouch(who)!=null,Floor))yield return frame;
            }
            StreetClick(who);
        }

        static IEnumerable<object> HelpAtStreetTables()
        {
            var tables=Enumerable.Range(0,3).Select(i=>Find("İhtiyaç simgesi "+i).transform.position).ToArray();
            foreach(var frame in StreetDrag(Find("Taşınan ihtiyaç işareti 0"),tables[1]))yield return frame;
            HomeCheck(State("VisitorHelped0")==0,"The wrong aid table leaves the request open");
            for(int i=0;i<3;i++)
            {
                foreach(var frame in StreetDrag(Find("Taşınan ihtiyaç işareti "+i),tables[i]))yield return frame;
                HomeCheck(State("VisitorHelped"+i)==1,"Visitor "+(i+1)+" is routed to the matching table");
            }
        }

        static IEnumerable<object> TuneStreetRadio()
        {
            bool tuned=State("BroadcastDial")==120;
            var listen=Find("Resmî duyuruyu dinle");
            if(!tuned)
            {
                StreetClick(listen);
                HomeCheck(State("BroadcastHeard")==0,"The untuned receiver asks the player to find the channel");
                var dial=Find("Yardım alıcısının frekans düğmesi");
                foreach(var frame in StreetDrag(dial,dial.transform.position+new Vector3(.10f,0,.173205f)))yield return frame;
            }
            StreetClick(listen);
            HomeCheck(State("BroadcastHeard")==1,"The official announcement was heard");
        }
    }
}
