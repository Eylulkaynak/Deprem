// Saved native meshes only. Shoes follow Foot; socks overlap them and follow LowerLeg.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace YanYana.Editor
{
    public static class YanYanaChildSneakerFinish
    {
        const string Work=".codex_tmp/cast_motion_review_20261012/child-motion-polish";
        [Serializable] sealed class Group{public int[] triangles;}
        [Serializable] sealed class Template{public Vector3[] positions;public Group[] groups;}
        static Matrix4x4 Blend(BoneWeight w,Matrix4x4[] m){var r=new Matrix4x4();for(int i=0;i<16;i++)r[i]=m[w.boneIndex0][i]*w.weight0+m[w.boneIndex1][i]*w.weight1+m[w.boneIndex2][i]*w.weight2+m[w.boneIndex3][i]*w.weight3;return r;}
        static BoneWeight Mix(BoneWeight a,BoneWeight b,float t)
        {
            var values=new Dictionary<int,float>();void Put(int k,float v){values[k]=values.TryGetValue(k,out float p)?p+v:v;}
            Put(a.boneIndex0,a.weight0*(1-t));Put(a.boneIndex1,a.weight1*(1-t));Put(a.boneIndex2,a.weight2*(1-t));Put(a.boneIndex3,a.weight3*(1-t));Put(b.boneIndex0,b.weight0*t);Put(b.boneIndex1,b.weight1*t);Put(b.boneIndex2,b.weight2*t);Put(b.boneIndex3,b.weight3*t);
            var q=values.OrderByDescending(v=>v.Value).Take(4).ToArray();var k0=new int[4];var w=new float[4];float sum=q.Sum(v=>v.Value);for(int i=0;i<q.Length;i++){k0[i]=q[i].Key;w[i]=q[i].Value/sum;}return new BoneWeight{boneIndex0=k0[0],boneIndex1=k0[1],boneIndex2=k0[2],boneIndex3=k0[3],weight0=w[0],weight1=w[1],weight2=w[2],weight3=w[3]};
        }
        static List<List<int>> BoundaryLoops(Mesh mesh,Vector3[] posed)
        {
            var unique=new Dictionary<Vector3Int,int>();var map=new int[posed.Length];
            foreach(int i in mesh.GetTriangles(0).Distinct()){var p=posed[i];var key=new Vector3Int(Mathf.RoundToInt(p.x*10000),Mathf.RoundToInt(p.y*10000),Mathf.RoundToInt(p.z*10000));if(!unique.TryGetValue(key,out int id)){id=i;unique[key]=i;}map[i]=id;}
            var counts=new Dictionary<(int,int),int>();var triangles=mesh.GetTriangles(0);
            for(int i=0;i<triangles.Length;i+=3)for(int j=0;j<3;j++){int a=map[triangles[i+j]],b=map[triangles[i+(j+1)%3]];if(a==b)continue;var key=(Mathf.Min(a,b),Mathf.Max(a,b));counts[key]=counts.TryGetValue(key,out int n)?n+1:1;}
            var adjacent=new Dictionary<int,List<int>>();foreach(var edge in counts.Where(e=>e.Value==1).Select(e=>e.Key)){if(!adjacent.ContainsKey(edge.Item1))adjacent[edge.Item1]=new List<int>();if(!adjacent.ContainsKey(edge.Item2))adjacent[edge.Item2]=new List<int>();adjacent[edge.Item1].Add(edge.Item2);adjacent[edge.Item2].Add(edge.Item1);}
            var remaining=new HashSet<int>(adjacent.Keys);var loops=new List<List<int>>();while(remaining.Count>0){var loop=new List<int>();var pending=new Stack<int>();pending.Push(remaining.First());while(pending.Count>0){int id=pending.Pop();if(!remaining.Remove(id))continue;loop.Add(id);foreach(int next in adjacent[id])pending.Push(next);}loops.Add(loop);}return loops;
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Fit Lining To Trouser Cuff Mesh")]
        public static void FitTrouserLining()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Adventure Edit Mode required");
            if(File.Exists(Work+"/fitted-trouser-ankles-v4.txt"))throw new InvalidOperationException("Fitted lining already saved");
            var root=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;var template=JsonUtility.FromJson<Template>(File.ReadAllText("ArtDirection/YanYana/Characters/SurfaceRepair/CleanSneaker.json"));var report=new List<string>();
            foreach(string name in new[]{"Arda","Umut"})
            {
                var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.enabled&&s.name=="Arda_Wardrobe"&&YanYanaCastAssets.VisibleBranch(s.transform,actor));var mesh=skin.sharedMesh;
                string temp="Assets/YanYana/Editor/"+name+"_BeforeAnkleLining.asset";File.Copy(Work+"/before-ankle-lining/"+name+".asset",temp,true);AssetDatabase.ImportAsset(temp,ImportAssetOptions.ForceSynchronousImport);var reference=AssetDatabase.LoadAssetAtPath<Mesh>(temp);EditorUtility.CopySerialized(reference,mesh);AssetDatabase.DeleteAsset(temp);
                var posed=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();var loops=BoundaryLoops(mesh,posed).Where(g=>g.Count>=12&&g.Max(i=>posed[i].y)<.4f).ToList();
                report.Add(name+": candidate cuff loops "+string.Join("; ",loops.Select(g=>g.Count+" at "+(g.Select(i=>posed[i]).Aggregate(Vector3.zero,(a,b)=>a+b)/g.Count).ToString("F4"))));
                File.WriteAllLines(Work+"/cuff-boundary-diagnostic.txt",report);if(loops.Count<2)throw new InvalidOperationException(name+": cuff boundaries not found");
                var raw=mesh.vertices.ToList();var weights=mesh.boneWeights.ToList();var uv=mesh.uv.ToList();var groups=Enumerable.Range(0,mesh.subMeshCount).Select(i=>mesh.GetTriangles(i).ToList()).ToArray();int material=Array.FindIndex(skin.sharedMaterials,m=>m.name=="CleanFootwear_Upper");int shoeStart=raw.Count-2*template.positions.Length;
                for(int side=0;side<2;side++)
                {
                    if(template.positions.Length!=562)throw new InvalidOperationException("Sneaker template topology changed");
                    // The fourth 48-vertex upper ring lies below the trouser hem.
                    // Bridging to this ring keeps the lining inside the existing shoe.
                    var shoeIds=Enumerable.Range(338,48).Select(i=>shoeStart+side*template.positions.Length+i).ToArray();var shoeRing=shoeIds.Select(i=>posed[i]).ToArray();var shoeCenter=shoeRing.Aggregate(Vector3.zero,(a,b)=>a+b)/shoeRing.Length;
                    var ring=loops.OrderBy(g=>Mathf.Abs(g.Average(i=>posed[i].x)-shoeCenter.x)).ThenBy(g=>g.Average(i=>posed[i].y)).First();loops.Remove(ring);var cuffCenter=ring.Select(i=>posed[i]).Aggregate(Vector3.zero,(a,b)=>a+b)/ring.Count;ring=ring.OrderBy(i=>Mathf.Atan2(posed[i].z-cuffCenter.z,posed[i].x-cuffCenter.x)).ToList();
                    var bottom=shoeCenter;int start=raw.Count,n=ring.Count;const int rows=2;
                    // Both rims copy existing mesh vertices and their exact native weights.
                    // This preserves the flexible shoe collar as well as the trouser edge.
                    for(int j=0;j<n;j++){int id=ring[j];raw.Add(raw[id]);weights.Add(weights[id]);uv.Add(uv[id]);}
                    for(int j=0;j<n;j++){float angle=Mathf.Atan2(posed[ring[j]].z-cuffCenter.z,posed[ring[j]].x-cuffCenter.x)*Mathf.Rad2Deg;int id=shoeIds.OrderBy(i=>Mathf.Abs(Mathf.DeltaAngle(angle,Mathf.Atan2(posed[i].z-shoeCenter.z,posed[i].x-shoeCenter.x)*Mathf.Rad2Deg))).First();raw.Add(raw[id]);weights.Add(weights[id]);uv.Add(uv[id]);}
                    bool upwards=bottom.y>cuffCenter.y;
                    for(int row=0;row<rows-1;row++)for(int j=0;j<n;j++){int a=start+row*n+j,b=start+row*n+(j+1)%n,c=a+n,d=b+n;groups[material].AddRange(upwards?new[]{a,c,b,b,c,d}:new[]{a,b,c,b,d,c});}
                    report.Add(name+": cuff="+cuffCenter.ToString("F4")+", shoe="+shoeCenter.ToString("F4")+", matched rim vertices="+n);
                }
                var binds=mesh.bindposes;mesh.Clear(false);mesh.indexFormat=raw.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;mesh.SetVertices(raw);mesh.SetUVs(0,uv);mesh.boneWeights=weights.ToArray();mesh.bindposes=binds;mesh.subMeshCount=groups.Length;for(int i=0;i<groups.Length;i++)mesh.SetTriangles(groups[i],i);YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);
            }
            AssetDatabase.SaveAssets();File.WriteAllLines(Work+"/fitted-trouser-ankles-v4.txt",report);Debug.Log(string.Join("\n",report));
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Line Child Trouser Ankles")]
        public static void LineTrouserAnkles()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Adventure Edit Mode required");
            if(File.Exists(Work+"/trouser-ankle-lining.txt"))throw new InvalidOperationException("Ankle lining already saved");
            var root=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;var report=new List<string>();
            foreach(string name in new[]{"Arda","Umut"})
            {
                var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);
                var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));
                var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.enabled&&s.name=="Arda_Wardrobe"&&YanYanaCastAssets.VisibleBranch(s.transform,actor));var mesh=skin.sharedMesh;
                if(mesh.blendShapeCount!=0)throw new InvalidOperationException("Unexpected trouser shape frames");
                string backup=Work+"/before-ankle-lining/"+name+".asset";Directory.CreateDirectory(Path.GetDirectoryName(backup));File.Copy(AssetDatabase.GetAssetPath(mesh),backup,false);
                var raw=mesh.vertices.ToList();var weights=mesh.boneWeights.ToList();var uv=mesh.uv.ToList();var groups=Enumerable.Range(0,mesh.subMeshCount).Select(i=>mesh.GetTriangles(i).ToList()).ToArray();
                int material=Array.FindIndex(skin.sharedMaterials,m=>m.name=="CleanFootwear_Upper");if(material<0)throw new InvalidOperationException("Shoe upper material missing");
                var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();var p=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();float scale=(p.Max(v=>v.y)-p.Min(v=>v.y))/.80f;
                foreach(var side in new[]{0,1})
                {
                    var foot=animator.GetBoneTransform(side==0?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot);var leg=animator.GetBoneTransform(side==0?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg);int li=Array.IndexOf(skin.bones,leg);
                    var center=actor.InverseTransformPoint(foot.position);var axis=(actor.InverseTransformPoint(leg.position)-center).normalized;var right=Vector3.ProjectOnPlane(Vector3.right,axis).normalized;var forward=Vector3.Cross(right,axis).normalized;
                    int Add(Vector3 q){int i=raw.Count;raw.Add(poses[li].inverse.MultiplyPoint3x4(q));weights.Add(new BoneWeight{boneIndex0=li,weight0=1});uv.Add(Vector2.zero);return i;}
                    const int sides=40,rows=9;int start=raw.Count;
                    for(int row=0;row<rows;row++)for(int j=0;j<sides;j++)
                    {
                        float t=row/(float)(rows-1),angle=j*Mathf.PI*2/sides;float height=Mathf.Lerp(.15f,-.025f,t)*scale;float radius=Mathf.Lerp(.034f,.038f,Mathf.Sin(t*Mathf.PI))*scale;
                        Add(center+axis*height+(right*Mathf.Cos(angle)+forward*Mathf.Sin(angle))*radius);
                    }
                    for(int row=0;row<rows-1;row++)for(int j=0;j<sides;j++){int a=start+row*sides+j,b=start+row*sides+(j+1)%sides,c=a+sides,d=b+sides;groups[material].AddRange(new[]{a,b,c,b,d,c});}
                    int top=Add(center+axis*.15f*scale),bottom=Add(center-axis*.025f*scale);
                    for(int j=0;j<sides;j++){int next=(j+1)%sides;groups[material].AddRange(new[]{top,start+next,start+j,bottom,start+(rows-1)*sides+j,start+(rows-1)*sides+next});}
                }
                var binds=mesh.bindposes;mesh.Clear(false);mesh.indexFormat=raw.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;mesh.SetVertices(raw);mesh.SetUVs(0,uv);mesh.boneWeights=weights.ToArray();mesh.bindposes=binds;mesh.subMeshCount=groups.Length;for(int i=0;i<groups.Length;i++)mesh.SetTriangles(groups[i],i);
                YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);report.Add(name+": closed ankle lining inside trouser cuffs and shoes; lower-leg binding; vertices="+mesh.vertexCount);
            }
            AssetDatabase.SaveAssets();File.WriteAllLines(Work+"/trouser-ankle-lining.txt",report);Debug.Log(string.Join("\n",report));
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Build Connected Child Sneakers And Socks")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Adventure Edit Mode required");if(File.Exists(Work+"/clean-sneakers.txt"))throw new InvalidOperationException("Sneakers already finished");
            var root=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;var template=JsonUtility.FromJson<Template>(File.ReadAllText("ArtDirection/YanYana/Characters/SurfaceRepair/CleanSneaker.json"));var report=new List<string>();
            foreach(string name in new[]{"Ece","Mina"})
            {
                var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.enabled&&s.name=="Ece_Wardrobe"&&YanYanaCastAssets.VisibleBranch(s.transform,actor));var mesh=skin.sharedMesh;
                if(mesh.blendShapeCount!=0||skin.sharedMaterials.Length!=5)throw new InvalidOperationException("Unexpected child mesh layout");
                string temp="Assets/YanYana/Editor/"+name+"_SourceFootRest.asset";File.Copy(Work+"/backup/"+AssetDatabase.GetAssetPath(mesh),temp,true);AssetDatabase.ImportAsset(temp,ImportAssetOptions.ForceSynchronousImport);var reference=AssetDatabase.LoadAssetAtPath<Mesh>(temp);var rest=YanYanaEditableCharacterExport.EvaluateSurface(skin,reference).Select(actor.InverseTransformPoint).ToArray();var referenceRaw=reference.vertices;var referenceWeights=reference.boneWeights;AssetDatabase.DeleteAsset(temp);
                var raw=mesh.vertices.ToList();var uv=mesh.uv.ToList();var weights=mesh.boneWeights.ToList();for(int i=0;i<rest.Length;i++)if(rest[i].y<.28f){raw[i]=referenceRaw[i];weights[i]=referenceWeights[i];}mesh.SetVertices(raw);mesh.boneWeights=weights.ToArray();
                var posed=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToList();var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
                var groups=Enumerable.Range(0,mesh.subMeshCount).Select(i=>mesh.GetTriangles(i).ToList()).ToList();int shoeStart=groups.Count;for(int i=0;i<3;i++)groups.Add(new List<int>());
                var feet=new[]{HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot}.Select(animator.GetBoneTransform).ToArray();var toes=new[]{HumanBodyBones.LeftToes,HumanBodyBones.RightToes}.Select(animator.GetBoneTransform).ToArray();var legs=new[]{HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg}.Select(animator.GetBoneTransform).ToArray();var fp=feet.Select(f=>actor.InverseTransformPoint(f.position)).ToArray();
                float scale=(rest.Max(p=>p.y)-rest.Min(p=>p.y))/1.71f;var cuts=fp.Select(p=>p.y+.17f*scale).ToArray();var cutVertices=new[]{new HashSet<int>(),new HashSet<int>()};var crossings=new Dictionary<(int,int,int),int>();
                int Side(Vector3 p)=>Mathf.Abs(p.x-fp[0].x)<Mathf.Abs(p.x-fp[1].x)?0:1;
                int Add(Vector3 p,BoneWeight w,Vector2 tex){int i=raw.Count;raw.Add(Blend(w,poses).inverse.MultiplyPoint3x4(p));weights.Add(w);uv.Add(tex);posed.Add(p);return i;}
                int Crossing(int a,int b,int side)
                {
                    var key=(Mathf.Min(a,b),Mathf.Max(a,b),side);if(crossings.TryGetValue(key,out int known))return known;float t=(cuts[side]-posed[a].y)/(posed[b].y-posed[a].y);int id=Add(Vector3.Lerp(posed[a],posed[b],t),Mix(weights[a],weights[b],t),Vector2.Lerp(uv[a],uv[b],t));crossings[key]=id;cutVertices[side].Add(id);return id;
                }
                var kept=new List<int>();var old=groups[0];for(int i=0;i<old.Count;i+=3)
                {
                    var tri=new[]{old[i],old[i+1],old[i+2]};int side=Side((posed[tri[0]]+posed[tri[1]]+posed[tri[2]])/3);var polygon=new List<int>();
                    for(int j=0;j<3;j++){int a=tri[j],b=tri[(j+1)%3];bool insideA=posed[a].y>=cuts[side],insideB=posed[b].y>=cuts[side];if(insideA)polygon.Add(a);if(insideA!=insideB)polygon.Add(Crossing(a,b,side));}
                    for(int j=1;j<polygon.Count-1;j++)kept.AddRange(new[]{polygon[0],polygon[j],polygon[j+1]});
                }groups[0]=kept;
                for(int side=0;side<2;side++)
                {
                    int fi=Array.IndexOf(skin.bones,feet[side]),li=Array.IndexOf(skin.bones,legs[side]);var ring=cutVertices[side].GroupBy(i=>new Vector3Int(Mathf.RoundToInt(posed[i].x*100000),Mathf.RoundToInt(posed[i].y*100000),Mathf.RoundToInt(posed[i].z*100000))).Select(g=>g.First()).ToArray();if(ring.Length<12)throw new InvalidOperationException(name+": calf ring missing");var center=ring.Select(i=>posed[i]).Aggregate(Vector3.zero,(a,b)=>a+b)/ring.Length;ring=ring.OrderBy(i=>Mathf.Atan2(posed[i].z-center.z,posed[i].x-center.x)).ToArray();
                    int start=raw.Count;const int rows=8;var bottom=fp[side]-Vector3.up*.04f*scale;int n=ring.Length;
                    for(int row=0;row<rows;row++)for(int j=0;j<n;j++)
                    {
                        float t=row/(float)(rows-1);var radial=Vector3.ProjectOnPlane(posed[ring[j]]-center,Vector3.up);var p=Vector3.Lerp(center,bottom,t)+Vector3.Lerp(radial,radial.normalized*.029f*scale,t);var w=row==0?weights[ring[j]]:new BoneWeight{boneIndex0=li,weight0=1};Add(p,w,Vector2.zero);
                    }
                    for(int row=0;row<rows-1;row++)for(int j=0;j<n;j++){int a=start+row*n+j,b=start+row*n+(j+1)%n,c=a+n,d=b+n;groups[shoeStart+2].AddRange(new[]{a,b,c,b,d,c});}
                    int cap=Add(bottom,new BoneWeight{boneIndex0=li,weight0=1},Vector2.zero);for(int j=0;j<n;j++)groups[shoeStart+2].AddRange(new[]{cap,start+(rows-1)*n+(j+1)%n,start+(rows-1)*n+j});
                    var direction=actor.InverseTransformVector(toes[side].position-feet[side].position);direction.y=0;if(direction.z<0)direction=-direction;if(direction.sqrMagnitude<.0001f)direction=Vector3.forward;var rotation=Quaternion.LookRotation(direction,Vector3.up);float floor=rest.Where(p=>Side(p)==side).Min(p=>p.y);var shoeCenter=new Vector3(fp[side].x,floor,fp[side].z);int shoe=raw.Count;
                    foreach(var v in template.positions){var q=v;float widen=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.095f,.155f,v.y));q.x*=Mathf.Lerp(1,1.4f,widen);q.z=-.019f+(q.z+.019f)*Mathf.Lerp(1,1.4f,widen);if(q.y>.095f)q.y=.095f+(q.y-.095f)*.6f;Add(shoeCenter+rotation*(q*scale),new BoneWeight{boneIndex0=fi,weight0=1},Vector2.zero);}
                    for(int i=0;i<3;i++)groups[shoeStart+i].AddRange(template.groups[i].triangles.Select(v=>v+shoe));
                }
                var materials=skin.sharedMaterials.ToList();var colors=new[]{name=="Ece"?new Color(.48f,.28f,.70f):new Color(.2174f,.3981f,.4376f),new Color(.84f,.86f,.85f),new Color(.94f,.95f,.93f)};var labels=new[]{"Upper","Sole","Laces"};for(int i=0;i<3;i++){var mat=AssetDatabase.LoadAssetAtPath<Material>(YanYanaCastAssets.Root+"/"+name+"/CleanFootwear_"+labels[i]+".mat");mat.SetColor("_BaseColor",colors[i]);mat.SetFloat("_SpecularHighlights",0);mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");EditorUtility.SetDirty(mat);materials.Add(mat);}
                var binds=mesh.bindposes;mesh.Clear(false);mesh.indexFormat=raw.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;mesh.SetVertices(raw);mesh.SetUVs(0,uv);mesh.boneWeights=weights.ToArray();mesh.bindposes=binds;mesh.subMeshCount=groups.Count;for(int i=0;i<groups.Count;i++)mesh.SetTriangles(groups[i],i);skin.sharedMaterials=materials.ToArray();YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);EditorUtility.SetDirty(skin);PrefabUtility.RecordPrefabInstancePropertyModifications(skin);report.Add(name+": closed low sneakers and continuous calf socks; hand lining retained; vertices="+mesh.vertexCount);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());File.WriteAllLines(Work+"/clean-sneakers.txt",report);Debug.Log(string.Join("\n",report));
        }
    }
}
