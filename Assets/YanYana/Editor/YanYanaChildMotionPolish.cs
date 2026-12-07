// Editor-only authoring: saved mesh weights, collar geometry and materials.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace YanYana.Editor
{
    public static class YanYanaChildMotionPolish
    {
        const string Work=".codex_tmp/cast_motion_review_20261012/child-motion-polish";
        const string Records="ArtDirection/YanYana/Characters/CastRefreshSources.json";
        static Matrix4x4 Blend(BoneWeight w,Matrix4x4[] p)
        {var m=new Matrix4x4();for(int i=0;i<16;i++)m[i]=p[w.boneIndex0][i]*w.weight0+p[w.boneIndex1][i]*w.weight1+p[w.boneIndex2][i]*w.weight2+p[w.boneIndex3][i]*w.weight3;return m;}
        static BoneWeight Pair(int a,int b,float t)=>t<=.5f?new BoneWeight{boneIndex0=a,weight0=1-t,boneIndex1=b,weight1=t}:new BoneWeight{boneIndex0=b,weight0=t,boneIndex1=a,weight1=1-t};
        static void Backup(string path){var dest=Work+"/backup/"+path;Directory.CreateDirectory(Path.GetDirectoryName(dest));if(!File.Exists(dest))File.Copy(path,dest);}
        [Serializable] sealed class SneakerProfile {public Vector3[] positions;}
        static SkinnedMeshRenderer Skin(Transform actor,string name)=>actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.enabled&&s.name==name&&YanYanaCastAssets.VisibleBranch(s.transform,actor));
        static Animator Rig(Transform actor)=>actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));
        static Mesh Original(YanYanaCastAssets.Source record)=>AssetDatabase.LoadAllAssetsAtPath(record.mesh.path).OfType<Mesh>().First(m=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string guid,out long id);return id==record.mesh.id;});
        static void Feet(Transform actor,YanYanaCastAssets.Manifest manifest,List<string> report)
        {
            var skin=Skin(actor,"Ece_Wardrobe");var mesh=skin.sharedMesh;Backup(AssetDatabase.GetAssetPath(mesh));var animator=Rig(actor);
            var record=manifest.sources.First(s=>s.actor==actor.name&&s.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));var original=Original(record);
            var p=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();var weights=mesh.boneWeights;
            var foot=new[]{HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot}.Select(animator.GetBoneTransform).ToArray();var lower=new[]{HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg}.Select(animator.GetBoneTransform).ToArray();
            var fp=foot.Select(t=>actor.InverseTransformPoint(t.position)).ToArray();int count=0;
            foreach(int i in mesh.GetTriangles(0).Distinct().Where(i=>i<original.vertexCount))
            {
                int side=Mathf.Abs(p[i].x-fp[0].x)<Mathf.Abs(p[i].x-fp[1].x)?0:1;float h=p[i].y-fp[side].y;
                if(h>.105f)continue;float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.055f,.105f,h));
                // Weight painting is performed in the authored bind space. The shoe
                // keeps its source shape; freezing an animated pose would bake in the bend.
                weights[i]=Pair(Array.IndexOf(skin.bones,foot[side]),Array.IndexOf(skin.bones,lower[side]),t);count++;
            }
            mesh.boneWeights=weights;int seams=YanYanaMotionSurfaceRepair.Stitch(mesh,original,skin,actor);YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);
            report.Add(actor.name+": rigid source sneaker weights="+count+", seam copies="+seams+", original shape frames="+mesh.blendShapeCount);
        }
        static List<int> Collar(Mesh mesh,Vector3[] p,float headY)
        {
            var ids=new Dictionary<Vector3Int,int>();var map=new int[p.Length];var rep=new List<int>();
            for(int i=0;i<p.Length;i++){var key=new Vector3Int(Mathf.RoundToInt(p[i].x*10000),Mathf.RoundToInt(p[i].y*10000),Mathf.RoundToInt(p[i].z*10000));if(!ids.TryGetValue(key,out int id)){id=rep.Count;rep.Add(i);ids[key]=id;}map[i]=id;}
            var edges=new Dictionary<(int,int),int>();var tri=mesh.GetTriangles(0);
            for(int i=0;i<tri.Length;i+=3)for(int j=0;j<3;j++){int a=map[tri[i+j]],b=map[tri[i+(j+1)%3]];if(a==b)continue;var k=(Mathf.Min(a,b),Mathf.Max(a,b));edges[k]=edges.TryGetValue(k,out int n)?n+1:1;}
            var adj=new Dictionary<int,List<int>>();foreach(var e in edges.Where(e=>e.Value==1).Select(e=>e.Key)){if(!adj.ContainsKey(e.Item1))adj[e.Item1]=new List<int>();if(!adj.ContainsKey(e.Item2))adj[e.Item2]=new List<int>();adj[e.Item1].Add(e.Item2);adj[e.Item2].Add(e.Item1);}
            var remain=new HashSet<int>(adj.Keys);var groups=new List<List<int>>();while(remain.Count>0){var group=new List<int>();var pending=new Stack<int>();pending.Push(remain.First());while(pending.Count>0){int i=pending.Pop();if(!remain.Remove(i))continue;group.Add(i);foreach(int j in adj[i])pending.Push(j);}if(group.All(i=>adj[i].Count==2))groups.Add(group);}
            var ring=groups.Where(g=>g.Count>50&&Mathf.Abs(g.Average(i=>p[rep[i]].y)-headY)<.10f).OrderByDescending(g=>g.Count).First();
            var ordered=new List<int>();int last=-1,current=ring[0];do{ordered.Add(rep[current]);int next=adj[current].First(i=>i!=last);last=current;current=next;}while(current!=ring[0]&&ordered.Count<=ring.Count);
            if(ordered.Count!=ring.Count)throw new InvalidOperationException("Collar loop is not closed");return ordered;
        }
        static void Neck(Transform actor,YanYanaCastAssets.Manifest manifest,List<string> report)
        {
            var source=Skin(actor,"Arda_Wardrobe");var mesh=source.sharedMesh;var animator=Rig(actor);var neck=animator.GetBoneTransform(HumanBodyBones.Neck);var head=animator.GetBoneTransform(HumanBodyBones.Head);int ni=Array.IndexOf(source.bones,neck),hi=Array.IndexOf(source.bones,head);
            var hp=actor.InverseTransformPoint(head.position);var np=actor.InverseTransformPoint(neck.position);float scale=Vector3.Distance(hp,np)/.128f;
            var p=YanYanaEditableCharacterExport.EvaluateSurface(source).Select(actor.InverseTransformPoint).ToArray();var ring=Collar(mesh,p,hp.y);var poses=source.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
            var raw=new List<Vector3>();var weights=new List<BoneWeight>();var skinFaces=new List<int>();var clothFaces=new List<int>();
            int Add(Vector3 q,BoneWeight w){int i=raw.Count;raw.Add(Blend(w,poses).inverse.MultiplyPoint3x4(q));weights.Add(w);return i;}
            BoneWeight W(float t)=>Pair(ni,hi,t);
            const int sides=40,rows=8;
            for(int r=0;r<rows;r++)for(int j=0;j<sides;j++){float t=r/(float)(rows-1),angle=j*Mathf.PI*2/sides;var center=Vector3.Lerp(hp-Vector3.up*.105f*scale,hp+Vector3.up*.045f*scale,t);Add(center+new Vector3(Mathf.Cos(angle)*Mathf.Lerp(.048f,.065f,t)*scale,0,Mathf.Sin(angle)*Mathf.Lerp(.036f,.048f,t)*scale),W(Mathf.SmoothStep(0,1,t)));}
            for(int r=0;r<rows-1;r++)for(int j=0;j<sides;j++){int a=r*sides+j,b=r*sides+(j+1)%sides,c=a+sides,d=b+sides;skinFaces.AddRange(new[]{a,c,b,b,c,d});}
            int outer=raw.Count;foreach(int i in ring){raw.Add(mesh.vertices[i]);weights.Add(mesh.boneWeights[i]);}
            int inner=raw.Count;foreach(int i in ring){var direction=Vector3.ProjectOnPlane(p[i]-hp,Vector3.up).normalized;Add(hp-Vector3.up*.025f*scale+new Vector3(direction.x*.046f*scale,0,direction.z*.034f*scale),W(.7f));}
            for(int i=0;i<ring.Count;i++){int j=(i+1)%ring.Count;clothFaces.AddRange(new[]{outer+i,outer+j,inner+i,outer+j,inner+j,inner+i});}
            string identity=YanYanaResidentWorkshop.Identity(actor.name),folder=YanYanaCastAssets.Root+"/"+identity,path=folder+"/CollarLining.asset";
            var lining=new Mesh{name=identity+" closed collar and neck"};lining.SetVertices(raw);lining.SetUVs(0,Enumerable.Repeat(Vector2.zero,raw.Count).ToList());lining.boneWeights=weights.ToArray();lining.bindposes=mesh.bindposes;lining.subMeshCount=2;lining.SetTriangles(skinFaces,0);lining.SetTriangles(clothFaces,1);AssetDatabase.CreateAsset(lining,path);
            var child=new GameObject("Closed sweater collar").transform;child.SetParent(source.transform.parent,false);child.localPosition=source.transform.localPosition;child.localRotation=source.transform.localRotation;child.localScale=source.transform.localScale;
            var renderer=child.gameObject.AddComponent<SkinnedMeshRenderer>();renderer.bones=source.bones;renderer.rootBone=source.rootBone;renderer.sharedMesh=lining;renderer.updateWhenOffscreen=true;
            Material Mat(string name,Color color){var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name};m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.1f);m.SetFloat("_SpecularHighlights",0);m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");m.SetFloat("_Cull",0);AssetDatabase.CreateAsset(m,folder+"/"+name+".mat");return m;}
            var tint=Skin(actor,"Arda_SculptedBody").sharedMaterials[0].GetColor("_BaseColor");renderer.sharedMaterials=new[]{Mat("CollarSkin",new Color(.8f,.537255f,.482353f)*tint),Mat("SweaterInner",source.sharedMaterials[0].GetColor("_WardrobeColor")*.85f)};
            YanYanaCastAssets.RecalculatePosedNormals(lining,renderer,actor);EditorUtility.SetDirty(lining);EditorUtility.SetDirty(renderer);
            YanYanaCastAssets.AssetRef Ref(UnityEngine.Object o){AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string guid,out long id);return new YanYanaCastAssets.AssetRef{path=AssetDatabase.GetAssetPath(o),id=id};}
            manifest.sources.Add(new YanYanaCastAssets.Source{actor=actor.name,renderer=AnimationUtility.CalculateTransformPath(child,actor),enabled=true,mesh=Ref(lining),materials=renderer.sharedMaterials.Select(Ref).ToArray()});report.Add(actor.name+": closed native collar, rim="+ring.Count);
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Polish Child Motion")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Saved Adventure Edit Mode required");
            Directory.CreateDirectory(Work);if(File.Exists(Work+"/applied.txt"))throw new InvalidOperationException("Already applied");Backup(Records);Backup(YanYanaAdventureBuilder.ScenePath);
            var manifest=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText(Records));var root=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;var report=new List<string>();
            foreach(string name in new[]{"Ece","Mina","Arda","Umut"}){var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);if(name=="Ece"||name=="Mina")Feet(actor,manifest,report);else Neck(actor,manifest,report);}
            string maskPath=YanYanaCastAssets.Root+"/RegionMasks/Mina_SemanticRegions.png";var importer=(TextureImporter)AssetImporter.GetAtPath(maskPath);importer.sRGBTexture=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=true;importer.filterMode=FilterMode.Trilinear;importer.maxTextureSize=2048;importer.SaveAndReimport();
            var mina=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)=="Mina");var material=Skin(mina,"Ece_Wardrobe").sharedMaterials[0];Backup(AssetDatabase.GetAssetPath(material));material.SetTexture("_WardrobeRegions",AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath));material.SetFloat("_WardrobeMode",12);EditorUtility.SetDirty(material);
            File.WriteAllText(Records,JsonUtility.ToJson(manifest,true));AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());File.WriteAllLines(Work+"/applied.txt",report);Debug.Log(string.Join("\n",report));
        }
        [MenuItem("Tools/Yan Yana/QA/Record Four Repaired Children")]
        public static void Record()=>typeof(YanYanaNativeCastReview).GetMethod("Start",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{new[]{"Ece","Mina","Arda","Umut"}});
        [MenuItem("Tools/Yan Yana/QA/Record Two Repaired Children")]
        public static void RecordTwo()=>typeof(YanYanaNativeCastReview).GetMethod("Start",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{new[]{"Ece","Mina"}});
        [MenuItem("Tools/Yan Yana/QA/Record Repaired Trouser Cuffs")]
        public static void RecordCuffs()=>typeof(YanYanaNativeCastReview).GetMethod("Start",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{new[]{"Arda","Umut"}});
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Close Child Trouser Cuffs")]
        public static void CloseCuffs()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");if(File.Exists(Work+"/trouser-cuffs.txt"))throw new InvalidOperationException("Cuffs already closed");
            var root=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;var profile=JsonUtility.FromJson<SneakerProfile>(File.ReadAllText("ArtDirection/YanYana/Characters/SurfaceRepair/CleanSneaker.json")).positions;var report=new List<string>();
            foreach(string name in new[]{"Arda","Umut"})
            {
                var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);var skin=Skin(actor,"Arda_Wardrobe");var mesh=skin.sharedMesh;Backup(AssetDatabase.GetAssetPath(mesh));var raw=mesh.vertices;var weights=mesh.boneWeights;int start=raw.Length-2*profile.Length;
                var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();var p=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();float scale=(p.Max(v=>v.y)-p.Min(v=>v.y))/.80f;
                for(int side=0;side<2;side++)for(int j=0;j<profile.Length;j++){float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.095f,.15f,profile[j].y));if(t<=0)continue;int i=start+side*profile.Length+j;raw[i]+=Blend(weights[i],poses).inverse.MultiplyVector(Vector3.up*.022f*scale*t);}
                mesh.vertices=raw;YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);report.Add(name+": upper shoe collar overlaps animated trouser cuff");
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());File.WriteAllLines(Work+"/trouser-cuffs.txt",report);
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Rebind Child Footwear In Posed Space")]
        public static void RebindFeet()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");var root=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;var report=new List<string>();
            foreach(string name in new[]{"Ece","Mina"})
            {
                var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);var skin=Skin(actor,"Ece_Wardrobe");var mesh=skin.sharedMesh;var animator=Rig(actor);
                string temp="Assets/YanYana/Editor/"+name+"_FootBindReference.asset";File.Copy(Work+"/backup/"+AssetDatabase.GetAssetPath(mesh),temp,true);AssetDatabase.ImportAsset(temp,ImportAssetOptions.ForceSynchronousImport);var reference=AssetDatabase.LoadAssetAtPath<Mesh>(temp);
                var originalPoints=YanYanaEditableCharacterExport.EvaluateSurface(skin,reference).Select(actor.InverseTransformPoint).ToArray();var oldRaw=reference.vertices;var oldWeights=reference.boneWeights;AssetDatabase.DeleteAsset(temp);
                var raw=mesh.vertices;var weights=mesh.boneWeights;var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
                var feet=new[]{HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot}.Select(animator.GetBoneTransform).ToArray();var legs=new[]{HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg}.Select(animator.GetBoneTransform).ToArray();var fp=feet.Select(t=>actor.InverseTransformPoint(t.position)).ToArray();int count=0;
                foreach(int i in mesh.GetTriangles(0).Distinct())
                {
                    if(i>=oldRaw.Length)continue;var p=originalPoints[i];int side=Mathf.Abs(p.x-fp[0].x)<Mathf.Abs(p.x-fp[1].x)?0:1;float h=p.y-fp[side].y;if(h>.12f)continue;raw[i]=oldRaw[i];weights[i]=oldWeights[i];if(h>.105f)continue;
                    float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.055f,.105f,h));var next=Pair(Array.IndexOf(skin.bones,feet[side]),Array.IndexOf(skin.bones,legs[side]),t);
                    raw[i]=Blend(next,poses).inverse.MultiplyPoint3x4(p);weights[i]=next;count++;
                }
                mesh.vertices=raw;mesh.boneWeights=weights;YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);report.Add(name+": pose-preserving foot bindings="+count);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());File.WriteAllLines(Work+"/posed-foot-rebind.txt",report);Debug.Log(string.Join("\n",report));
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Finish Child Wrist And Ankle Transitions")]
        public static void FinishTransitions()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Adventure Edit Mode required");
            string receipt=Work+"/transitions.txt";if(File.Exists(receipt))throw new InvalidOperationException("Transitions already applied");
            var root=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;var report=new List<string>();
            foreach(string name in new[]{"Ece","Mina"})
            {
                var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);var skin=Skin(actor,"Ece_Wardrobe");var mesh=skin.sharedMesh;var animator=Rig(actor);
                string temp="Assets/YanYana/Editor/"+name+"_FootWeightReference.asset";File.Copy(Work+"/backup/"+AssetDatabase.GetAssetPath(mesh),temp,true);AssetDatabase.ImportAsset(temp,ImportAssetOptions.ForceSynchronousImport);var before=AssetDatabase.LoadAssetAtPath<Mesh>(temp);
                mesh.vertices=before.vertices;mesh.boneWeights=before.boneWeights;AssetDatabase.DeleteAsset(temp);
                var points=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();var raw=mesh.vertices.ToList();var weights=mesh.boneWeights.ToList();var uv=mesh.uv.ToList();var groups=Enumerable.Range(0,mesh.subMeshCount).Select(i=>mesh.GetTriangles(i).ToList()).ToArray();var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
                var feet=new[]{HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot}.Select(animator.GetBoneTransform).ToArray();var legs=new[]{HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg}.Select(animator.GetBoneTransform).ToArray();var fp=feet.Select(t=>actor.InverseTransformPoint(t.position)).ToArray();
                foreach(int i in groups[0].Distinct())
                {
                    int side=Mathf.Abs(points[i].x-fp[0].x)<Mathf.Abs(points[i].x-fp[1].x)?0:1;float h=points[i].y-fp[side].y;if(h>.075f)continue;
                    float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.025f,.070f,h));weights[i]=Pair(Array.IndexOf(skin.bones,feet[side]),Array.IndexOf(skin.bones,legs[side]),t);
                }
                int handSlot=Array.FindIndex(skin.sharedMaterials,m=>m.name=="CleanHands");int startCount=raw.Count;
                foreach(var side in new[]{(HumanBodyBones.LeftHand,HumanBodyBones.LeftLowerArm),(HumanBodyBones.RightHand,HumanBodyBones.RightLowerArm)})
                {
                    var hand=animator.GetBoneTransform(side.Item1);var arm=animator.GetBoneTransform(side.Item2);int hi=Array.IndexOf(skin.bones,hand),li=Array.IndexOf(skin.bones,arm);var hp=actor.InverseTransformPoint(hand.position);var axis=actor.InverseTransformVector(hand.position-arm.position).normalized;
                    var ids=groups[handSlot].Distinct().Where(i=>weights[i].boneIndex0==hi).ToArray();float lo=ids.Min(i=>Vector3.Dot(points[i]-hp,axis)),high=ids.Max(i=>Vector3.Dot(points[i]-hp,axis));var edge=ids.Where(i=>Vector3.Dot(points[i]-hp,axis)<lo+.004f).ToArray();var wrist=edge.Select(i=>points[i]).Aggregate(Vector3.zero,(a,b)=>a+b)/edge.Length;float scale=(high-lo)/.20f;
                    var x=Vector3.ProjectOnPlane(Vector3.right,axis).normalized;var z=Vector3.Cross(x,axis).normalized;const int rows=10,sides=32;int start=raw.Count;
                    for(int r=0;r<rows;r++)for(int j=0;j<sides;j++)
                    {
                        float t=r/(float)(rows-1),angle=j*Mathf.PI*2/sides;var center=wrist+axis*Mathf.Lerp(-.075f,.028f,t)*scale;float radius=Mathf.Lerp(.029f,.016f,t)*scale;var p=center+(x*Mathf.Cos(angle)+z*Mathf.Sin(angle))*radius;var w=Pair(li,hi,Mathf.SmoothStep(0,1,t));raw.Add(Blend(w,poses).inverse.MultiplyPoint3x4(p));weights.Add(w);uv.Add(Vector2.zero);
                    }
                    for(int r=0;r<rows-1;r++)for(int j=0;j<sides;j++){int a=start+r*sides+j,b=start+r*sides+(j+1)%sides,c=a+sides,d=b+sides;groups[handSlot].AddRange(new[]{a,c,b,b,c,d});}
                }
                if(mesh.blendShapeCount!=0)throw new InvalidOperationException("Unexpected child clothing shapes");var binds=mesh.bindposes;mesh.Clear(false);mesh.indexFormat=raw.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;mesh.SetVertices(raw);mesh.SetUVs(0,uv);mesh.boneWeights=weights.ToArray();mesh.bindposes=binds;mesh.subMeshCount=groups.Length;for(int i=0;i<groups.Length;i++)mesh.SetTriangles(groups[i],i);YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);report.Add(name+": ankle influence transition lowered into sock; added native wrist lining vertices="+(raw.Count-startCount));
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());File.WriteAllLines(receipt,report);Debug.Log(string.Join("\n",report));
        }
    }
}
