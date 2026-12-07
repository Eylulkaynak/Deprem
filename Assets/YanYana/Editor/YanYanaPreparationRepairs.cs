// Editor-only migration. Gameplay is authored as native scene objects and Visual Scripting.
using System;
using System.Collections.Generic;

using System.Linq;
using TMPro;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace YanYana.Editor
{
    public static class YanYanaPreparationRepairs
    {
        const string Version = "PreparationRepairs20261013";
        static T[] All<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        static Transform Find(string name) => All<Transform>().Single(t => t.name == name && t.gameObject.scene == SceneManager.GetActiveScene() && (name!="Ada" || t.parent!=null && t.parent.name.StartsWith("03 Karakterler")));
        static GameObject Flow => SceneManager.GetActiveScene().GetRootGameObjects().Single(o => o.name.StartsWith("01 Akış"));
        static object Constant(ValueInput p) => p.hasValidConnection && p.connection.source.unit is Literal l ? l.value : p.unit.defaultValues.TryGetValue(p.key, out var v) ? v : null;
        static ValueOutput Eq(YanYanaGraphAuthor g, object a, object b) => g.Binary<Equal>(a,b);
        static ValueOutput And(YanYanaGraphAuthor g, object a, object b) => g.Binary<And>(a,b);
        static ValueOutput Or(YanYanaGraphAuthor g, object a, object b) => g.Binary<Or>(a,b);
        static ValueOutput Select(YanYanaGraphAuthor g, object c, object a, object b) { var s=g.Add(new SelectUnit());g.Bind(s.condition,c);g.Bind(s.ifTrue,a);g.Bind(s.ifFalse,b);return s.selection; }
        static ValueOutput Add(YanYanaGraphAuthor g, object a, object b) => g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},a,b).result;
        static ValueOutput Mul(YanYanaGraphAuthor g, object a, object b) => g.Call(typeof(Vector3),"op_Multiply",null,new[]{typeof(Vector3),typeof(float)},a,b).result;
        static ValueOutput V3(YanYanaGraphAuthor g, object x, object y, object z) => Add(g,Add(g,Mul(g,Vector3.right,x),Mul(g,Vector3.up,y)),Mul(g,Vector3.forward,z));
        static ValueOutput Clamp(YanYanaGraphAuthor g, object x, float min, float max) => g.Call(typeof(Mathf),"Clamp",null,new[]{typeof(float),typeof(float),typeof(float)},x,min,max).result;
        static ValueOutput At(YanYanaGraphAuthor g, string work) => And(g,And(g,Eq(g,g.Var("Workspace",Flow),work),Eq(g,g.Var("Busy",Flow),false)),Eq(g,g.Var("Paused",Flow),false));
        static void Rebind(YanYanaGraphAuthor g, ValueInput input, object value) { foreach(var c in g.Graph.valueConnections.Where(c=>c.destination==input).ToArray())g.Graph.valueConnections.Remove(c);g.Bind(input,value); }
        static Bounds BoundsOf(Transform t) { var rr=t.GetComponentsInChildren<Renderer>(true); var b=rr[0].bounds;foreach(var r in rr)b.Encapsulate(r.bounds);return b; }
        static GameObject Group(string name, Transform parent, Vector3 position) { var go=new GameObject(name);go.transform.SetParent(parent,false);go.transform.position=position;return go; }
        static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/YanYana/Art/Materials/"+name+".mat") ?? All<Renderer>().SelectMany(r=>r.sharedMaterials).First(m=>m && m.name==name);
        static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material material, bool hit=false)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.position=position;go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=material;
            if(!hit)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());return go;
        }

        [MenuItem("Tools/Yan Yana/Art/Repair Preparation Interactions")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying || SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Adventure must be open in Edit mode.");
            if(Variables.Object(Flow).IsDefined(Version)) { Debug.Log("Preparation repair migration already applied.");return; }
            if(SceneManager.GetActiveScene().isDirty)throw new InvalidOperationException("Save the current authored scene before applying preparation repairs.");
            try
            {
                // The following sibling must yield when the player turns around a furniture corner.
                Find("Ada").GetComponent<NavMeshAgent>().avoidancePriority=30;
                SupportMap(); BoundSupplies(); FoldBlanket(); CarryCamera(); GuideTargets(); ClearCloseUps();
            }
            catch { EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);throw; }
            Variables.Object(Flow).Set(Version,true);EditorUtility.SetDirty(Flow.GetComponent<Variables>());
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
            Debug.Log("Preparation repaired: map support, bounded supplies, exact cues, carry camera and two real blanket folds.");
        }

        static void SupportMap()
        {
            var board=Find("Harita tahtası");
            if((board.parent.position-YanYanaSalonLayout.MapOrigin).sqrMagnitude<.0001f)return;
            var b=BoundsOf(board);var support=Group("Harita masasının yere basan desteği",board.parent.parent,b.center);
            float floor=.015f, top=b.min.y;var wood=board.GetComponent<Renderer>().sharedMaterial;
            foreach(float x in new[]{b.min.x+.065f,b.max.x-.065f})foreach(float z in new[]{b.min.z+.065f,b.max.z-.065f})
                Box("Harita masası ayağı",support.transform,new Vector3(x,(top+floor)*.5f,z),new Vector3(.075f,top-floor,.075f),wood);
            foreach(float z in new[]{b.min.z+.065f,b.max.z-.065f})Box("Harita masası kuşağı",support.transform,new Vector3(b.center.x,top-.085f,z),new Vector3(b.size.x-.055f,.17f,.045f),wood);
            var collider=support.AddComponent<BoxCollider>();collider.center=new Vector3(0,(floor+top)*.5f-b.center.y,0);collider.size=new Vector3(b.size.x,top-floor,b.size.z);
            var obstacle=support.AddComponent<NavMeshObstacle>();obstacle.shape=NavMeshObstacleShape.Box;obstacle.center=collider.center;obstacle.size=collider.size;obstacle.carving=true;
        }

        static void BoundSupplies()
        {
            foreach(string key in new[]{"Water","Food"})
            {
                var root=Find("Ambalaj incelemesi · "+key);var bounds=BoundsOf(root.Find("Temiz karşılaştırma yüzeyi"));
                foreach(var t in root.Cast<Transform>().Where(t=>t.name.StartsWith("İncelenen ")))
                {
                    var machine=t.GetComponent<ScriptMachine>();Undo.RecordObject(machine,"Keep inspected supplies on their work surface");var g=new YanYanaGraphAuthor(machine);
                    // A rotation-invariant radius keeps the entire visible package on the mat.
                    var b=BoundsOf(t);float radius=Mathf.Sqrt(b.extents.x*b.extents.x+b.extents.z*b.extents.z)+.006f;
                    foreach(var set in g.Graph.units.OfType<SetMember>().Where(s=>s.member.name=="position" && Constant(s.target) as Transform==t && s.input.hasValidConnection && !(s.input.connection.source.unit is Literal)).ToArray())
                    {
                        var point=set.input.connection.source;
                        Rebind(g,set.input,V3(g,Clamp(g,g.Get(typeof(Vector3),"x",point),bounds.min.x+radius,bounds.max.x-radius),t.position.y,Clamp(g,g.Get(typeof(Vector3),"z",point),bounds.min.z+radius,bounds.max.z-radius)));
                    }
                    g.Dirty();
                }
            }
        }

        static void CarryCamera()
        {
            var camera=Group("Çantayla yürü · görünen ayak izleri",Find("Ada ile odada gezin").parent,Vector3.zero).AddComponent<CinemachineCamera>();
            camera.Priority=19;var lens=camera.Lens;lens.ModeOverride=LensSettings.OverrideModes.Perspective;lens.FieldOfView=56;lens.NearClipPlane=.04f;camera.Lens=lens;
            var g=new YanYanaGraphAuthor(Flow,"Taşıma denemesinde sıradaki ayak izi ve Ada aynı kadrajda");
            var active=And(g,And(g,Eq(g,g.Var("Phase",Flow),0),Eq(g,g.Var("BagCarryActive",Flow),1)),Eq(g,g.Var("Workspace",Flow),""));
            var path=g.Active(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,camera.gameObject,active);
            // The camera remains inside the apartment and looks down the short walking route.
            var ada=g.Get(typeof(Transform),"position",Find("Ada"));
            var target=Select(g,Eq(g,g.Var("BagCarryStep",Flow),0),Find("Çanta taşıma adımı 0").position,Find("Çanta taşıma adımı 1").position);
            var focus=g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},ada,target,.50f).result;
            path=g.Set(path,typeof(Transform),"position",camera.transform,Add(g,focus,new Vector3(0,5.8f,-.65f)));
            g.Do(path,typeof(Transform),"LookAt",camera.transform,new[]{typeof(Vector3)},Add(g,focus,Vector3.up*.25f));g.Dirty();camera.gameObject.SetActive(false);
        }

        static ValueOutput PointerPlane(YanYanaGraphAuthor g, ValueOutput data, float height)
        {
            var pos=g.Get(typeof(PointerEventData),"position",data);
            var ray=g.Call(typeof(Camera),"ScreenPointToRay",Camera.main,new[]{typeof(Vector3)},V3(g,g.Get(typeof(Vector2),"x",pos),g.Get(typeof(Vector2),"y",pos),0f)).result;
            var distance=g.Binary<ScalarDivide>(g.Binary<ScalarSubtract>(height,g.Get(typeof(Vector3),"y",g.Get(typeof(Ray),"origin",ray))),g.Get(typeof(Vector3),"y",g.Get(typeof(Ray),"direction",ray)));
            return g.Call(typeof(Ray),"GetPoint",ray,new[]{typeof(float)},distance).result;
        }

        static void FoldBlanket()
        {
            var item=Find("Odada bulunacak · Blanket");var old=item.GetComponent<ScriptMachine>();var oldGraph=new YanYanaGraphAuthor(old);
            var collected=old.graph.units.OfType<SetVariable>().Single(v=>Constant(v.name) as string=="Found.Blanket");
            foreach(var c in old.graph.controlConnections.Where(c=>c.destination==collected.assign).ToArray()) { old.graph.controlConnections.Remove(c);oldGraph.Send(c.source,Flow,"OpenBlanket"); } oldGraph.Dirty();
            var pad=BoundsOf(Find("Düzenleme bezi"));var center=new Vector3(2.50f,pad.max.y+.007f,-3.03f);
            var root=Group("İki kez katlanan battaniye",Find("04 Etkileşimler — nesnelerin gerçek davranışları"),center);
            var second=Group("Battaniye ikinci kat menteşesi",root.transform,center+Vector3.up*.018f);
            var firstBack=Group("Battaniye ilk kat arka",root.transform,center+Vector3.up*.006f);
            var firstFront=Group("Battaniye ilk kat ön",second.transform,center+Vector3.up*.006f);
            var cloth=Mat("YY_mustard");var seam=Mat("YY_cream");
            foreach(bool front in new[]{false,true})foreach(bool left in new[]{false,true})
            {
                Transform parent=left?(front?firstFront.transform:firstBack.transform):(front?second.transform:root.transform);
                Vector3 at=center+new Vector3(left?-.18f:.18f,0,front?-.16f:.16f);
                var panel=Box("Battaniye kumaşı",parent,at,new Vector3(.36f,.012f,.32f),cloth);
                Box("Battaniye kenar dikişi",parent,at+new Vector3(left?-.169f:.169f,.0065f,0),new Vector3(.012f,.001f,.32f),seam);
                foreach(float face in new[]{-.0065f,.0065f})foreach(float stripe in new[]{-.117f,-.103f,.103f,.117f})
                    Box("Battaniye dokuma çizgisi",parent,at+new Vector3(0,face,stripe),new Vector3(.36f,.001f,.004f),seam);
            }
            var firstHandle=Box("Battaniye sol köşesi",firstBack.transform,center+new Vector3(-.325f,.018f,.14f),new Vector3(.060f,.020f,.090f),Mat("YY_coral"),true);
            var secondHandle=Box("Battaniye alt köşesi",second.transform,center+new Vector3(.18f,.030f,-.285f),new Vector3(.090f,.020f,.060f),Mat("YY_coral"),true);
            var target1=Box("Battaniye ilk kat hedefi",root.transform,center+new Vector3(.325f,.040f,.14f),new Vector3(.067f,.010f,.090f),Mat("YY_teal"));
            var target2=Box("Battaniye ikinci kat hedefi",root.transform,center+new Vector3(.18f,.060f,.285f),new Vector3(.090f,.010f,.067f),Mat("YY_teal"));
            var shot=Group("Yakından incele · blanket",Find("Ada ile odada gezin").parent,center+new Vector3(0,1.75f,-.65f)).AddComponent<CinemachineCamera>();
            shot.transform.LookAt(center);shot.Priority=20;var lens=shot.Lens;lens.ModeOverride=LensSettings.OverrideModes.Perspective;lens.FieldOfView=47;lens.NearClipPlane=.03f;shot.Lens=lens;
            var g=new YanYanaGraphAuthor(Flow,"Battaniyeyi iki yönde gerçekten katla");g.Initial("BlanketFoldStep",0);
            var show=g.Add(new Unity.VisualScripting.Update());var inWork=Eq(g,g.Var("Workspace",Flow),"blanket");var p=g.Active(show.trigger,root,inWork);p=g.Active(p,shot.gameObject,inWork);
            p=g.Active(p,firstHandle,Eq(g,g.Var("BlanketFoldStep",Flow),0));p=g.Active(p,target1,Eq(g,g.Var("BlanketFoldStep",Flow),0));
            p=g.Active(p,secondHandle,Eq(g,g.Var("BlanketFoldStep",Flow),1));g.Active(p,target2,Eq(g,g.Var("BlanketFoldStep",Flow),1));
            var open=g.Event("OpenBlanket");p=g.Send(open.trigger,Flow,"CapturePhysicalSnapshot","blanket");g.Send(p,Flow,"OpenWork","blanket","Battaniyeyi iki kez katla","Kırmızı köşeyi yeşil köşeye götür.");
            var work=g.Event("OpenWork",true,3);var choice=g.Branch(work.trigger,Eq(g,work.argumentPorts[0],"blanket"));p=g.Send(choice.ifTrue,Flow,"RestoreBlanketFolds");p=g.Send(p,Flow,"RestorePacking");p=g.Wait(p,.80f);g.SetVar(p,"Busy",false,Flow);
            var restore=g.Event("RestorePhysicalObjects");g.Send(restore.trigger,Flow,"RestoreBlanketFolds");var apply=g.Event("RestoreBlanketFolds");
            p=g.Set(apply.trigger,typeof(Transform),"localEulerAngles",firstBack.transform,V3(g,0f,0f,Select(g,g.Binary<GreaterOrEqual>(g.Var("BlanketFoldStep",Flow),1),-180f,0f)));
            p=g.Set(p,typeof(Transform),"localEulerAngles",firstFront.transform,V3(g,0f,0f,Select(g,g.Binary<GreaterOrEqual>(g.Var("BlanketFoldStep",Flow),1),-180f,0f)));
            g.Set(p,typeof(Transform),"localEulerAngles",second.transform,V3(g,Select(g,g.Binary<GreaterOrEqual>(g.Var("BlanketFoldStep",Flow),2),180f,0f),0f,0f));
            FoldHandle(firstHandle,0,center,firstBack.transform,firstFront.transform);FoldHandle(secondHandle,1,center,second.transform);
            var done=g.Event("FinishBlanket",true);p=g.Wait(done.trigger,.65f);p=g.SetVar(p,"Found.Blanket",1,Flow);p=g.Active(p,item.gameObject,false);p=g.Send(p,Flow,"RestorePacking");p=g.Send(p,Flow,"CommitCheckpoint");g.Send(p,Flow,"Explore");g.Dirty();
            RegisterBlanketPersistence();root.SetActive(false);shot.gameObject.SetActive(false);
        }

        static void FoldHandle(GameObject handle,int stage,Vector3 center,params Transform[] hinges)
        {
            var g=new YanYanaGraphAuthor(handle,"Köşeyi tut, kat boyunca sürükle ve karşı kenarda bırak");g.Initial("Held",false);g.Initial("Finger",-999);g.Initial("Progress",0f);g.Initial("Cross",0f);
            object Allowed() => And(g,At(g,"blanket"),Eq(g,g.Var("BlanketFoldStep",Flow),stage));
            var down=g.Add(new OnPointerDown());g.Bind(down.target,handle);var ready=g.Branch(down.trigger,And(g,Allowed(),Eq(g,g.Var("Dragging",Flow),false)));
            var p=g.SetVar(ready.ifTrue,"Held",true);p=g.SetVar(p,"Finger",g.Get(typeof(PointerEventData),"pointerId",down.data));g.SetVar(p,"Dragging",true,Flow);
            var drag=g.Add(new OnDrag());g.Bind(drag.target,handle);var own=And(g,g.Var("Held"),Eq(g,g.Var("Finger"),g.Get(typeof(PointerEventData),"pointerId",drag.data)));
            ready=g.Branch(drag.trigger,And(g,Allowed(),own));var point=PointerPlane(g,drag.data,center.y+.03f);
            var axis=g.Binary<ScalarSubtract>(g.Get(typeof(Vector3),stage==0?"x":"z",point),stage==0?center.x:center.z);
            var progress=Clamp(g,g.Binary<ScalarDivide>(g.Binary<ScalarSubtract>(axis,stage==0?-.325f:-.285f),stage==0?.650f:.570f),0f,1f);
            p=g.SetVar(ready.ifTrue,"Progress",progress);p=g.SetVar(p,"Cross",g.Call(typeof(Mathf),"Abs",null,new[]{typeof(float)},g.Binary<ScalarSubtract>(g.Get(typeof(Vector3),stage==0?"z":"x",point),stage==0?center.z+.14f:center.x+.18f)).result);
            foreach(var hinge in hinges)p=g.Set(p,typeof(Transform),"localEulerAngles",hinge,stage==0?V3(g,0f,0f,g.Binary<ScalarMultiply>(progress,-180f)):V3(g,g.Binary<ScalarMultiply>(progress,180f),0f,0f));
            var end=g.Add(new OnEndDrag());g.Bind(end.target,handle);ready=g.Branch(end.trigger,And(g,Allowed(),And(g,g.Var("Held"),Eq(g,g.Var("Finger"),g.Get(typeof(PointerEventData),"pointerId",end.data)))));
            p=g.SetVar(ready.ifTrue,"Held",false);p=g.SetVar(p,"Dragging",false,Flow);var good=g.Branch(p,And(g,g.Binary<GreaterOrEqual>(g.Var("Progress"),.93f),g.Binary<Less>(g.Var("Cross"),.15f)));
            p=g.SetVar(good.ifTrue,"BlanketFoldStep",stage+1,Flow);p=g.Send(p,Flow,"RestoreBlanketFolds");p=g.Send(p,Flow,"CommitCheckpoint");if(stage==1)g.Send(p,Flow,"FinishBlanket");g.Send(good.ifFalse,Flow,"RestoreBlanketFolds");
            var up=g.Add(new OnPointerUp());g.Bind(up.target,handle);ready=g.Branch(up.trigger,And(g,g.Var("Held"),Eq(g,g.Get(typeof(PointerEventData),"dragging",up.data),false)));p=g.SetVar(ready.ifTrue,"Held",false);g.SetVar(p,"Dragging",false,Flow);
            var reset=new YanYanaGraphAuthor(Flow,"Katlama tutuşunu bırak · "+stage);p=reset.SetVar(reset.Event("RestorePhysicalObjects").trigger,"Held",false,handle);reset.Dirty();g.Dirty();
        }

        static void RegisterBlanketPersistence()
        {
            foreach(var machine in Flow.GetComponents<ScriptMachine>())
            {
                var g=new YanYanaGraphAuthor(machine);bool changed=false;
                foreach(var unit in g.Graph.units.OfType<ForEach>())if(Constant(unit.collection) is List<string> keys && keys.Contains("Found.Blanket") && !keys.Contains("BlanketFoldStep")) { keys.Add("BlanketFoldStep");changed=true; }
                foreach(var e in g.Graph.units.OfType<BoltUnityEvent>().Where(e=>Constant(e.name) as string=="NewPhysical").ToArray())
                {
                    var connections=g.Graph.controlConnections.Where(c=>c.source==e.trigger).ToArray();foreach(var c in connections)g.Graph.controlConnections.Remove(c);
                    var p=g.SetVar(e.trigger,"BlanketFoldStep",0,Flow);p=g.Do(p,typeof(PlayerPrefs),"SetInt",null,new[]{typeof(string),typeof(int)},"Deprem.YanYana.v1.snapshot.blanket.exists",0);foreach(var c in connections)g.Link(p,c.destination);changed=true;
                }
                foreach(var sw in g.Graph.units.OfType<SwitchOnString>().Where(s=>s.options.Contains("supplyWater") && s.selector.hasValidConnection && s.selector.connection.source.unit is GetVariable v && Constant(v.name) as string=="SavedWorkspace").ToArray())
                {
                    sw.options.Add("blanket");sw.Define();g.Send(sw.branches.Single(b=>b.Key=="blanket").Value,Flow,"OpenBlanket");changed=true;
                }
                if(changed)g.Dirty();
            }
        }

        static void ClearCloseUps()
        {
            var machine=Flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Yakından çanta incelerken bedenler nesneyi kapatmaz");var g=new YanYanaGraphAuthor(machine);
            var work=g.Var("Workspace",Flow);var hidden=Or(g,Eq(g,work,"supplyWater"),Or(g,Eq(g,work,"supplyFood"),Eq(g,work,"blanket")));
            foreach(var set in g.Graph.units.OfType<SetMember>().Where(s=>s.member.name=="enabled" && Constant(s.target) is Renderer).ToArray())
                Rebind(g,set.input,And(g,set.input.connection.source,Eq(g,hidden,false)));
            g.Dirty();
            foreach(var owner in Flow.GetComponents<ScriptMachine>())
            {
                var a=new YanYanaGraphAuthor(owner);bool changed=false;
                foreach(var call in a.Graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="SetActive" && Constant(u.target) is GameObject o &&
                    (o.name.StartsWith("Yerleşim ·") || o.name=="Çantanın gerçek yerleşim alanı" || o.name=="Çantanın kapanan dış yüzü" || o.name=="Çantayı kapatma tokası")).ToArray())
                {
                    var input=call.inputParameters[0];object prior=input.hasValidConnection?input.connection.source:Constant(input);
                    Rebind(a,input,And(a,prior,Eq(a,Eq(a,a.Var("Workspace",Flow),"blanket"),false)));changed=true;
                }
                if(changed)a.Dirty();
            }
            var panel=new GameObject("KKTC_Battaniye açıklaması",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));panel.transform.SetParent(Find("Kısa konuşma"),false);
            var rect=(RectTransform)panel.transform;rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(12,6);rect.offsetMax=new Vector2(-12,-6);
            var background=panel.GetComponent<Image>();background.color=new Color(1f,.969f,.867f);background.raycastTarget=false;
            var label=new GameObject("KKTC_Battaniye yönergesi",typeof(RectTransform),typeof(TextMeshProUGUI));label.transform.SetParent(panel.transform,false);
            var text=label.GetComponent<TextMeshProUGUI>();text.font=Find("KKTC_Preparation_action").GetComponent<TMP_Text>().font;text.fontSize=25;text.enableAutoSizing=true;text.fontSizeMin=18;text.fontSizeMax=25;text.alignment=TextAlignmentOptions.MidlineLeft;text.color=new Color(.12f,.24f,.23f);text.raycastTarget=false;
            var tr=(RectTransform)label.transform;tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;tr.offsetMin=new Vector2(15,0);tr.offsetMax=new Vector2(-15,0);
            var ui=new YanYanaGraphAuthor(Flow,"Katlama yönergesi görünür kumaşı tarif eder");var p=ui.Active(ui.Add(new Unity.VisualScripting.LateUpdate()).trigger,panel,Eq(ui,ui.Var("Workspace",Flow),"blanket"));
            ui.Set(p,typeof(TMP_Text),"text",text,Select(ui,Eq(ui,ui.Var("BlanketFoldStep",Flow),2),"Katlandı. Çantaya hazır.","Kırmızı köşeyi yeşile sürükle."));ui.Dirty();panel.SetActive(false);
        }

        static void GuideTargets()
        {
            var g=new YanYanaGraphAuthor(Flow,"Hazırlıkta el işareti gerçek tutamağın üstünde");var work=g.Var("Workspace",Flow);
            object targeted=Or(g,Eq(g,work,"radio"),Or(g,Eq(g,work,"bagfit"),Or(g,Eq(g,work,"supplyWater"),Or(g,Eq(g,work,"supplyFood"),Eq(g,work,"blanket")))));
            targeted=Or(g,targeted,And(g,Eq(g,work,""),Eq(g,g.Var("IntroDone",Flow),1)));
            var ready=And(g,Eq(g,g.Var("Phase",Flow),0),And(g,And(g,targeted,Eq(g,g.Var("Busy",Flow),false)),Eq(g,g.Var("Paused",Flow),false)));
            var branch=g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,ready);var cue=Find("On saniyede dikkat, yirmi beşte hareket");var path=g.Active(branch.ifTrue,cue.gameObject,true);
            object Pos(string name) => g.Get(typeof(Transform),"position",Find(name));
            object target=Select(g,Eq(g,g.Var("BagCarryStep",Flow),0),Pos("Çanta taşıma adımı 0"),Pos("Çanta taşıma adımı 1"));
            target=Select(g,And(g,Eq(g,work,""),Eq(g,g.Var("BagCarryActive",Flow),0)),Pos("Pilli fener"),target);
            target=Select(g,Eq(g,work,"radio"),Pos("Frekans düğmesi"),target);
            target=Select(g,Eq(g,work,"bagfit"),Select(g,g.Binary<Less>(g.Var("BagZipStep",Flow),6),Pos("Çantanın sürüklenen fermuarı"),Select(g,Eq(g,g.Var("BagStrapLeft",Flow),0),Pos("Ayarlanabilir askı · Left"),Pos("Ayarlanabilir askı · Right"))),target);
            foreach(string key in new[]{"Water","Food"})target=Select(g,Eq(g,work,"supply"+key),Select(g,Eq(g,g.Var("SupplyViewed"+key,Flow),0),Pos("Ambalajı çevir · "+key),Pos("İncelenen "+key+" 1")),target);
            target=Select(g,Eq(g,work,"blanket"),Select(g,Eq(g,g.Var("BlanketFoldStep",Flow),0),Pos("Battaniye sol köşesi"),Pos("Battaniye alt köşesi")),target);
            var screen=g.Call(typeof(Camera),"WorldToScreenPoint",Camera.main,new[]{typeof(Vector3)},target).result;
            var inside=And(g,g.Call(typeof(Rect),"Contains",g.Get(typeof(Camera),"pixelRect",Camera.main),new[]{typeof(Vector3)},screen).result,g.Binary<Greater>(g.Get(typeof(Vector3),"z",screen),0f));
            // The existing picture guide already hides a scene cue with negative depth.
            path=g.Set(path,typeof(Transform),"position",cue,Select(g,inside,screen,new Vector3(-1000,-1000,-1)));
            var group=cue.GetComponent<CanvasGroup>();if(!group)group=cue.gameObject.AddComponent<CanvasGroup>();
            path=g.Set(path,typeof(CanvasGroup),"alpha",group,Select(g,And(g,inside,Eq(g,g.Get(typeof(Deprem.Accessibility.ReadingFree3D),"Enabled"),false)),1f,0f));
            g.Active(path,Find("Hareketi gösteren el").gameObject,true);
            var unrelated=g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,Eq(g,And(g,targeted,Eq(g,g.Var("Phase",Flow),0)),false));
            g.Set(unrelated.ifTrue,typeof(CanvasGroup),"alpha",group,1f);
            // Preserve the shared accessibility guide; supply exact scene cue coordinates to it.
            var label=Find("KKTC_Preparation_action").GetComponent<TMP_Text>();var original=Find("Hareket ipucu").GetComponentsInChildren<TMP_Text>(true).First(t=>!t.name.StartsWith("KKTC_"));
            var caption=g.Branch(g.Add(new Unity.VisualScripting.LateUpdate()).trigger,And(g,targeted,Eq(g,g.Var("Phase",Flow),0)));path=g.Active(caption.ifTrue,label.gameObject,true);path=g.Active(path,original.gameObject,false);
            object words=Select(g,Eq(g,work,"radio"),"Düğmeyi çevir",Select(g,Eq(g,work,"bagfit"),Select(g,g.Binary<Less>(g.Var("BagZipStep",Flow),6),"Fermuarı sarı iz boyunca sürükle","Tokayı sarı bölgeye sürükle"),Select(g,Eq(g,work,"blanket"),Select(g,Eq(g,g.Var("BlanketFoldStep",Flow),0),"Sol köşeyi sağdaki yeşile katla","Alt köşeyi üstteki yeşile katla"),"Ayak izlerine dokunarak yürü")));
            foreach(string key in new[]{"Water","Food"})words=Select(g,Eq(g,work,"supply"+key),Select(g,Eq(g,g.Var("SupplyViewed"+key,Flow),0),"Ortadaki düğmeyi sürükle","Seçtiğini yeşil alana sürükle"),words);
            words=Select(g,And(g,Eq(g,work,""),Eq(g,g.Var("BagCarryActive",Flow),0)),YanYanaTapNavigationAuthoring.PreparationHint,words);
            words=Select(g,And(g,Eq(g,work,"blanket"),Eq(g,g.Var("BlanketFoldStep",Flow),2)),"Battaniye katlandı",words);
            path=g.Set(path,typeof(TMP_Text),"text",label,words);
            g.Set(path,typeof(TMP_Text),"text",original,"Dokun");
            g.Dirty();
            YanYanaInterfaceArtDirection.GuideFreeExploration(Flow);
        }
    }
}
