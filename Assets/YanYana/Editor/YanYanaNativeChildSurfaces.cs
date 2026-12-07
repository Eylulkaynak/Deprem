// Offline restoration of the connected source sneakers, retaining authored hands.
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
    public static class YanYanaNativeChildSurfaces
    {
        static void CopyMesh(Mesh source,Mesh target)
        {
            target.Clear(false);target.indexFormat=source.indexFormat;target.vertices=source.vertices;target.normals=source.normals;target.tangents=source.tangents;target.uv=source.uv;target.boneWeights=source.boneWeights;target.bindposes=source.bindposes;target.subMeshCount=source.subMeshCount;
            for(int s=0;s<source.subMeshCount;s++)target.SetTriangles(source.GetTriangles(s),s);target.ClearBlendShapes();
            for(int s=0;s<source.blendShapeCount;s++)for(int f=0;f<source.GetBlendShapeFrameCount(s);f++){var d=new Vector3[source.vertexCount];source.GetBlendShapeFrameVertices(s,f,d,null,null);target.AddBlendShapeFrame(source.GetBlendShapeName(s),source.GetBlendShapeFrameWeight(s,f),d,null,null);}target.RecalculateBounds();EditorUtility.SetDirty(target);
        }
        static void SoftenThroat(Mesh mesh,SkinnedMeshRenderer skin,Transform actor,Animator animator)
        {
            var p=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();var head=actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position);var neck=actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Neck).position);float scale=Vector3.Distance(head,neck)/.0623f;
            var bins=new Dictionary<Vector3Int,int>();var alias=new int[p.Length];var v=new List<Vector3>();
            for(int i=0;i<p.Length;i++){var key=new Vector3Int(Mathf.RoundToInt(p[i].x*100000),Mathf.RoundToInt(p[i].y*100000),Mathf.RoundToInt(p[i].z*100000));if(!bins.TryGetValue(key,out int id)){id=v.Count;bins[key]=id;v.Add(p[i]);}alias[i]=id;}
            var near=v.Select(x=>new HashSet<int>()).ToArray();var tri=mesh.GetTriangles(0);for(int i=0;i<tri.Length;i+=3)for(int j=0;j<3;j++){int a=alias[tri[i+j]],b=alias[tri[i+(j+1)%3]];if(a!=b){near[a].Add(b);near[b].Add(a);}}
            var a0=v.ToArray();var a1=v.ToArray();var a2=new Vector3[v.Count];var factor=v.Select(x=>1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(head.y+.025f*scale,head.y+.055f*scale,x.y))).ToArray();
            for(int n=0;n<40;n++){for(int i=0;i<a1.Length;i++){a2[i]=a1[i];if(factor[i]<=0||near[i].Count==0)continue;var mean=Vector3.zero;foreach(int j in near[i])mean+=a1[j];a2[i]+=(mean/near[i].Count-a1[i])*.45f*factor[i];}var swap=a1;a1=a2;a2=swap;}
            var raw=mesh.vertices;var w=mesh.boneWeights;var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
            for(int i=0;i<raw.Length;i++){var delta=Vector3.ClampMagnitude(a1[alias[i]]-a0[alias[i]],.022f*scale);if(delta.sqrMagnitude<1e-14f)continue;var m=new Matrix4x4();for(int k=0;k<16;k++)m[k]=poses[w[i].boneIndex0][k]*w[i].weight0+poses[w[i].boneIndex1][k]*w[i].weight1+poses[w[i].boneIndex2][k]*w[i].weight2+poses[w[i].boneIndex3][k]*w[i].weight3;raw[i]+=m.inverse.MultiplyVector(delta);}mesh.vertices=raw;YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Restore Connected Child Sneakers")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");
            string receipt=".codex_tmp/cast_motion_review_20261012/native-child-surfaces.txt";if(File.Exists(receipt))throw new InvalidOperationException("Already restored");
            var scene=SceneManager.GetActiveScene();var root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;
            var manifest=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));var report=new List<string>();
            foreach(string name in new[]{"Ece","Mina"})
            {
                var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));
                var body=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.name=="Ece_SculptedBody"&&s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor));
                string temp="Assets/YanYana/Editor/"+name+"_NeckRestore.asset";File.Copy(".codex_tmp/cast_motion_review_20261012/neck-polish-backup/"+AssetDatabase.GetAssetPath(body.sharedMesh),temp,true);AssetDatabase.ImportAsset(temp,ImportAssetOptions.ForceSynchronousImport);
                var old=AssetDatabase.LoadAssetAtPath<Mesh>(temp);CopyMesh(old,body.sharedMesh);body.sharedMaterials=body.sharedMaterials.Take(old.subMeshCount).ToArray();AssetDatabase.DeleteAsset(temp);SoftenThroat(body.sharedMesh,body,actor,animator);EditorUtility.SetDirty(body);PrefabUtility.RecordPrefabInstancePropertyModifications(body);
                var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.name=="Ece_Wardrobe"&&s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor));var mesh=skin.sharedMesh;
                var source=manifest.sources.First(s=>s.actor==actor.name&&s.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));var original=AssetDatabase.LoadAllAssetsAtPath(source.mesh.path).OfType<Mesh>().First(m=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string guid,out long id);return id==source.mesh.id;});
                var points=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();var originalPoints=YanYanaEditableCharacterExport.EvaluateSurface(skin,original).Select(actor.InverseTransformPoint).ToArray();
                var triangles=new List<int>();var keys=new HashSet<string>();void Add(int a,int b,int c){string key=a+","+b+","+c;if(keys.Add(key))triangles.AddRange(new[]{a,b,c});}
                var current=mesh.GetTriangles(0);for(int i=0;i<current.Length;i+=3){int a=current[i],b=current[i+1],c=current[i+2];if((a>=original.vertexCount||b>=original.vertexCount||c>=original.vertexCount)&&Mathf.Max(points[a].y,Mathf.Max(points[b].y,points[c].y))<.30f)continue;Add(a,b,c);}
                var before=original.GetTriangles(0);for(int i=0;i<before.Length;i+=3){int a=before[i],b=before[i+1],c=before[i+2];if(Mathf.Min(originalPoints[a].y,Mathf.Min(originalPoints[b].y,originalPoints[c].y))<.26f)Add(a,b,c);}
                if(!skin.sharedMaterials[skin.sharedMaterials.Length-3].name.Contains("CleanFootwear"))throw new InvalidOperationException("Unexpected footwear layout");mesh.SetTriangles(triangles,0);mesh.subMeshCount-=3;skin.sharedMaterials=skin.sharedMaterials.Take(mesh.subMeshCount).ToArray();YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);EditorUtility.SetDirty(skin);PrefabUtility.RecordPrefabInstancePropertyModifications(skin);report.Add(name+": original connected sneakers restored; repaired hand geometry retained; throat texture boundary removed");
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllLines(receipt,report);Debug.Log(string.Join("\n",report));
        }
    }
}
