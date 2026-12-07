using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.EventSystems;

namespace YanYana.Editor
{
    internal static partial class YanYanaFamilyTables
    {
        const string LabelMaterial=Art+"Materials/YY_FamilySupplyDates.mat";
        const string ControllerPath=Art+"FamilyPackageTurn.controller";
        const string Pivot="Ambalaj yüzü";
        static string FaceKey(string key,int index)=>key+"PackageFace"+index;

        static AnimatorController PackageTurn()
        {
            var controller=AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if(!controller)controller=AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            if(controller.layers.Length==0)controller.AddLayer("Base Layer");
            if(controller.parameters.All(p=>p.name!="Back"))controller.AddParameter("Back",AnimatorControllerParameterType.Bool);
            var graph=controller.layers[0].stateMachine;
            if(graph.states.Length==2 && graph.states.All(s=>s.state.motion) && graph.anyStateTransitions.Length==2)return controller;
            foreach(bool back in new[]{false,true})
            {
                string name=back?"Back":"Front";
                var clip=new AnimationClip{name=name,frameRate=30};
                var rotation=back?new Quaternion(0,1,0,0):Quaternion.identity;
                foreach(var c in new[]{("x",rotation.x),("y",rotation.y),("z",rotation.z),("w",rotation.w)})
                    clip.SetCurve(Pivot,typeof(Transform),"localRotation."+c.Item1,AnimationCurve.Constant(0,.3f,c.Item2));
                AssetDatabase.AddObjectToAsset(clip,controller);
                var pose=graph.AddState(name);pose.motion=clip;
                if(!back)graph.defaultState=pose;
                var turn=graph.AddAnyStateTransition(pose);
                turn.hasExitTime=false;turn.hasFixedDuration=true;turn.duration=.30f;turn.canTransitionToSelf=false;
                turn.AddCondition(back?AnimatorConditionMode.If:AnimatorConditionMode.IfNot,0,"Back");
            }
            EditorUtility.SetDirty(graph);EditorUtility.SetDirty(controller);AssetDatabase.SaveAssets();
            return controller;
        }

        static void DateLabel(Transform pivot,Bounds body,string key,int index)
        {
            var material=AssetDatabase.LoadAssetAtPath<Material>(LabelMaterial);
            if(!material)
            {
                material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                material.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Textures/FamilySupplyDates.png"));
                material.SetFloat("_Smoothness",.16f);material.SetFloat("_Cull",0);
                AssetDatabase.CreateAsset(material,LabelMaterial);
            }
            bool water=key=="Water";
            string name="Date"+key+index;
            var mesh=AssetDatabase.LoadAllAssetsAtPath(LabelMaterial).OfType<Mesh>().SingleOrDefault(m=>m.name==name);
            if(!mesh){mesh=new Mesh{name=name};AssetDatabase.AddObjectToAsset(mesh,material);}
            int segments=water?24:1;
            var points=new List<Vector3>();var uv=new List<Vector2>();var triangles=new List<int>();
            float radius=body.extents.x*.955f+.0011f;
            float halfWidth=body.extents.x*(index==0?.63f:.72f);
            float centerY=water?-body.extents.y*.13f:0f;
            float height=water?radius*.89f:body.size.y*.63f;
            for(int i=0;i<=segments;i++)
            {
                float t=i/(float)segments,theta=(t-.5f)*1.92f;
                float x=water?-radius*Mathf.Sin(theta):Mathf.Lerp(halfWidth,-halfWidth,t)+(index==0?.010f:0f);
                float z=water?radius*Mathf.Cos(theta):body.extents.z+.0014f;
                for(int upper=0;upper<=1;upper++)
                {
                    points.Add(new Vector3(x,centerY+(upper-.5f)*height,z));
                    uv.Add(new Vector2((index+Mathf.Lerp(.008f,.992f,t))*.5f,((water?1:0)+Mathf.Lerp(.012f,.988f,upper))*.5f));
                }
                if(i==segments)continue;
                int a=2*i;triangles.AddRange(new[]{a,a+1,a+2,a+2,a+1,a+3});
            }
            mesh.Clear();mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            var ink=Child(pivot,"Basılı tarih");ink.gameObject.layer=2;
            var filter=ink.GetComponent<MeshFilter>();if(!filter)filter=ink.gameObject.AddComponent<MeshFilter>();filter.sharedMesh=mesh;
            var r=ink.GetComponent<MeshRenderer>();if(!r)r=ink.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Supply(GameObject flow,Func<string,Transform> find,YanYanaPackingArt.Kit kit,string key)
        {
            var surface=find("Ambalaj incelemesi · "+key);
            var mat=surface.Find("Temiz karşılaştırma yüzeyi");
            var old=mat.GetComponent<Renderer>();
            var top=mat.TransformPoint(Vector3.up*.5f);
            Hide(old);
            kit.Mesh(mat,"InspectionMat",top-Vector3.up*.003f,FaceUp);
            var pocket=surface.Find("Seçtiğin malzemenin yeri");
            foreach(var r in pocket.GetComponentsInChildren<MeshRenderer>(true).Where(r=>!r.name.StartsWith("Kanvas · ")))Hide(r);
            kit.Mesh(pocket,"PackingPocket",new Vector3(pocket.position.x,top.y+.0008f,pocket.position.z),FaceUp);
            foreach(var label in surface.GetComponentsInChildren<TMP_Text>(true))label.gameObject.SetActive(false);
            surface.Find("Ambalajı çevir · "+key).gameObject.SetActive(false);
            if(key=="Water")
            {
                var bottle=find("İncelenen Water 0");
                var cap=bottle.GetComponentsInChildren<MeshRenderer>(true).SingleOrDefault(r=>r.name=="Cap" && r.enabled);
                if(cap)
                {
                    // The loose lid stays on the cloth as the open bottle turns or is carried away.
                    var loose=Child(surface,"Masadaki açık kapak");
                    var filter=loose.GetComponent<MeshFilter>();if(!filter)filter=loose.gameObject.AddComponent<MeshFilter>();
                    filter.sharedMesh=cap.GetComponent<MeshFilter>().sharedMesh;
                    var r=loose.GetComponent<MeshRenderer>();if(!r)r=loose.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterials=cap.sharedMaterials;
                    loose.SetPositionAndRotation(cap.transform.position,cap.transform.rotation);loose.localScale=cap.transform.lossyScale;
                    loose.gameObject.layer=2;Hide(cap);
                }
                var previous=surface.Find("Masadaki açık kapak");
                if(previous)Hide(previous.GetComponent<MeshRenderer>());
                var foot=new Vector3(bottle.position.x-.077f,top.y+.010f,bottle.position.z-.012f);
                kit.Mesh(surface,"LooseBottleCap",foot,Quaternion.Euler(-21,0,0)*FaceUp);
            }
            for(int i=0;i<2;i++)
            {
                var item=find("İncelenen "+key+" "+i);
                var visual=item.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.name=="Kanvas · "+key+(i==0?"Open":""));
                var assembly=Child(item,"Paketi çevir");
                var pivot=Child(assembly,Pivot);
                pivot.localRotation=Quaternion.identity;
                var bounds=visual.bounds;
                var meshOrigin=visual.transform.position;
                assembly.position=bounds.center;
                visual.transform.SetParent(pivot,true);
                visual.transform.position=meshOrigin;
                if(key=="Water")
                {
                    var neck=bounds.center+Vector3.up*(bounds.extents.y-(i==0?.002f:.0313f));
                    kit.Mesh(pivot,i==0?"OpenBottleLip":"BottleSeal",neck,FaceUp);
                }
                DateLabel(pivot,bounds,key,i);
                var animator=assembly.GetComponent<Animator>();if(!animator)animator=assembly.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController=PackageTurn();animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                var hit=item.GetComponent<BoxCollider>();
                hit.center=item.InverseTransformPoint(bounds.center);
                hit.size=new Vector3(Mathf.Max(.155f,bounds.size.x+.021f),bounds.size.y+.024f,Mathf.Max(.132f,bounds.size.z+.024f));
                var graph=new YanYanaGraphAuthor(item.GetComponent<ScriptMachine>());
                if(!graph.Graph.variables.IsDefined(Version)) PackageInput(graph,flow,key,i,animator,pocket.position,top,surface.position);
            }
            var focus=surface.position+new Vector3(0,key=="Water"?.115f:.061f,-.038f);
            Frame(flow,find("Yakından incele · supply"+key),focus,key=="Water"?23:26,2,1.72f,48);
            var main=Graph(flow,"Kesintisiz macera · gerçek nesne durumları");
            if(!main.Graph.variables.IsDefined(Version+key)) PersistFaces(main,key,find);
        }

        static ValueOutput OnMat(YanYanaGraphAuthor g,Camera camera,ValueOutput data,string coordinate,float height)
        {
            var screen=g.Get(typeof(PointerEventData),coordinate,data);
            var ray=g.Call(typeof(Camera),"ScreenPointToRay",camera,new[]{typeof(Vector3)},screen).result;
            var origin=g.Get(typeof(Ray),"origin",ray);
            var direction=g.Get(typeof(Ray),"direction",ray);
            var t=g.Binary<ScalarDivide>(g.Binary<ScalarSubtract>(height,g.Get(typeof(Vector3),"y",origin)),g.Get(typeof(Vector3),"y",direction));
            return g.Call(typeof(Ray),"GetPoint",ray,new[]{typeof(float)},t).result;
        }

        static void PackageInput(YanYanaGraphAuthor g,GameObject flow,string key,int index,Animator animator,Vector3 pocket,Vector3 top,Vector3 surface)
        {
            var item=g.Owner.transform;
            var inStation=Is(g,g.Var("Workspace",flow),"supply"+key);
            var available=g.Binary<And>(inStation,g.Negate(g.Binary<Or>(g.Var("Paused",flow),g.Var("Busy",flow))));
            string face=FaceKey(key,index);
            var down=g.Graph.units.OfType<OnPointerDown>().Single();
            var downGate=(If)down.trigger.connection.destination.unit;
            // Arm a tap only for the finger that acquired this package. Cancel it as soon as a drag starts.
            g.Initial("TapFinger",-999);g.Initial("TapArmed",false);
            void After(ControlOutput source,Func<ControlOutput,ControlOutput> insert)
            {
                var link=source.connection;var dest=link?.destination;
                if(link!=null)g.Graph.controlConnections.Remove(link);
                var next=insert(source);if(dest!=null)g.Link(next,dest);
            }
            After(downGate.ifTrue,p=>
            {
                p=g.SetVar(p,"TapArmed",true);
                return g.SetVar(p,"TapFinger",g.Get(typeof(PointerEventData),"pointerId",down.data));
            });
            var drag=g.Graph.units.OfType<OnDrag>().Single();
            var dragGate=(If)drag.trigger.connection.destination.unit;
            After(dragGate.ifTrue,p=>g.SetVar(p,"TapArmed",false));
            var click=g.Add(new OnPointerClick());g.Bind(click.target,g.Owner);
            var same=Is(g,g.Var("TapFinger"),g.Get(typeof(PointerEventData),"pointerId",click.data));
            var ok=g.Branch(click.trigger,g.Binary<And>(available,g.Binary<And>(g.Var("TapArmed"),same)));
            var path=g.SetVar(ok.ifTrue,"TapArmed",false);
            path=g.SetVar(path,face,g.Choose(Is(g,g.Var(face,flow),1),0,1),flow);
            path=g.Do(path,typeof(Animator),"SetBool",animator,new[]{typeof(string),typeof(bool)},"Back",Is(g,g.Var(face,flow),1));
            path=g.SetVar(path,"LastPackage"+key,index,flow);
            path=g.SetVar(path,"SupplyViewed"+key,1,flow);
            path=g.SetVar(path,"PackageFeedback",0,flow);
            path=g.SetVar(path,"IdleSeconds",0f,flow);
            g.Send(path,flow,"CommitCheckpoint");
            var restore=g.Event("RestorePackageFace");
            var back=Is(g,g.Var(face,flow),1);
            path=g.SetVar(restore.trigger,"Held",false);
            path=g.SetVar(path,"TapArmed",false);
            path=g.Set(path,typeof(Transform),"position",item,item.position);
            path=g.Do(path,typeof(Animator),"SetBool",animator,new[]{typeof(string),typeof(bool)},"Back",back);
            g.Do(path,typeof(Animator),"Play",animator,new[]{typeof(string),typeof(int),typeof(float)},g.Choose(back,"Base Layer.Back","Base Layer.Front"),0,1f);

            var camera=flow.scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Camera>(true)).Single(c=>c.CompareTag("MainCamera"));
            var move=g.Graph.units.OfType<SetMember>().Single(s=>s.member.name=="position" && Equals(Constant(s.target),item) && s.input.hasValidConnection && !(s.input.connection.source.unit is Literal));
            var start=OnMat(g,camera,drag.data,"pressPosition",top.y);
            var now=OnMat(g,camera,drag.data,"position",top.y);
            var offset=g.Call(typeof(Vector3),"op_Subtraction",null,new[]{typeof(Vector3),typeof(Vector3)},now,start).result;
            var wanted=g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},item.position,offset).result;
            float radius=key=="Water"?.092f:.146f;
            ValueOutput Clamp(string axis,float min,float max)=>g.Call(typeof(Mathf),"Clamp",null,new[]{typeof(float),typeof(float),typeof(float)},g.Get(typeof(Vector3),axis,wanted),min+radius,max-radius).result;
            ValueOutput Along(Vector3 axis,object distance)=>g.Call(typeof(Vector3),"op_Multiply",null,new[]{typeof(Vector3),typeof(float)},axis,distance).result;
            ValueOutput Add(object a,object b)=>g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},a,b).result;
            var pos=Add(Add(Along(Vector3.right,Clamp("x",surface.x-.455f,surface.x+.455f)),Vector3.up*item.position.y),Along(Vector3.forward,Clamp("z",surface.z-.485f,surface.z+.485f)));
            g.Replace(move.input,pos);
            var end=g.Graph.units.OfType<OnEndDrag>().Single();
            var distance=g.Graph.units.OfType<InvokeMember>().Single(u=>u.member.targetType==typeof(Vector3) && u.member.name=="Distance");
            var over=OnMat(g,camera,end.data,"position",top.y);
            // A visible finger released in the cloth pocket selects the item, including a grab high on the bottle.
            g.Replace(distance.inputParameters[0],over);g.Replace(distance.inputParameters[1],new Vector3(pocket.x,top.y,pocket.z));
            var collect=g.Graph.units.OfType<SetVariable>().Single(u=>Equals(Constant(u.name),"Found."+key));
            var gate=(If)g.Graph.controlConnections.Single(c=>c.destination==collect.assign).source.unit;
            if(index==1)g.Replace(gate.condition,g.Binary<GreaterOrEqual>(g.Var(face,flow),0));
            After(gate.ifFalse,p=>
            {
                p=g.SetVar(p,"PackageFeedback",1,flow);
                return g.Send(p,flow,"DrawStationHeader","supply"+key);
            });
            g.Graph.variables.Set(Version,true);g.Dirty();
        }

        // A replay may load an older checkpoint in the same scene. Missing keys must start
        // uninspected even if a package has already been turned during the current game.
        static void ResetFacesBeforeLoad(GameObject flow)
        {
            const string marker="FamilyPackageLoadDefaults";
            foreach(var machine in flow.GetComponents<ScriptMachine>())
            {
                var graph=machine.graph;
                if(graph.variables.IsDefined(marker))continue;
                var loads=graph.units.OfType<InvokeMember>().Where(u=>u.member.targetType==typeof(PlayerPrefs) && u.member.name=="GetInt")
                    .Select(u=>u.inputParameters.TryGetValue(1,out var fallback)?fallback.connection?.source.unit as GetVariable:null)
                    .Select(v=>v?.name.connection?.source.unit as ForEach).Where(loop=>loop!=null && Constant(loop.collection) is List<string> keys && keys.Contains(FaceKey("Water",0)))
                    .Distinct().ToArray();
                if(loads.Length==0)continue;
                var g=new YanYanaGraphAuthor(machine);
                foreach(var loop in loads)
                foreach(var edge in graph.controlConnections.Where(c=>c.destination==loop.enter).ToArray())
                {
                    var p=edge.source;graph.controlConnections.Remove(edge);
                    foreach(var key in new[]{"Water","Food"})
                    {
                        p=g.SetVar(p,FaceKey(key,0),-1);p=g.SetVar(p,FaceKey(key,1),-1);
                        p=g.SetVar(p,"LastPackage"+key,-1);
                    }
                    g.Link(p,loop.enter);
                }
                graph.variables.Set(marker,true);g.Dirty();
            }
        }

        static void PersistFaces(YanYanaGraphAuthor g,string key,Func<string,Transform> find)
        {
            var flow=g.Owner;
            var fields=new[]{FaceKey(key,0),FaceKey(key,1),"LastPackage"+key};
            foreach(string field in fields)g.Initial(field,-1);
            g.Initial("PackageFeedback",0);
            foreach(var machine in flow.GetComponents<ScriptMachine>())
            {
                bool changed=false;
                foreach(var loop in machine.graph.units.OfType<ForEach>())
                {
                    if(!(Constant(loop.collection) is List<string> keys) || !keys.Contains("SupplyViewed"+key))continue;
                    foreach(var field in fields)if(!keys.Contains(field)){keys.Add(field);changed=true;}
                }
                if(changed)EditorUtility.SetDirty(machine);
            }
            var fresh=g.Graph.units.OfType<BoltUnityEvent>().Single(e=>Equals(Constant(e.name),"NewPhysical"));
            var initial=fresh.trigger.connection;
            var destination=initial.destination;g.Graph.controlConnections.Remove(initial);
            var p=fresh.trigger;foreach(var field in fields)p=g.SetVar(p,field,-1);
            g.Link(p,destination);
            var open=g.Event("OpenWork",arguments:3);
            var activate=g.Branch(open.trigger,Is(g,open.argumentPorts[0],"supply"+key)).ifTrue;
            g.Send(activate,flow,"RefreshPackageFaces"+key);
            var restore=g.Event("RestorePhysicalObjects");
            g.Send(g.Branch(restore.trigger,Is(g,g.Var("Workspace"),"supply"+key)).ifTrue,flow,"RefreshPackageFaces"+key);
            var refresh=g.Event("RefreshPackageFaces"+key);
            p=g.SetVar(refresh.trigger,"PackageFeedback",0);
            p=g.SetVar(p,"Dragging",false);
            // An older save with a turned shared wheel means that both packages were inspected.
            var migrate=g.Branch(p,g.Binary<And>(Is(g,g.Var("SupplyViewed"+key),1),Is(g,g.Var("LastPackage"+key),-1)));
            p=g.SetVar(migrate.ifTrue,fields[0],1);
            p=g.SetVar(p,fields[1],1);p=g.SetVar(p,fields[2],1);
            foreach(var branch in new[]{p,migrate.ifFalse})
            {
                var path=branch;
                foreach(int i in new[]{0,1})path=g.Send(path,find("İncelenen "+key+" "+i).gameObject,"RestorePackageFace");
                g.Send(path,flow,"DrawStationHeader","supply"+key);
            }
            var pause=g.Event("PauseAdventure");
            g.Send(g.Branch(pause.trigger,Is(g,g.Var("Workspace"),"supply"+key)).ifTrue,flow,"RefreshPackageFaces"+key);
            g.Graph.variables.Set(Version+key,true);g.Dirty();
        }
    }
}
