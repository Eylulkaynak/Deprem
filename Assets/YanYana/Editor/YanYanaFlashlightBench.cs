using System;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

namespace YanYana.Editor
{
    internal static class YanYanaFlashlightBench
    {
        const string Art = "Assets/YanYana/Art/";
        const string CloseUp = Art + "YanYanaFlashlightRenderer.asset";
        const string Target = "FlashlightHelpTarget";
        const string Gesture = "FlashlightGesture";
        static readonly Quaternion FaceLamp = Quaternion.Euler(0,180,0);

        [MenuItem("Tools/Yan Yana/Art/Prepare the Family Flashlight")]
        public static void ApplyBatch()
        {
            var scene=EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);
            var roots=scene.GetRootGameObjects();
            var nodes=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToLookup(t=>t.name);
            Dress(roots.Single(r=>r.name.StartsWith("01 Akış")),name=>nodes[name].Single());
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new IOException("Saving the family flashlight failed.");
            AssetDatabase.SaveAssets();
            Debug.Log("Family flashlight workbench saved.");
        }

        static void HideOld(Transform root,Transform keep=null)
        {
            foreach(var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if(!r.enabled || r.transform==keep || r.name.StartsWith("Kanvas · ",StringComparison.Ordinal))continue;
                r.enabled=false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                EditorUtility.SetDirty(r);
            }
        }

        internal static void Dress(GameObject flow,Func<string,Transform> find)
        {
            var kit=new YanYanaPackingArt.Kit(Art+"Models/FamilyFlashlightBench.fbx");
            var anchor=find("Anchor_FlashlightWork");
            var origin=anchor.position+new Vector3(0,.075f,-.028f);
            var table=find("Workbench_Top").GetComponent<Renderer>().bounds.max.y;
            var shell=find("Fenerin pil yuvası ve gerçek anahtarı");
            var lid=find("Kaydırılabilir pil kapağı");
            var button=find("Gerçek açma anahtarı");
            var lens=find("Merceğin yanan yüzü");
            var card=find("Işığı görme kartı");
            var cell1=find("AA pil 1");var cell2=find("AA pil 2");
            var camera=flow.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).Single(c=>c.CompareTag("MainCamera"));
            foreach(var root in new[]{shell,lid,button,cell1,cell2,card})HideOld(root,lens);
            kit.Mesh(shell,"TorchShell",origin,FaceLamp);
            var closed=origin+new Vector3(0,.074f,.008f);
            var rest=new Vector3(origin.x+.207f,table+.068f,closed.z-.017f);
            lid.position=closed;
            var cap=lid.GetComponent<BoxCollider>();
            cap.center=new Vector3(0,-.70f,0);cap.size=new Vector3(1.05f,2.8f,.83f);
            kit.Mesh(lid,"SlidingHatch",origin,FaceLamp);
            var right=kit.Mesh(lid,"SlideRight",origin,FaceLamp).gameObject;
            var left=kit.Mesh(lid,"SlideLeft",origin,FaceLamp).gameObject;
            right.SetActive(true);left.SetActive(false);
            button.position=origin+new Vector3(0,.103f,.145f);
            button.GetComponent<BoxCollider>().size=new Vector3(2.1f,1.35f,1.06f);
            kit.Mesh(button,"CoralSwitch",origin,FaceLamp);
            kit.Mesh(button,"PowerPrint",origin,FaceLamp);
            foreach(var cell in new[]{cell1,cell2})
            {
                var g=new YanYanaGraphAuthor(cell.GetComponent<ScriptMachine>());
                var home=new Vector3(origin.x+(cell==cell1?-.223f:-.149f),table+.028f,origin.z-.060f);
                ReplaceVectors(g,cell.position,home);
                cell.position=home;
                kit.Mesh(cell,"AlkalineCell",home,FaceLamp);
                cell.GetComponent<BoxCollider>().size=new Vector3(.056f,.050f,.123f);
                DressBattery(g,flow,origin);
            }
            lens.position=origin+new Vector3(0,.041f,.3285f);
            lens.localScale=new Vector3(.173f,.0009f,.173f);
            var light=find("Fener ışığı");
            light.position=lens.position+Vector3.forward*.004f;
            var cardBase=new Vector3(origin.x+.034f,table+.001f,origin.z+.507f);
            card.position=cardBase;
            kit.Mesh(card,"LightTestCard",cardBase,FaceLamp);
            var spot=kit.Mesh(card,"LightSpot",cardBase,FaceLamp).gameObject;
            spot.SetActive(false);
            light.rotation=Quaternion.LookRotation(cardBase+new Vector3(0,.095f,.019f)-light.position);
            var tray=new Vector3(origin.x-.186f,table+.0008f,origin.z-.060f);
            kit.Mesh(find("Workbench_Top"),"BatteryCloth",tray,FaceLamp);
            var view=find("Yakından incele · flashlight").GetComponent<CinemachineCamera>();
            var angle=Quaternion.Euler(31.5f,-34,0);
            view.transform.SetPositionAndRotation(origin+new Vector3(.012f,.021f,.030f)-angle*Vector3.forward*1.35f,angle);
            var turnA=kit.Mesh(cell1,"TurnCell",cell1.position,FaceLamp).gameObject;
            var turnB=kit.Mesh(cell2,"TurnCell",cell2.position,FaceLamp).gameObject;
            turnA.SetActive(false);turnB.SetActive(false);

            ConstrainLid(flow,lid,camera,closed,rest);
            var header=new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Tezgahtaki eşya ve ilerleme"));
            var rendererSlot=RegisterCloseUpInk();
            StationHeader(header,find,cell1.gameObject,cell2.gameObject,lid.gameObject,button.gameObject,right,left,spot,lens.gameObject,camera,rendererSlot);
            ShowReversedCell(header,turnA,turnB);
            RestoreInterruptedDrag(header,lid.gameObject,cell1.gameObject,cell2.gameObject);
            DressIdleCue(flow,anchor.position);
        }

        static void Replace(YanYanaGraphAuthor g,ValueInput port,object value)
        {
            if(port.hasValidConnection)g.Graph.valueConnections.Remove(port.connection);
            g.Bind(port,value);
        }

        static void ReplaceVectors(YanYanaGraphAuthor g,Vector3 old,Vector3 current)
        {
            if(old==current)return;
            foreach(var u in g.Graph.units)
            {
                if(u is Literal lit && lit.value is Vector3 point && point==old)lit.value=current;
                foreach(var key in u.defaultValues.Where(v=>v.Value is Vector3 p && p==old).Select(v=>v.Key).ToArray())u.defaultValues[key]=current;
            }
            g.Dirty();
        }

        static ValueOutput Choose(YanYanaGraphAuthor g,object when,object yes,object no)
        {
            var value=g.Add(new SelectUnit());
            g.Bind(value.condition,when);g.Bind(value.ifTrue,yes);g.Bind(value.ifFalse,no);
            return value.selection;
        }

        static void ConstrainLid(GameObject flow,Transform lid,Camera camera,Vector3 closed,Vector3 rest)
        {
            var g=new YanYanaGraphAuthor(lid.GetComponent<ScriptMachine>());
            const string finger="FlashlightLidPointer";
            if(g.Graph.variables.IsDefined(finger))return;
            var previous=g.Graph.units.OfType<SetMember>().Where(s=>s.member.name=="position")
                .Select(s=>YanYanaActivityPresentation.Constant(s.input)).OfType<Vector3>().Distinct().OrderBy(p=>p.x).ToArray();
            ReplaceVectors(g,previous.First(),closed);ReplaceVectors(g,previous.Last(),rest);
            var move=g.Graph.units.OfType<SetMember>().Single(s=>s.member.name=="position" && s.input.hasValidConnection
                && s.input.connection.source.unit is InvokeMember call && call.member.name=="GetPoint");
            var down=g.Graph.units.OfType<OnPointerDown>().Single();
            var start=g.Graph.units.OfType<SetVariable>().Single(s=>Equals(YanYanaActivityPresentation.Constant(s.name),"Dragging") && Equals(YanYanaActivityPresentation.Constant(s.input),true));
            g.Initial(finger,-1);
            g.SetVar(start.assigned,finger,g.Get(typeof(PointerEventData),"pointerId",down.data));
            var drag=g.Graph.units.OfType<OnDrag>().Single();
            void OwnPointer(ControlInput gate,ValueOutput data)
            {
                var branch=(If)gate.unit;
                var current=branch.condition.connection.source;
                Replace(g,branch.condition,g.Binary<And>(current,g.Binary<Equal>(g.Var(finger),g.Get(typeof(PointerEventData),"pointerId",data))));
            }
            OwnPointer(drag.trigger.connection.destination,drag.data);
            var end=g.Graph.units.OfType<OnEndDrag>().Single();
            OwnPointer(end.trigger.connection.destination,end.data);
            ValueOutput ScreenX(Vector3 where)=>g.Get(typeof(Vector3),"x",g.Call(typeof(Camera),"WorldToScreenPoint",camera,new[]{typeof(Vector3)},where).result);
            ValueOutput TouchX(string key)=>g.Get(typeof(Vector2),"x",g.Get(typeof(PointerEventData),key,drag.data));
            var travel=g.Binary<ScalarSubtract>(ScreenX(rest),ScreenX(closed));
            var delta=g.Binary<ScalarSubtract>(TouchX("position"),TouchX("pressPosition"));
            var fromOpen=g.Var("FCoverOpen",flow);
            var fraction=g.Binary<ScalarSum>(fromOpen,g.Binary<ScalarDivide>(delta,travel));
            Replace(g,move.input,g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},closed,rest,fraction).result);
            var distance=g.Graph.units.OfType<Less>().Single(u=>u.valueInputs.Any(i=>Equals(YanYanaActivityPresentation.Constant(i),.13f)));
            Replace(g,distance.valueInputs.Single(i=>Equals(YanYanaActivityPresentation.Constant(i),.13f)),Vector3.Distance(closed,rest)*.5f);
            g.Graph.variables.Set(finger,true);g.Dirty();
        }

        static void DressBattery(YanYanaGraphAuthor g,GameObject flow,Vector3 origin)
        {
            const string flag="NearestFlashlightSlot";
            if(g.Graph.variables.IsDefined(flag))return;
            var distances=g.Graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="Distance").Select(u=>
                (call:u,slot:(Vector3)YanYanaActivityPresentation.Constant(u.inputParameters[1]))).OrderBy(d=>d.slot.x).ToArray();
            if(distances.Length!=2 || Mathf.Abs((distances[0].slot.x+distances[1].slot.x)/2-origin.x)>.001f)
                throw new InvalidOperationException("Expected the two battery slots on the family workbench.");
            foreach(var test in g.Graph.units.OfType<Less>().Where(u=>u.valueInputs.Any(i=>Equals(YanYanaActivityPresentation.Constant(i),.06f))).ToArray())
            {
                bool a=test.valueInputs.Any(i=>i.hasValidConnection && i.connection.source.unit==distances[0].call);
                var near=test.valueOutputs.First();
                var destination=(ValueInput)near.connections.Single().destination;
                var own=g.Binary<LessOrEqual>(distances[a?0:1].call.result,distances[a?1:0].call.result);
                Replace(g,destination,g.Binary<And>(near,own));
            }
            g.Send(g.Event("SyncFacing").trigger,flow,"CommitCheckpoint");
            g.Graph.variables.Set(flag,true);g.Dirty();
        }

        static int RegisterCloseUpInk()
        {
            var data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(CloseUp);
            if(!data)
            {
                if(!AssetDatabase.CopyAsset(YanYanaActivityPresentation.RendererPath,CloseUp))throw new IOException(CloseUp);
                data=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(CloseUp);
            }
            var pass=data.rendererFeatures.OfType<FullScreenPassRendererFeature>().Single(f=>f.name=="Contour Ink");
            var ink=AssetDatabase.LoadAllAssetsAtPath(CloseUp).OfType<Material>().SingleOrDefault(m=>m.name=="Flashlight ink");
            if(!ink)
            {
                ink=new Material(pass.passMaterial){name="Flashlight ink"};
                AssetDatabase.AddObjectToAsset(ink,data);
            }
            ink.SetFloat("_Width",3.8f);ink.SetFloat("_Crease",.76f);
            pass.requirements=ScriptableRenderPassInput.Depth;
            pass.passMaterial=ink;pass.SetActive(true);
            EditorUtility.SetDirty(ink);EditorUtility.SetDirty(pass);data.SetDirty();EditorUtility.SetDirty(data);
            int Index(string name)
            {
                var profile=new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/Settings/"+name+".asset"));
                var list=profile.FindProperty("m_RendererDataList");
                for(int i=0;i<list.arraySize;i++)if(list.GetArrayElementAtIndex(i).objectReferenceValue==data)return i;
                int slot=list.arraySize++;list.GetArrayElementAtIndex(slot).objectReferenceValue=data;
                profile.ApplyModifiedPropertiesWithoutUndo();return slot;
            }
            return new[]{Index("PC_RPAsset"),Index("Mobile_RPAsset")}.Distinct().Single();
        }

        static void StationHeader(YanYanaGraphAuthor g,Func<string,Transform> find,GameObject first,GameObject second,
            GameObject lid,GameObject button,GameObject right,GameObject left,GameObject spot,GameObject lens,Camera camera,int slot)
        {
            if(g.Graph.variables.IsDefined(Target))return;
            var flow=g.Owner;
            g.Initial(Target,lid);g.Initial(Gesture,"Üstündeki oku izle");
            var card=g.Graph.units.OfType<TriggerCustomEvent>().Single(u=>Equals(YanYanaActivityPresentation.Constant(u.name),"SetStationCard")
                && Equals(YanYanaActivityPresentation.Constant(u.arguments[2]),"El feneri"));
            var incoming=g.Graph.controlConnections.Single(c=>c.destination==card.enter);
            var before=incoming.source;g.Graph.controlConnections.Remove(incoming);
            var open=g.Binary<Equal>(g.Var("FCoverOpen"),1);
            var hasA=g.Binary<Greater>(g.Var("FSlotAOwner"),0);var hasB=g.Binary<Greater>(g.Var("FSlotBOwner"),0);
            var both=g.Binary<And>(hasA,hasB);
            var wrongA=g.Binary<And>(hasA,g.Binary<Equal>(g.Var("FSlotAFacing"),1));
            var wrongB=g.Binary<And>(hasB,g.Binary<Equal>(g.Var("FSlotBFacing"),0));
            var wrong=g.Binary<Or>(wrongA,wrongB);
            var fitted=g.Binary<And>(both,g.Negate(wrong));
            var ready=g.Binary<Equal>(g.Var("FlashlightReady"),1);
            var lit=g.Get(typeof(GameObject),"activeSelf",lens);
            var firstOccupied=g.Binary<Or>(g.Binary<Equal>(g.Var("FSlotAOwner"),1),g.Binary<Equal>(g.Var("FSlotBOwner"),1));
            var reversed=g.Binary<Equal>(Choose(g,wrongA,g.Var("FSlotAOwner"),g.Var("FSlotBOwner")),1);
            var target=Choose(g,open,Choose(g,wrong,Choose(g,reversed,first,second),Choose(g,both,lid,Choose(g,firstOccupied,second,first))),
                Choose(g,fitted,button,lid));
            var path=g.SetVar(before,Target,target);
            path=g.Active(path,left,open);path=g.Active(path,right,g.Negate(open));
            path=g.Active(path,spot,lit);
            var selected=g.Var("SelectedItem");
            path=g.Active(path,find("RotateItem").gameObject,g.Binary<And>(open,g.Binary<Or>(g.Binary<Equal>(selected,first),g.Binary<Equal>(selected,second))));
            var gesture=Choose(g,open,Choose(g,wrong,"Çıkıntılı uç + işaretine gelir",Choose(g,both,"Kapağı gövdeye geri getir","Düz uç yaya dayanır")),
                Choose(g,fitted,"Işığı kartta dene",Choose(g,wrong,"İçeride ters bir pil var","Üstündeki oku izle")));
            g.Link(g.SetVar(path,Gesture,gesture),card.enter);
            Replace(g,card.arguments[1],AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Textures/FamilyFlashlightIcon.png"));
            var instruction=Choose(g,open,Choose(g,wrong,"Ters pili seç ve çevir",Choose(g,both,"Kapağı sola kaydır","Çıkıntılı ucu + ile eşleştir")),
                Choose(g,fitted,Choose(g,lit,"Fener çalışıyor",Choose(g,ready,"Feneri yeniden yak","Turuncu düğmeye dokun")),"Kapağı sağa kaydır"));
            Replace(g,card.arguments[3],instruction);

            var view=g.Event("DrawStationHeader",arguments:1);
            var inside=g.Binary<Equal>(view.argumentPorts[0],"flashlight");
            const string active="UsingFlashlightCamera";
            g.Initial(active,false);
            var changed=g.Branch(view.trigger,g.Negate(g.Binary<Equal>(g.Var(active),inside)));
            path=g.SetVar(changed.ifTrue,active,inside);
            path=g.Do(path,typeof(UniversalAdditionalCameraData),"SetRenderer",camera.GetUniversalAdditionalCameraData(),new[]{typeof(int)},Choose(g,inside,slot,YanYanaScenePolish.InkSlot()));
            var speech=find("Kısa konuşma").gameObject;
            if(!speech.TryGetComponent<CanvasGroup>(out var panel))panel=speech.AddComponent<CanvasGroup>();
            path=g.Set(path,typeof(CanvasGroup),"alpha",panel,Choose(g,inside,0f,panel.alpha));
            g.Active(path,find("Anchor_FlashlightWork").gameObject,g.Negate(inside));

            foreach(var machine in flow.GetComponents<ScriptMachine>())
            {
                var hint=new YanYanaGraphAuthor(machine);
                var inputs=hint.Graph.units.SelectMany(u=>u.valueInputs).Where(i=>
                    Equals(YanYanaActivityPresentation.Constant(i),"Kapağı sürükle · pili çevir")).ToArray();
                foreach(var port in inputs)Replace(hint,port,hint.Var(Gesture,flow));
                if(inputs.Length>0)hint.Dirty();
            }
            g.Graph.variables.Set(Target,true);g.Dirty();
        }

        static void ShowReversedCell(YanYanaGraphAuthor g,GameObject first,GameObject second)
        {
            const string marked="MarkedReversedFlashlightCells";
            if(g.Graph.variables.IsDefined(marked))return;
            var view=g.Event("DrawStationHeader",arguments:1);
            var openedHere=g.Binary<And>(g.Binary<Equal>(view.argumentPorts[0],"flashlight"),g.Binary<Equal>(g.Var("FCoverOpen"),1));
            var path=view.trigger;
            foreach(var cell in new[]{(first,1),(second,2)})
            {
                var wrongA=g.Binary<And>(g.Binary<Equal>(g.Var("FSlotAOwner"),cell.Item2),g.Binary<Equal>(g.Var("FSlotAFacing"),1));
                var wrongB=g.Binary<And>(g.Binary<Equal>(g.Var("FSlotBOwner"),cell.Item2),g.Binary<Equal>(g.Var("FSlotBFacing"),0));
                path=g.Active(path,cell.Item1,g.Binary<And>(openedHere,g.Binary<Or>(wrongA,wrongB)));
            }
            g.Graph.variables.Set(marked,true);g.Dirty();
        }

        static void RestoreInterruptedDrag(YanYanaGraphAuthor g,params GameObject[] parts)
        {
            const string flag="FlashlightDragRestored";
            if(g.Graph.variables.IsDefined(flag))return;
            var leave=g.Event("LeaveWorkspace",arguments:1);
            var pause=g.Event("PauseAdventure");
            foreach(var path in new[]{g.Branch(leave.trigger,g.Binary<Equal>(leave.argumentPorts[0],"flashlight")).ifTrue,
                                     g.Branch(pause.trigger,g.Binary<Equal>(g.Var("Workspace"),"flashlight")).ifTrue})
            {
                var end=path;
                foreach(var part in parts)end=g.Send(end,part,"Restore");
            }
            g.Graph.variables.Set(flag,true);g.Dirty();
        }

        static void DressIdleCue(GameObject flow,Vector3 oldTarget)
        {
            var cue=new YanYanaGraphAuthor(flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title.StartsWith("İlerleme yoksa nesneyi göster")));
            if(cue.Graph.variables.IsDefined(Target))return;
            var work=cue.Graph.units.OfType<SwitchOnString>().First(u=>u.options.Contains("flashlight"));
            var branch=work.branches.Single(b=>b.Key=="flashlight").Value;
            var setter=(SetMember)branch.connection.destination.unit;
            var project=cue.Graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="WorldToScreenPoint"
                && YanYanaActivityPresentation.Constant(u.inputParameters[0]) is Vector3 point && point==oldTarget
                && u.result.connections.Any(c=>setter.input.hasValidConnection && c.destination.unit==setter.input.connection.source.unit));
            var go=cue.Var(Target,flow);
            Replace(cue,project.inputParameters[0],cue.Get(typeof(Transform),"position",cue.Get(typeof(GameObject),"transform",go)));
            cue.Graph.variables.Set(Target,true);cue.Dirty();
        }
    }
}
