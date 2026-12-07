// Offline sleeve correction; uses the existing gait, rig and palm constraints.
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace YanYana.Editor
{
    public static partial class YanYanaEvacuationVisualRepairs
    {
        public const string PushMeshPath=AssetFolder+"/Ada_PushSurface.asset";
        public const string PushShape="EvacPushSleeve";
        static void PushPose(Animator a)
        {
            a.SetInteger("Pose",4);a.SetFloat("Speed",0);a.SetFloat("EvacWalkDirection",1);a.Play("Kutu itişi",0,0);a.Update(0);
            foreach(bool right in new[]{false,true})
            {
                var d=YanYanaInteractionHands.Read("Ada").hands.Single(h=>h.right==right);var upper=a.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=a.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var hand=a.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
                var rotation=Quaternion.LookRotation(Vector3.up,Vector3.forward)*Quaternion.Inverse(Quaternion.LookRotation(d.forward,d.normal));
                hand.rotation=rotation;Solve.Invoke(null,new object[]{upper,lower,hand,new Vector3(right?.13f:-.13f,.84f,.285f)-hand.TransformVector(d.palm),new Vector3(right?.6f:-.6f,-.4f,.3f)});hand.rotation=rotation;
            }
        }
        [MenuItem("Tools/Yan Yana/QA/Export Evacuation Push Surface")]
        public static void ExportPushSurface()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");var scene=EditorSceneManager.NewPreviewScene();
            try{var actor=PreviewActor("Ada",scene,out var a,out var skin);Export(actor,"Ada","push-rest");PushPose(a);Export(actor,"Ada","push-posed");}
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [MenuItem("Tools/Yan Yana/Art/Bake Evacuation Push Surface")]
        public static void BakePushSurface()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var actor=PreviewActor("Ada",scene,out var a,out var skin);PushPose(a);var mesh=UnityEngine.Object.Instantiate(skin.sharedMesh);var desired=ReadPoints(Output+"/Ada-push-relaxed.bin",mesh.vertexCount);var points=YanYanaEditableCharacterExport.EvaluateSurface(skin);var matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*mesh.bindposes[i]).ToArray();var weights=mesh.boneWeights;
                var rest=JsonUtility.FromJson<Surface>(File.ReadAllText(Output+"/Ada-push-rest.json"));var aliases=Enumerable.Range(0,rest.vertices.Length).GroupBy(i=>new Vector3(Mathf.Round(rest.vertices[i].x*100000),Mathf.Round(rest.vertices[i].y*100000),Mathf.Round(rest.vertices[i].z*100000))).Where(g=>g.Count()>1).Select(g=>g.ToArray()).ToArray();
                var normals=SurfaceNormals(mesh,desired,aliases);var dv=new Vector3[points.Length];var dn=new Vector3[points.Length];var raw=mesh.vertices;var oldNormals=mesh.normals;
                for(int i=0;i<points.Length;i++){var inv=Weighted(matrices,weights[i]).inverse;dv[i]=inv.MultiplyPoint3x4(desired[i])-raw[i];dn[i]=inv.MultiplyVector(normals[i]).normalized-oldNormals[i];}
                mesh.AddBlendShapeFrame(PushShape,100,dv,dn,new Vector3[dv.Length]);mesh.name="Ada_EvacuationPushSurface";SaveAsset(mesh,PushMeshPath);AssetDatabase.SaveAssets();
                skin.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(PushMeshPath);skin.SetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex(PushShape),100);a.enabled=false;
                var camera=new GameObject("Push surface preview").AddComponent<Camera>();SceneManager.MoveGameObjectToScene(camera.gameObject,scene);camera.scene=scene;camera.cameraType=CameraType.Preview;camera.orthographic=true;camera.nearClipPlane=.02f;camera.farClipPlane=20;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.73f,.76f,.75f);
                var light=new GameObject("Preview light").AddComponent<Light>();SceneManager.MoveGameObjectToScene(light.gameObject,scene);light.type=LightType.Directional;light.intensity=1.35f;light.transform.rotation=Quaternion.Euler(35,-25,0);Capture(actor,camera,"Ada","push-relaxed",false);
                File.WriteAllText(Output+"/push-correction.txt","maximum bind delta="+dv.Max(v=>v.magnitude)+"; maximum world delta="+desired.Select((v,i)=>Vector3.Distance(v,points[i])).Max());
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
