using System;
using System.Linq;
using TMPro;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaAdventureBuilder
    {
        // Each shortcut uses the same authored walk and arrival as tapping the item in the room.
        internal static void AuthorRoomActivities(GameObject story)
        {
            const string title = "Evdeki eşyaya yürüyerek git";
            if (story.GetComponents<ScriptMachine>().Any(m => m.graph?.title == title)) return;
            var finish = QuakeFind("PreparationDone").GetComponent<Button>();
            var face = finish.GetComponentsInChildren<TMP_Text>(true).First(t=>t.name=="Visual caption" || t.font);
            var parent = finish.transform.parent;
            var style = (Image)finish.targetGraphic;
            Button Choice(string id,string caption,Transform group,Vector2 low,Vector2 high,Vector2 inset,Vector2 far)
            {
                var button = Button(id,caption,group,low,high,inset,far);
                var image = (Image)button.targetGraphic;
                image.sprite = style.sprite;
                image.type = style.type;
                image.color = new Color32(37,87,127,255);
                var label = button.GetComponentInChildren<TMP_Text>(true);
                label.name = "Visual caption";
                label.font = face.font;
                label.fontSize = 22;
                label.enableAutoSizing = true;
                label.fontSizeMin = 14;
                label.fontSizeMax = 22;
                label.color = Color.white;
                return button;
            }

            var open = Choice("RoomActivities","Eşya seç",parent,Vector2.zero,Vector2.zero,new Vector2(20,12),new Vector2(161,64));
            var shade = Panel("Ev hazırlığı menüsü",parent,Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero,new Color(.06f,.12f,.16f,.65f));
            shade.raycastTarget = true;
            var sheet = Panel("Hazırlık yerleri",shade.transform,new Vector2(.07f,.20f),new Vector2(.93f,.81f),Vector2.zero,Vector2.zero,new Color32(245,248,244,255));
            sheet.sprite = style.sprite;
            var header = Label("Eşya seç",sheet.transform,new Vector2(0,.86f),Vector2.one,new Vector2(16,2),new Vector2(-16,-4),29,new Color32(36,57,70,255),TextAlignmentOptions.Center);
            header.name = "Visual caption";
            header.font = face.font;
            var g = new YanYanaGraphAuthor(story,title);
            var tick = g.Add(new Unity.VisualScripting.LateUpdate());
            var canOpen = g.Get(typeof(GameObject),"activeInHierarchy",finish.gameObject);
            var none = g.Branch(g.Active(tick.trigger,open.gameObject,canOpen),canOpen);
            g.Active(none.ifFalse,shade.gameObject,false);
            var opened=g.Active(ButtonEvent(g,open.name,"ChooseHomeItem"),shade.gameObject,true);
            var close = Choice("RoomActivitiesBack","Kapat",sheet.transform,new Vector2(.25f,.025f),new Vector2(.75f,.12f),Vector2.zero,Vector2.zero);
            g.Active(ButtonEvent(g,close.name,"CloseHomeItems"),shade.gameObject,false);

            var items = new[] {
                ("Pilli fener","Fener"), ("Ayarlanabilir radyo","Radyo"),
                ("Odada bulunacak · Water","Su"), ("Odada bulunacak · Food","Yiyecek"),
                ("Odada bulunacak · Blanket","Battaniye"), ("Ailecek denenen resimli mahalle planı","Aile haritası"),
                ("Odada bulunacak · FirstAid","İlk yardım"), ("Odada bulunacak · Whistle","Düdük"),
                ("Odada bulunacak · FamilyCard","Aile kartı"), ("Odada bulunacak · ComfortFox","Oyuncak tilki"),
                ("Aile çantası","Çanta")
            };
            for(int i=0;i<items.Length;i++)
            {
                var (name,caption)=items[i];
                var target=QuakeFind(name).gameObject;
                float x=.035f+(i%2)*.48f, y=.855f-(i/2)*.12f;
                var choice=Choice("Odaya git · "+name,caption,sheet.transform,new Vector2(x,y-.105f),new Vector2(x+.45f,y),Vector2.zero,Vector2.zero);
                g.Active(ButtonEvent(g,choice.name,"SelectHomeItem"+i),shade.gameObject,false);
                // Collected loose supplies can disappear, while the work tables stay reusable.
                var collider=target.GetComponent<Collider>();
                var available=g.Binary<And>(g.Get(typeof(GameObject),"activeInHierarchy",target),
                    g.Get(typeof(Collider),"enabled",collider));
                opened=g.Set(opened,typeof(Selectable),"interactable",choice,available);
                int bindings=0;
                foreach(var machine in target.GetComponents<ScriptMachine>())
                {
                    var station=new YanYanaGraphAuthor(machine);
                    var clicks=station.Graph.units.OfType<OnPointerClick>().Where(u=>Equals(YanYanaActivityPresentation.Constant(u.target),target) && u.trigger.hasValidConnection).ToArray();
                    if(clicks.Length==0)continue;
                    var eventName="ChooseHomeStation"+i;
                    UnityEventTools.AddStringPersistentListener(choice.onClick,machine.TriggerUnityEvent,eventName);
                    foreach(var click in clicks)
                    {
                        var selected=station.Add(new BoltUnityEvent());
                        station.Bind(selected.name,eventName);
                        station.Link(selected.trigger,click.trigger.connection.destination);
                        bindings++;
                    }
                    station.Dirty();
                }
                if(bindings==0)throw new InvalidOperationException("Room item has no authored pointer action: "+name);
            }
            open.gameObject.SetActive(false);
            shade.gameObject.SetActive(false);
            g.Dirty();
        }
    }
}

