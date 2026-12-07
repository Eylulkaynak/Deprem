using System;
using System.Linq;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.EventSystems;

namespace YanYana.Editor
{
    // Extends the production drag handlers at edit time. The existing placement graph owns all saved cells.
    internal static class YanYanaPackingFeedback
    {
        const float Cell=.095f;
        const string Show="ShowPackingFootprint", Clear="ClearPackingFootprint", Title="Çanta astarında yerleştirme izi";

        static ValueOutput Choose(YanYanaGraphAuthor g,object condition,object yes,object no)
        {
            var select=g.Add(new SelectUnit());g.Bind(select.condition,condition);g.Bind(select.ifTrue,yes);g.Bind(select.ifFalse,no);
            return select.selection;
        }

        static ValueOutput Vector(YanYanaGraphAuthor g,object x,float y,object z)
        {
            var right=g.Call(typeof(Vector3),"op_Multiply",null,new[]{typeof(Vector3),typeof(float)},Vector3.right,x).result;
            var ahead=g.Call(typeof(Vector3),"op_Multiply",null,new[]{typeof(Vector3),typeof(float)},Vector3.forward,z).result;
            var flat=g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},right,ahead).result;
            return g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},flat,Vector3.up*y).result;
        }

        internal static void Apply(GameObject flow,Func<string,Transform> find,YanYanaPackingArt.Kit kit,Bounds first)
        {
            var interior=find("Çantanın gerçek yerleşim alanı");
            const string name="Sürüklenen eşyanın astardaki izi";
            var pivot=interior.Find(name);
            if(!pivot){pivot=new GameObject(name).transform;pivot.SetParent(interior,false);}
            pivot.SetPositionAndRotation(Vector3.zero,Quaternion.identity);pivot.localScale=Vector3.one;
            var free=kit.Mesh(pivot,"FreeCells",Vector3.zero,Quaternion.identity);
            var busy=kit.Mesh(pivot,"BusyCells",Vector3.zero,Quaternion.identity);
            free.shadowCastingMode=busy.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            pivot.gameObject.SetActive(false);
            if(!flow.GetComponents<ScriptMachine>().Any(m=>m.graph?.title==Title))
                MakePreview(flow,pivot,free.gameObject,busy.gameObject,first);
            DressTableInstructions(flow,pivot.gameObject,free.gameObject);
            GuidePackingHand(flow,find);
            MatchClosureRule(flow);
            for(int i=0;i<YanYanaPackingArt.Supplies.Length;i++)
            {
                var s=YanYanaPackingArt.Supplies[i];
                var item=find("Yerleşim · "+s.key).gameObject;
                var machine=item.GetComponents<ScriptMachine>().Single(m=>m.graph.title.StartsWith("Çantada alan, yön ve çakışma"));
                var g=new YanYanaGraphAuthor(machine);
                float looseScale=s.key=="FamilyCard"?1.55f:s.key=="Whistle"?1.40f:s.key=="ComfortFox"?1.20f:1f;
                if(looseScale>1f)FitSmallSupply(g,item,s.key,looseScale);
                if(g.Graph.variables.IsDefined(Show)) continue;
                var move=g.Graph.units.OfType<SetMember>().Single(u=>u.member.name=="position" && u.input.hasValidConnection
                    && u.input.connection.source.unit is InvokeMember method && method.member.name=="GetPoint");
                var next=move.assigned.hasValidConnection?move.assigned.connection.destination:null;
                if(next!=null)g.Graph.controlConnections.Remove(move.assigned.connection);
                var upright=g.Binary<Equal>(g.Var("DraftRot"),0);
                var sent=g.Send(move.assigned,flow,Show,g.Get(typeof(Transform),"position",item.transform),
                    Choose(g,upright,s.width,s.depth),Choose(g,upright,s.depth,s.width),i+1);
                g.Link(sent,next);
                var up=g.Add(new OnPointerUp());g.Bind(up.target,item);
                var own=g.Branch(up.trigger,g.Binary<Equal>(g.Var("PackingFinger"),g.Get(typeof(PointerEventData),"pointerId",up.data)));
                g.Send(own.ifTrue,flow,Clear);
                g.Graph.variables.Set(Show,true);g.Dirty();
            }
        }

        static void Replace(YanYanaGraphAuthor g,ValueInput port,object value)
        {
            if(port.hasValidConnection)g.Graph.valueConnections.Remove(port.connection);
            g.Bind(port,value);
        }

        // Efe's fox is a comfort item. The production clasp accepts the eight required supplies.
        static void MatchClosureRule(GameObject flow)
        {
            const string ready="WorkshopCanClose";
            var machines=flow.GetComponents<ScriptMachine>();
            var header=new YanYanaGraphAuthor(machines.Single(m=>m.graph.title=="Tezgahtaki eşya ve ilerleme"));
            if(header.Graph.variables.IsDefined(ready))return;
            header.Initial(ready,false);
            var count=header.Graph.units.OfType<SetVariable>().Single(u=>Equals(YanYanaActivityPresentation.Constant(u.name),"WorkshopPackedCount"));
            var next=count.assigned.connection.destination;header.Graph.controlConnections.Remove(count.assigned.connection);
            object required=true;
            foreach(string key in YanYanaPreparationPolish.RequiredItems)
                required=header.Binary<And>(required,header.Binary<GreaterOrEqual>(header.Var("Pack."+key+".X"),0));
            header.Link(header.SetVar(count.assigned,ready,required),next);
            ValueOutput Loose(YanYanaGraphAuthor g)=>g.Binary<Greater>(g.Var("WorkshopFound",flow),g.Var("WorkshopPackedCount",flow));
            var card=header.Graph.units.OfType<TriggerCustomEvent>().Single(u=>Equals(YanYanaActivityPresentation.Constant(u.name),"SetStationCard")
                && u.arguments[2].hasValidConnection && u.arguments[2].connection.source.unit is InvokeMember method && method.member.name=="Format");
            Replace(header,card.arguments[3],Choose(header,header.Var(ready),Choose(header,Loose(header),"Tilkiyi ekle veya çantayı kapat","Çantayı kapat"),
                Choose(header,Loose(header),"Eşyaları çantaya yerleştir","Odadan malzeme topla")));
            var hint=new YanYanaGraphAuthor(machines.Single(m=>m.graph.title=="Ev hazırlığı · açık kadraj ve dokunma alanı"));
            var empty=hint.Graph.units.OfType<SelectUnit>().Single(u=>Equals(YanYanaActivityPresentation.Constant(u.ifTrue),"Geri dön · odadan eşya topla"));
            Replace(hint,empty.condition,hint.Negate(hint.Binary<Or>(Loose(hint),hint.Var(ready,flow))));
            var close=hint.Graph.units.OfType<SelectUnit>().Single(u=>Equals(YanYanaActivityPresentation.Constant(u.ifTrue),"Tokaya dokun · çantayı kapat"));
            Replace(hint,close.condition,hint.Var(ready,flow));
            Replace(hint,close.ifTrue,Choose(hint,Loose(hint),"Tilki isteğe bağlı · toka hazır","Tokaya dokun · çantayı kapat"));
            var cue=new YanYanaGraphAuthor(machines.Single(m=>m.graph.title.StartsWith("İlerleme yoksa nesneyi göster")));
            var all=cue.Graph.units.OfType<Equal>().Single(u=>u.valueInputs.Any(i=>i.hasValidConnection && i.connection.source.unit is GetVariable v
                && Equals(YanYanaActivityPresentation.Constant(v.name),"WorkshopPackedCount")) && u.valueInputs.Any(i=>Equals(YanYanaActivityPresentation.Constant(i),9f)));
            foreach(var input in all.valueOutputs.First().connections.Select(c=>c.destination).OfType<ValueInput>().ToArray())
                Replace(cue,input,cue.Var(ready,flow));
            header.Graph.variables.Set(ready,true);header.Dirty();hint.Dirty();cue.Dirty();
        }

        static void GuidePackingHand(GameObject flow,Func<string,Transform> find)
        {
            const string target="WorkshopTarget";
            var clasp=find("Çantayı kapatma tokası");
            var card=new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Tezgahtaki eşya ve ilerleme"));
            const string guided="PackingUsesSceneCue";
            if(!card.Graph.variables.IsDefined(guided))
            {
                // The reading-free manager otherwise points at this empty room marker when the authored cue is hidden.
                var station=card.Event("DrawStationHeader",arguments:1);
                var packing=card.Binary<Equal>(station.argumentPorts[0],"bag");
                card.Active(station.trigger,find("Anchor_BagWork").gameObject,card.Binary<Equal>(packing,false));
                card.Graph.variables.Set(guided,true);card.Dirty();
            }
            if(!card.Graph.variables.IsDefined(target))
            {
                card.Initial(target,clasp.gameObject);
                var count=card.Graph.units.OfType<SetVariable>().Single(u=>Equals(YanYanaActivityPresentation.Constant(u.name),"WorkshopPackedCount"));
                var next=count.assigned.connection.destination;
                card.Graph.controlConnections.Remove(count.assigned.connection);
                object first=clasp.gameObject;
                foreach(var s in YanYanaPackingArt.Supplies.Reverse())
                {
                    var loose=card.Binary<And>(card.Binary<Equal>(card.Var("Found."+s.key),1),card.Binary<Less>(card.Var("Pack."+s.key+".X"),0));
                    first=Choose(card,loose,find("Yerleşim · "+s.key).gameObject,first);
                }
                card.Link(card.SetVar(count.assigned,target,first),next);
                var view=card.Event("DrawStationHeader",arguments:1);
                var station=view.argumentPorts[0];
                var inside=card.Binary<Or>(card.Binary<Equal>(station,"bag"),card.Binary<Equal>(station,"bagfit"));
                var path=view.trigger;
                foreach(string key in new[]{"Whistle","FamilyCard"})
                {
                    var room=find("Odada bulunacak · "+key);
                    var prop=room.Find("Kanvas · "+key).GetComponent<Renderer>();
                    path=card.Set(path,typeof(Renderer),"forceRenderingOff",prop,inside);
                    foreach(var hit in room.GetComponents<Collider>().Where(c=>c.enabled))
                        path=card.Set(path,typeof(Collider),"enabled",hit,card.Binary<Equal>(inside,false));
                }
                card.Graph.variables.Set(target,true);card.Dirty();
            }
            var cue=new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title.StartsWith("İlerleme yoksa nesneyi göster")));
            if(cue.Graph.variables.IsDefined(target))return;
            var root=find("On saniyede dikkat, yirmi beşte hareket").gameObject;
            var toggle=cue.Graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="SetActive" && Equals(YanYanaActivityPresentation.Constant(u.target),root));
            var rule=toggle.inputParameters[0];
            var original=rule.connection.source;
            cue.Graph.valueConnections.Remove(rule.connection);
            var available=cue.Binary<Or>(cue.Binary<Greater>(cue.Var("WorkshopFound",flow),cue.Var("WorkshopPackedCount",flow)),cue.Binary<Equal>(cue.Var("WorkshopPackedCount",flow),9f));
            var visible=cue.Binary<Or>(cue.Binary<Equal>(cue.Binary<Equal>(cue.Var("Workspace",flow),"bag"),false),
                cue.Binary<And>(available,cue.Binary<Equal>(cue.Var("Dragging",flow),false)));
            cue.Bind(rule,cue.Binary<And>(original,visible));
            var origin=find("Anchor_BagWork").position;
            var projection=cue.Graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="WorldToScreenPoint"
                && YanYanaActivityPresentation.Constant(u.inputParameters[0]) is Vector3 p && (p-origin).sqrMagnitude<.000001f);
            var point=projection.inputParameters[0];
            if(point.hasValidConnection)cue.Graph.valueConnections.Remove(point.connection);
            cue.Bind(point,cue.Get(typeof(Transform),"position",cue.Get(typeof(GameObject),"transform",cue.Var(target,flow))));
            cue.Graph.variables.Set(target,true);cue.Dirty();
        }

        static void FitSmallSupply(YanYanaGraphAuthor g,GameObject item,string key,float scale)
        {
            const string fit="DisplayLooseSupply";
            // The loose prop and its hit area grow from their contact with the cloth.
            // The first drag restores the physical cell size, with the same grid pivot.
            var visual=item.transform.Find("Kanvas · "+key);
            var hit=item.GetComponent<BoxCollider>();
            var bounds=visual.GetComponent<Renderer>().bounds;
            var anchor=item.transform.InverseTransformPoint(new Vector3(bounds.center.x,bounds.min.y,bounds.center.z));
            var states=new (Component owner,string property,Vector3 loose,Vector3 packed)[]{
                (visual,"localScale",visual.localScale*scale,visual.localScale),
                (visual,"localPosition",anchor+(visual.localPosition-anchor)*scale,visual.localPosition),
                (hit,"size",hit.size*scale,hit.size),
                (hit,"center",anchor+(hit.center-anchor)*scale,hit.center)
            };
            if(g.Graph.variables.IsDefined(fit))
            {
                foreach(var state in states)
                {
                    var setter=g.Graph.units.OfType<SetMember>().Single(u=>u.member.name==state.property && Equals(YanYanaActivityPresentation.Constant(u.target),state.owner));
                    var pick=(SelectUnit)setter.input.connection.source.unit;
                    Rebind(pick.ifTrue,state.loose);Rebind(pick.ifFalse,state.packed);
                }
                g.Dirty();return;
            }
            void Rebind(ValueInput input,Vector3 value)
            {
                if(input.hasValidConnection && input.connection.source.unit is Literal literal)literal.value=value;
                else g.Bind(input,value);
            }
            var display=g.Event(fit,arguments:1);
            var loose=display.argumentPorts[0];
            g.Initial(fit,false);
            var same=g.Branch(display.trigger,g.Binary<Equal>(g.Var(fit),loose));
            var path=g.SetVar(same.ifFalse,fit,loose);
            foreach(var state in states)
                path=g.Set(path,state.owner.GetType(),state.property,state.owner,Choose(g,loose,state.loose,state.packed));
            foreach(var position in g.Graph.units.OfType<SetMember>().Where(u=>u.member.name=="position").ToArray())
            {
                var value=YanYanaActivityPresentation.Constant(position.input);
                bool onCloth=value is Vector3 location && Vector3.SqrMagnitude(location-item.transform.position)<.000001f;
                if(value is Vector3 && !onCloth)continue;
                var next=position.assigned.hasValidConnection?position.assigned.connection.destination:null;
                if(next!=null)g.Graph.controlConnections.Remove(position.assigned.connection);
                g.Link(g.Send(position.assigned,item,fit,onCloth),next);
            }
            g.Graph.variables.Set(fit,true);g.Dirty();
        }

        static void DressTableInstructions(GameObject flow,GameObject mark,GameObject free)
        {
            const string full="WorkshopPackedCount";
            var header=new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Tezgahtaki eşya ve ilerleme"));
            var icon=UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/YanYana/Art/Textures/FamilyPackingIcon.png");
            if(!icon) throw new InvalidOperationException("Missing family packing icon.");
            foreach(var card in header.Graph.units.OfType<TriggerCustomEvent>().Where(u=>Equals(YanYanaActivityPresentation.Constant(u.name),"SetStationCard")).ToArray())
            {
                var label=card.arguments[2];
                bool count=label.hasValidConnection && label.connection.source.unit is InvokeMember formatLabel && formatLabel.member.name=="Format";
                if(!count && !Equals(YanYanaActivityPresentation.Constant(label),"Çanta denemesi"))continue;
                var picture=card.arguments[1];
                if(Equals(YanYanaActivityPresentation.Constant(picture),icon))continue;
                if(picture.hasValidConnection)header.Graph.valueConnections.Remove(picture.connection);
                header.Bind(picture,icon);header.Dirty();
            }
            if(!header.Graph.variables.IsDefined(full))
            {
                var found=header.Graph.units.OfType<SetVariable>().Single(u=>Equals(YanYanaActivityPresentation.Constant(u.name),"WorkshopFound"));
                var format=header.Graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="Format" && Equals(YanYanaActivityPresentation.Constant(u.inputParameters[0]),"Çanta · {0} / 9"));
                var next=found.assigned.connection.destination;
                header.Graph.controlConnections.Remove(found.assigned.connection);
                header.Initial(full,0f);
                header.Link(header.SetVar(found.assigned,full,format.inputParameters[1].connection.source),next);
                header.Graph.variables.Set(full,true);header.Dirty();
            }
            var hint=new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Ev hazırlığı · açık kadraj ve dokunma alanı"));
            if(hint.Graph.variables.IsDefined(full))return;
            var bag=hint.Graph.units.OfType<SelectUnit>().Single(u=>Equals(YanYanaActivityPresentation.Constant(u.ifFalse),"Eşyayı çantaya sürükle"));
            if(bag.ifFalse.hasValidConnection)hint.Graph.valueConnections.Remove(bag.ifFalse.connection);
            var idle=Choose(hint,hint.Binary<Equal>(hint.Var(full,flow),9f),"Tokaya dokun · çantayı kapat","Eşyayı çantaya sürükle");
            var held=Choose(hint,hint.Get(typeof(GameObject),"activeSelf",free),"Boş yer · buraya bırak","Buraya sığmıyor");
            hint.Bind(bag.ifFalse,Choose(hint,hint.Get(typeof(GameObject),"activeInHierarchy",mark),held,idle));
            hint.Graph.variables.Set(full,true);hint.Dirty();
        }

        static void MakePreview(GameObject flow,Transform mark,GameObject free,GameObject busy,Bounds first)
        {
            var g=new YanYanaGraphAuthor(flow,Title);
            g.Initial("PackingHoverX",0);g.Initial("PackingHoverY",0);
            foreach(string name in new[]{Clear,"RestorePacking","RestorePhysicalObjects","PauseAdventure","Explore","NewAdventure"})
                g.Active(g.Event(name).trigger,mark.gameObject,false);
            g.Active(g.Event("LeaveWorkspace",arguments:1).trigger,mark.gameObject,false);
            var drag=g.Event(Show,arguments:4);
            var pos=drag.argumentPorts[0];var w=drag.argumentPorts[1];var d=drag.argumentPorts[2];var id=drag.argumentPorts[3];
            float left=first.center.x-Cell*.5f, back=first.center.z-Cell*.5f;
            ValueOutput Add(object a,object b)=>g.Binary<ScalarSum>(a,b);
            ValueOutput Times(object a,object b)=>g.Binary<ScalarMultiply>(a,b);
            ValueOutput And(object a,object b)=>g.Binary<And>(a,b);
            ValueOutput Or(object a,object b)=>g.Binary<Or>(a,b);
            ValueOutput Clamp(object v,int min,int max)=>g.Call(typeof(Mathf),"Clamp",null,new[]{typeof(int),typeof(int),typeof(int)},v,min,max).result;
            ValueOutput GridOrigin(string axis,float offset,object span)
            {
                var cells=g.Binary<ScalarDivide>(g.Binary<ScalarSubtract>(g.Get(typeof(Vector3),axis,pos),offset),Cell);
                return g.Call(typeof(Mathf),"RoundToInt",null,new[]{typeof(float)},g.Binary<ScalarSubtract>(cells,Times(span,.5f))).result;
            }
            var path=g.SetVar(drag.trigger,"PackingHoverX",GridOrigin("x",left,w));
            path=g.SetVar(path,"PackingHoverY",GridOrigin("z",back,d));
            var x=g.Var("PackingHoverX");var y=g.Var("PackingHoverY");
            var ax=g.Get(typeof(Vector3),"x",pos);var az=g.Get(typeof(Vector3),"z",pos);
            var onLining=And(And(g.Binary<GreaterOrEqual>(ax,left),g.Binary<Less>(ax,left+5*Cell)),
                And(g.Binary<GreaterOrEqual>(az,back),g.Binary<Less>(az,back+6*Cell)));
            var over=g.Branch(path,onLining);g.Active(over.ifFalse,mark.gameObject,false);
            var inside=And(And(g.Binary<GreaterOrEqual>(x,0),g.Binary<LessOrEqual>(Add(x,w),5)),
                And(g.Binary<GreaterOrEqual>(y,0),g.Binary<LessOrEqual>(Add(y,d),6)));
            object fits=inside;
            // A rotated radio covers up to three rows. Bounds and ownership match TryPlace, including re-grabbing one's own spaces.
            for(int row=0;row<3;row++)for(int col=0;col<3;col++)
            {
                var index=Add(Add(x,col),Times(Add(y,row),5));
                var name=g.Call(typeof(string),"Concat",null,new[]{typeof(object),typeof(object)},"BagCell",Clamp(index,0,29)).result;
                var occupant=g.Add(new GetVariable{kind=VariableKind.Object});g.Bind(occupant.@object,flow);g.Bind(occupant.name,name);
                var unused=Or(g.Binary<LessOrEqual>(w,col),g.Binary<LessOrEqual>(d,row));
                fits=And(fits,Or(unused,Or(g.Binary<Equal>(occupant.value,0),g.Binary<Equal>(occupant.value,id))));
            }
            path=g.Set(over.ifTrue,typeof(Transform),"position",mark,Vector(g,Add(left,Times(Add(x,Times(w,.5f)),Cell)),first.max.y+.0027f,Add(back,Times(Add(y,Times(d,.5f)),Cell))));
            path=g.Set(path,typeof(Transform),"localScale",mark,Vector(g,Times(w,Cell),.14f,Times(d,Cell)));
            path=g.Active(path,mark.gameObject,true);
            var match=g.Branch(path,fits);
            g.Active(g.Active(match.ifTrue,busy,false),free,true);
            g.Active(g.Active(match.ifFalse,free,false),busy,true);
            g.Dirty();
        }
    }
}
