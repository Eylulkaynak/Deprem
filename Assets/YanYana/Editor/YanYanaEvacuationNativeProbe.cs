// Editor-only comparison between authored skinning and Unity's actual renderer.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Unity.VisualScripting;
namespace YanYana.Editor
{
    public static partial class YanYanaAdventureBuilder
    {
        [MenuItem("Tools/Yan Yana/Art/Use Distinct Evacuation Skin Bindings")]
        public static void UseDistinctEvacuationSkinBindings()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");HydrateQuakeContext();var data=YanYanaEvacuationVisualRepairs.ReadPush();var actor=cast["Ada"];
            var original=data.bonePaths.Select(path=>actor.transform.Find(path)).ToArray();var fitted=original.Select(b=>{var t=b.Find("EVAC fitted skin binding");if(!t){t=new GameObject("EVAC fitted skin binding").transform;t.SetParent(b,false);}return t;}).ToArray();
            var intro=flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");var g=new YanYanaGraphAuthor(intro);int changed=0;
            foreach(var set in g.Graph.units.OfType<SetMember>().Where(u=>u.member.name=="bones").ToArray())
            {
                if(!(EvacBoundValue(g.Graph,set.input) is Transform[] current)||current.Length!=original.Length*2)continue;
                foreach(var edge in g.Graph.valueConnections.Where(c=>c.destination==set.input).ToArray())g.Graph.valueConnections.Remove(edge);g.Bind(set.input,original.Concat(fitted).ToArray());changed++;
            }
            if(changed!=1)throw new InvalidOperationException("Expected one fitted skin binding array; found "+changed);
            g.Dirty();var scene=SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        }
    }
    public static partial class YanYanaEvacuationVisualRepairs
    {
        public static Vector3[] NativeGpuSurface(SkinnedMeshRenderer skin)
        {
            using(var buffer=skin.GetVertexBuffer())
            {
                var raw=new float[buffer.count*buffer.stride/4];buffer.GetData(raw);int stride=buffer.stride/4;
                // Unity's post-skinning buffer is relative to the root bone without its import scale.
                var root=skin.rootBone?skin.rootBone:skin.transform;var matrix=Matrix4x4.TRS(root.position,root.rotation,Vector3.one);
                return Enumerable.Range(0,skin.sharedMesh.vertexCount).Select(i=>matrix.MultiplyPoint3x4(new Vector3(raw[i*stride],raw[i*stride+1],raw[i*stride+2]))).ToArray();
            }
        }
        public static string VisibleFloorAt(Vector3 point)
        {
            float height=float.NegativeInfinity;string surface="none";
            foreach(var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                var renderer=filter.GetComponent<MeshRenderer>();var mesh=filter.sharedMesh;
                if(!renderer||!renderer.enabled||!mesh)continue;var b=renderer.bounds;
                if(point.x<b.min.x||point.x>b.max.x||point.z<b.min.z||point.z>b.max.z||b.min.y>point.y+.04f)continue;
                var vertices=mesh.vertices;var indices=mesh.triangles;var matrix=filter.transform.localToWorldMatrix;
                for(int i=0;i<indices.Length;i+=3)
                {
                    var a=matrix.MultiplyPoint3x4(vertices[indices[i]]);var c=matrix.MultiplyPoint3x4(vertices[indices[i+1]]);var d=matrix.MultiplyPoint3x4(vertices[indices[i+2]]);
                    float denominator=(c.z-d.z)*(a.x-d.x)+(d.x-c.x)*(a.z-d.z);if(Mathf.Abs(denominator)<.000001f)continue;
                    float u=((c.z-d.z)*(point.x-d.x)+(d.x-c.x)*(point.z-d.z))/denominator;
                    float v=((d.z-a.z)*(point.x-d.x)+(a.x-d.x)*(point.z-d.z))/denominator;
                    if(u<0||v<0||u+v>1)continue;float y=u*a.y+v*c.y+(1-u-v)*d.y;
                    if(y>point.y+.04f||y<=height)continue;height=y;surface=AnimationUtility.CalculateTransformPath(filter.transform,null);
                }
            }
            return "visibleFloor="+surface+" y="+height+" gap="+(point.y-height);
        }
        static Mesh FreshPushMesh(Mesh source)
        {
            var mesh=new Mesh{name=source.name+"_Fresh",indexFormat=source.indexFormat};mesh.vertices=source.vertices;mesh.normals=source.normals;mesh.tangents=source.tangents;mesh.uv=source.uv;mesh.uv2=source.uv2;mesh.colors32=source.colors32;mesh.bindposes=source.bindposes;mesh.boneWeights=source.boneWeights;mesh.subMeshCount=source.subMeshCount;
            for(int s=0;s<source.subMeshCount;s++)mesh.SetTriangles(source.GetTriangles(s),s);
            for(int s=0;s<source.blendShapeCount;s++)for(int f=0;f<source.GetBlendShapeFrameCount(s);f++){var dv=new Vector3[source.vertexCount];var dn=new Vector3[dv.Length];var dt=new Vector3[dv.Length];source.GetBlendShapeFrameVertices(s,f,dv,dn,dt);mesh.AddBlendShapeFrame(source.GetBlendShapeName(s),source.GetBlendShapeFrameWeight(s,f),dv,dn,dt);}mesh.bounds=source.bounds;return mesh;
        }
        public static float NativeSurfaceError(SkinnedMeshRenderer skin,string label)
        {
            var expected=YanYanaEditableCharacterExport.EvaluateSurface(skin,includeBlendShapes:true);var baked=new Mesh();skin.BakeMesh(baked,true);var points=baked.vertices.Select(skin.transform.TransformPoint).ToArray();float error=points.Select((p,i)=>Vector3.Distance(p,expected[i])).Max();
            var bounds=new Bounds(points[0],Vector3.zero);foreach(var p in points)bounds.Encapsulate(p);
            File.AppendAllText(Output+"/native-skinning.txt",label+" mesh="+skin.sharedMesh.name+" bones="+skin.bones.Length+" binds="+skin.sharedMesh.bindposes.Length+" error="+error+" size="+bounds.size.ToString("F4")+"\n");UnityEngine.Object.DestroyImmediate(baked);
            if(label=="rendered-push"&&bounds.size.sqrMagnitude>6)throw new InvalidOperationException("Rendered character surface exceeds its physical body: "+bounds.size);
            return error;
        }
        [MenuItem("Tools/Yan Yana/QA/Probe Native Evacuation Push")]
        public static void ProbeNativePush()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");var scene=EditorSceneManager.NewPreviewScene();
            try
            {
                var camera=new GameObject("Native renderer preview").AddComponent<Camera>();SceneManager.MoveGameObjectToScene(camera.gameObject,scene);camera.scene=scene;camera.cameraType=CameraType.Preview;camera.orthographic=true;camera.orthographicSize=.8f;camera.nearClipPlane=.02f;camera.farClipPlane=40;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.73f,.76f,.75f);
                var light=new GameObject("Preview light").AddComponent<Light>();SceneManager.MoveGameObjectToScene(light.gameObject,scene);light.type=LightType.Directional;light.intensity=1.35f;light.transform.rotation=Quaternion.Euler(35,-25,0);
                foreach(int mode in new[]{0,1,2,3})
                {
                    var actor=PreviewActor("Ada",scene,out var a,out var skin);var data=ReadPush();var bones=data.bonePaths.Select(path=>actor.transform.Find(path)).ToArray();var source=AssetDatabase.LoadAssetAtPath<Mesh>(PushFitMesh);Mesh fresh=null;
                    if(mode%2==1){var replacement=new GameObject("Fresh push renderer");replacement.transform.SetParent(skin.transform,false);var next=replacement.AddComponent<SkinnedMeshRenderer>();next.sharedMaterials=skin.sharedMaterials;next.rootBone=skin.rootBone;next.localBounds=skin.localBounds;skin.enabled=false;skin=next;}
                    if(mode>=2)fresh=FreshPushMesh(source);skin.sharedMesh=fresh?fresh:source;skin.bones=bones.Concat(bones).ToArray();skin.quality=SkinQuality.Bone4;skin.updateWhenOffscreen=true;FittedPushPose(actor,a,data);a.enabled=false;actor.transform.SetPositionAndRotation(new Vector3(-1.5f,-.48f,-9.1f),Quaternion.Euler(0,90,0));
                    string label="mode-"+mode;NativeSurfaceError(skin,"preview-"+label);camera.transform.position=actor.transform.position+new Vector3(-2,1.2f,-2);camera.transform.LookAt(actor.transform.position+Vector3.up*.6f);YanYanaGaitReview.Render(camera,Output+"/push-native-"+label+".png",640,800);UnityEngine.Object.DestroyImmediate(actor);if(fresh)UnityEngine.Object.DestroyImmediate(fresh);
                }
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
