using System;
using System.Collections.Generic;
using System.Linq;
using Deprem.Minigames;
using Deprem.Story;
using TMPro;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace YanYana.Editor
{
    internal static partial class YanYanaMeydan
    {
        static readonly Vector3[] OldCenters={At(-5.1f,-18),At(-2.7f,-19),At(-4,-21)};
        internal static void FrameFireStage(CinemachineCamera view, int stage, Vector3 mid)
        {
            // Keep the crate and the helmet on opposite sides on a narrow phone screen.
            var offset = stage == 2 ? new Vector3(-1.95f, 2.45f, 4.25f) : new Vector3(.73f, 2.05f, 4.40f);
            Pose(view.transform, Stands[stage] + offset);
            view.transform.LookAt(Vector3.Lerp(Stands[stage], mid, .50f) + Vector3.up * .82f);
            var lens = view.Lens;
            lens.ModeOverride = LensSettings.OverrideModes.Perspective;
            lens.FieldOfView = stage == 1 ? 48 : 45;
            lens.FarClipPlane = 130;
            view.Lens = lens;
        }

        static void ServiceStreet(YanYanaMeydanArt art,Transform district)
        {
            var yard=YanYanaMeydanArt.Group(district,"Marangozlar Sokağı · itfaiye avlusu",Vector3.zero);
            art.Walkway(yard,"Atölyenin servis avlusu",At(38,-16.2f,.009f),16.1f,13.4f,2.6f,2.05f,true);
            art.Slab(yard,"Marangozlar Sokağı taşıt yolu",At(44.5f,-6.25f,-.044f),new Vector3(59.8f,.08f,4.5f),"Servis",true);
            art.Turnaround(yard,At(14.60f,-6.25f,.006f));
            foreach(var curb in new[]{(17.97f,31.8f,-8.535f),(37.20f,74.40f,-8.535f),(17.97f,74.40f,-3.965f)})
                art.Slab(yard,"Yol bordürü",At((curb.Item1+curb.Item2)*.5f,curb.Item3,.045f),new Vector3(curb.Item2-curb.Item1,.10f,.16f),"Kenar");
            art.Walkway(yard,"Marangozlar Sokağı kaldırımı",At(31.3f,-9.13f,.016f),36.4f,1.28f,1.24f,1.28f);
            var shop=art.Model(yard,"İki kepenkli mahalle atölyesi","Joinery",At(38.1f,-24.95f));
            YanYanaMeydanArt.Block(shop,new Vector3(0,1.8f,0),new Vector3(11.6f,3.6f,5.3f));
            var font=Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include,FindObjectsSortMode.None).First(t=>t.font).font;
            void Sign(string name,string content,Vector3 at,float width,float height,float points,Color color)
            {
                var t=YanYanaMeydanArt.Group(yard,name,at);t.rotation=Quaternion.Euler(0,180,0);
                var text=t.gameObject.AddComponent<TextMeshPro>();text.font=font;text.text=content;text.fontSize=points;
                text.color=color;text.alignment=TextAlignmentOptions.Center;text.fontStyle=FontStyles.Bold;text.raycastTarget=false;
                text.textWrappingMode=TextWrappingModes.NoWrap;text.rectTransform.sizeDelta=new Vector2(width,height);
            }
            Sign("Atölyenin alın yazısı","MAHALLE MARANGOZHANESİ",At(38.9f,-22.0f,3.21f),7.60f,.38f,1.65f,new Color(1,.94f,.79f));
            var truck=art.Model(yard,"İtfaiye aracı · pompa ve merdiven","PumpEngine",At(32.25f,-14.52f),180);
            YanYanaMeydanArt.Block(truck,new Vector3(0,1.13f,0),new Vector3(2.03f,2.25f,5.12f));
            art.Model(yard,"Mal kabul paleti","LoadingPallet",At(35.95f,-19.18f),-12,1.22f);
            art.Model(yard,"Kurutma konsolu ve kereste","LumberRack",At(38.76f,-19.69f),0,1.03f);
            art.Model(yard,"Kesim artıklarının kasası","EmberCrate",At(41.20f,-20.02f),16,1.1f);
            art.Model(yard,"Duvar dibindeki yedek palet","LoadingPallet",At(43.1f,-22.0f),88,.9f);
            foreach(var side in new[]{29.85f,46.20f})
            {
                art.Slab(yard,"Avlu taş duvarı",At(side,-18.06f,.60f),new Vector3(.28f,1.20f,17.52f),"Siva",true);
                art.Slab(yard,"Duvarın taş harpuştası",At(side,-18.06f,1.22f),new Vector3(.36f,.085f,17.56f),"Kenar");
            }
            art.Slab(yard,"Atölye arka duvarı",At(38.02f,-27.0f,.75f),new Vector3(16.55f,1.50f,.30f),"Siva",true);
            foreach(var wall in new[]{(30.9f,2.1f),(41.63f,9.0f)})
            {
                art.Slab(yard,"Sokak cephesi",At(wall.Item1,-9.7f,.535f),new Vector3(wall.Item2,1.07f,.25f),"Siva",true);
                art.Slab(yard,"Taş başlık",At(wall.Item1,-9.7f,1.08f),new Vector3(wall.Item2+.05f,.08f,.32f),"Kenar");
            }
            foreach(float x in new[]{32.06f,36.93f})art.Slab(yard,"Kapı ayağı",At(x,-9.7f,.79f),new Vector3(.30f,1.58f,.37f),"Stone",true);
            for(int i=0;i<26;i++)art.Slab(yard,"Sürgülü kapı lameli",At(32.24f+i*.179f,-9.7f,.69f),new Vector3(.079f,1.33f,.055f),"Frame");
            foreach(float y in new[]{.20f,1.07f})art.Slab(yard,"Kapı traversi",At(34.49f,-9.70f,y),new Vector3(4.95f,.075f,.090f),"Iron");
            var gate=YanYanaMeydanArt.Group(yard,"Kapalı servis kapısı",At(34.50f,-9.7f));
            YanYanaMeydanArt.Block(gate,new Vector3(0,.71f,0),new Vector3(4.90f,1.42f,.12f));
            foreach(float x in new[]{33.3f,35.60f})art.Model(yard,"Sokak girişindeki itfaiye bariyeri","SafetyTrestle",At(x,-8.72f),x<34?-6:5);
            YanYanaMeydanArt.Group(yard,"Pompanın besleme çıkışı",Pump+new Vector3(0,.02f,.026f));
            var feed=YanYanaMeydanArt.Group(yard,"Araçtan kuplaja gelen besleme hortumu",Vector3.zero).gameObject.AddComponent<LineRenderer>();
            feed.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/YanYana/Art/Materials/FirefighterSupplyHose.mat");
            feed.useWorldSpace=true;feed.widthMultiplier=.085f;feed.numCornerVertices=6;feed.numCapVertices=4;
            var run=new[]{At(32.42f,-11.9f,.63f),At(32.42f,-11.60f,.54f),At(32.52f,-11.34f,.22f),At(32.76f,-11.22f,.065f),At(33.07f,-11.20f,.045f),At(33.38f,-11.24f,.045f),At(33.68f,-11.24f,.059f),Pump+new Vector3(-.086f,-.027f,.255f)};
            feed.positionCount=run.Length;feed.SetPositions(run);
        }
        static void Incident(YanYanaMeydanArt art,Transform world,Transform area,GameObject flow,Func<string,Transform> find,Dictionary<Vector3Int,Vector3> moved)
        {
            var actor=find("Idil");var mover=actor.GetComponent<StoryPlayerMovement>();
            var boundary=world.Find("İtfaiyenin kapattığı müdahale sınırı");
            foreach(Transform edge in boundary)Switch(edge.gameObject,false);
            foreach(var cone in world.Cast<Transform>().Where(t=>t.name=="Cone"&&Mathf.Abs(t.position.z+14.4f)<.05f))Switch(cone.gameObject,false);
            var phaseGraph=new YanYanaGraphAuthor(area.gameObject,"Atölye · etkin ihbar ve soğuyan malzeme");
            var tick=phaseGraph.Add(new Unity.VisualScripting.Update());
            var phase=phaseGraph.Var("Phase",flow);var stageNumber=phaseGraph.Var("FireStage",flow);
            var currentPhase=phaseGraph.Binary<Equal>(phase,5);var path=tick.trigger;
            for(int s=0;s<3;s++)
            {
                int stage=s+1;
                var root=find("Gerçek müdahale alanı "+stage);
                var manager=root.GetComponent<FirefighterExtinguishManager>();
                var preview=world.Find("Ada’nın uzaktan gördüğü yangın "+stage);
                var pending=preview.Cast<Transform>().Where(t=>t.name.StartsWith("Bekleyen yangın odağı")).ToArray();
                if(pending.Length!=3)throw new InvalidOperationException(preview.name+" "+pending.Length);
                var data=new SerializedObject(manager);var fires=data.FindProperty("fires");fires.arraySize=Flames[s].Length;
                data.FindProperty("extinguishSeconds").floatValue=new[]{2.5f,2.0f,3.4f}[s];
                data.FindProperty("aimPlaneHeight").floatValue=Flames[s][0].y+.2f;
                data.ApplyModifiedPropertiesWithoutUndo();
                var active=phaseGraph.Binary<And>(currentPhase,phaseGraph.Binary<Equal>(stageNumber,stage));
                for(int j=0;j<3;j++)
                {
                    var target=root.Find("Alev odağı "+stage+" "+j);
                    var hit=target.GetComponent<Collider>();bool keep=j<Flames[s].Length;
                    Switch(target.gameObject,keep);hit.enabled=keep;EditorUtility.SetDirty(hit);
                    var steam=world.Find("Sönünce kalan buhar · "+target.name);
                    if(steam){Switch(steam.gameObject,keep);if(keep)Pose(steam,Flames[s][j]+Vector3.up*.20f);}
                    var origin=OldCenters[s]+new Vector3((j-1)*.64f,0,(j%2)*.5f);
                    var rec=flow.GetComponents<ScriptMachine>().FirstOrDefault(m=>m.graph.title=="Tam sönen odağı kaydet · "+stage+" / "+j);
                    if(rec){rec.enabled=keep;EditorUtility.SetDirty(rec);}
                    Switch(pending[j].gameObject,false);
                    if(!keep)continue;
                    var position=Flames[s][j];
                    Pose(target,position);Pose(pending[j],position);
                    float scale=s==2?.78f:s==0?1.7f:1.45f;
                    target.localScale=Vector3.one*scale;pending[j].localScale=Vector3.one*scale;
                    moved[Key(origin)]=position;
                    foreach(var spot in new[]{target,pending[j]})
                    {
                        if(s==2)
                        {
                            var flame=spot.Find("Yangın sunumu/Alev dilleri");
                            foreach(var ps in flame.GetComponentsInChildren<ParticleSystem>(true))
                            {
                                var settings=ps.main;
                                settings.startSizeY=new ParticleSystem.MinMaxCurve(.095f,.19f);
                                settings.startSizeX=new ParticleSystem.MinMaxCurve(.14f,.23f);
                            }
                        }
                        var fuel=spot.Find("Yangın sunumu/Yanan malzeme");
                        if(fuel)foreach(var r in fuel.GetComponentsInChildren<Renderer>(true))r.enabled=false;
                        var parcel=spot.Find("Parcel");if(parcel)Switch(parcel.gameObject,false);
                        foreach(string n in new[]{"Yanık zemin","Hedefte kalan ıslak iz"})
                        {var d=spot.Find("Yangın sunumu/"+n);if(d&&d.GetComponent<Renderer>())d.GetComponent<Renderer>().enabled=false;}
                    }
                    if(s==2)
                    {
                        var cinders=art.Embers(area,At(41.20f,-20.02f,.422f));
                        var heat=target.Find("Söndürme ilerlemesi");
                        var glowing=phaseGraph.Binary<And>(active,phaseGraph.Get(typeof(GameObject),"activeSelf",heat.gameObject));
                        path=phaseGraph.Active(path,cinders.gameObject,glowing);
                    }
                    path=phaseGraph.Active(path,pending[j].gameObject,active);
                }
                var wet=world.Find("Söndürülmüş ıslak alan "+stage);Pose(wet,At(Flames[s].Average(v=>v.x),Flames[s][0].z,.020f));
                wet.localScale=new Vector3(s==1?2.75f:1.5f,.003f,s==1?1.11f:.88f);
                var damp=AssetDatabase.LoadAssetAtPath<Material>("Assets/YanYana/Art/Materials/FirefighterWetGround.mat");
                if(damp)
                {
                    var trace=wet.GetComponent<MeshRenderer>();
                    trace.sharedMaterial=damp;
                    trace.enabled=true;
                }
                var view=find("Yakından incele · fire"+stage).GetComponent<CinemachineCamera>();
                var mid=Flames[s].Aggregate(Vector3.zero,(a,b)=>a+b)/Flames[s].Length;
                FrameFireStage(view,s,mid);
                moved[Key(OldCenters[s]+Vector3.forward*2.2f)]=Stands[s];
                moved[Key(OldCenters[s]+Vector3.up*.5f)]=mid+Vector3.up*.24f;
            }
            var oldPump=At(-3.3f,-15.5f,.10f);var coupling=world.Find("İdil’in hortum bağlantısı");
            var previousPump=coupling.position;
            Pose(coupling,Pump);
            var fixedPump=YanYanaMeydanArt.Group(area,"Aracın sabit pompa takımı",Pump);
            foreach(string part in new[]{"CouplingStation","Pompanın bağlantı ucu/CouplingSocket","Su vanası/CouplingWheel"})
            {
                var original=coupling.Find(part);
                var duplicate=Object.Instantiate(original,original.parent,false);
                duplicate.SetParent(fixedPump,true);duplicate.name=original.name;
            }
            var pumpClosed=phaseGraph.Negate(phaseGraph.Get(typeof(GameObject),"activeSelf",coupling.gameObject));
            phaseGraph.Active(path,fixedPump.gameObject,pumpClosed);
            phaseGraph.Dirty();
            var hoseView=find("Yakından incele · hose");
            Pose(hoseView,Pump+new Vector3(.32f,.93f,.73f));
            hoseView.LookAt(Pump+new Vector3(.014f,.031f,.012f),Vector3.up);
            var pumpCamera=hoseView.GetComponent<CinemachineCamera>();
            var pumpLens=pumpCamera.Lens;pumpLens.ModeOverride=LensSettings.OverrideModes.Perspective;pumpLens.FieldOfView=48;pumpCamera.Lens=pumpLens;
            moved[Key(At(34.15f,-12.65f))]=YardStart;
            Pose(find("Street_FireFocus"),Flames[1][0]);
            moved[Key(At(2,-13.8f))]=SafeWait;
            foreach(var before in new[]{oldPump,previousPump})
                foreach(var offset in new[]{new Vector3(0,.02f,.026f),new Vector3(-.2f,.02f,-.15f),Vector3.up*.02f})
                    moved[Key(before+offset)]=Pump+offset;
            var main=flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Kesintisiz macera · gerçek nesne durumları");
            var g=new YanYanaGraphAuthor(main);
            if(!Variables.Object(flow).IsDefined("Atölyede görev devri"))
            {
                foreach(var ev in g.Graph.units.OfType<CustomEvent>().Where(e=>new[]{"PrepareHose","AdvanceFire"}.Contains(YanYanaActivityPresentation.Constant(e.name) as string)).ToArray())
                {
                    var edge=g.Graph.controlConnections.First(c=>c.source==ev.trigger);var destination=edge.destination;
                    g.Graph.controlConnections.Remove(edge);
                    var position=g.Get(typeof(Transform),"position",actor);
                    var outside=g.Binary<Less>(g.Get(typeof(Vector3),"x",position),28f);
                    var spawn=g.Choose(outside,YardStart,position);
                    var step=g.Do(ev.trigger,typeof(StoryPlayerMovement),"Warp",mover,new[]{typeof(Vector3)},spawn);
                    g.Link(step,destination);
                }
                g.Initial("Atölyede görev devri",true);g.Dirty();
            }
            var label=find("Kalan odak").GetComponent<TMP_Text>();
            if(label)label.text="Rampa";
            var chapters=new[]{("palet","İdil: Yükleme paleti tutuşmuş. Suyu paletin üzerinde tut."),("raf","İdil: Alevler rafın iki ucunda. Suyu bir uçtan diğerine gezdir."),("kor","İdil: Kasada köz kalmış. Sönünceye kadar suyu üzerinde tut.")};
            foreach(var line in g.Graph.units.OfType<SetMember>())
            {
                var previous=YanYanaActivityPresentation.Constant(line.input) as string;
                if(previous==null||(!previous.Contains("Hortum bende")&&!previous.Contains("Her odağı dikkatle")))continue;
                string dialogue=null;
                IUnit current=line;
                for(int i=0;i<12 && current!=null && dialogue==null;i++)
                {
                    current=g.Graph.controlConnections.FirstOrDefault(e=>e.destination.unit==current)?.source.unit;
                    if(!(current is SetMember setter) || !(YanYanaActivityPresentation.Constant(setter.input) is string goal))continue;
                    if(goal.StartsWith("Soldaki"))goal="palet";
                    else if(goal.StartsWith("Yeni konumdan"))goal="raf";
                    else if(goal.StartsWith("Arka bölümü"))goal="kor";
                    dialogue=chapters.FirstOrDefault(chapter=>goal.IndexOf(chapter.Item1,StringComparison.OrdinalIgnoreCase)>=0).Item2;
                }
                if(dialogue==null)continue;
                // Text and its following speech event must deliver the same line.
                current=line;
                for(int i=0;i<8 && current!=null;i++)
                {
                    foreach(var input in current.valueInputs.Where(input=>Equals(YanYanaActivityPresentation.Constant(input),previous)))
                    {
                        if(input.hasValidConnection && input.connection.source.unit is Literal literal)literal.value=dialogue;
                        else input.unit.defaultValues[input.key]=dialogue;
                    }
                    if(current is TriggerCustomEvent)break;
                    current=g.Graph.controlConnections.FirstOrDefault(e=>e.source.unit==current)?.destination.unit;
                }
            }
            g.Dirty();
        }
        static void UpdateGraphConstants(GameObject[] roots,Dictionary<Vector3Int,Vector3> moved)
        {
            var strings=new Dictionary<string,string>{
                {"İdil: Siz güvenli noktada kalın. Müdahaleyi ekibimiz yapacak.","İdil: Atölyenin yükleme avlusundan ihbar geldi. Siz Eren’le meydanda kalın. Ben araçtaki ekibe geçiyorum."},
                {"İdil ile yeni konuma ilerle","İdil yükleme avlusunda konum alıyor"},
                {"Soldaki yangın odaklarını kontrol et","Yanan paleti söndür"},{"Rampadaki paleti söndür","Yanan paleti söndür"},
                {"Yeni konumdan kalan alevlere ulaş","Kereste rafını söndür"},{"Suyu rafın iki ucuna gezdir","Kereste rafını söndür"},
                {"Arka bölümü son kez kontrol et","Son koru soğut"},{"Artık kasasındaki son koru soğut","Son koru soğut"},
                {"Suyu alevin tabanına yönlendir","Basılı tut ve suyu yanan malzemenin üzerinde gezdir"},
                {"İdil: Yeni konumdayız. Her odağı dikkatle kontrol edelim.","İdil: Avlu boşaltıldı. Hortum bende."},
                {"İdil: Önce bağlantıyı oturtalım. Sonra vanayı çevirelim.","İdil: Aracın pompasındayız. Hortumu çıkışa tak, sonra vanayı çevir."},
                {"İdil: Kontrol tamam. Yardım noktasına güvenli geçişi izleyin.","İdil: Avlu ekibimizin kontrolünde. Ada, meydandaki Bora sizi bekliyor."},
                {"1/3 · ","Rampa · "},{"2/3 · ","Kereste · "},{"3/3 · ","Soğutma · "}
            };
            foreach(var machine in roots.SelectMany(r=>r.GetComponentsInChildren<ScriptMachine>(true)).Where(m=>m.graph!=null))
            {
                bool changed=false;
                object Remap(object value)
                {
                    if(value is string str && strings.TryGetValue(str,out var replacement))return replacement;
                    if(value is Vector3 point)
                    {
                        if(moved.TryGetValue(Key(point),out var to))return to;
                        if(machine.name.StartsWith("Bilgi parçası ") && Vector2.Distance(new Vector2(point.x,point.z),new Vector2(6,-23.15f))<1.2f)
                            return point+Tents[2]-OldTents[2];
                    }
                    if(machine.name=="Su vanası" && value is float coordinate)
                    {
                        if(Mathf.Abs(coordinate+3.11f)<.001f || Mathf.Abs(coordinate-33.29f)<.001f)return Pump.x+.19f;
                        if(Mathf.Abs(coordinate+15.35f)<.001f || Mathf.Abs(coordinate+11.95f)<.001f)return Pump.z+.15f;
                    }
                    return value;
                }
                foreach(var unit in machine.graph.units)
                {
                    if(unit is Literal l){var before=l.value;var after=Remap(before);if(!Equals(before,after)){l.value=after;changed=true;}}
                    foreach(var k in unit.defaultValues.Keys.ToArray())
                    {
                        var before=unit.defaultValues[k];var after=Remap(before);
                        if(Equals(before,after))continue;unit.defaultValues[k]=after;changed=true;
                    }
                }
                if(changed)EditorUtility.SetDirty(machine);
            }
        }
    }
}

