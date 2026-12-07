// Editor-only repair of UV split wrist vertices and stale scene mesh references.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static class YanYanaIntroHandSeams
    {
        public const string NormalMesh="Assets/YanYana/Characters/RefreshedCast/Ada/Visual_Komsu.asset";
        static object Value(FlowGraph graph,ValueInput port)
        {var c=graph.valueConnections.FirstOrDefault(w=>w.destination==port);return c!=null?(c.source.unit is Literal l?l.value:(object)c.source):port.unit.defaultValues.TryGetValue(port.key,out var v)?v:null;}

        // Grip the outer shoulders of the woven loops. When turning the bag end-first,
        // slide down the two separate stems on its near end to keep the wrists apart.
        public static Vector3 GripLocal(bool right,float turn)
        {
            var broad=new Vector3(right?.11963f:-.11963f,.23961f,right?.04384f:-.04384f);
            var narrow=new Vector3(.14977f,.16113f,right?.08671f:-.08671f);
            return Vector3.Lerp(broad,narrow,turn);
        }
        public static ValueOutput CarryContact(YanYanaGraphAuthor g,Transform kit,GameObject flow,bool right)
        {
            var local=g.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},GripLocal(right,0),GripLocal(right,1),g.Var("IntroTurn",flow)).result;
            return g.Call(typeof(Transform),"TransformPoint",kit,new[]{typeof(Vector3)},local).result;
        }
        public static ValueOutput CarryBob(YanYanaGraphAuthor g,GameObject actor,object point)
        {
            var animator=actor.GetComponentInChildren<Animator>();
            var chest=animator.GetBoneTransform(HumanBodyBones.Chest)??animator.GetBoneTransform(HumanBodyBones.Spine);
            float rest=chest.position.y-actor.transform.position.y;
            var y=g.Get(typeof(Vector3),"y",g.Get(typeof(Transform),"position",chest));var rootY=g.Get(typeof(Vector3),"y",g.Get(typeof(Transform),"position",actor.transform));
            var delta=g.Binary<ScalarSubtract>(g.Binary<ScalarSubtract>(y,rootY),rest);
            var amount=g.Call(typeof(Mathf),"Clamp",null,new[]{typeof(float),typeof(float),typeof(float)},delta,-.008f,.008f).result;
            var offset=g.Call(typeof(Vector3),"op_Multiply",null,new[]{typeof(Vector3),typeof(float)},Vector3.up,amount).result;
            return g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},point,offset).result;
        }
        public static ValueOutput CarryArc(YanYanaGraphAuthor g,GameObject actor,object point)
        {
            // Give the rounded end clearance as it swings past the knees.
            var angle=g.Binary<ScalarMultiply>(g.Var("IntroTurn"),Mathf.PI);
            var amount=g.Binary<ScalarMultiply>(g.Call(typeof(Mathf),"Sin",null,new[]{typeof(float)},angle).result,YanYanaPlayBag.TurnArc);
            var offset=g.Call(typeof(Vector3),"op_Multiply",null,new[]{typeof(Vector3),typeof(float)},g.Get(typeof(Transform),"forward",actor.transform),amount).result;
            return g.Call(typeof(Vector3),"op_Addition",null,new[]{typeof(Vector3),typeof(Vector3)},point,offset).result;
        }
        static void BindTurningArc(YanYanaGraphAuthor g,GameObject actor,Transform kit)
        {
            if(Variables.Object(g.Owner).IsDefined("IntroGripArcV3"))return;
            var set=g.Graph.units.OfType<SetMember>().Single(u=>u.member.name=="position"&&Value(g.Graph,u.target) as Transform==kit&&Value(g.Graph,u.input) is ValueOutput output&&output.unit is InvokeMember call&&call.member.name=="op_Addition");
            var point=Value(g.Graph,set.input);var arc=CarryArc(g,actor,point);foreach(var wire in g.Graph.valueConnections.Where(c=>c.destination==set.input).ToArray())g.Graph.valueConnections.Remove(wire);g.Bind(set.input,arc);g.Initial("IntroGripArcV3",true);
        }

        static Transform ContactArm(YanYanaGraphAuthor g,InvokeMember contact)
        {
            foreach(var difference in g.Graph.valueConnections.Where(c=>c.source==contact.result).Select(c=>c.destination.unit).Where(u=>u is Vector3Subtract||u is InvokeMember subtract&&subtract.member.name=="op_Subtraction"))
                foreach(var solve in g.Graph.valueConnections.Where(c=>c.source.unit==difference).Select(c=>c.destination.unit).OfType<InvokeMember>().Where(u=>u.member.name=="SolveArm"))
                    return Value(g.Graph,solve.inputParameters[0]) as Transform;
            return null;
        }
        static int CorrectContactSides(YanYanaGraphAuthor g,GameObject actor,Transform kit)
        {
            var animator=actor.GetComponentInChildren<Animator>();var left=animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);var right=animator.GetBoneTransform(HumanBodyBones.RightUpperArm);int count=0;
            foreach(var contact in g.Graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="TransformPoint"&&Value(g.Graph,u.target) as Transform==kit).ToArray())
            {
                var upper=ContactArm(g,contact);if(upper!=left&&upper!=right)continue;
                if(!(Value(g.Graph,contact.inputParameters[0]) is ValueOutput p)||!(p.unit is InvokeMember lerp)||lerp.member.name!="Lerp")continue;
                for(int i=0;i<2;i++){var input=lerp.inputParameters[i];foreach(var wire in g.Graph.valueConnections.Where(c=>c.destination==input).ToArray())g.Graph.valueConnections.Remove(wire);g.Bind(input,GripLocal(upper==right,i));}count++;
            }
            return count;
        }

        [MenuItem("Tools/Yan Yana/Art/Bind Intro Kit To Grips")]
        public static void BindCarry()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");
            var scene=SceneManager.GetActiveScene();var roots=scene.GetRootGameObjects();var all=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
            var actor=all.Single(t=>t.name=="Ada"&&t.GetComponent<Deprem.Story.StoryPlayerMovement>()).gameObject;var kit=all.Single(t=>t.name=="Efe’nin taşınabilir oyun kutusu");
            var intro=roots.SelectMany(r=>r.GetComponentsInChildren<ScriptMachine>(true)).Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");var g=new YanYanaGraphAuthor(intro);
            if(Variables.Object(g.Owner).IsDefined("IntroGripFollowsKitV2"))
            {
                int corrected=CorrectContactSides(g,actor,kit);if(corrected!=2)throw new InvalidOperationException("Expected two carrying contacts, found "+corrected);
                BindTurningArc(g,actor,kit);
                g.Dirty();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Debug.Log("Both intro contact sides verified against their actual upper-arm bones.");return;
            }
            bool Number(ValueInput input,float wanted,HashSet<IUnit> seen)
            {
                var value=Value(g.Graph,input);if(value is float f&&Mathf.Abs(f-wanted)<.000001f)return true;
                if(!(value is ValueOutput output)||!seen.Add(output.unit))return false;
                return output.unit.valueInputs.Any(p=>Number(p,wanted,seen));
            }
            int contacts=0,positions=0;
            foreach(var call in g.Graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="TransformPoint"&&Value(g.Graph,u.target) as Transform==actor.transform).ToArray())
            {
                var input=call.inputParameters[0];bool isContact=Number(input,.14f,new HashSet<IUnit>())||Number(input,-.14f,new HashSet<IUnit>());if(!isContact)continue;
                var upper=ContactArm(g,call);if(!upper)throw new InvalidOperationException("No arm attached to intro contact");bool right=upper==actor.GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.RightUpperArm);
                var replacement=CarryContact(g,kit,g.Owner,right);
                foreach(var wire in g.Graph.valueConnections.Where(c=>c.source==call.result).ToArray()){var to=wire.destination;g.Graph.valueConnections.Remove(wire);g.Bind(to,replacement);}contacts++;
            }
            foreach(var set in g.Graph.units.OfType<SetMember>().Where(u=>u.member.name=="position"&&Value(g.Graph,u.target) as Transform==kit).ToArray())
            {
                if(!(Value(g.Graph,set.input) is ValueOutput output)||!(output.unit is InvokeMember call)||call.member.name!="TransformPoint"||Value(g.Graph,call.target) as Transform!=actor.transform)continue;
                var bob=CarryBob(g,actor,output);foreach(var wire in g.Graph.valueConnections.Where(c=>c.destination==set.input).ToArray())g.Graph.valueConnections.Remove(wire);g.Bind(set.input,bob);positions++;
            }
            if(contacts!=2||positions!=1)throw new InvalidOperationException("Unexpected intro contact graph: contacts="+contacts+" positions="+positions);
            BindTurningArc(g,actor,kit);g.Initial("IntroGripFollowsKitV2",true);g.Dirty();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Debug.Log("Intro kit: two contacts follow the rotated physical handles; subtle torso movement is shared by the held item and hands.");
        }

        [MenuItem("Tools/Yan Yana/Art/Align Intro Wrists To Forearms")]
        public static void AlignWrists()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");var scene=SceneManager.GetActiveScene();var roots=scene.GetRootGameObjects();var actor=roots.SelectMany(r=>r.GetComponentsInChildren<Deprem.Story.StoryPlayerMovement>(true)).Single(m=>m.name=="Ada").gameObject;var animator=actor.GetComponentInChildren<Animator>();var machine=roots.SelectMany(r=>r.GetComponentsInChildren<ScriptMachine>(true)).Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");var g=new YanYanaGraphAuthor(machine);
            if(Variables.Object(g.Owner).IsDefined("IntroAlignedWristsV4"))return;
            foreach(bool right in new[]{false,true})
            {
                var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);var rotation=YanYanaIntroArmPoseAuthoring.HandRotation(g,actor,right);
                foreach(var set in g.Graph.units.OfType<SetMember>().Where(u=>u.member.name=="rotation"&&Value(g.Graph,u.target) as Transform==hand).ToArray()){foreach(var wire in g.Graph.valueConnections.Where(c=>c.destination==set.input).ToArray())g.Graph.valueConnections.Remove(wire);g.Bind(set.input,rotation);}
                foreach(var cache in g.Graph.units.OfType<SetVariable>().Where(u=>Value(g.Graph,u.name) as string==(right?"IntroFittedRightForearm":"IntroFittedLeftForearm")).ToArray())
                {
                    var connection=g.Graph.controlConnections.Single(c=>c.destination==cache.assign);var before=connection.source;var last=(SetMember)before.unit;var solve=(InvokeMember)g.Graph.controlConnections.Single(c=>c.destination==last.assign).source.unit;if(solve.member.name!="SolveArm")throw new InvalidOperationException("Unexpected intro arm chain");var arguments=solve.inputParameters.OrderBy(p=>p.Key).Select(p=>Value(g.Graph,p.Value)).ToArray();g.Graph.controlConnections.Remove(connection);var tail=before;
                    for(int pass=0;pass<4;pass++){tail=g.Do(tail,typeof(Deprem.Minigames.FirefighterExtinguishManager),"SolveArm",null,new[]{typeof(Transform),typeof(Transform),typeof(Transform),typeof(Vector3),typeof(Vector3)},arguments);tail=g.Set(tail,typeof(Transform),"rotation",hand,rotation);}g.Link(tail,cache.assign);
                }
            }
            g.Initial("IntroAlignedWristsV4",true);g.Dirty();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("Tools/Yan Yana/Art/Repair Intro Wrist Seams")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");
            var source=AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaCharacterStyle.Root+"/Ada_Surface.asset");
            var handIds=new HashSet<int>(YanYanaInteractionHands.Read("Ada").hands.SelectMany(h=>h.indices));
            var raw=source.vertices;var groups=Enumerable.Range(0,raw.Length).GroupBy(i=>raw[i]).Where(g=>g.Count()>1&&g.Any(handIds.Contains)).ToArray();
            var aliases=groups.SelectMany(g=>{int seed=g.First(handIds.Contains);return g.Where(i=>i!=seed).Select(i=>(seed,i));}).ToArray();
            var rows=new List<string>();
            foreach(string path in new[]{YanYanaInteractionHands.Root+"/Ada_InteractionSurface.asset",YanYanaIntroArmPoseAuthoring.MeshPath,NormalMesh})
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(mesh.vertexCount<raw.Length)throw new InvalidOperationException("Unexpected vertex layout "+path);
                var copy=UnityEngine.Object.Instantiate(mesh);var vertices=copy.vertices;var weights=copy.boneWeights;var normals=copy.normals;var tangents=copy.tangents;
                foreach(var pair in aliases){vertices[pair.i]=vertices[pair.seed];weights[pair.i]=weights[pair.seed];normals[pair.i]=normals[pair.seed];if(tangents.Length==mesh.vertexCount)tangents[pair.i]=tangents[pair.seed];}
                var shapes=new List<(string,float,Vector3[],Vector3[],Vector3[])>();
                for(int s=0;s<copy.blendShapeCount;s++)for(int f=0;f<copy.GetBlendShapeFrameCount(s);f++)
                {
                    var dv=new Vector3[mesh.vertexCount];var dn=new Vector3[mesh.vertexCount];var dt=new Vector3[mesh.vertexCount];copy.GetBlendShapeFrameVertices(s,f,dv,dn,dt);
                    foreach(var pair in aliases){dv[pair.i]=dv[pair.seed];dn[pair.i]=dn[pair.seed];dt[pair.i]=dt[pair.seed];}
                    shapes.Add((copy.GetBlendShapeName(s),copy.GetBlendShapeFrameWeight(s,f),dv,dn,dt));
                }
                copy.vertices=vertices;copy.normals=normals;copy.tangents=tangents;copy.boneWeights=weights;copy.ClearBlendShapes();foreach(var s in shapes)copy.AddBlendShapeFrame(s.Item1,s.Item2,s.Item3,s.Item4,s.Item5);
                // Rebuild the native buffers as well as the serialized mesh data.
                mesh.Clear(false);mesh.indexFormat=copy.indexFormat;mesh.vertices=copy.vertices;mesh.normals=copy.normals;mesh.tangents=copy.tangents;mesh.uv=copy.uv;mesh.uv2=copy.uv2;mesh.colors=copy.colors;mesh.boneWeights=copy.boneWeights;mesh.bindposes=copy.bindposes;mesh.subMeshCount=copy.subMeshCount;
                for(int s=0;s<copy.subMeshCount;s++)mesh.SetTriangles(copy.GetTriangles(s),s);mesh.ClearBlendShapes();foreach(var s in shapes)mesh.AddBlendShapeFrame(s.Item1,s.Item2,s.Item3,s.Item4,s.Item5);
                mesh.RecalculateBounds();mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);UnityEngine.Object.DestroyImmediate(copy);rows.Add(path+" synchronized seam aliases="+aliases.Length);
            }
            var scene=SceneManager.GetActiveScene();if(scene.path!="Assets/YanYana/Scenes/YanYana_Adventure.unity")throw new InvalidOperationException("Open Adventure scene");
            int references=0;
            var intro=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ScriptMachine>(true)).Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");
            var g=new YanYanaGraphAuthor(intro);
            foreach(var set in g.Graph.units.OfType<SetMember>().Where(u=>u.member.name=="sharedMesh").ToArray())
            {
                if(!(Value(g.Graph,set.input) is Mesh m)||AssetDatabase.GetAssetPath(m)!=YanYanaInteractionHands.Root+"/Ada_InteractionSurface.asset")continue;
                foreach(var wire in g.Graph.valueConnections.Where(c=>c.destination==set.input).ToArray())g.Graph.valueConnections.Remove(wire);
                g.Bind(set.input,AssetDatabase.LoadAssetAtPath<Mesh>(NormalMesh));references++;
            }
            g.Dirty();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            rows.Add("Intro reset references upgraded="+references);Directory.CreateDirectory("ClientExports/YanYana/IntroHandsReview");File.WriteAllLines("ClientExports/YanYana/IntroHandsReview/wrist-repair.txt",rows);
            Debug.Log(string.Join("\n",rows));
        }
    }
}
