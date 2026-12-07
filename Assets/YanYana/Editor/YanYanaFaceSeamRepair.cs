// Offline mesh authoring and close-up QA only; no component is added to the game.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaFaceSeamRepair
    {
        const string Output="ClientExports/YanYana/CharacterRefresh/FaceSeams";
        const string BackupRoot=".codex_tmp/face_seams_20261012/backup";
        const float Radius=.0005f;
        sealed class Frame { public string name; public float weight; public Vector3[] delta,normal,tangent; }
        sealed class Plan { public List<List<int>> groups=new List<List<int>>(); public List<Frame> frames; public Vector3[] points; public int[] head; public int skipped; }
        static Transform[] Actors()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Open the saved Adventure in Edit Mode.");
            return SceneManager.GetActiveScene().GetRootGameObjects().Single(g=>g.name.StartsWith("03 Karakterler")).transform.Cast<Transform>()
                .Where(a=>a.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,a))).ToArray();
        }
        static IEnumerable<SkinnedMeshRenderer> Skins(Transform actor)=>actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(s=>s.enabled&&s.sharedMesh&&YanYanaCastAssets.VisibleBranch(s.transform,actor));
        static float HeadWeight(BoneWeight w,HashSet<int> bones)
            =>(bones.Contains(w.boneIndex0)?w.weight0:0)+(bones.Contains(w.boneIndex1)?w.weight1:0)+(bones.Contains(w.boneIndex2)?w.weight2:0)+(bones.Contains(w.boneIndex3)?w.weight3:0);
        static bool SameWeights(BoneWeight a,BoneWeight b)
            =>a.boneIndex0==b.boneIndex0&&a.boneIndex1==b.boneIndex1&&a.boneIndex2==b.boneIndex2&&a.boneIndex3==b.boneIndex3
            &&Mathf.Abs(a.weight0-b.weight0)<1e-7f&&Mathf.Abs(a.weight1-b.weight1)<1e-7f&&Mathf.Abs(a.weight2-b.weight2)<1e-7f&&Mathf.Abs(a.weight3-b.weight3)<1e-7f;
        static Plan Inspect(Transform actor,SkinnedMeshRenderer skin,Mesh mesh,Mesh groupingSource=null)
        {
            var headBones=new HashSet<int>(skin.bones.Select((b,i)=>(b,i)).Where(x=>x.b&&(x.b.name.IndexOf("head",StringComparison.OrdinalIgnoreCase)>=0||x.b.name.IndexOf("neck",StringComparison.OrdinalIgnoreCase)>=0)).Select(x=>x.i));
            var weights=mesh.boneWeights;
            var used=mesh.triangles.Distinct().OrderBy(i=>i).ToArray();
            var plan=new Plan{head=used.Where(i=>HeadWeight(weights[i],headBones)>.75f).ToArray(),frames=new List<Frame>()};
            if(plan.head.Length==0)return plan;
            plan.points=YanYanaEditableCharacterExport.EvaluateSurface(skin,mesh).Select(actor.InverseTransformPoint).ToArray();
            var groupingPoints=groupingSource?YanYanaEditableCharacterExport.EvaluateSurface(skin,groupingSource).Select(actor.InverseTransformPoint).ToArray():plan.points;
            for(int s=0;s<mesh.blendShapeCount;s++)for(int f=0;f<mesh.GetBlendShapeFrameCount(s);f++)
            {
                var frame=new Frame{name=mesh.GetBlendShapeName(s),weight=mesh.GetBlendShapeFrameWeight(s,f),delta=new Vector3[mesh.vertexCount],normal=new Vector3[mesh.vertexCount],tangent=new Vector3[mesh.vertexCount]};
                mesh.GetBlendShapeFrameVertices(s,f,frame.delta,frame.normal,frame.tangent);plan.frames.Add(frame);
            }
            var bins=new Dictionary<Vector3Int,List<List<int>>>();
            foreach(int i in plan.head)
            {
                if(i>=groupingPoints.Length)continue;
                var point=groupingPoints[i];var key=new Vector3Int(Mathf.FloorToInt(point.x/Radius),Mathf.FloorToInt(point.y/Radius),Mathf.FloorToInt(point.z/Radius));List<int> match=null;
                for(int x=-1;x<=1&&match==null;x++)for(int y=-1;y<=1&&match==null;y++)for(int z=-1;z<=1&&match==null;z++)
                {
                    if(!bins.TryGetValue(key+new Vector3Int(x,y,z),out var groups))continue;
                    foreach(var group in groups)
                    {
                        int j=group[0];if((point-groupingPoints[j]).sqrMagnitude>Radius*Radius)continue;
                        // Separate eyelids/lips are deliberately coincident in the rest pose.
                        if(!SameWeights(weights[i],weights[j])||plan.frames.Any(f=>(f.delta[i]-f.delta[j]).sqrMagnitude>2.5e-7f)){plan.skipped++;continue;}
                        match=group;break;
                    }
                }
                if(match==null){match=new List<int>();if(!bins.TryGetValue(key,out var groups))bins[key]=groups=new List<List<int>>();groups.Add(match);plan.groups.Add(match);}
                match.Add(i);
            }
            var raw=mesh.vertices;
            plan.groups=plan.groups.Where(g=>g.Count>1&&g.Any(i=>!raw[i].Equals(raw[g[0]])||plan.frames.Any(f=>!f.delta[i].Equals(f.delta[g[0]])))).ToList();return plan;
        }
        static string Summary(Transform actor,SkinnedMeshRenderer skin,Plan plan)
        {
            var raw=skin.sharedMesh.vertices;var gaps=plan.groups.SelectMany(g=>g.Skip(1).Select(i=>Vector3.Distance(plan.points[i],plan.points[g[0]]))).ToArray();
            int split=plan.groups.Sum(g=>g.Skip(1).Count(i=>!raw[i].Equals(raw[g[0]])));
            return YanYanaResidentWorkshop.Identity(actor.name)+" / "+skin.name+": head="+plan.head.Length+" groups="+plan.groups.Count+" split="+split+" maxGapM="+(gaps.Length>0?gaps.Max():0).ToString("R")+" protectedShapePairs="+plan.skipped;
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Audit Face Seams")]
        public static void Audit()
        {
            Directory.CreateDirectory(Output);var rows=new List<string>{DateTime.UtcNow.ToString("O"),"Head-only, 0.5 millimetre proximity; equal bone weights and compatible expression deltas."};
            foreach(var actor in Actors())foreach(var skin in Skins(actor)){var plan=Inspect(actor,skin,skin.sharedMesh);if(plan.head.Length>0)rows.Add(Summary(actor,skin,plan));}
            File.WriteAllLines(Output+"/audit.txt",rows);Debug.Log("FACE_SEAM_AUDIT_COMPLETE");
        }
        static int Weld(Mesh mesh,Plan plan)
        {
            var raw=mesh.vertices;var weights=mesh.boneWeights;int count=0;
            foreach(var group in plan.groups)
            {
                int reference=group[0];
                foreach(int i in group.Skip(1))
                {
                    if(!raw[i].Equals(raw[reference]))count++;
                    raw[i]=raw[reference];weights[i]=weights[reference];
                    foreach(var frame in plan.frames)frame.delta[i]=frame.delta[reference];
                }
            }
            mesh.vertices=raw;mesh.boneWeights=weights;mesh.ClearBlendShapes();
            foreach(var frame in plan.frames)mesh.AddBlendShapeFrame(frame.name,frame.weight,frame.delta,frame.normal,frame.tangent);
            mesh.RecalculateBounds();return count;
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Preview Face Seam Repair")]
        public static void Preview()
        {
            var actor=Actors().First(a=>YanYanaResidentWorkshop.Identity(a.name)=="Eren");
            Capture(actor,"before");var temporary=new List<(SkinnedMeshRenderer skin,Mesh original,Mesh copy)>();
            var rows=new List<string>();bool deferred=false;
            try
            {
                foreach(var skin in Skins(actor))
                {
                    var original=skin.sharedMesh;var plan=Inspect(actor,skin,original);if(plan.head.Length==0)continue;
                    var copy=UnityEngine.Object.Instantiate(original);rows.Add(Summary(actor,skin,plan)+" welded="+Weld(copy,plan));skin.sharedMesh=copy;temporary.Add((skin,original,copy));
                }
                double ready=EditorApplication.timeSinceStartup+.7;EditorApplication.CallbackFunction capture=null;
                capture=()=>
                {
                    if(EditorApplication.timeSinceStartup<ready){EditorApplication.QueuePlayerLoopUpdate();return;}
                    EditorApplication.update-=capture;
                    try{Capture(actor,"preview");File.WriteAllLines(Output+"/preview.txt",rows);Debug.Log("FACE_SEAM_PREVIEW_COMPLETE");}
                    finally{foreach(var item in temporary){item.skin.sharedMesh=item.original;UnityEngine.Object.DestroyImmediate(item.copy);}}
                };
                EditorApplication.update+=capture;EditorApplication.QueuePlayerLoopUpdate();SceneView.RepaintAll();deferred=true;
            }
            finally{if(!deferred)foreach(var item in temporary){item.skin.sharedMesh=item.original;UnityEngine.Object.DestroyImmediate(item.copy);}}
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Capture Face Seams Before")]
        public static void CaptureBefore(){foreach(var actor in Actors())Capture(actor,"before");}
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Capture Face Seams After")]
        public static void CaptureAfter(){foreach(var actor in Actors())Capture(actor,"after");}
        internal static Bounds HeadBounds(Transform actor)
        {
            var points=Skins(actor).SelectMany(s=>
            {
                var p=Inspect(actor,s,s.sharedMesh);var headBones=new HashSet<int>(s.bones.Select((b,i)=>(b,i)).Where(x=>x.b&&x.b.name.IndexOf("head",StringComparison.OrdinalIgnoreCase)>=0).Select(x=>x.i));
                var weights=s.sharedMesh.boneWeights;return p.head.Where(i=>HeadWeight(weights[i],headBones)>.75f).Select(i=>p.points[i]);
            }).ToArray();
            if(points.Length==0)throw new InvalidOperationException("Head surface missing: "+actor.name);
            var bounds=new Bounds(points[0],Vector3.zero);foreach(var point in points)bounds.Encapsulate(point);return bounds;
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Diagnose Face Draw")]
        public static void DiagnoseDraw()
        {
            var actor=Actors().First(a=>YanYanaResidentWorkshop.Identity(a.name)=="Eren");var skins=Skins(actor).ToArray();
            var mats=skins.Select(s=>s.sharedMaterials).ToArray();var shadows=skins.Select(s=>s.shadowCastingMode).ToArray();
            var shapes=skins.Select(s=>Enumerable.Range(0,s.sharedMesh.blendShapeCount).Select(s.GetBlendShapeWeight).ToArray()).ToArray();
            var flat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));flat.SetColor("_BaseColor",new Color(.35f,.17f,.08f));flat.SetFloat("_Cull",2);
            var rows=new List<string>();
            try
            {
                for(int i=0;i<skins.Length;i++)
                {
                    var s=skins[i];rows.Add(s.name+" "+string.Join(", ",mats[i].Select(m=>m.name+"/"+m.shader.name)));
                    for(int j=0;j<shapes[i].Length;j++)rows.Add(s.sharedMesh.GetBlendShapeName(j)+"="+shapes[i][j]);
                    s.sharedMaterials=Enumerable.Repeat(flat,s.sharedMesh.subMeshCount).ToArray();
                }
                Capture(actor,"flat");flat.SetFloat("_Cull",0);Capture(actor,"flat-two-sided");
                for(int i=0;i<skins.Length;i++){skins[i].sharedMaterials=mats[i];skins[i].shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;}
                Capture(actor,"no-shadow");
                for(int i=0;i<skins.Length;i++){skins[i].shadowCastingMode=shadows[i];for(int j=0;j<shapes[i].Length;j++)skins[i].SetBlendShapeWeight(j,0);}
                Capture(actor,"zero-expressions");
            }
            finally
            {
                for(int i=0;i<skins.Length;i++){skins[i].sharedMaterials=mats[i];skins[i].shadowCastingMode=shadows[i];for(int j=0;j<shapes[i].Length;j++)skins[i].SetBlendShapeWeight(j,shapes[i][j]);}
                UnityEngine.Object.DestroyImmediate(flat);
            }
            File.WriteAllLines(Output+"/draw-state.txt",rows);Debug.Log("FACE_DRAW_DIAGNOSED");
        }
        internal static void Capture(Transform actor,string stage)
        {
            string identity=YanYanaResidentWorkshop.Identity(actor.name);
            string path=Output+"/"+stage+"/"+(identity=="Yardım"?actor.GetSiblingIndex().ToString("D2")+"_":"")+identity;Directory.CreateDirectory(path);
            var bounds=HeadBounds(actor);
            var renderers=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None);var visibility=renderers.Select(r=>r.forceRenderingOff).ToArray();
            for(int i=0;i<renderers.Length;i++)renderers[i].forceRenderingOff=visibility[i]||!renderers[i].transform.IsChildOf(actor);
            var go=new GameObject("Temporary face seam camera"){hideFlags=HideFlags.HideAndDontSave};var camera=go.AddComponent<Camera>();
            if(Camera.main)camera.CopyFrom(Camera.main);camera.enabled=false;camera.cameraType=CameraType.Game;camera.scene=SceneManager.GetActiveScene();
            camera.orthographic=true;camera.orthographicSize=bounds.size.y*.49f;camera.nearClipPlane=.005f;camera.farClipPlane=100;camera.allowHDR=false;camera.ResetProjectionMatrix();
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=stage=="mouth-preview"?Color.magenta:new Color(.5f,.74f,.8f);
            var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.None;
            try
            {
                foreach(int angle in new[]{-55,0,55})
                {
                    var target=actor.TransformPoint(bounds.center);var offset=Quaternion.AngleAxis(angle,Vector3.up)*Vector3.forward;
                    camera.transform.position=target+actor.TransformDirection(offset)*1.7f;camera.transform.LookAt(target,actor.up);
                    YanYanaResidentWorkshopQA.Capture(camera,1080,1080,path+"/"+angle+".png");
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(go);for(int i=0;i<renderers.Length;i++)if(renderers[i])renderers[i].forceRenderingOff=visibility[i];}
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Apply Face Seam Repair")]
        public static void Apply()
        {
            if(File.Exists(Output+"/applied.txt"))throw new InvalidOperationException("Repair is already saved. Inspect before applying again.");
            var rows=new List<string>{DateTime.UtcNow.ToString("O"),"UVs, triangles, materials and non-head vertices retained. No runtime component."};
            foreach(var actor in Actors())foreach(var skin in Skins(actor))
            {
                var mesh=skin.sharedMesh;var plan=Inspect(actor,skin,mesh);if(plan.groups.Count==0)continue;
                string asset=AssetDatabase.GetAssetPath(mesh);if(!asset.StartsWith("Assets/YanYana/Characters/RefreshedCast/"))throw new InvalidOperationException("Unexpected shared source: "+asset);
                string backup=BackupRoot+"/"+asset;Directory.CreateDirectory(Path.GetDirectoryName(backup));if(!File.Exists(backup))File.Copy(asset,backup);
                rows.Add(Summary(actor,skin,plan)+" repairedVertices="+Weld(mesh,plan));EditorUtility.SetDirty(mesh);
            }
            AssetDatabase.SaveAssets();Directory.CreateDirectory(Output);File.WriteAllLines(Output+"/applied.txt",rows);Debug.Log("FACE_SEAMS_SAVED");
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Complete Source Face Seams")]
        public static void CompleteSourceSeams()
        {
            if(File.Exists(Output+"/source-seams.txt"))throw new InvalidOperationException("Source seam repair is already saved.");
            var manifest=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));
            var rows=new List<string>{DateTime.UtcNow.ToString("O"),"Source-index seam correspondence includes neck skin; earlier independent throat smoothing must not split source UV aliases."};
            foreach(var actor in Actors())foreach(var skin in Skins(actor))
            {
                var record=manifest.sources.FirstOrDefault(r=>r.actor==actor.name&&r.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));
                if(record==null||!record.mesh.path.StartsWith("Assets/YanYana/Characters/ResidentWorkshop/"))continue;
                var original=AssetDatabase.LoadAllAssetsAtPath(record.mesh.path).OfType<Mesh>().First(m=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string g,out long id);return id==record.mesh.id;});
                var mesh=skin.sharedMesh;var plan=Inspect(actor,skin,mesh,original);
                if(plan.groups.Count>0)
                {
                    string asset=AssetDatabase.GetAssetPath(mesh),backup=BackupRoot+"/"+asset;Directory.CreateDirectory(Path.GetDirectoryName(backup));if(!File.Exists(backup))File.Copy(asset,backup);
                    rows.Add(Summary(actor,skin,plan)+" repairedVertices="+Weld(mesh,plan));EditorUtility.SetDirty(mesh);
                }
                if(skin.sharedMesh.GetBlendShapeIndex("Mouth_A")>=0&&skin.sharedMesh.subMeshCount>1)
                {
                    var material=skin.sharedMaterials[1];
                    if(!material.name.Contains("Original_1"))throw new InvalidOperationException("Unexpected mouth lining material: "+material.name);
                    string path=AssetDatabase.GetAssetPath(material),backup=BackupRoot+"/"+path;Directory.CreateDirectory(Path.GetDirectoryName(backup));if(!File.Exists(backup))File.Copy(path,backup);
                    material.SetFloat("_Cull",0);EditorUtility.SetDirty(material);rows.Add(actor.name+": two-sided native mouth cavity "+path);
                }
            }
            AssetDatabase.SaveAssets();File.WriteAllLines(Output+"/source-seams.txt",rows);Debug.Log("SOURCE_FACE_SEAMS_SAVED");
        }
        static int CloseSmallSkinHoles(Mesh mesh,Plan plan)
        {
            var points=plan.points;var head=new HashSet<int>(plan.head);var keys=new Dictionary<Vector3Int,int>();var canonical=new int[points.Length];var reps=new Dictionary<int,int>();
            for(int i=0;i<points.Length;i++)
            {
                var p=points[i];var key=new Vector3Int(Mathf.RoundToInt(p.x*1000000),Mathf.RoundToInt(p.y*1000000),Mathf.RoundToInt(p.z*1000000));
                if(!keys.TryGetValue(key,out int id)){id=keys.Count;keys[key]=id;reps[id]=i;}canonical[i]=id;
            }
            var triangles=mesh.GetTriangles(0);var edges=new Dictionary<(int,int),List<(int,int)>>();
            for(int t=0;t<triangles.Length;t+=3)for(int j=0;j<3;j++)
            {
                int a=triangles[t+j],b=triangles[t+(j+1)%3],ca=canonical[a],cb=canonical[b];if(ca==cb)continue;
                var key=ca<cb?(ca,cb):(cb,ca);if(!edges.TryGetValue(key,out var list))edges[key]=list=new List<(int,int)>();list.Add((a,b));
            }
            var boundary=edges.Where(e=>e.Value.Count==1).ToDictionary(e=>e.Key,e=>e.Value[0]);var adjacent=new Dictionary<int,List<int>>();
            foreach(var pair in boundary){foreach(var side in new[]{pair.Key,(pair.Key.Item2,pair.Key.Item1)}){if(!adjacent.TryGetValue(side.Item1,out var list))adjacent[side.Item1]=list=new List<int>();list.Add(side.Item2);}}
            Bounds? mouth=null;
            if(mesh.subMeshCount>1)
            {
                var inner=mesh.GetTriangles(1);if(inner.Length>0){var bounds=new Bounds(points[inner[0]],Vector3.zero);foreach(int i in inner)bounds.Encapsulate(points[i]);bounds.Expand(.015f);mouth=bounds;}
            }
            var visited=new HashSet<int>();var added=new List<int>();
            foreach(int start in adjacent.Keys)
            {
                if(visited.Contains(start))continue;var component=new List<int>();var stack=new Stack<int>();stack.Push(start);
                while(stack.Count>0){int i=stack.Pop();if(!visited.Add(i))continue;component.Add(i);foreach(int n in adjacent[i])if(!visited.Contains(n))stack.Push(n);}
                if(component.Count<3||component.Count>12||component.Any(i=>adjacent[i].Count!=2||!head.Contains(reps[i])))continue;
                if(mouth.HasValue&&component.Any(i=>mouth.Value.Contains(points[reps[i]])))continue;
                var first=boundary.First(e=>component.Contains(e.Key.Item1)&&component.Contains(e.Key.Item2)).Value;
                var loop=new List<int>{canonical[first.Item1],canonical[first.Item2]};
                while(loop.Count<component.Count){var next=adjacent[loop[loop.Count-1]].First(i=>i!=loop[loop.Count-2]);if(loop.Contains(next))break;loop.Add(next);}
                if(loop.Count!=component.Count)continue;var ring=loop.Select(i=>reps[i]).ToArray();
                float perimeter=0;var area=Vector3.zero;for(int j=0;j<ring.Length;j++){var a=points[ring[j]];var b=points[ring[(j+1)%ring.Length]];perimeter+=Vector3.Distance(a,b);area+=Vector3.Cross(a-points[ring[0]],b-points[ring[0]]);}
                if(perimeter>.08f||area.magnitude*.5f/(perimeter*perimeter)>.02f)continue;
                // Eye and mouth openings must remain independently animated.
                if(plan.frames.Any(f=>f.name=="Blink"&&ring.Any(i=>f.delta[i].sqrMagnitude>1e-6f)))continue;
                for(int j=1;j<ring.Length-1;j++)added.AddRange(new[]{ring[0],ring[j+1],ring[j]});
            }
            if(added.Count>0)mesh.SetTriangles(triangles.Concat(added).ToArray(),0);return added.Count/3;
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Finish Face Surface Continuity")]
        public static void FinishContinuity()
        {
            if(File.Exists(Output+"/continuity.txt"))throw new InvalidOperationException("Face continuity finish is already saved.");
            var rows=new List<string>{DateTime.UtcNow.ToString("O"),"Close only small, thin skin boundary loops outside mouth/eyelids. Recalculate head/neck normals in posed space."};
            foreach(var actor in Actors())foreach(var skin in Skins(actor))
            {
                if(!skin.name.EndsWith("_SculptedBody"))continue;
                var mesh=skin.sharedMesh;var plan=Inspect(actor,skin,mesh);if(plan.head.Length==0)continue;
                string path=AssetDatabase.GetAssetPath(mesh),backup=BackupRoot+"/"+path;Directory.CreateDirectory(Path.GetDirectoryName(backup));if(!File.Exists(backup))File.Copy(path,backup);
                int triangles=CloseSmallSkinHoles(mesh,plan);var temporary=UnityEngine.Object.Instantiate(mesh);
                try
                {
                    YanYanaCastAssets.RecalculatePosedNormals(temporary,skin,actor);var normals=mesh.normals;var calculated=temporary.normals;
                    foreach(int i in plan.head)normals[i]=calculated[i];mesh.normals=normals;mesh.RecalculateTangents();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
                }
                finally{UnityEngine.Object.DestroyImmediate(temporary);}
                rows.Add(actor.name+" "+skin.name+" thinHoleTriangles="+triangles+" headNormals="+plan.head.Length);
            }
            AssetDatabase.SaveAssets();File.WriteAllLines(Output+"/continuity.txt",rows);Debug.Log("FACE_CONTINUITY_SAVED");
        }
        static int RestoreArticulation(Transform actor,SkinnedMeshRenderer skin,Mesh mesh)
        {
            var manifest=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));
            var record=manifest.sources.Single(r=>r.actor==actor.name&&r.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));
            var original=AssetDatabase.LoadAllAssetsAtPath(record.mesh.path).OfType<Mesh>().First(m=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string g,out long id);return id==record.mesh.id;});
            var plan=Inspect(actor,skin,mesh);Weld(mesh,plan);var raw=mesh.vertices;var source=original.vertices;var head=new HashSet<int>(plan.head);int added=0;
            string Key(int a,int b,int c){var ids=new[]{a,b,c};Array.Sort(ids);return string.Join(",",ids);}
            for(int sub=0;sub<original.subMeshCount;sub++)
            {
                var triangles=mesh.GetTriangles(sub).ToList();var present=new HashSet<string>();for(int t=0;t<triangles.Count;t+=3)present.Add(Key(triangles[t],triangles[t+1],triangles[t+2]));
                var candidates=original.GetTriangles(sub);
                for(int t=0;t<candidates.Length;t+=3)
                {
                    int a=candidates[t],b=candidates[t+1],c=candidates[t+2];if(present.Contains(Key(a,b,c)))continue;
                    // Neutral-pose cleanup removed collapsed teeth and the cavity's middle row.
                    // These source triangles have area when an expression opens the mouth.
                    if(sub==0&&(!head.Contains(a)||!head.Contains(b)||!head.Contains(c)))continue;
                    if(Vector3.Cross(source[b]-source[a],source[c]-source[a]).sqrMagnitude>=1e-18f&&Vector3.Cross(raw[b]-raw[a],raw[c]-raw[a]).sqrMagnitude>=1e-18f)continue;
                    if(!plan.frames.Any(f=>Vector3.Cross(raw[b]+f.delta[b]-raw[a]-f.delta[a],raw[c]+f.delta[c]-raw[a]-f.delta[a]).sqrMagnitude>1e-16f))continue;
                    triangles.AddRange(new[]{a,b,c});present.Add(Key(a,b,c));added++;
                }
                mesh.SetTriangles(triangles,sub);
            }
            YanYanaCastAssets.RestoreCollapsedShapeNormals(mesh,skin,actor);mesh.RecalculateBounds();return added;
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Preview Mouth Lining")]
        public static void PreviewMouthLining()
        {
            var actor=Actors().First(a=>YanYanaResidentWorkshop.Identity(a.name)=="Eren");var skin=Skins(actor).First(s=>s.sharedMesh.GetBlendShapeIndex("Mouth_A")>=0);
            var original=skin.sharedMesh;var copy=UnityEngine.Object.Instantiate(original);int restored=RestoreArticulation(actor,skin,copy);Debug.Log("MOUTH_ARTICULATION_PREVIEW_TRIANGLES="+restored);
            int index=copy.GetBlendShapeIndex("Mouth_A");float prior=skin.GetBlendShapeWeight(index);skin.sharedMesh=copy;skin.SetBlendShapeWeight(index,100);
            double ready=EditorApplication.timeSinceStartup+.7;EditorApplication.CallbackFunction capture=null;
            capture=()=>{if(EditorApplication.timeSinceStartup<ready){EditorApplication.QueuePlayerLoopUpdate();return;}EditorApplication.update-=capture;
                try{Capture(actor,"mouth-preview");Debug.Log("MOUTH_LINING_PREVIEW_COMPLETE");}
                finally{skin.sharedMesh=original;skin.SetBlendShapeWeight(index,prior);UnityEngine.Object.DestroyImmediate(copy);}};
            EditorApplication.update+=capture;EditorApplication.QueuePlayerLoopUpdate();SceneView.RepaintAll();
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Restore Articulated Face Triangles")]
        public static void SaveArticulation()
        {
            if(File.Exists(Output+"/articulation.txt"))throw new InvalidOperationException("Articulated face triangles are already restored.");
            var rows=new List<string>{DateTime.UtcNow.ToString("O"),"Restore source triangles collapsed in neutral pose but nondegenerate in a face expression. Preserve original skin triangles and vertex streams."};
            foreach(var actor in Actors())foreach(var skin in Skins(actor))
            {
                if(!skin.name.EndsWith("_SculptedBody")||skin.sharedMesh.GetBlendShapeIndex("Mouth_A")<0)continue;
                var mesh=skin.sharedMesh;rows.Add(actor.name+": restored source face triangles="+RestoreArticulation(actor,skin,mesh));EditorUtility.SetDirty(mesh);
            }
            AssetDatabase.SaveAssets();File.WriteAllLines(Output+"/articulation.txt",rows);Debug.Log("FACE_ARTICULATION_TRIANGLES_SAVED");
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Finish Articulated Face Normals")]
        public static void FinishArticulatedNormals()
        {
            var rows=new List<string>{DateTime.UtcNow.ToString("O"),"Use a valid expression pose to supply normals for triangles collapsed in neutral pose."};
            foreach(var actor in Actors())foreach(var skin in Skins(actor))
            {
                if(!skin.name.EndsWith("_SculptedBody")||skin.sharedMesh.GetBlendShapeIndex("Mouth_A")<0)continue;
                int count=YanYanaCastAssets.RestoreCollapsedShapeNormals(skin.sharedMesh,skin,actor);rows.Add(actor.name+": normals restored="+count);EditorUtility.SetDirty(skin.sharedMesh);
            }
            AssetDatabase.SaveAssets();File.WriteAllLines(Output+"/articulation-normals.txt",rows);Debug.Log("FACE_ARTICULATION_NORMALS_SAVED");
        }
    }
}
