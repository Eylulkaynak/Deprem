// Editor-only fitted sleeve authoring. Lower-body gait and original blend shapes are preserved.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace YanYana.Editor
{
    public static partial class YanYanaEvacuationVisualRepairs
    {
        public const string PushFitMesh=AssetFolder+"/Ada_PushFitted.asset";
        public const string PushFitData="ArtDirection/YanYana/Characters/Interaction/Ada_EvacuationPush.json";
        static readonly HumanBodyBones[] PushBones={HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand};
        [Serializable] public class PushSettings{public string[] paths,bonePaths;public Vector3[] positions;public YanYanaInteractionHands.Character hands;}
        public static PushSettings ReadPush()=>JsonUtility.FromJson<PushSettings>(File.ReadAllText(PushFitData));
        static PushSettings FitPush(GameObject actor,Animator a,SkinnedMeshRenderer skin)
        {
            var source=skin.sharedMesh;var before=skin.bones.Select((b,i)=>b.localToWorldMatrix*source.bindposes[i]).ToArray();var joints=PushBones.Select(a.GetBoneTransform).ToArray();var ids=joints.Select(j=>Array.IndexOf(skin.bones,j)).ToArray();
            var temporary=UnityEngine.Object.Instantiate(source);skin.sharedMesh=temporary;trial=new Trial{legs=false,torso=false};var hands=FitArms(skin,a,"Ada");
            var mesh=UnityEngine.Object.Instantiate(source);skin.sharedMesh=mesh;UnityEngine.Object.DestroyImmediate(temporary);
            var bones=skin.bones;int boneCount=bones.Length;var fittedBind=bones.Select(b=>b.worldToLocalMatrix*skin.transform.localToWorldMatrix).ToArray();mesh.bindposes=source.bindposes.Concat(fittedBind).ToArray();
            var painted=JsonUtility.FromJson<WeightField>(File.ReadAllText(Output+"/Ada-painted.json")).weights;var oldWeights=source.boneWeights;var weights=(BoneWeight[])oldWeights.Clone();
            for(int i=0;i<weights.Length;i++)
            {
                var pw=painted[i];float arm=pw.bones.Select((b,j)=>ids.Contains(b)?pw.weights[j]:0).Sum();if(arm<.002f)continue;
                var old=oldWeights[i];var entries=new[]{(old.boneIndex0,old.weight0),(old.boneIndex1,old.weight1),(old.boneIndex2,old.weight2),(old.boneIndex3,old.weight3)};float body=entries.Where(e=>!ids.Contains(e.Item1)).Sum(e=>e.Item2);
                var next=entries.Where(e=>!ids.Contains(e.Item1)&&body>.000001f).Select(e=>(e.Item1,e.Item2/body*(1-arm))).Concat(pw.bones.Select((b,j)=>(b,pw.weights[j])).Where(e=>ids.Contains(e.b))).GroupBy(e=>e.Item1).Select(g=>(g.Key,g.Sum(e=>e.Item2))).OrderByDescending(e=>e.Item2).Take(4).ToArray();float sum=next.Sum(e=>e.Item2);Array.Resize(ref next,4);
                weights[i]=new BoneWeight{boneIndex0=next[0].Item1,boneIndex1=next[1].Item1,boneIndex2=next[2].Item1,boneIndex3=next[3].Item1,weight0=next[0].Item2/sum,weight1=next[1].Item2/sum,weight2=next[2].Item2/sum,weight3=next[3].Item2/sum};
            }
            var originalPoints=source.vertices.Select((v,i)=>Weighted(before,oldWeights[i]).MultiplyPoint3x4(v)).ToArray();var upperSurface=originalPoints.Select((p,i)=>p.y>.53f||painted[i].bones.Select((b,j)=>ids.Contains(b)?painted[i].weights[j]:0).Sum()>.002f).ToArray();foreach(var hand in hands.hands)foreach(int i in hand.indices)upperSurface[i]=true;
            var conversion=weights.Select((w,i)=>upperSurface[i]?skin.transform.worldToLocalMatrix*Weighted(before,oldWeights[i]):Matrix4x4.identity).ToArray();var vertices=source.vertices;var normals=source.normals;var tangents=source.tangents;
            for(int i=0;i<weights.Length;i++)if(upperSurface[i]){var w=weights[i];w.boneIndex0+=boneCount;w.boneIndex1+=boneCount;w.boneIndex2+=boneCount;w.boneIndex3+=boneCount;weights[i]=w;}else weights[i]=oldWeights[i];
            for(int i=0;i<vertices.Length;i++){vertices[i]=conversion[i].MultiplyPoint3x4(vertices[i]);normals[i]=conversion[i].MultiplyVector(normals[i]).normalized;if(tangents.Length==vertices.Length){var v=conversion[i].MultiplyVector(tangents[i]);tangents[i]=new Vector4(v.x,v.y,v.z,tangents[i].w);}}
            mesh.ClearBlendShapes();
            for(int s=0;s<source.blendShapeCount;s++)for(int f=0;f<source.GetBlendShapeFrameCount(s);f++)
            {
                var dv=new Vector3[vertices.Length];var dn=new Vector3[vertices.Length];var dt=new Vector3[vertices.Length];source.GetBlendShapeFrameVertices(s,f,dv,dn,dt);
                for(int i=0;i<dv.Length;i++){dv[i]=conversion[i].MultiplyVector(dv[i]);dn[i]=conversion[i].MultiplyVector(dn[i]);dt[i]=conversion[i].MultiplyVector(dt[i]);}mesh.AddBlendShapeFrame(source.GetBlendShapeName(s),source.GetBlendShapeFrameWeight(s,f),dv,dn,dt);
            }
            mesh.vertices=vertices;mesh.normals=normals;mesh.tangents=tangents;mesh.boneWeights=weights;mesh.RecalculateBounds();mesh.name="Ada_EvacuationPushFitted";skin.bones=bones.Concat(bones).ToArray();
            return new PushSettings{paths=joints.Select(t=>AnimationUtility.CalculateTransformPath(t,actor.transform)).ToArray(),bonePaths=bones.Select(t=>AnimationUtility.CalculateTransformPath(t,actor.transform)).ToArray(),positions=joints.Select(t=>t.localPosition).ToArray(),hands=hands};
        }
        static void FittedPushPose(GameObject actor,Animator a,PushSettings data)
        {
            a.SetInteger("Pose",4);a.SetFloat("Speed",0);a.SetFloat("EvacWalkDirection",1);a.Play("Kutu itişi",0,0);a.Update(0);
            for(int i=0;i<data.paths.Length;i++)actor.transform.Find(data.paths[i]).localPosition=data.positions[i];
            foreach(bool right in new[]{false,true})
            {
                var d=data.hands.hands.Single(h=>h.right==right);var upper=a.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=a.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var hand=a.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);var rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward)*Quaternion.Inverse(Quaternion.LookRotation(d.forward,d.normal));
                hand.rotation=rotation;Solve.Invoke(null,new object[]{upper,lower,hand,new Vector3(right?.13f:-.13f,.84f,.285f)-hand.TransformVector(d.palm),new Vector3(right?.6f:-.6f,-.4f,.3f)});hand.rotation=rotation;
            }
        }
        [MenuItem("Tools/Yan Yana/Art/Fit Evacuation Push Sleeves")]
        public static void FitPushSleeves()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var actor=PreviewActor("Ada",scene,out var a,out var skin);var data=FitPush(actor,a,skin);File.WriteAllText(PushFitData,JsonUtility.ToJson(data,true));SaveAsset(UnityEngine.Object.Instantiate(skin.sharedMesh),PushFitMesh);AssetDatabase.SaveAssets();Export(actor,"Ada","push-fitted-rest");FittedPushPose(actor,a,data);Export(actor,"Ada","push-fitted-posed");
                RenderPushCandidate(actor,"push-fitted");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        static void RenderPushCandidate(GameObject actor,string label)
        {
            var scene=actor.scene;var camera=new GameObject("Push fitted preview").AddComponent<Camera>();SceneManager.MoveGameObjectToScene(camera.gameObject,scene);camera.scene=scene;camera.cameraType=CameraType.Preview;camera.orthographic=true;camera.nearClipPlane=.02f;camera.farClipPlane=20;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.73f,.76f,.75f);
            var light=new GameObject("Preview light").AddComponent<Light>();SceneManager.MoveGameObjectToScene(light.gameObject,scene);light.type=LightType.Directional;light.intensity=1.35f;light.transform.rotation=Quaternion.Euler(35,-25,0);Capture(actor,camera,"Ada",label,false);
        }
    }
}
