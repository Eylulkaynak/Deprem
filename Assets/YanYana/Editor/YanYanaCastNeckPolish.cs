// Editor-only asset finishing; never attached to gameplay objects.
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
    public static class YanYanaCastNeckPolish
    {
        const string Receipt=".codex_tmp/cast_motion_review_20261012/neck-polish-applied.txt";
        static Matrix4x4 Blend(BoneWeight w,Matrix4x4[] m)
        {var q=new Matrix4x4();for(int i=0;i<16;i++)q[i]=m[w.boneIndex0][i]*w.weight0+m[w.boneIndex1][i]*w.weight1+m[w.boneIndex2][i]*w.weight2+m[w.boneIndex3][i]*w.weight3;return q;}
        [Serializable] sealed class Template {public Vector3[] positions;}
        static float Weight(BoneWeight w,int b)=>(w.boneIndex0==b?w.weight0:0)+(w.boneIndex1==b?w.weight1:0)+(w.boneIndex2==b?w.weight2:0)+(w.boneIndex3==b?w.weight3:0);
        static void FitBoots(Transform actor,Animator animator,List<string> report)
        {
            var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.name=="Ece_Wardrobe"&&s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor));var mesh=skin.sharedMesh;
            string backup=".codex_tmp/cast_motion_review_20261012/neck-polish-backup/"+AssetDatabase.GetAssetPath(mesh);Directory.CreateDirectory(Path.GetDirectoryName(backup));if(!File.Exists(backup))File.Copy(AssetDatabase.GetAssetPath(mesh),backup);
            var template=JsonUtility.FromJson<Template>(File.ReadAllText("ArtDirection/YanYana/Characters/SurfaceRepair/CleanSneaker.json")).positions;int start=mesh.vertexCount-2*template.Length;
            var points=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();var raw=mesh.vertices;var weights=mesh.boneWeights;var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();var body=mesh.GetTriangles(0).Distinct().Where(i=>i<start).ToArray();
            for(int side=0;side<2;side++)
            {
                int leg=Array.IndexOf(skin.bones,animator.GetBoneTransform(side==0?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg));int offset=start+side*template.Length;
                var ring=Enumerable.Range(0,template.Length).Where(i=>Mathf.Abs(template[i].y-.158f)<.0001f).Select(i=>points[offset+i]).ToArray();var bounds=new Bounds(ring[0],Vector3.zero);foreach(var p in ring)bounds.Encapsulate(p);var center=bounds.center;
                var cross=body.Where(i=>Weight(weights[i],leg)>.5f&&Mathf.Abs(points[i].y-center.y)<.009f).Select(i=>points[i]).ToArray();if(cross.Length<12)throw new InvalidOperationException(actor.name+": insufficient calf cross-section");var target=new Bounds(cross[0],Vector3.zero);foreach(var p in cross)target.Encapsulate(p);
                float sx=target.size.x*1.06f/bounds.size.x,sz=target.size.z*1.06f/bounds.size.z;
                for(int j=0;j<template.Length;j++){float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.075f,.153f,template[j].y));if(t<=0)continue;int i=offset+j;var p=points[i];var q=new Vector3(target.center.x+(p.x-center.x)*sx,p.y,target.center.z+(p.z-center.z)*sz);raw[i]=Blend(weights[i],poses).inverse.MultiplyPoint3x4(Vector3.Lerp(p,q,t));}
                report.Add(actor.name+": boot "+side+" collar fitted to calf, scale="+sx.ToString("F3")+","+sz.ToString("F3"));
            }
            mesh.vertices=raw;YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Polish Child Neck Shading")]
        public static void Apply()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");
            if(File.Exists(Receipt))throw new InvalidOperationException("Already applied; restore dedicated backups before repeating");
            var scene=SceneManager.GetActiveScene();var root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;var report=new List<string>();
            foreach(string name in new[]{"Ece","Mina"})
            {
                var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);
                var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.name=="Ece_SculptedBody"&&s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor));var mesh=skin.sharedMesh;
                string backup=".codex_tmp/cast_motion_review_20261012/neck-polish-backup/"+AssetDatabase.GetAssetPath(mesh);Directory.CreateDirectory(Path.GetDirectoryName(backup));if(!File.Exists(backup))File.Copy(AssetDatabase.GetAssetPath(mesh),backup);
                var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));var head=actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position);var neck=actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Neck).position);float scale=Vector3.Distance(head,neck)/.0623f;
                var points=YanYanaEditableCharacterExport.EvaluateSurface(skin).Select(actor.InverseTransformPoint).ToArray();var raw=mesh.vertices;var weights=mesh.boneWeights;var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
                var bins=new Dictionary<Vector3Int,int>();var aliases=new int[points.Length];var positions=new List<Vector3>();
                for(int i=0;i<points.Length;i++){var p=points[i];var key=new Vector3Int(Mathf.RoundToInt(p.x*100000),Mathf.RoundToInt(p.y*100000),Mathf.RoundToInt(p.z*100000));if(!bins.TryGetValue(key,out int k)){k=positions.Count;bins[key]=k;positions.Add(p);}aliases[i]=k;}
                var neighbors=positions.Select(p=>new HashSet<int>()).ToArray();var tri=mesh.GetTriangles(0);
                for(int i=0;i<tri.Length;i+=3)for(int j=0;j<3;j++){int a=aliases[tri[i+j]],b=aliases[tri[i+(j+1)%3]];if(a!=b){neighbors[a].Add(b);neighbors[b].Add(a);}}
                var protectedVertices=new bool[points.Length];for(int s=0;s<mesh.blendShapeCount;s++)for(int f=0;f<mesh.GetBlendShapeFrameCount(s);f++){var delta=new Vector3[points.Length];mesh.GetBlendShapeFrameVertices(s,f,delta,null,null);for(int i=0;i<delta.Length;i++)if(delta[i].sqrMagnitude>1e-10f)protectedVertices[i]=true;}
                var factors=positions.Select(p=>1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(head.y+.009f*scale,head.y+.061f*scale,p.y))).ToArray();for(int i=0;i<points.Length;i++)if(protectedVertices[i])factors[aliases[i]]=0;
                var initial=positions.ToArray();var current=positions.ToArray();var next=new Vector3[current.Length];
                for(int iteration=0;iteration<24;iteration++)foreach(float factor in new[]{.5f,-.53f})
                {for(int i=0;i<current.Length;i++){if(factors[i]<=0||neighbors[i].Count==0){next[i]=current[i];continue;}var mean=Vector3.zero;foreach(int j in neighbors[i])mean+=current[j];mean/=neighbors[i].Count;next[i]=current[i]+(mean-current[i])*factor*factors[i];}var swap=current;current=next;next=swap;}
                int changed=0;for(int i=0;i<raw.Length;i++){var delta=Vector3.ClampMagnitude(current[aliases[i]]-initial[aliases[i]],.010f*scale);if(delta.sqrMagnitude<1e-14f)continue;raw[i]+=Blend(weights[i],poses).inverse.MultiplyVector(delta);changed++;}mesh.vertices=raw;
                string folder=YanYanaCastAssets.Root+"/"+name;var material=AssetDatabase.LoadAssetAtPath<Material>(folder+"/NeckSkin.mat");
                // Match the source peach skin instead of the previous grey/brown placeholder.
                var tint=skin.sharedMaterial.GetColor("_BaseColor");var skinColor=new Color(.925f,.715f,.613f,1)*tint;skinColor.a=1;material.SetColor("_BaseColor",skinColor);material.SetFloat("_SpecularHighlights",0);material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");EditorUtility.SetDirty(material);
                var hands=AssetDatabase.LoadAssetAtPath<Material>(folder+"/CleanHands.mat");if(hands){hands.SetColor("_BaseColor",skinColor);hands.SetFloat("_SpecularHighlights",0);hands.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");EditorUtility.SetDirty(hands);}
                // Corrupted source UV texels below the chin contain remnants of the old collar.
                // Give only that anatomical region the same skin material as the closed neck.
                var keep=new List<int>();var throat=new List<int>();float cutoff=head.y+.060f*scale;
                for(int i=0;i<tri.Length;i+=3){var target=points[tri[i]].y<cutoff&&points[tri[i+1]].y<cutoff&&points[tri[i+2]].y<cutoff?throat:keep;target.AddRange(new[]{tri[i],tri[i+1],tri[i+2]});}
                int slot=mesh.subMeshCount;mesh.subMeshCount++;mesh.SetTriangles(keep,0);mesh.SetTriangles(throat,slot);skin.sharedMaterials=skin.sharedMaterials.Concat(new[]{material}).ToArray();
                YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);EditorUtility.SetDirty(skin);PrefabUtility.RecordPrefabInstancePropertyModifications(skin);report.Add(name+": smoothed throat vertices="+changed+", unified skin triangles="+throat.Count/3);
                FitBoots(actor,animator,report);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllLines(Receipt,report);Debug.Log(string.Join("\n",report));
        }
    }
}
