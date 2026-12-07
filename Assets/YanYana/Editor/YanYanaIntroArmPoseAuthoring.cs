// Editor-only authoring of the intro's fitted arm rig, mesh and native scene nodes.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.VisualScripting;
using Deprem.Story;
using Deprem.Minigames;

namespace YanYana.Editor
{
    public static class YanYanaIntroArmPoseAuthoring
    {
        public const string MeshPath="Assets/YanYana/Characters/Interaction/Ada_IntroCarrySurface.asset";
        const string DataPath="ArtDirection/YanYana/Characters/Interaction/Ada_IntroCarry.json";
        static readonly HumanBodyBones[] Bones={HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand};
        [Serializable] public class Settings
        {
            public Vector3[] originalPositions,carryPositions;
            public YanYanaInteractionHands.Character hands;
        }
        public static Settings Read()=>JsonUtility.FromJson<Settings>(File.ReadAllText(DataPath));

        static void Generate(GameObject source)
        {
            var preview=EditorSceneManager.NewPreviewScene();
            try
            {
                var actor=UnityEngine.Object.Instantiate(source);SceneManager.MoveGameObjectToScene(actor,preview);actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var animator=actor.GetComponentInChildren<Animator>();var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();
                animator.Rebind();animator.Update(.1f);
                var settings=new Settings{hands=YanYanaInteractionHands.Read("Ada"),originalPositions=Bones.Select(b=>animator.GetBoneTransform(b).localPosition).ToArray()};
                RebindArms(skin,animator,settings.hands);var intermediate=skin.sharedMesh;ReweightSleeves(skin,animator,settings.hands);UnityEngine.Object.DestroyImmediate(intermediate);
                settings.carryPositions=Bones.Select(b=>animator.GetBoneTransform(b).localPosition).ToArray();
                var mesh=skin.sharedMesh;mesh.name="Ada_IntroCarrySurface";var saved=AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
                if(saved){EditorUtility.CopySerialized(mesh,saved);UnityEngine.Object.DestroyImmediate(mesh);}else AssetDatabase.CreateAsset(mesh,MeshPath);
                File.WriteAllText(DataPath,JsonUtility.ToJson(settings,true));AssetDatabase.SaveAssets();
            }
            finally{EditorSceneManager.ClosePreviewScene(preview);}
        }

        public static ControlOutput Restore(YanYanaGraphAuthor g,ControlOutput p,GameObject actor)
        {
            var settings=Read();var animator=actor.GetComponentInChildren<Animator>();var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();
            // Keep the seam repairs and wardrobe authored on the scene's normal mesh.
            p=g.Set(p,typeof(SkinnedMeshRenderer),"sharedMesh",skin,AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaIntroHandSeams.NormalMesh));
            for(int i=0;i<Bones.Length;i++)p=g.Set(p,typeof(Transform),"localPosition",animator.GetBoneTransform(Bones[i]),settings.originalPositions[i]);
            return p;
        }

        static ValueOutput Guide(YanYanaGraphAuthor g,bool right,bool upper,object amount)
        {
            Vector3 low,high;
            if(upper){low=right?new Vector3(.5550413f,.0946633f,-.8264189f):new Vector3(-.3415713f,-.2454578f,-.9072373f);high=right?new Vector3(.8601391f,.0210695f,-.5096244f):new Vector3(-.2055688f,-.2169096f,-.9543019f);}
            else{low=right?new Vector3(.5907659f,.4603510f,-.6626258f):new Vector3(-.5372576f,.0576621f,-.8414448f);high=right?new Vector3(.2485341f,.3679782f,-.8960042f):new Vector3(.1318066f,-.1022289f,-.9859903f);}
            return g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},low,high,amount).result;
        }

        static ControlOutput Align(YanYanaGraphAuthor g,ControlOutput p,Transform bone,Transform child,object guide,object direction)
        {
            var axis=g.Binary<Vector3Subtract>(g.Get(typeof(Transform),"position",child),g.Get(typeof(Transform),"position",bone));
            var from=g.Call(typeof(Vector3),"ProjectOnPlane",null,new[]{typeof(Vector3),typeof(Vector3)},g.Call(typeof(Transform),"TransformDirection",bone,new[]{typeof(Vector3)},guide).result,axis).result;
            var to=g.Call(typeof(Vector3),"ProjectOnPlane",null,new[]{typeof(Vector3),typeof(Vector3)},direction,axis).result;
            var angle=g.Call(typeof(Vector3),"SignedAngle",null,new[]{typeof(Vector3),typeof(Vector3),typeof(Vector3)},from,to,axis).result;
            var turn=g.Call(typeof(Quaternion),"AngleAxis",null,new[]{typeof(float),typeof(Vector3)},angle,axis).result;
            return g.Set(p,typeof(Transform),"rotation",bone,g.Call(typeof(Quaternion),"op_Multiply",null,new[]{typeof(Quaternion),typeof(Quaternion)},turn,g.Get(typeof(Transform),"rotation",bone)).result);
        }

        public static ValueOutput HandRotation(YanYanaGraphAuthor g,GameObject actor,bool right)
        {
            var animator=actor.GetComponentInChildren<Animator>();var lower=animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);var definition=Read().hands.hands.Single(h=>h.right==right);
            var direction=g.Binary<Vector3Subtract>(g.Get(typeof(Transform),"position",hand),g.Get(typeof(Transform),"position",lower));var down=g.Call(typeof(Vector3),"op_Multiply",null,new[]{typeof(Vector3),typeof(float)},g.Get(typeof(Transform),"up",actor.transform),-1f).result;
            var world=g.Call(typeof(Quaternion),"LookRotation",null,new[]{typeof(Vector3),typeof(Vector3)},direction,down).result;
            return g.Call(typeof(Quaternion),"op_Multiply",null,new[]{typeof(Quaternion),typeof(Quaternion)},world,Quaternion.Inverse(Quaternion.LookRotation(definition.forward,definition.normal))).result;
        }

        public static ControlOutput Arm(YanYanaGraphAuthor g,ControlOutput p,GameObject actor,object contact,bool right)
        {
            var settings=Read();var animator=actor.GetComponentInChildren<Animator>();var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();int offset=right?3:0;
            var upper=animator.GetBoneTransform(Bones[offset]);var lower=animator.GetBoneTransform(Bones[offset+1]);var hand=animator.GetBoneTransform(Bones[offset+2]);
            var definition=settings.hands.hands.Single(h=>h.right==right);var grip=definition.poses.Single(h=>h.name.EndsWith("_Loop"));var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            if(!right)p=g.Set(p,typeof(SkinnedMeshRenderer),"sharedMesh",skin,mesh);
            for(int i=0;i<3;i++)p=g.Set(p,typeof(Transform),"localPosition",animator.GetBoneTransform(Bones[offset+i]),settings.carryPositions[offset+i]);
            p=g.Do(p,typeof(SkinnedMeshRenderer),"SetBlendShapeWeight",skin,new[]{typeof(int),typeof(float)},mesh.GetBlendShapeIndex(grip.name),100f);
            var rotation=HandRotation(g,actor,right);
            var hint=g.Call(typeof(Transform),"TransformDirection",actor.transform,new[]{typeof(Vector3)},new Vector3(right?.65f:-.65f,-1,-.2f)).result;
            p=g.Set(p,typeof(Transform),"rotation",hand,rotation);
            for(int i=0;i<6;i++)
            {
                var goal=g.Binary<Vector3Subtract>(contact,g.Call(typeof(Transform),"TransformVector",hand,new[]{typeof(Vector3)},grip.center).result);
                p=g.Do(p,typeof(FirefighterExtinguishManager),"SolveArm",null,new[]{typeof(Transform),typeof(Transform),typeof(Transform),typeof(Vector3),typeof(Vector3)},upper,lower,hand,goal,hint);
                p=g.Set(p,typeof(Transform),"rotation",hand,rotation);
            }
            var height=g.Get(typeof(Vector3),"y",g.Call(typeof(Transform),"InverseTransformPoint",actor.transform,new[]{typeof(Vector3)},contact).result);
            var amount=g.Call(typeof(Mathf),"InverseLerp",null,new[]{typeof(float),typeof(float),typeof(float)},.69f,.81f,height).result;
            string key=right?"IntroFittedRightForearm":"IntroFittedLeftForearm";
            var cache=g.Add(new SetVariable{kind=VariableKind.Flow});g.Bind(cache.name,key);g.Bind(cache.input,g.Get(typeof(Transform),"rotation",lower));g.Link(p,cache.assign);
            p=Align(g,cache.assigned,upper,lower,Guide(g,right,true,amount),g.Get(typeof(Transform),"forward",actor.transform));
            var saved=g.Add(new GetVariable{kind=VariableKind.Flow});g.Bind(saved.name,key);p=g.Set(p,typeof(Transform),"rotation",lower,saved.value);
            p=Align(g,p,lower,hand,Guide(g,right,false,amount),g.Get(typeof(Transform),"up",actor.transform));p=g.Set(p,typeof(Transform),"rotation",hand,rotation);
            var actual=g.Call(typeof(Transform),"TransformPoint",hand,new[]{typeof(Vector3)},grip.center).result;
            return g.SetVar(p,right?"AdaRightGripError":"AdaLeftGripError",g.Call(typeof(Vector3),"Distance",null,new[]{typeof(Vector3),typeof(Vector3)},actual,contact).result);
        }

        [MenuItem("Tools/Yan Yana/Art/Fit Intro Arm Rig")]
        public static void Author()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play before authoring the intro pose.");
            var scene=SceneManager.GetActiveScene();if(scene.path!="Assets/YanYana/Scenes/YanYana_Adventure.unity")throw new InvalidOperationException("Open YanYana_Adventure first.");
            var roots=scene.GetRootGameObjects();var actor=roots.SelectMany(r=>r.GetComponentsInChildren<StoryPlayerMovement>(true)).Single(m=>m.name=="Ada").gameObject;
            var machine=roots.SelectMany(r=>r.GetComponentsInChildren<ScriptMachine>(true)).Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");var graph=machine.graph;
            object Input(ValueInput port){var c=graph.valueConnections.SingleOrDefault(x=>x.destination==port);return c!=null?(c.source.unit is Literal literal?literal.value:(object)c.source):port.unit.defaultValues.TryGetValue(port.key,out var v)?v:null;}
            if(graph.units.OfType<SetVariable>().Any(u=>Input(u.name) is string key&&key.StartsWith("IntroFitted"))){Debug.Log("Fitted intro arm rig is already authored.");return;}
            var starts=graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="SetBlendShapeWeight").ToArray();if(starts.Length!=6)throw new InvalidOperationException("Expected six intro arm chains.");
            var patches=new List<(InvokeMember start,Unit end,List<Unit> units,ControlOutput before,ControlInput after,object contact,bool right)>();var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();
            foreach(var start in starts)
            {
                var units=new List<Unit>();Unit current=start;InvokeMember firstSolve=null;bool found=false;
                for(int n=0;n<50;n++)
                {
                    units.Add(current);if(current is InvokeMember call&&call.member.name=="SolveArm"&&firstSolve==null)firstSolve=call;
                    if(current is SetVariable variable&&Input(variable.name) is string key&&(key=="AdaLeftGripError"||key=="AdaRightGripError")){found=true;break;}
                    current=(Unit)graph.controlConnections.Single(c=>c.source.unit==current).destination.unit;
                }
                if(!found||firstSolve==null)throw new InvalidOperationException("Cannot identify the old intro solve chain.");
                for(int n=0;n<3;n++){current=(Unit)graph.controlConnections.Single(c=>c.source.unit==current).destination.unit;units.Add(current);}
                if(!(Input(firstSolve.inputParameters[3]) is ValueOutput goal)||!(goal.unit is InvokeMember subtract)||subtract.member.name!="op_Subtraction")throw new InvalidOperationException("Unexpected old grip target.");
                var before=graph.controlConnections.Single(c=>c.destination.unit==start).source;var after=graph.controlConnections.SingleOrDefault(c=>c.source.unit==current)?.destination;
                bool right=skin.sharedMesh.GetBlendShapeName(Convert.ToInt32(Input(start.inputParameters[0]))).StartsWith("Right_");
                patches.Add((start,current,units,before,after,Input(subtract.inputParameters[0]),right));
            }
            Generate(actor);Undo.RecordObject(machine,"Fit intro arm rig and preserve wrist seams");var author=new YanYanaGraphAuthor(machine);var old=new HashSet<Unit>(patches.SelectMany(p=>p.units));var dependencies=new HashSet<Unit>();
            void Collect(Unit u){foreach(var c in graph.valueConnections.Where(c=>c.destination.unit==u).ToArray())if(dependencies.Add((Unit)c.source.unit))Collect((Unit)c.source.unit);}
            foreach(var u in old)Collect(u);
            foreach(var c in graph.controlConnections.Where(c=>old.Contains((Unit)c.source.unit)||old.Contains((Unit)c.destination.unit)).ToArray())graph.controlConnections.Remove(c);
            var entryMap=new Dictionary<ControlInput,ControlInput>();var exitMap=new Dictionary<ControlOutput,ControlOutput>();
            foreach(var patch in patches)
            {
                var prior=new HashSet<IUnit>(graph.units);var end=Arm(author,null,actor,patch.contact,patch.right);
                entryMap[patch.start.enter]=graph.units.OfType<SetMember>().First(u=>!prior.Contains(u)).assign;exitMap[((SetMember)patch.end).assigned]=end;
            }
            void LinkOnce(ControlOutput from,ControlInput to){if(from!=null&&to!=null&&!graph.controlConnections.Any(c=>c.source==from&&c.destination==to))author.Link(from,to);}
            foreach(var patch in patches)
            {
                LinkOnce(exitMap.TryGetValue(patch.before,out var before)?before:patch.before,entryMap[patch.start.enter]);
                if(patch.after!=null)LinkOnce(exitMap[((SetMember)patch.end).assigned],entryMap.TryGetValue(patch.after,out var after)?after:patch.after);
            }
            foreach(var u in old){foreach(var c in graph.valueConnections.Where(c=>c.source.unit==u||c.destination.unit==u).ToArray())graph.valueConnections.Remove(c);graph.units.Remove(u);}
            bool removed;do{removed=false;foreach(var u in dependencies.ToArray())if(graph.units.Contains(u)&&!graph.valueConnections.Any(c=>c.source.unit==u)&&!graph.controlConnections.Any(c=>c.source.unit==u||c.destination.unit==u)){foreach(var c in graph.valueConnections.Where(c=>c.destination.unit==u).ToArray())graph.valueConnections.Remove(c);graph.units.Remove(u);dependencies.Remove(u);removed=true;}}while(removed);
            var late=graph.units.OfType<Unity.VisualScripting.LateUpdate>().Single();var next=graph.controlConnections.Single(c=>c.source==late.trigger);var destination=next.destination;graph.controlConnections.Remove(next);author.Link(Restore(author,late.trigger,actor),destination);
            var animator=actor.GetComponentInChildren<Animator>();var settings=Read();
            foreach(var call in graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="TransformPoint").ToArray())
            {
                var target=Input(call.target) as Transform;bool right=target==animator.GetBoneTransform(HumanBodyBones.RightHand);if(!right&&target!=animator.GetBoneTransform(HumanBodyBones.LeftHand))continue;
                var port=call.inputParameters[0];foreach(var c in graph.valueConnections.Where(c=>c.destination==port).ToArray())graph.valueConnections.Remove(c);author.Bind(port,settings.hands.hands.Single(h=>h.right==right).poses.Single(p=>p.name.EndsWith("_Loop")).center);
            }
            author.Dirty();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Debug.Log("Intro arm rig fitted: six native pose chains, coherent wrist seams and original rig restored outside the interaction.");
        }

        static void RebindArms(SkinnedMeshRenderer skin,Animator animator,YanYanaInteractionHands.Character data)
        {
            var mesh=UnityEngine.Object.Instantiate(skin.sharedMesh);var matrices=skin.bones.Select((bone,i)=>bone.localToWorldMatrix*mesh.bindposes[i]).ToArray();var weights=mesh.boneWeights;var vertices=mesh.vertices;var normals=mesh.normals;var tangents=mesh.tangents;
            Matrix4x4 Weighted(Matrix4x4[] m,BoneWeight w){var result=Matrix4x4.zero;for(int i=0;i<16;i++)result[i]=m[w.boneIndex0][i]*w.weight0+m[w.boneIndex1][i]*w.weight1+m[w.boneIndex2][i]*w.weight2+m[w.boneIndex3][i]*w.weight3;return result;}
            foreach(bool right in new[]{false,true})
            {
                var upper=animator.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);var def=data.hands.Single(h=>h.right==right);var centers=def.poses.Select(p=>hand.TransformPoint(p.center)).ToArray();
                upper.position=right?new Vector3(.165f,.855f,.015f):new Vector3(-.14f,.84f,.04f);lower.position=right?new Vector3(.20f,.73f,-.065f):new Vector3(-.195f,.70f,.06f);hand.position=right?new Vector3(.205f,.60f,-.075f):new Vector3(-.198f,.565f,.09f);for(int i=0;i<def.poses.Length;i++)def.poses[i].center=hand.InverseTransformPoint(centers[i]);
            }
            var conversion=weights.Select(w=>skin.transform.worldToLocalMatrix*Weighted(matrices,w)).ToArray();mesh.bindposes=skin.bones.Select(b=>b.worldToLocalMatrix*skin.transform.localToWorldMatrix).ToArray();
            var shapes=new List<(string,Vector3[],Vector3[],Vector3[])>();for(int s=0;s<mesh.blendShapeCount;s++){var dv=new Vector3[vertices.Length];var dn=new Vector3[vertices.Length];var dt=new Vector3[vertices.Length];mesh.GetBlendShapeFrameVertices(s,0,dv,dn,dt);for(int i=0;i<vertices.Length;i++){dv[i]=conversion[i].MultiplyVector(dv[i]);dn[i]=conversion[i].MultiplyVector(dn[i]);dt[i]=conversion[i].MultiplyVector(dt[i]);}shapes.Add((mesh.GetBlendShapeName(s),dv,dn,dt));}
            for(int i=0;i<vertices.Length;i++){vertices[i]=conversion[i].MultiplyPoint3x4(vertices[i]);normals[i]=conversion[i].MultiplyVector(normals[i]).normalized;var t=conversion[i].MultiplyVector(tangents[i]);tangents[i]=new Vector4(t.x,t.y,t.z,tangents[i].w);}mesh.ClearBlendShapes();mesh.vertices=vertices;mesh.normals=normals;mesh.tangents=tangents;foreach(var shape in shapes)mesh.AddBlendShapeFrame(shape.Item1,100,shape.Item2,shape.Item3,shape.Item4);mesh.RecalculateBounds();skin.sharedMesh=mesh;
        }
        static void ReweightSleeves(SkinnedMeshRenderer skin,Animator animator,YanYanaInteractionHands.Character data)
        {
            var original=skin.sharedMesh;var mesh=UnityEngine.Object.Instantiate(original);var vertices=mesh.vertices;var normals=mesh.normals;var tangents=mesh.tangents;var weights=mesh.boneWeights;var points=YanYanaEditableCharacterExport.EvaluateSurface(skin);var matrices=skin.bones.Select((bone,i)=>bone.localToWorldMatrix*mesh.bindposes[i]).ToArray();var handSet=new HashSet<int>(data.hands.SelectMany(h=>h.indices));var seams=new Dictionary<int,int>();
            Matrix4x4 Weighted(BoneWeight w){var result=Matrix4x4.zero;for(int i=0;i<16;i++)result[i]=matrices[w.boneIndex0][i]*w.weight0+matrices[w.boneIndex1][i]*w.weight1+matrices[w.boneIndex2][i]*w.weight2+matrices[w.boneIndex3][i]*w.weight3;return result;}
            foreach(bool right in new[]{false,true})
            {
                var upper=animator.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var shoulder=animator.GetBoneTransform(right?HumanBodyBones.RightShoulder:HumanBodyBones.LeftShoulder);var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);int ui=Array.IndexOf(skin.bones,upper),li=Array.IndexOf(skin.bones,lower),si=Array.IndexOf(skin.bones,shoulder),hi=Array.IndexOf(skin.bones,hand);
                var handIndices=data.hands.Single(h=>h.right==right).indices;
                for(int i=0;i<vertices.Length;i++)
                {
                    if(handSet.Contains(i))continue;
                    var w=weights[i];var entries=new[]{(w.boneIndex0,w.weight0),(w.boneIndex1,w.weight1),(w.boneIndex2,w.weight2),(w.boneIndex3,w.weight3)};float arm=entries.Where(v=>v.Item1==ui||v.Item1==li).Sum(v=>v.Item2);if(arm<.001f)continue;
                    float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(lower.position.y+.035f,lower.position.y-.04f,points[i].y));
                    float nearest=float.PositiveInfinity;int neighbour=-1;if(arm>.4f&&points[i].y<hand.position.y+.09f)foreach(int h in handIndices){float distance=(points[i]-points[h]).sqrMagnitude;if(distance<nearest){nearest=distance;neighbour=h;}}
                    float cuff=Mathf.Max(Mathf.SmoothStep(0,1,Mathf.InverseLerp(hand.position.y+.04f,hand.position.y-.01f,points[i].y)),Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,.0005f,Mathf.Sqrt(nearest))));var entries2=entries.Where(v=>v.Item1!=ui&&v.Item1!=li).Concat(new[]{(ui,arm*(1-blend)*(1-cuff)),(li,arm*blend*(1-cuff)),(hi,arm*cuff)}).GroupBy(v=>v.Item1).Select(g=>(g.Key,g.Sum(v=>v.Item2))).Where(v=>v.Item2>.0001f).OrderByDescending(v=>v.Item2).Take(4).ToArray();float total=entries2.Sum(v=>v.Item2);var ids=new int[4];var values=new float[4];for(int j=0;j<entries2.Length;j++){ids[j]=entries2[j].Item1;values[j]=entries2[j].Item2/total;}
                    if(nearest<.00000001f){ids=new[]{hi,0,0,0};values=new[]{1f,0,0,0};seams[i]=neighbour;}
                    var next=new BoneWeight{boneIndex0=ids[0],boneIndex1=ids[1],boneIndex2=ids[2],boneIndex3=ids[3],weight0=values[0],weight1=values[1],weight2=values[2],weight3=values[3]};var convert=Weighted(next).inverse*Weighted(w);vertices[i]=convert.MultiplyPoint3x4(vertices[i]);normals[i]=convert.MultiplyVector(normals[i]).normalized;var tv=convert.MultiplyVector(tangents[i]);tangents[i]=new Vector4(tv.x,tv.y,tv.z,tangents[i].w);weights[i]=next;
                }
            }
            var shapes=new List<(string,Vector3[],Vector3[],Vector3[])>();for(int s=0;s<mesh.blendShapeCount;s++){var dv=new Vector3[vertices.Length];var dn=new Vector3[vertices.Length];var dt=new Vector3[vertices.Length];mesh.GetBlendShapeFrameVertices(s,0,dv,dn,dt);foreach(var pair in seams){dv[pair.Key]=dv[pair.Value];dn[pair.Key]=dn[pair.Value];dt[pair.Key]=dt[pair.Value];}shapes.Add((mesh.GetBlendShapeName(s),dv,dn,dt));}mesh.ClearBlendShapes();foreach(var shape in shapes)mesh.AddBlendShapeFrame(shape.Item1,100,shape.Item2,shape.Item3,shape.Item4);
            mesh.vertices=vertices;mesh.normals=normals;mesh.tangents=tangents;mesh.boneWeights=weights;mesh.RecalculateBounds();skin.sharedMesh=mesh;
        }


    }
}
