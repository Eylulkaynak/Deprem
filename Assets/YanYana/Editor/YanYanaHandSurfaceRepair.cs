// Editor-only native hand authoring. Original facial indices are retained.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace YanYana.Editor {
public static class YanYanaHandSurfaceRepair {
[Serializable] sealed class Template {public Vector3[] positions;public int[] triangles;}
static float Weight(BoneWeight w,bool[] s)=>(s[w.boneIndex0]?w.weight0:0)+(s[w.boneIndex1]?w.weight1:0)+(s[w.boneIndex2]?w.weight2:0)+(s[w.boneIndex3]?w.weight3:0);
public static void Repair(Mesh mesh,SkinnedMeshRenderer skin,Transform actor,List<Material> materials,string folder) {
 var animator=actor.GetComponentInChildren<Animator>();var points=YanYanaEditableCharacterExport.EvaluateSurface(skin,mesh);
 var actorPoints=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor)).SelectMany(s=>YanYanaEditableCharacterExport.EvaluateSurface(s,s==skin?mesh:s.sharedMesh)).Select(actor.InverseTransformPoint).ToArray();
 float scale=(actorPoints.Max(p=>p.y)-actorPoints.Min(p=>p.y))/1.71f;
 var raw=mesh.vertices.ToList();var uv=mesh.uv.ToList();var weights=mesh.boneWeights.ToList();int originalCount=raw.Count;
 var groups=Enumerable.Range(0,mesh.subMeshCount).Select(i=>mesh.GetTriangles(i).ToList()).ToList();var hands=new List<int>();
 var template=JsonUtility.FromJson<Template>(File.ReadAllText("ArtDirection/YanYana/Characters/SurfaceRepair/CleanHand.json"));
 foreach(var side in new[]{(HumanBodyBones.LeftHand,HumanBodyBones.LeftLowerArm,1f),(HumanBodyBones.RightHand,HumanBodyBones.RightLowerArm,-1f)}) {
  var hand=animator.GetBoneTransform(side.Item1);var arm=animator.GetBoneTransform(side.Item2);int bone=Array.IndexOf(skin.bones,hand);
  var along=(hand.position-arm.position).normalized;var frame=Quaternion.LookRotation(Vector3.ProjectOnPlane(actor.forward,along).normalized,along);
  var handMask=skin.bones.Select(b=>b==hand||b.IsChildOf(hand)).ToArray();var handVertices=mesh.triangles.Distinct().Where(v=>Weight(weights[v],handMask)>.25f).ToArray();
  if(handVertices.Length<12)throw new InvalidOperationException(actor.name+": hand surface missing");
  var palm=Vector3.zero;foreach(int v in handVertices)palm+=points[v];palm/=handVertices.Length;var oldWrist=palm-along*(.060f*scale);
  var cuff=mesh.triangles.Distinct().Where(v=>{var p=Quaternion.Inverse(frame)*(points[v]-oldWrist)/scale;return p.y>-.06f&&p.y<-.02f&&Mathf.Abs(p.x)<.10f&&Mathf.Abs(p.z)<.10f&&Weight(weights[v],handMask)<.2f;}).ToArray();
  var offsetToCuff=Vector3.zero;foreach(int v in cuff)offsetToCuff+=Vector3.ProjectOnPlane(points[v]-oldWrist,along);if(cuff.Length>0)offsetToCuff/=cuff.Length;
  var wrist=oldWrist+offsetToCuff-along*(.008f*scale);
  bool Replace(int v){var local=Quaternion.Inverse(frame)*(points[v]-oldWrist)/scale;return Weight(weights[v],handMask)>.15f||(local.y>-.025f&&local.y<.24f&&Mathf.Abs(local.x)<.10f&&Mathf.Abs(local.z)<.10f);}
  // Workshop skirts and trim can lie beside a resting hand. Only the source
  // skin/cloth slot contains hands; neighbouring authored garment slots stay intact.
  var old=groups[0];var kept=new List<int>();for(int i=0;i<old.Count;i+=3)if(!Replace(old[i])&&!Replace(old[i+1])&&!Replace(old[i+2])){kept.Add(old[i]);kept.Add(old[i+1]);kept.Add(old[i+2]);}groups[0]=kept;
  int offset=raw.Count;var inverse=(skin.bones[bone].localToWorldMatrix*mesh.bindposes[bone]).inverse;
  foreach(var v in template.positions){var p=wrist+frame*new Vector3(v.x*side.Item3,v.y,v.z)*scale;raw.Add(inverse.MultiplyPoint3x4(p));uv.Add(Vector2.zero);weights.Add(new BoneWeight{boneIndex0=bone,weight0=1});}
  for(int i=0;i<template.triangles.Length;i+=3)if(side.Item3>0){hands.Add(offset+template.triangles[i]);hands.Add(offset+template.triangles[i+1]);hands.Add(offset+template.triangles[i+2]);}else{hands.Add(offset+template.triangles[i+2]);hands.Add(offset+template.triangles[i+1]);hands.Add(offset+template.triangles[i]);}
 }
 var shapes=new List<(string name,float weight,Vector3[] values)>();
 for(int s=0;s<mesh.blendShapeCount;s++)for(int f=0;f<mesh.GetBlendShapeFrameCount(s);f++){var old=new Vector3[originalCount];mesh.GetBlendShapeFrameVertices(s,f,old,null,null);var values=new Vector3[raw.Count];Array.Copy(old,values,old.Length);shapes.Add((mesh.GetBlendShapeName(s),mesh.GetBlendShapeFrameWeight(s,f),values));}
 var binds=mesh.bindposes;mesh.Clear(false);mesh.ClearBlendShapes();mesh.indexFormat=raw.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;mesh.SetVertices(raw);mesh.SetUVs(0,uv);mesh.boneWeights=weights.ToArray();mesh.bindposes=binds;groups.Add(hands);mesh.subMeshCount=groups.Count;
 for(int i=0;i<groups.Count;i++)mesh.SetTriangles(groups[i],i,false);foreach(var shape in shapes)mesh.AddBlendShapeFrame(shape.name,shape.weight,shape.values,null,null);mesh.RecalculateBounds();
 string path=folder+"/CleanHands.mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
 var tone=YanYanaResidentWorkshop.Identity(actor.name)=="Mina"?new Color(.63f,.46f,.33f):new Color(.76f,.61f,.47f);
 material.shader=Shader.Find("Universal Render Pipeline/Lit");material.name="CleanHands";material.SetTexture("_BaseMap",null);material.SetColor("_BaseColor",tone);material.SetFloat("_Cull",2);material.SetFloat("_Smoothness",.12f);EditorUtility.SetDirty(material);materials.Add(material);
}
}}
