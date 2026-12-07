// Editor authoring and verification only; the result uses native mesh skinning.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaFirePresentation
    {
        const int SleeveVertices = 222, SleeveSides = 20, ElbowCap = 220;
        const string JoinOutput = ".codex_tmp/fire_arm_constraint_recheck_20261012";
        static Vector3Int SeamKey(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x*100000),Mathf.RoundToInt(v.y*100000),Mathf.RoundToInt(v.z*100000));
        static (int,int) SeamEdge(int a,int b) => a<b?(a,b):(b,a);

        static List<int[]> UniformCutLoops(Mesh body)
        {
            var original=AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaInteractionHands.Root+"/Idil_InteractionSurface.asset");
            if(!original||original.vertexCount!=body.vertexCount)throw new InvalidOperationException("Unexpected uniform source topology.");
            var points=body.vertices;var source=original.vertices;
            if(points.Where((v,i)=>(v-source[i]).sqrMagnitude>1e-12f).Any())throw new InvalidOperationException("Uniform source positions changed.");
            var canonical=new int[points.Length];var aliases=new Dictionary<Vector3Int,int>();
            for(int i=0;i<points.Length;i++){var key=SeamKey(points[i]);if(!aliases.TryGetValue(key,out int id))aliases[key]=id=i;canonical[i]=id;}
            Dictionary<(int,int),int> Edges(int[] triangles,Dictionary<(int,int),(int,int)> real=null)
            {
                var result=new Dictionary<(int,int),int>();
                for(int i=0;i<triangles.Length;i+=3)for(int j=0;j<3;j++)
                {
                    int a=triangles[i+j],b=triangles[i+(j+1)%3];int ca=canonical[a],cb=canonical[b];if(ca==cb)continue;
                    var edge=SeamEdge(ca,cb);result.TryGetValue(edge,out int n);result[edge]=n+1;if(real!=null)real[edge]=(a,b);
                }
                return result;
            }
            var originals=Edges(original.GetTriangles(0));var realEdges=new Dictionary<(int,int),(int,int)>();var kept=Edges(body.GetTriangles(0),realEdges);
            var graph=new Dictionary<int,List<int>>();var representatives=new Dictionary<int,int>();
            foreach(var pair in kept.Where(e=>e.Value==1&&originals.TryGetValue(e.Key,out int n)&&n>=2))
            {
                int a=pair.Key.Item1,b=pair.Key.Item2;
                if(!graph.ContainsKey(a))graph[a]=new List<int>();if(!graph.ContainsKey(b))graph[b]=new List<int>();
                graph[a].Add(b);graph[b].Add(a);
                var edge=realEdges[pair.Key];representatives[canonical[edge.Item1]]=edge.Item1;representatives[canonical[edge.Item2]]=edge.Item2;
            }
            if(graph.Count==0||graph.Any(p=>p.Value.Count!=2))throw new InvalidOperationException("Uniform cut is not a pair of closed rings.");
            var unseen=new HashSet<int>(graph.Keys);var loops=new List<int[]>();
            while(unseen.Count>0)
            {
                int start=unseen.First(),previous=-1,current=start;var loop=new List<int>();
                do
                {
                    if(!unseen.Remove(current))throw new InvalidOperationException("Crossed uniform cut boundary.");
                    loop.Add(representatives[current]);int next=graph[current].First(n=>n!=previous);previous=current;current=next;
                }while(current!=start);
                if(loop.Count<8)throw new InvalidOperationException("Unexpected small cut boundary.");
                loops.Add(loop.ToArray());
            }
            if(loops.Count!=2)throw new InvalidOperationException("Expected two uniform elbow boundaries.");
            return loops;
        }

        static Vector3[] BakedWorld(SkinnedMeshRenderer skin)
        {
            var mesh=new Mesh();
            try{skin.BakeMesh(mesh,true);return mesh.vertices.Select(skin.transform.TransformPoint).ToArray();}
            finally{UnityEngine.Object.DestroyImmediate(mesh);}
        }
        static Vector3 SeamArea(Vector3[] ring)
        {
            var center=ring.Aggregate(Vector3.zero,(a,b)=>a+b)/ring.Length;var area=Vector3.zero;
            for(int i=0;i<ring.Length;i++)area+=Vector3.Cross(ring[i]-center,ring[(i+1)%ring.Length]-center);
            return area;
        }
        static float[] SeamLengths(Vector3[] ring)
        {
            var result=new float[ring.Length+1];
            for(int i=0;i<ring.Length;i++)result[i+1]=result[i]+Vector3.Distance(ring[i],ring[(i+1)%ring.Length]);
            if(result[ring.Length]<.001f)throw new InvalidOperationException("Collapsed elbow seam.");
            for(int i=1;i<result.Length;i++)result[i]/=result[ring.Length];
            return result;
        }
        static BoneWeight BodySeamWeight(BoneWeight w)
        {
            w.boneIndex0+=2;w.boneIndex1+=2;w.boneIndex2+=2;w.boneIndex3+=2;return w;
        }
        static string AssetDigest(string path)
        {
            using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(path)));
        }

        // Copy the cut boundary's native shape deltas, in the forearm bind space.
        static void CopySeamShapes(Mesh generated,SkinnedMeshRenderer body,int[] order,Matrix4x4 convert)
        {
            var source=body.sharedMesh;var normalMatrix=convert.inverse.transpose;
            bool affected=false;
            for(int shape=0;shape<source.blendShapeCount;shape++)for(int frame=0;frame<source.GetBlendShapeFrameCount(shape);frame++)
            {
                var dp=new Vector3[source.vertexCount];var dn=new Vector3[source.vertexCount];var dt=new Vector3[source.vertexCount];
                source.GetBlendShapeFrameVertices(shape,frame,dp,dn,dt);
                affected|=order.Any(i=>dp[i].sqrMagnitude+dn[i].sqrMagnitude+dt[i].sqrMagnitude>1e-16f);
            }
            if(!affected)return;
            for(int shape=0;shape<source.blendShapeCount;shape++)for(int frame=0;frame<source.GetBlendShapeFrameCount(shape);frame++)
            {
                var dp=new Vector3[source.vertexCount];var dn=new Vector3[source.vertexCount];var dt=new Vector3[source.vertexCount];
                source.GetBlendShapeFrameVertices(shape,frame,dp,dn,dt);
                var points=new Vector3[generated.vertexCount];var normals=new Vector3[generated.vertexCount];var tangents=new Vector3[generated.vertexCount];
                for(int i=0;i<order.Length;i++)
                {
                    points[SleeveVertices+i]=convert.MultiplyVector(dp[order[i]]);
                    normals[SleeveVertices+i]=normalMatrix.MultiplyVector(dn[order[i]]);
                    tangents[SleeveVertices+i]=convert.MultiplyVector(dt[order[i]]);
                }
                generated.AddBlendShapeFrame(source.GetBlendShapeName(shape),source.GetBlendShapeFrameWeight(shape,frame),points,normals,tangents);
            }
        }

        static object SeamPortValue(FlowGraph graph,ValueInput input)
        {
            var connection=graph.valueConnections.SingleOrDefault(c=>c.destination==input);
            if(connection!=null)return connection.source;
            if(input.unit.defaultValues.TryGetValue(input.key,out var value))return value;
            throw new InvalidOperationException("Shape graph has an unbound port: "+input.key);
        }
        static object SeamConstant(FlowGraph graph,ValueInput input)
        {
            var value=SeamPortValue(graph,input);
            return value is ValueOutput port&&port.unit is Literal literal?literal.value:value;
        }
        static void BindSeamShapeGraphs(SkinnedMeshRenderer body,SkinnedMeshRenderer[] sleeves,List<string> rows)
        {
            int bound=0,removed=0;bool unused=sleeves.All(s=>s.sharedMesh.blendShapeCount==0);
            foreach(var machine in UnityEngine.Object.FindObjectsByType<ScriptMachine>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var graph=machine.graph;if(graph==null)continue;
                var setters=graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="SetBlendShapeWeight"&&u.target!=null&&(SeamConstant(graph,u.target) as SkinnedMeshRenderer)==body).ToArray();
                if(setters.Length==0)continue;
                var g=new YanYanaGraphAuthor(machine);
                foreach(var setter in setters)
                {
                    var next=graph.controlConnections.Where(c=>c.source==setter.exit).ToArray();
                    if(unused)
                    {
                        if(next.Length!=1||!(next[0].destination.unit is InvokeMember first)||first.member.name!="SetBlendShapeWeight"||!sleeves.Contains(SeamConstant(graph,first.target) as SkinnedMeshRenderer))continue;
                        var middle=graph.controlConnections.Single(c=>c.source==first.exit);
                        if(!(middle.destination.unit is InvokeMember second)||second.member.name!="SetBlendShapeWeight"||!sleeves.Contains(SeamConstant(graph,second.target) as SkinnedMeshRenderer))throw new InvalidOperationException("Unexpected seam shape chain.");
                        var after=graph.controlConnections.Where(c=>c.source==second.exit).Select(c=>c.destination).ToArray();
                        var old=new HashSet<IUnit>{first,second};
                        var weightSource=graph.valueConnections.Single(c=>c.destination==first.inputParameters[1]).source.unit;
                        if(weightSource is InvokeMember get&&get.member.name=="GetBlendShapeWeight"&&graph.valueConnections.Where(c=>c.source.unit==weightSource).All(c=>old.Contains(c.destination.unit)))old.Add(weightSource);
                        foreach(var c in graph.controlConnections.Where(c=>old.Contains(c.source.unit)||old.Contains(c.destination.unit)).ToArray())graph.controlConnections.Remove(c);
                        foreach(var c in graph.valueConnections.Where(c=>old.Contains(c.source.unit)||old.Contains(c.destination.unit)).ToArray())graph.valueConnections.Remove(c);
                        foreach(var unit in old)graph.units.Remove(unit);
                        foreach(var destination in after)g.Link(setter.exit,destination);
                        removed++;continue;
                    }
                    if(next.Any(c=>c.destination.unit is InvokeMember u&&u.member.name=="SetBlendShapeWeight"&&u.target!=null&&sleeves.Contains(SeamConstant(graph,u.target) as SkinnedMeshRenderer)))continue;
                    foreach(var connection in next)graph.controlConnections.Remove(connection);
                    object index=SeamPortValue(graph,setter.inputParameters[0]);
                    var weight=g.Call(typeof(SkinnedMeshRenderer),"GetBlendShapeWeight",body,new[]{typeof(int)},index).result;
                    var p=setter.exit;
                    foreach(var sleeve in sleeves)p=g.Do(p,typeof(SkinnedMeshRenderer),"SetBlendShapeWeight",sleeve,new[]{typeof(int),typeof(float)},index,weight);
                    foreach(var connection in next)g.Link(p,connection.destination);
                    bound++;
                }
                g.Dirty();PrefabUtility.RecordPrefabInstancePropertyModifications(machine);
            }
            rows.Add("Native shape chains extended="+bound+" redundant chains removed="+removed+"; hose, feet and input graphs retained.");
        }

        // The source exporter deliberately omits shapes; seam QA must include them.
        static Vector3[] EvaluateShapedUniform(SkinnedMeshRenderer skin)
        {
            var source=skin.sharedMesh;if(source.blendShapeCount==0)return YanYanaEditableCharacterExport.EvaluateSurface(skin);var mesh=UnityEngine.Object.Instantiate(source);
            try
            {
                var vertices=source.vertices;
                for(int shape=0;shape<source.blendShapeCount;shape++)
                {
                    float weight=skin.GetBlendShapeWeight(shape);if(Mathf.Abs(weight)<1e-6f)continue;
                    if(source.GetBlendShapeFrameCount(shape)!=1)throw new InvalidOperationException("Seam QA expects the authored single-frame hand shapes.");
                    float scale=weight/source.GetBlendShapeFrameWeight(shape,0);var delta=new Vector3[source.vertexCount];
                    source.GetBlendShapeFrameVertices(shape,0,delta,null,null);
                    for(int i=0;i<vertices.Length;i++)vertices[i]+=delta[i]*scale;
                }
                mesh.vertices=vertices;
                return YanYanaEditableCharacterExport.EvaluateSurface(skin,mesh);
            }
            finally{UnityEngine.Object.DestroyImmediate(mesh);}
        }

        [MenuItem("Tools/Yan Yana/Presentation/Stitch Uniform Elbow Seams")]
        public static void StitchUniformElbowSeams()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Author sleeves in the saved Adventure scene, in Edit Mode.");
            var actor=Find("Idil");var skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>();
            var body=skins.Single(s=>s.sharedMesh&&s.sharedMesh.name=="FirefighterConnectedUniform");
            var sleeves=skins.Where(s=>s.name.EndsWith("kesintisiz kol kumaşı")).ToArray();
            if(sleeves.Length!=2)throw new InvalidOperationException("Expected both authored forearm skins.");
            var loops=UniformCutLoops(body.sharedMesh);var bodyWorld=BakedWorld(body);var usedLoops=new HashSet<int[]>();
            var untouched=new Dictionary<string,string>();
            foreach(var skin in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var assets=skin.sharedMaterials.Cast<UnityEngine.Object>().Concat(new[]{skin.sharedMesh});
                foreach(var asset in assets.Where(a=>a))
                {
                    string path=AssetDatabase.GetAssetPath(asset);
                    if(path.Length>0&&!sleeves.Any(s=>s.sharedMesh==asset)&&File.Exists(path))untouched[path]=AssetDigest(path);
                }
            }
            var rows=new List<string>();
            foreach(var sleeve in sleeves)
            {
                var old=sleeve.sharedMesh;if(old.vertexCount<SleeveVertices||sleeve.bones.Length<2)throw new InvalidOperationException("Unexpected forearm layout.");
                var rootWorld=BakedWorld(sleeve).Take(SleeveSides).ToArray();
                var loop=loops.Where(l=>!usedLoops.Contains(l)).OrderBy(l=>Vector3.Distance(l.Select(i=>bodyWorld[i]).Aggregate(Vector3.zero,(a,b)=>a+b)/l.Length,sleeve.bones[0].position)).First();
                usedLoops.Add(loop);var order=loop.ToArray();var upperWorld=order.Select(i=>bodyWorld[i]).ToArray();
                if(Vector3.Dot(SeamArea(upperWorld),SeamArea(rootWorld))<0){Array.Reverse(order);upperWorld=order.Select(i=>bodyWorld[i]).ToArray();}
                var upperCenter=upperWorld.Aggregate(Vector3.zero,(a,b)=>a+b)/upperWorld.Length;
                var lowerCenter=rootWorld.Aggregate(Vector3.zero,(a,b)=>a+b)/rootWorld.Length;
                var axis=SeamArea(rootWorld).normalized;var rootDirection=Vector3.ProjectOnPlane(rootWorld[0]-lowerCenter,axis).normalized;
                int start=Enumerable.Range(0,order.Length).OrderByDescending(i=>Vector3.Dot(rootDirection,Vector3.ProjectOnPlane(upperWorld[i]-upperCenter,axis).normalized)).First();
                order=Enumerable.Range(0,order.Length).Select(i=>order[(i+start)%order.Length]).ToArray();upperWorld=order.Select(i=>bodyWorld[i]).ToArray();
                var convert=sleeve.transform.worldToLocalMatrix*body.transform.localToWorldMatrix;
                var normalMatrix=convert.inverse.transpose;
                var vertices=old.vertices.Take(SleeveVertices).ToList();var normals=old.normals.Take(SleeveVertices).ToList();var uv=old.uv.Take(SleeveVertices).ToList();
                var weights=old.boneWeights.Take(SleeveVertices).ToList();var bodyVertices=body.sharedMesh.vertices;var bodyNormals=body.sharedMesh.normals;var bodyUv=body.sharedMesh.uv;var bodyWeights=body.sharedMesh.boneWeights;
                foreach(int i in order)
                {
                    vertices.Add(convert.MultiplyPoint3x4(bodyVertices[i]));normals.Add(normalMatrix.MultiplyVector(bodyNormals[i]).normalized);
                    uv.Add(bodyUv[i]);weights.Add(BodySeamWeight(bodyWeights[i]));
                }
                var triangles=new List<int>[old.subMeshCount];
                for(int sub=0;sub<triangles.Length;sub++)
                {
                    triangles[sub]=new List<int>();var sourceTriangles=old.GetTriangles(sub);
                    for(int i=0;i<sourceTriangles.Length;i+=3)
                        if(sourceTriangles[i]<SleeveVertices&&sourceTriangles[i+1]<SleeveVertices&&sourceTriangles[i+2]<SleeveVertices&&sourceTriangles[i]!=ElbowCap&&sourceTriangles[i+1]!=ElbowCap&&sourceTriangles[i+2]!=ElbowCap)
                            triangles[sub].AddRange(new[]{sourceTriangles[i],sourceTriangles[i+1],sourceTriangles[i+2]});
                }
                var upperLengths=SeamLengths(upperWorld);var lowerLengths=SeamLengths(rootWorld);int aIndex=0,bIndex=0;
                while(aIndex<order.Length||bIndex<SleeveSides)
                {
                    int a=SleeveVertices+aIndex%order.Length,b=bIndex%SleeveSides;
                    if(bIndex==SleeveSides||(aIndex<order.Length&&upperLengths[aIndex+1]<=lowerLengths[bIndex+1]))
                    {triangles[0].AddRange(new[]{a,SleeveVertices+(aIndex+1)%order.Length,b});aIndex++;}
                    else{triangles[0].AddRange(new[]{a,(bIndex+1)%SleeveSides,b});bIndex++;}
                }
                // The upper cap lies inside the existing uniform; the visible rim shares its deformation.
                for(int i=1;i<order.Length-1;i++)triangles[0].AddRange(new[]{SleeveVertices,SleeveVertices+i+1,SleeveVertices+i});
                var generated=new Mesh{name=old.name};generated.SetVertices(vertices);generated.SetNormals(normals);generated.SetUVs(0,uv);generated.boneWeights=weights.ToArray();
                var bodyBindConvert=body.transform.worldToLocalMatrix*sleeve.transform.localToWorldMatrix;
                generated.bindposes=old.bindposes.Take(2).Concat(body.sharedMesh.bindposes.Select(p=>p*bodyBindConvert)).ToArray();
                generated.subMeshCount=triangles.Length;for(int sub=0;sub<triangles.Length;sub++)generated.SetTriangles(triangles[sub],sub);generated.RecalculateBounds();
                CopySeamShapes(generated,body,order,convert);
                string path=AssetDatabase.GetAssetPath(old);sleeve.sharedMesh=StoreUniformMesh(generated,path);
                for(int shape=0;shape<sleeve.sharedMesh.blendShapeCount;shape++)sleeve.SetBlendShapeWeight(shape,body.GetBlendShapeWeight(shape));
                sleeve.bones=sleeve.bones.Take(2).Concat(body.bones).ToArray();EditorUtility.SetDirty(sleeve);PrefabUtility.RecordPrefabInstancePropertyModifications(sleeve);
                AssetDatabase.SaveAssetIfDirty(sleeve.sharedMesh);rows.Add(sleeve.name+": rim="+order.Length+" vertices="+sleeve.sharedMesh.vertexCount+" bones="+sleeve.bones.Length+" shapes="+sleeve.sharedMesh.blendShapeCount);
            }
            BindSeamShapeGraphs(body,sleeves,rows);
            foreach(var asset in untouched)if(AssetDigest(asset.Key)!=asset.Value)throw new InvalidOperationException("Unrelated mesh/material changed: "+asset.Key);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Directory.CreateDirectory(JoinOutput);File.WriteAllLines(JoinOutput+"/sleeve-authoring.txt",rows.Concat(new[]{"Preserved "+untouched.Count+" unrelated mesh/material assets."}));
            ReviewConnectedSleeves();
        }

        static (float gap,float rendered) MeasureUniformSeams(Transform actor)
        {
            var skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>();var body=skins.Single(s=>s.sharedMesh&&s.sharedMesh.name=="FirefighterConnectedUniform");
            var loops=UniformCutLoops(body.sharedMesh);var boundary=loops.SelectMany(l=>l).Distinct().ToArray();
            var source=body.sharedMesh.vertices;var drawnBody=BakedWorld(body);var expectedBody=EvaluateShapedUniform(body);float gap=0,rendered=0,cpuGap=0;
            foreach(var sleeve in skins.Where(s=>s.name.EndsWith("kesintisiz kol kumaşı")))
            {
                var mesh=sleeve.sharedMesh;
                if(mesh.vertexCount<=SleeveVertices||sleeve.bones.Length!=body.bones.Length+2)throw new InvalidOperationException("Forearm has no native uniform seam binding.");
                var drawn=BakedWorld(sleeve);var expected=EvaluateShapedUniform(sleeve);
                rendered=Mathf.Max(rendered,drawn.Select((v,i)=>Vector3.Distance(v,expected[i])).Max());
                var convert=sleeve.transform.worldToLocalMatrix*body.transform.localToWorldMatrix;var raw=mesh.vertices;
                for(int i=SleeveVertices;i<raw.Length;i++)
                {
                    int match=boundary.OrderBy(j=>(convert.MultiplyPoint3x4(source[j])-raw[i]).sqrMagnitude).First();
                    if(Vector3.Distance(convert.MultiplyPoint3x4(source[match]),raw[i])>.00005f)throw new InvalidOperationException("Seam vertex lost its original uniform rim.");
                    gap=Mathf.Max(gap,Vector3.Distance(drawn[i],drawnBody[match]));
                    cpuGap=Mathf.Max(cpuGap,Vector3.Distance(expected[i],expectedBody[match]));
                }
            }
            if(gap>.001f||rendered>.001f)throw new InvalidOperationException("Uniform elbow seam separated: gap="+gap+" rendered="+rendered+" cpuGap="+cpuGap+" bodyRendered="+boundary.Max(i=>Vector3.Distance(drawnBody[i],expectedBody[i]))+" activeShapes="+string.Join(",",Enumerable.Range(0,body.sharedMesh.blendShapeCount).Where(i=>body.GetBlendShapeWeight(i)>0).Select(i=>body.sharedMesh.GetBlendShapeName(i)+":"+body.GetBlendShapeWeight(i))));
            return(gap,rendered);
        }

        [MenuItem("Tools/Yan Yana/QA/Diagnose Uniform Seam Skin")]
        public static void DiagnoseUniformSeamSkin()
        {
            var actor=Find("Idil");var skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>();var body=skins.Single(s=>s.sharedMesh&&s.sharedMesh.name=="FirefighterConnectedUniform");
            var rows=new List<string>();
            foreach(var skin in skins)
            {
                var cpu=EvaluateShapedUniform(skin);var baked=BakedWorld(skin);var mesh=skin.sharedMesh;
                rows.Add(skin.name+" localScale="+skin.transform.localScale+" lossy="+skin.transform.lossyScale+" root="+skin.rootBone.name+" error="+cpu.Select((v,i)=>Vector3.Distance(v,baked[i])).Max());
                var scaled=new Mesh();skin.BakeMesh(scaled,true);var scaledWorld=scaled.vertices.Select(skin.transform.TransformPoint).ToArray();
                rows.Add("Bake true error="+cpu.Select((v,i)=>Vector3.Distance(v,scaledWorld[i])).Max()+" first="+scaledWorld[0]);UnityEngine.Object.DestroyImmediate(scaled);
                rows.Add("Shapes "+string.Join(",",Enumerable.Range(0,mesh.blendShapeCount).Select(i=>mesh.GetBlendShapeName(i)+":"+skin.GetBlendShapeWeight(i)+":"+mesh.GetBlendShapeFrameWeight(i,0))));
                if(skin!=body)continue;
                var counts=mesh.GetBonesPerVertex();rows.Add("Influences "+string.Join(",",counts.ToArray().GroupBy(i=>i).Select(g=>g.Key+":"+g.Count())));
                foreach(int i in UniformCutLoops(mesh).SelectMany(l=>l).Take(4))
                {
                    var w=mesh.boneWeights[i];var delta=new Vector3[mesh.vertexCount];var names=new List<string>();
                    for(int s=0;s<mesh.blendShapeCount;s++){mesh.GetBlendShapeFrameVertices(s,0,delta,null,null);names.Add(mesh.GetBlendShapeName(s)+":"+delta[i].ToString("F6"));}
                    rows.Add("vertex="+i+" raw="+mesh.vertices[i].ToString("F6")+" cpu="+cpu[i].ToString("F6")+" bake="+baked[i].ToString("F6")+" weights="+w.boneIndex0+":"+w.weight0+","+w.boneIndex1+":"+w.weight1+","+w.boneIndex2+":"+w.weight2+","+w.boneIndex3+":"+w.weight3+" deltas="+string.Join(";",names));
                }
            }
            File.WriteAllLines(JoinOutput+"/seam-native-diagnostic.txt",rows);
        }

        [MenuItem("Tools/Yan Yana/QA/Review Joined Uniform Seams")]
        public static void ReviewUniformSeams()
        {
            var result=MeasureUniformSeams(Find("Idil"));
            File.AppendAllText("ClientExports/YanYana/Reports/connected-fire-sleeves.txt","UNIFORM SEAM gap="+result.gap+" rendered="+result.rendered+"\n");
        }

        [MenuItem("Tools/Yan Yana/QA/Review Uniform Seam Shape Range")]
        public static void ReviewUniformSeamShapes()
        {
            var actor=Find("Idil");var skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>();
            var body=skins.Single(s=>s.sharedMesh&&s.sharedMesh.name=="FirefighterConnectedUniform");
            var joined=skins.Where(s=>s==body||s.name.EndsWith("kesintisiz kol kumaşı")).ToArray();
            var weights=joined.Select(s=>Enumerable.Range(0,s.sharedMesh.blendShapeCount).Select(s.GetBlendShapeWeight).ToArray()).ToArray();
            var rows=new List<string>();
            try
            {
                for(int pose=-1;pose<body.sharedMesh.blendShapeCount;pose++)
                {
                    foreach(var skin in joined)for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)skin.SetBlendShapeWeight(i,i==pose?100:0);
                    var result=MeasureUniformSeams(actor);rows.Add("PASS "+(pose<0?"neutral":body.sharedMesh.GetBlendShapeName(pose))+" gap="+result.gap+" rendered="+result.rendered);
                }
            }
            finally{for(int s=0;s<joined.Length;s++)for(int i=0;i<weights[s].Length;i++)joined[s].SetBlendShapeWeight(i,weights[s][i]);}
            File.WriteAllLines(JoinOutput+"/seam-shape-range.txt",rows);
        }

        static bool seamProbe;static int seamFrames,seamPreviousFrame;static float seamMaxGap,seamMaxRendered,seamMaxAngle,seamMaxSpeed;
        static Quaternion seamFirstArm;static string seamProbeReport;
        [MenuItem("Tools/Yan Yana/QA/Probe Native Play Firefighter Seams")]
        public static void ProbeNativeFirefighterSeams()
        {
            if(!EditorApplication.isPlaying||SceneManager.GetActiveScene().path!="Assets/YanYana/Editor/CastMotionReviewScene.unity")throw new InvalidOperationException("Play the prepared native cast studio first.");
            if(seamProbe)throw new InvalidOperationException("Seam probe already running.");
            seamFrames=0;seamPreviousFrame=-1;seamMaxGap=seamMaxRendered=seamMaxAngle=seamMaxSpeed=0;
            seamProbeReport=JoinOutput+"/native-sleeve-probe-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".txt";
            typeof(YanYanaNativeCastReview).GetMethod("Start",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{new[]{"Idil"}});
            seamProbe=true;RenderPipelineManager.endCameraRendering+=MeasureSeamFrame;EditorApplication.playModeStateChanged+=StopSeamProbeOnExit;
        }
        static void MeasureSeamFrame(ScriptableRenderContext context,Camera camera)
        {
            if(!seamProbe||camera.name!="Native feet view")return;
            try
            {
                bool running=(bool)typeof(YanYanaNativeCastReview).GetField("running",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
                if(!running){FinishSeamProbe(true);return;}
                if(seamPreviousFrame==Time.frameCount)return;seamPreviousFrame=Time.frameCount;
                var actor=GameObject.Find("Idil").transform;var animator=actor.GetComponentInChildren<Animator>();
                if(seamFrames==0||seamFrames==80||seamFrames==160)
                {
                    foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>s.sharedMesh&&(s.sharedMesh.name=="FirefighterConnectedUniform"||s.name.EndsWith("kesintisiz kol kumaşı"))))
                        for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)
                        {
                            string name=skin.sharedMesh.GetBlendShapeName(i);
                            skin.SetBlendShapeWeight(i,seamFrames==80&&(name=="Left_Cylinder"||name=="Right_Loop")?100:0);
                        }
                }
                var angle=animator.GetBoneTransform(HumanBodyBones.RightLowerArm).rotation;
                if(seamFrames==0)seamFirstArm=angle;seamMaxAngle=Mathf.Max(seamMaxAngle,Quaternion.Angle(seamFirstArm,angle));
                var result=MeasureUniformSeams(actor);seamMaxGap=Mathf.Max(seamMaxGap,result.gap);seamMaxRendered=Mathf.Max(seamMaxRendered,result.rendered);
                seamMaxSpeed=Mathf.Max(seamMaxSpeed,animator.GetFloat("Speed"));seamFrames++;
            }
            catch(Exception e){File.WriteAllText(seamProbeReport,"FAIL "+e);FinishSeamProbe(false);YanYanaNativeCastReview.Stop();Debug.LogException(e);}
        }
        static void FinishSeamProbe(bool complete)
        {
            seamProbe=false;RenderPipelineManager.endCameraRendering-=MeasureSeamFrame;EditorApplication.playModeStateChanged-=StopSeamProbeOnExit;
            if(!complete)return;
            string values="frames="+seamFrames+" gap="+seamMaxGap+" rendered="+seamMaxRendered+" armAngle="+seamMaxAngle+" speed="+seamMaxSpeed;
            bool pass=seamFrames>=200&&seamMaxAngle>5&&seamMaxSpeed>.5f;
            File.WriteAllText(seamProbeReport,(pass?"PASS native Animator walking seam: ":"FAIL insufficient native walking: ")+values+"\n");
            if(!pass)Debug.LogError(values);
        }
        static void StopSeamProbeOnExit(PlayModeStateChange state){if(state==PlayModeStateChange.ExitingPlayMode&&seamProbe)FinishSeamProbe(false);}
        [MenuItem("Tools/Yan Yana/QA/Return To Saved Adventure")]
        public static void ReturnToSavedAdventure()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Stop Play first.");
            EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath,OpenSceneMode.Single);
        }
    }
}
