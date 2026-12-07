// Offline authoring. The scene samples native AnimationClip and Mesh assets.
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
        public const string AssetFolder="Assets/YanYana/Characters/Interaction/Evacuation";
        public const string PoseShape="EvacProtectionPose";
        public static string ProtectionMesh(string who)=>AssetFolder+"/"+who+"_ProtectionSamples.asset";
        [Serializable] public class PoseFrame
        {
            public float time;
            public Matrix4x4[] matrices;
            public Matrix4x4 hip;
            public Vector3[] positions;
            public Quaternion[] rotations;
        }
        [Serializable] public class PoseBake
        {
            public string character,sourceMesh,skinPath;
            public int hips;
            public string[] paths;
            public Vector3[] originalPositions;
            public Quaternion[] originalRotations;
            public PoseFrame[] frames;
            public YanYanaInteractionHands.Character hands;
        }
        public static PoseBake ReadBake(string who)=>JsonUtility.FromJson<PoseBake>(File.ReadAllText(Output+"/"+who+"-bake.json"));
        static GameObject PreviewActor(string who,Scene scene,out Animator a,out SkinnedMeshRenderer skin)
        {
            var actor=UnityEngine.Object.Instantiate(YanYanaGaitReview.Actor(who));SceneManager.MoveGameObjectToScene(actor,scene);actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);actor.SetActive(true);a=YanYanaGaitReview.AnimatorFor(actor);
            foreach(var b in actor.GetComponentsInChildren<Behaviour>(true))b.enabled=b==a;foreach(var c in actor.GetComponentsInChildren<Collider>(true))c.enabled=false;
            a.applyRootMotion=false;a.cullingMode=AnimatorCullingMode.AlwaysAnimate;a.Rebind();a.SetInteger("Pose",0);a.SetFloat("Speed",0);a.Play("Duruş ve yürüyüş",0,0);a.Update(0);skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);return actor;
        }
        [MenuItem("Tools/Yan Yana/QA/Export Evacuation Protection Frames")]
        public static void ExportProtectionFrames()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");Directory.CreateDirectory(Output);trial=JsonUtility.FromJson<Trial>(File.ReadAllText(Output+"/trial.json"));var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                foreach(string who in new[]{"Ada","Efe"})
                {
                    var actor=PreviewActor(who,scene,out var a,out var skin);var source=skin.sharedMesh;var originalBind=source.bindposes;int hipIndex=Array.IndexOf(skin.bones,a.GetBoneTransform(HumanBodyBones.Hips));
                    var hierarchy=skin.bones.Concat(a.GetBoneTransform(HumanBodyBones.Hips).GetComponentsInChildren<Transform>(true)).Concat(new[]{a.transform}).Distinct().ToArray();
                    var data=new PoseBake{character=who,sourceMesh=AssetDatabase.GetAssetPath(source),skinPath=AnimationUtility.CalculateTransformPath(skin.transform,actor.transform),hips=hipIndex,paths=hierarchy.Select(t=>AnimationUtility.CalculateTransformPath(t,actor.transform)).ToArray(),originalPositions=hierarchy.Select(t=>t.localPosition).ToArray(),originalRotations=hierarchy.Select(t=>t.localRotation).ToArray()};
                    skin.sharedMesh=Continuous(skin,who,80);data.hands=FitArms(skin,a,who);
                    var field=JsonUtility.FromJson<WeightField>(File.ReadAllText(Output+"/"+who+"-painted.json"));skin.sharedMesh.boneWeights=field.weights.Select(w=>new BoneWeight{boneIndex0=w.bones[0],boneIndex1=w.bones[1],boneIndex2=w.bones[2],boneIndex3=w.bones[3],weight0=w.weights[0],weight1=w.weights[1],weight2=w.weights[2],weight3=w.weights[3]}).ToArray();
                    Export(actor,who,"bake-rest");var restPositions=hierarchy.Select(t=>t.localPosition).ToArray();var restRotations=hierarchy.Select(t=>t.localRotation).ToArray();
                    var hands=new[]{a.GetBoneTransform(HumanBodyBones.LeftHand),a.GetBoneTransform(HumanBodyBones.RightHand)};
                    var palms=data.hands.hands.OrderBy(h=>h.right).ToArray();
                    var startPalms=hands.Select((h,i)=>h.TransformPoint(palms[i].palm)).ToArray();var startHandRotations=hands.Select(h=>h.rotation).ToArray();
                    var upperArms=new[]{a.GetBoneTransform(HumanBodyBones.LeftUpperArm),a.GetBoneTransform(HumanBodyBones.RightUpperArm)};
                    var lowerArms=new[]{a.GetBoneTransform(HumanBodyBones.LeftLowerArm),a.GetBoneTransform(HumanBodyBones.RightLowerArm)};
                    var previousUpper=upperArms.Select(b=>b.localRotation).ToArray();
                    var previousLower=lowerArms.Select(b=>b.localRotation).ToArray();
                    var restingBends=upperArms.Select((b,i)=>Vector3.ProjectOnPlane(lowerArms[i].position-b.position,hands[i].position-b.position).normalized).ToArray();
                    var feet=new[]{a.GetBoneTransform(HumanBodyBones.LeftFoot),a.GetBoneTransform(HumanBodyBones.RightFoot)};var footPositions=feet.Select(f=>f.position).ToArray();var footRotations=feet.Select(f=>f.rotation).ToArray();
                    Kneel(actor,a,who,data.hands);var endPositions=hierarchy.Select(t=>t.localPosition).ToArray();var endRotations=hierarchy.Select(t=>t.localRotation).ToArray();var frames=new List<PoseFrame>();
                    var endPalms=hands.Select((h,i)=>h.TransformPoint(palms[i].palm)).ToArray();var endHandRotations=hands.Select(h=>h.rotation).ToArray();
                    for(int frame=0;frame<=20;frame++)
                    {
                        float t=frame/20f,pose=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.96f));
                        for(int i=0;i<hierarchy.Length;i++){hierarchy[i].localPosition=Vector3.Lerp(restPositions[i],endPositions[i],pose);hierarchy[i].localRotation=Quaternion.Slerp(restRotations[i],endRotations[i],pose);}
                        foreach(bool right in new[]{false,true})
                        {
                            var thigh=a.GetBoneTransform(right?HumanBodyBones.RightUpperLeg:HumanBodyBones.LeftUpperLeg);var knee=a.GetBoneTransform(right?HumanBodyBones.RightLowerLeg:HumanBodyBones.LeftLowerLeg);var foot=feet[right?1:0];
                            if(frame>0)Solve.Invoke(null,new object[]{thigh,knee,foot,footPositions[right?1:0],Vector3.forward});foot.rotation=footRotations[right?1:0];
                            // Author a forward, outside-the-torso hand arc. Interpolating only
                            // the endpoint bone rotations sent Ada's elbows behind her back.
                            if(pose>0)
                            {
                                int side=right?1:0;var upper=a.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=a.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var hand=hands[side];
                                float arc=Mathf.Sin(pose*Mathf.PI),scale=who=="Ada"?1f:.82f;
                                var target=Vector3.Lerp(startPalms[side],endPalms[side],pose)+new Vector3(right?.045f:-.045f,0,.20f)*arc*scale;
                                float contact=Mathf.SmoothStep(0,1,pose);
                                // Transport the previous arm orientation through the whole arc.
                                // Endpoint slerps allowed a large humerus/forearm roll near contact.
                                upper.localRotation=previousUpper[side];lower.localRotation=previousLower[side];
                                var rotation=Quaternion.Slerp(startHandRotations[side],endHandRotations[side],contact);
                                for(int iteration=0;iteration<5;iteration++)
                                {
                                    // An outward component keeps the elbow plane away from the
                                    // wrist axis; a downward hint crossed it and flipped the elbow.
                                    var hint=Vector3.Slerp(restingBends[side],new Vector3(right?.65f:-.65f,-.08f,1f).normalized,contact);
                                    hand.rotation=rotation;Solve.Invoke(null,new object[]{upper,lower,hand,target-hand.TransformVector(palms[side].palm),hint});
                                }
                                hand.rotation=rotation;
                                previousUpper[side]=upper.localRotation;previousLower[side]=lower.localRotation;
                            }
                        }
                        frames.Add(new PoseFrame{time=t,matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*skin.sharedMesh.bindposes[i]).ToArray(),hip=skin.bones[hipIndex].localToWorldMatrix*originalBind[hipIndex],positions=hierarchy.Select(x=>x.localPosition).ToArray(),rotations=hierarchy.Select(x=>x.localRotation).ToArray()});
                    }
                    data.frames=frames.ToArray();File.WriteAllText(Output+"/"+who+"-bake.json",JsonUtility.ToJson(data));UnityEngine.Object.DestroyImmediate(skin.sharedMesh);UnityEngine.Object.DestroyImmediate(actor);
                }
                Debug.Log("EVAC_POSE_FRAMES exported 21 samples per character; no scene changes.");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        static Vector3[] ReadPoints(string path,int count)
        {
            using(var input=new BinaryReader(File.OpenRead(path))){if(input.BaseStream.Length!=count*12L)throw new InvalidDataException(path);var points=new Vector3[count];for(int i=0;i<count;i++)points[i]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());return points;}
        }
        static Vector3[] SurfaceNormals(Mesh mesh,Vector3[] points,int[][] aliases)
        {
            var temp=UnityEngine.Object.Instantiate(mesh);temp.vertices=points;temp.RecalculateNormals();var n=temp.normals;foreach(var group in aliases){var mean=group.Aggregate(Vector3.zero,(sum,i)=>sum+n[i]).normalized;foreach(int i in group)n[i]=mean;}UnityEngine.Object.DestroyImmediate(temp);return n;
        }
        static void SaveAsset<T>(T generated,string path) where T:UnityEngine.Object
        {
            var saved=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!saved){AssetDatabase.CreateAsset(generated,path);return;}
            if(saved is Mesh target&&generated is Mesh source)
            {
                // Mesh API writes invalidate native deformation buffers. CopySerialized
                // alone left old rendered poses behind while CPU reads had new values.
                target.ClearBlendShapes();target.Clear(false);target.indexFormat=source.indexFormat;
                target.vertices=source.vertices;target.normals=source.normals;target.tangents=source.tangents;target.colors=source.colors;
                for(int channel=0;channel<8;channel++)
                {
                    var attribute=(UnityEngine.Rendering.VertexAttribute)((int)UnityEngine.Rendering.VertexAttribute.TexCoord0+channel);
                    if(!source.HasVertexAttribute(attribute))continue;int dimensions=source.GetVertexAttributeDimension(attribute);
                    if(dimensions==2){var uv=new List<Vector2>();source.GetUVs(channel,uv);target.SetUVs(channel,uv);}
                    else if(dimensions==3){var uv=new List<Vector3>();source.GetUVs(channel,uv);target.SetUVs(channel,uv);}
                    else{var uv=new List<Vector4>();source.GetUVs(channel,uv);target.SetUVs(channel,uv);}
                }
                target.bindposes=source.bindposes;target.boneWeights=source.boneWeights;target.subMeshCount=source.subMeshCount;
                for(int submesh=0;submesh<source.subMeshCount;submesh++)target.SetIndices(source.GetIndices(submesh),source.GetTopology(submesh),submesh);
                for(int shape=0;shape<source.blendShapeCount;shape++)for(int frame=0;frame<source.GetBlendShapeFrameCount(shape);frame++)
                {
                    var vertices=new Vector3[source.vertexCount];var normals=new Vector3[vertices.Length];var tangents=new Vector3[vertices.Length];source.GetBlendShapeFrameVertices(shape,frame,vertices,normals,tangents);
                    target.AddBlendShapeFrame(source.GetBlendShapeName(shape),source.GetBlendShapeFrameWeight(shape,frame),vertices,normals,tangents);
                }
                target.bounds=source.bounds;target.name=source.name;target.UploadMeshData(false);
            }
            else EditorUtility.CopySerialized(generated,saved);
            UnityEngine.Object.DestroyImmediate(generated);EditorUtility.SetDirty(saved);
        }
        [MenuItem("Tools/Yan Yana/Art/Refresh Native Evacuation Mesh Buffers")]
        public static void RefreshNativeEvacuationMeshBuffers()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");
            foreach(string path in new[]{ProtectionMesh("Ada"),ProtectionMesh("Efe"),PushFitMesh})
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(!mesh)throw new InvalidOperationException(path);var copy=UnityEngine.Object.Instantiate(mesh);copy.name=mesh.name;SaveAsset(copy,path);
            }
            AssetDatabase.SaveAssets();
        }
        static AnimationCurve Linear(float[] values,PoseFrame[] frames)
        {var curve=new AnimationCurve(values.Select((v,i)=>new Keyframe(frames[i].time,v)).ToArray());for(int i=0;i<curve.length;i++){AnimationUtility.SetKeyLeftTangentMode(curve,i,AnimationUtility.TangentMode.Linear);AnimationUtility.SetKeyRightTangentMode(curve,i,AnimationUtility.TangentMode.Linear);}return curve;}
        [MenuItem("Tools/Yan Yana/QA/Preview Authored Evacuation Protection")]
        public static void PreviewNativeProtection()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");var scene=EditorSceneManager.NewPreviewScene();var report=new List<string>();
            try
            {
                var camera=new GameObject("Native pose preview").AddComponent<Camera>();SceneManager.MoveGameObjectToScene(camera.gameObject,scene);camera.scene=scene;camera.cameraType=CameraType.Preview;camera.orthographic=true;camera.nearClipPlane=.02f;camera.farClipPlane=20;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.73f,.76f,.75f);
                var light=new GameObject("Preview light").AddComponent<Light>();SceneManager.MoveGameObjectToScene(light.gameObject,scene);light.type=LightType.Directional;light.intensity=1.35f;light.transform.rotation=Quaternion.Euler(35,-25,0);
                var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);SceneManager.MoveGameObjectToScene(floor,scene);floor.transform.position=new Vector3(0,-.025f,0);floor.transform.localScale=new Vector3(2,.05f,2);
                foreach(string who in new[]{"Ada","Efe"})
                {
                    var actor=PreviewActor(who,scene,out var animator,out var skin);animator.enabled=false;skin.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(ProtectionMesh(who));var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetFolder+"/"+who+"_Protection.anim");
                    foreach(float time in new[]{0f,.25f,.5f,.75f,1f})
                    {
                        clip.SampleAnimation(actor,time);var points=YanYanaEditableCharacterExport.EvaluateSurface(skin,includeBlendShapes:true);report.Add(who+" t="+time+" shape="+skin.GetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex(PoseShape))+" sole="+points.Min(p=>p.y));
                        // A synchronous preview does not advance the renderer's deformation
                        // update. These are authored-surface previews; use the Play QA video
                        // and screenshots for acceptance of the native animated renderer.
                        Capture(actor,camera,who,"authored-"+Mathf.RoundToInt(time*100).ToString("000"),false);
                    }
                    UnityEngine.Object.DestroyImmediate(actor);
                }
                File.WriteAllLines(Output+"/native-preview.txt",report);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [MenuItem("Tools/Yan Yana/Art/Bake Native Evacuation Protection")]
        public static void BakeNativeProtection()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");Directory.CreateDirectory(AssetFolder);AssetDatabase.Refresh();
            foreach(string who in new[]{"Ada","Efe"})
            {
                var data=ReadBake(who);var source=AssetDatabase.LoadAssetAtPath<Mesh>(data.sourceMesh);var mesh=UnityEngine.Object.Instantiate(source);mesh.name=who+"_EvacProtection";var rest=JsonUtility.FromJson<Surface>(File.ReadAllText(Output+"/"+who+"-bake-rest.json"));
                var aliases=Enumerable.Range(0,rest.vertices.Length).GroupBy(i=>new Vector3(Mathf.Round(rest.vertices[i].x*100000),Mathf.Round(rest.vertices[i].y*100000),Mathf.Round(rest.vertices[i].z*100000))).Where(g=>g.Count()>1).Select(g=>g.ToArray()).ToArray();
                var initial=ReadPoints(Output+"/"+who+"-frame-00.bin",source.vertexCount);var inverse=data.frames[0].hip.inverse;var vertices=initial.Select(inverse.MultiplyPoint3x4).ToArray();var normals=SurfaceNormals(source,initial,aliases).Select(n=>inverse.MultiplyVector(n).normalized).ToArray();
                var oldShapes=Enumerable.Range(0,source.blendShapeCount).Select(source.GetBlendShapeName).ToArray();mesh.ClearBlendShapes();mesh.vertices=vertices;mesh.normals=normals;mesh.boneWeights=Enumerable.Repeat(new BoneWeight{boneIndex0=data.hips,weight0=1},source.vertexCount).ToArray();
                var zero=new Vector3[source.vertexCount];foreach(string name in oldShapes)mesh.AddBlendShapeFrame(name,100,zero,zero,zero);
                mesh.AddBlendShapeFrame(PoseShape,100,zero,zero,zero);
                var bounds=new Bounds(vertices[0],Vector3.zero);foreach(var p in vertices)bounds.Encapsulate(p);
                for(int frame=1;frame<data.frames.Length;frame++)
                {
                    var points=ReadPoints(Output+"/"+who+"-frame-"+frame.ToString("00")+".bin",source.vertexCount);var normal=SurfaceNormals(source,points,aliases);var convert=data.frames[frame].hip.inverse;var delta=new Vector3[vertices.Length];var dn=new Vector3[vertices.Length];
                    for(int i=0;i<delta.Length;i++){var at=convert.MultiplyPoint3x4(points[i]);delta[i]=at-vertices[i];dn[i]=convert.MultiplyVector(normal[i]).normalized-normals[i];bounds.Encapsulate(at);}
                    mesh.AddBlendShapeFrame(PoseShape+"_"+frame.ToString("00"),100,delta,dn,zero);
                }
                mesh.bounds=bounds;mesh.RecalculateTangents();SaveAsset(mesh,ProtectionMesh(who));
                var clip=new AnimationClip{name=who+"_EvacuationProtection",legacy=true,frameRate=30,wrapMode=WrapMode.ClampForever};
                for(int bone=0;bone<data.paths.Length;bone++)for(int axis=0;axis<3;axis++)clip.SetCurve(data.paths[bone],typeof(Transform),"m_LocalPosition."+"xyz"[axis],Linear(data.frames.Select(f=>f.positions[bone][axis]).ToArray(),data.frames));
                for(int bone=0;bone<data.paths.Length;bone++)for(int axis=0;axis<4;axis++)clip.SetCurve(data.paths[bone],typeof(Transform),"m_LocalRotation."+"xyzw"[axis],Linear(data.frames.Select(f=>f.rotations[bone][axis]).ToArray(),data.frames));
                clip.SetCurve(data.skinPath,typeof(SkinnedMeshRenderer),"blendShape."+PoseShape,AnimationCurve.Linear(0,0,1,100));clip.EnsureQuaternionContinuity();SaveAsset(clip,AssetFolder+"/"+who+"_Protection.anim");
                var savedClip=AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetFolder+"/"+who+"_Protection.anim");
                // Independent, single-frame channels have explicit neighbouring weights.
                // Only two nonzero geometry samples are needed between authored poses.
                for(int frame=1;frame<data.frames.Length;frame++)savedClip.SetCurve(data.skinPath,typeof(SkinnedMeshRenderer),"blendShape."+PoseShape+"_"+frame.ToString("00"),Linear(data.frames.Select((f,i)=>i==frame?100f:0f).ToArray(),data.frames));
                EditorUtility.SetDirty(savedClip);
            }
            AssetDatabase.SaveAssets();
            // Reimport after CopySerialized so previously uploaded deformation buffers
            // cannot retain an earlier pose while CPU mesh reads show the new one.
            foreach(string who in new[]{"Ada","Efe"})AssetDatabase.ImportAsset(ProtectionMesh(who),ImportAssetOptions.ForceUpdate);
            Debug.Log("EVAC_NATIVE_PROTECTION baked native assets; scene integration and input review still required.");
        }
    }
}
