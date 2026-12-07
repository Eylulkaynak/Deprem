// Offline correction of existing eyelid blend shapes; no runtime component.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaEyelidSurfaceRepair
    {
        const string Output="ClientExports/YanYana/CharacterRefresh/FacePalette";
        const string Backup=".codex_tmp/face_palette_20261012/blink-backup";
        sealed class Frame { public string name; public float weight; public Vector3[] delta,normal,tangent; }
        sealed class LidNormal
        {
            readonly Vector2 center;
            readonly float radius;
            readonly double[] c=new double[6];
            public LidNormal(Vector2 center,float radius,IEnumerable<Vector3> points)
            {
                this.center=center;this.radius=radius;var a=new double[6,7];
                foreach(var p in points)
                {
                    double x=(p.x-center.x)/radius,y=(p.y-center.y)/radius;var terms=new[]{1d,x,y,x*x,x*y,y*y};
                    for(int i=0;i<6;i++){for(int j=0;j<6;j++)a[i,j]+=terms[i]*terms[j];a[i,6]+=terms[i]*p.z;}
                }
                for(int col=0;col<6;col++)
                {
                    int pivot=col;for(int row=col+1;row<6;row++)if(Math.Abs(a[row,col])>Math.Abs(a[pivot,col]))pivot=row;
                    if(Math.Abs(a[pivot,col])<1e-10)throw new InvalidOperationException("Cannot fit eyelid surface normals.");
                    for(int j=col;j<7;j++){double v=a[col,j];a[col,j]=a[pivot,j];a[pivot,j]=v;}
                    double d=a[col,col];for(int j=col;j<7;j++)a[col,j]/=d;
                    for(int row=0;row<6;row++)if(row!=col){double f=a[row,col];for(int j=col;j<7;j++)a[row,j]-=f*a[col,j];}
                }
                for(int i=0;i<6;i++)c[i]=a[i,6];
            }
            public Vector3 At(Vector3 p)
            {
                double x=(p.x-center.x)/radius,y=(p.y-center.y)/radius;
                return new Vector3(-(float)((c[1]+2*c[3]*x+c[4]*y)/radius),-(float)((c[2]+c[4]*x+2*c[5]*y)/radius),1).normalized;
            }
        }
        static Transform[] Actors()
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Open Adventure in Edit Mode.");
            return SceneManager.GetActiveScene().GetRootGameObjects().Single(g=>g.name.StartsWith("03 Karakterler")).transform.Cast<Transform>().ToArray();
        }
        static SkinnedMeshRenderer Face(Transform actor)=>actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s=>s.enabled&&s.name.EndsWith("_SculptedBody")&&s.sharedMesh&&s.sharedMesh.GetBlendShapeIndex("Blink")>=0&&YanYanaCastAssets.VisibleBranch(s.transform,actor));
        static List<Frame> Frames(Mesh mesh)
        {
            var result=new List<Frame>();
            for(int s=0;s<mesh.blendShapeCount;s++)for(int f=0;f<mesh.GetBlendShapeFrameCount(s);f++)
            {
                var frame=new Frame{name=mesh.GetBlendShapeName(s),weight=mesh.GetBlendShapeFrameWeight(s,f),delta=new Vector3[mesh.vertexCount],normal=new Vector3[mesh.vertexCount],tangent=new Vector3[mesh.vertexCount]};
                mesh.GetBlendShapeFrameVertices(s,f,frame.delta,frame.normal,frame.tangent);result.Add(frame);
            }
            return result;
        }
        sealed class Surface
        {
            const float Cell=.01f;
            readonly Vector3[] points;
            readonly int[] triangles;
            readonly Dictionary<Vector2Int,List<int>> cells=new Dictionary<Vector2Int,List<int>>();
            static Vector2Int Key(float x,float y)=>new Vector2Int(Mathf.FloorToInt(x/Cell),Mathf.FloorToInt(y/Cell));
            public Surface(Vector3[] vertices,int[] faces,HashSet<int> excluded)
            {
                points=vertices;triangles=faces;
                for(int t=0;t<faces.Length;t+=3)
                {
                    if(excluded.Contains(faces[t])||excluded.Contains(faces[t+1])||excluded.Contains(faces[t+2]))continue;
                    var a=points[faces[t]];var b=points[faces[t+1]];var c=points[faces[t+2]];
                    var lo=Key(Mathf.Min(a.x,b.x,c.x),Mathf.Min(a.y,b.y,c.y));var hi=Key(Mathf.Max(a.x,b.x,c.x),Mathf.Max(a.y,b.y,c.y));
                    for(int x=lo.x;x<=hi.x;x++)for(int y=lo.y;y<=hi.y;y++){var key=new Vector2Int(x,y);if(!cells.TryGetValue(key,out var bucket))cells[key]=bucket=new List<int>();bucket.Add(t);}
                }
            }
            public float Front(float x,float y)
            {
                if(!cells.TryGetValue(Key(x,y),out var bucket))return float.NaN;
                float front=float.NegativeInfinity;
                foreach(int t in bucket)
                {
                    var a=points[triangles[t]];var b=points[triangles[t+1]];var c=points[triangles[t+2]];
                    float den=(b.y-c.y)*(a.x-c.x)+(c.x-b.x)*(a.y-c.y);if(Mathf.Abs(den)<1e-12f)continue;
                    float u=((b.y-c.y)*(x-c.x)+(c.x-b.x)*(y-c.y))/den,v=((c.y-a.y)*(x-c.x)+(a.x-c.x)*(y-c.y))/den,w=1-u-v;
                    if(u<-.001f||v<-.001f||w<-.001f)continue;front=Mathf.Max(front,u*a.z+v*b.z+w*c.z);
                }
                return float.IsNegativeInfinity(front)?float.NaN:front;
            }
        }
        static string Repair(Transform actor,SkinnedMeshRenderer skin,Mesh mesh)
        {
            var frames=Frames(mesh);var blink=frames.Single(f=>f.name=="Blink");var uv=mesh.uv;var raw=mesh.vertices;var weights=mesh.boneWeights;
            var sourceMatrices=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
            var matrices=new Matrix4x4[raw.Length];var posed=new Vector3[raw.Length];var closed=new Vector3[raw.Length];
            for(int i=0;i<raw.Length;i++)
            {
                var w=weights[i];var matrix=new Matrix4x4();for(int j=0;j<16;j++)matrix[j]=sourceMatrices[w.boneIndex0][j]*w.weight0+sourceMatrices[w.boneIndex1][j]*w.weight1+sourceMatrices[w.boneIndex2][j]*w.weight2+sourceMatrices[w.boneIndex3][j]*w.weight3;
                matrices[i]=matrix;posed[i]=matrix.MultiplyPoint3x4(raw[i]);closed[i]=posed[i]+matrix.MultiplyVector(blink.delta[i]);
            }
            var manifest=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));
            var record=manifest.sources.Single(r=>r.actor==actor.name&&r.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));
            var source=AssetDatabase.LoadAllAssetsAtPath(record.mesh.path).OfType<Mesh>().Single(m=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string guid,out long id);return id==record.mesh.id;});
            // Hand/foot repair appends vertices and material groups; source vertex
            // indices remain stable. Never replace those later repairs.
            if(source.vertexCount>mesh.vertexCount||source.subMeshCount>mesh.subMeshCount)throw new InvalidOperationException("Source topology does not match: "+actor.name+" source="+source.vertexCount+"/"+source.subMeshCount+" current="+mesh.vertexCount+"/"+mesh.subMeshCount);
            var used=new HashSet<int>(source.GetTriangles(0));
            var groups=used.GroupBy(i=>new Vector2Int(Mathf.RoundToInt(uv[i].x*1000000),Mathf.RoundToInt(uv[i].y*1000000)))
                .Where(g=>g.Count(i=>blink.delta[i].sqrMagnitude>1e-9f)>500).Select(g=>g.ToArray()).ToArray();
            if(groups.Length!=2)
            {
                var counts=used.GroupBy(i=>new Vector2Int(Mathf.RoundToInt(uv[i].x*1000000),Mathf.RoundToInt(uv[i].y*1000000))).Select(g=>new{uv=g.Key,count=g.Count(),moving=g.Count(i=>blink.delta[i].sqrMagnitude>1e-9f)}).OrderByDescending(g=>g.moving).Take(20);
                File.WriteAllLines(Output+"/blink-uv-"+YanYanaResidentWorkshop.Identity(actor.name)+".txt",counts.Select(c=>c.uv+" count="+c.count+" moving="+c.moving));
                throw new InvalidOperationException(actor.name+" / "+skin.name+": expected two authored lid UV islands, got "+groups.Length);
            }
            var lids=new HashSet<int>(groups.SelectMany(g=>g));var crease=new HashSet<int>();
            for(int sub=1;sub<source.subMeshCount;sub++)
            {
                var indices=source.GetTriangles(sub).Distinct().ToArray();
                if(indices.Length>50&&indices.Count(i=>blink.delta[i].sqrMagnitude>1e-9f)>indices.Length*.9f&&frames.Where(f=>f.name!="Blink").All(f=>indices.All(i=>f.delta[i].sqrMagnitude<1e-12f)))foreach(int i in indices)crease.Add(i);
            }
            var all=new HashSet<int>(lids.Concat(crease));int restored=0;
            var sourceUv=source.uv;if(all.Any(i=>(sourceUv[i]-uv[i]).sqrMagnitude>1e-10f))throw new InvalidOperationException("Lid UV correspondence changed: "+actor.name);
            for(int sub=0;sub<source.subMeshCount;sub++)
            {
                var current=mesh.GetTriangles(sub).ToList();var present=new HashSet<string>();
                string Key(int a,int b,int c){var v=new[]{a,b,c};Array.Sort(v);return string.Join(",",v);}
                for(int t=0;t<current.Count;t+=3)present.Add(Key(current[t],current[t+1],current[t+2]));
                var original=source.GetTriangles(sub);
                for(int t=0;t<original.Length;t+=3)
                {
                    int a=original[t],b=original[t+1],c=original[t+2];if(!all.Contains(a)||!all.Contains(b)||!all.Contains(c)||!present.Add(Key(a,b,c)))continue;
                    current.AddRange(new[]{a,b,c});restored++;
                }
                mesh.SetTriangles(current,sub);
            }
            var surface=new Surface(posed,mesh.GetTriangles(0),lids);
            var centers=groups.Select(g=>new Vector2((g.Min(i=>closed[i].x)+g.Max(i=>closed[i].x))*.5f,(g.Min(i=>closed[i].y)+g.Max(i=>closed[i].y))*.5f)).ToArray();
            var targets=new Dictionary<int,Vector3>();int missed=0;
            foreach(int i in all)
            {
                var q=closed[i];var center=centers.OrderBy(c=>Mathf.Abs(q.x-c.x)).First();q.x=center.x+(q.x-center.x)*1.18f;q.y=center.y+(q.y-center.y)*1.10f;targets[i]=q;
            }
            var smoothNormals=groups.Select((g,j)=>new LidNormal(centers[j],(g.Max(i=>closed[i].x)-g.Min(i=>closed[i].x))*.5f,
                g.Select(i=>{var q=targets[i];q.z=surface.Front(q.x,q.y);return q;}).Where(p=>!float.IsNaN(p.z)))).ToArray();
            mesh.ClearBlendShapes();
            foreach(var frame in frames)
            {
                if(frame.name!="Blink"){mesh.AddBlendShapeFrame(frame.name,frame.weight,frame.delta,frame.normal,frame.tangent);continue;}
                foreach(float amount in new[]{1f})
                {
                    var delta=frame.delta.Select(d=>d*amount).ToArray();var normal=frame.normal.Select(n=>n*amount).ToArray();var tangent=frame.tangent.Select(n=>n*amount).ToArray();
                    foreach(int i in all)
                    {
                        var q=Vector3.Lerp(posed[i],targets[i],amount);float z=surface.Front(q.x,q.y);
                        if(float.IsNaN(z)){missed++;continue;}
                        q.z=z+(crease.Contains(i)?.0031f:.0025f);delta[i]=matrices[i].inverse.MultiplyPoint3x4(q)-raw[i];
                    }
                    // Fit a smooth cap across the eye, so the lid does not inherit
                    // the modeled iris's rings or the collapsed strip's normals.
                    var basis=mesh.normals;
                    foreach(int i in all)
                    {
                        var q=posed[i]+matrices[i].MultiplyVector(delta[i]);int group=Mathf.Abs(q.x-centers[0].x)<Mathf.Abs(q.x-centers[1].x)?0:1;
                        normal[i]=matrices[i].inverse.MultiplyVector(smoothNormals[group].At(q)).normalized-basis[i];
                    }
                    mesh.AddBlendShapeFrame("Blink",amount*100,delta,normal,tangent);
                }
            }
            if(missed!=0)throw new InvalidOperationException(actor.name+": eyelid projection misses="+missed);
            mesh.RecalculateBounds();return YanYanaResidentWorkshop.Identity(actor.name)+": lid vertices="+lids.Count+", crease="+crease.Count+", restored triangles="+restored+", missed projections="+missed;
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Preview Eyelid Surface Repair")]
        public static void Preview()
        {
            if(File.Exists(Output+"/blink-applied.txt"))throw new InvalidOperationException("Repair is already saved; use Native Face Closeups to review the saved result.");
            var sequence=PreviewSequence();double due=0;EditorApplication.CallbackFunction tick=null;
            tick=()=>
            {
                if(EditorApplication.timeSinceStartup<due){EditorApplication.QueuePlayerLoopUpdate();return;}
                try{if(!sequence.MoveNext()){EditorApplication.update-=tick;return;}due=EditorApplication.timeSinceStartup+.45;EditorApplication.QueuePlayerLoopUpdate();SceneView.RepaintAll();}
                catch{EditorApplication.update-=tick;(sequence as IDisposable)?.Dispose();throw;}
            };
            EditorApplication.update+=tick;
        }
        static void CaptureBaked(Transform actor,SkinnedMeshRenderer skin,string stage)
        {
            var baked=new Mesh();skin.BakeMesh(baked);var go=new GameObject("Temporary baked eyelid preview"){hideFlags=HideFlags.HideAndDontSave};go.transform.SetParent(skin.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=baked;go.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;bool prior=skin.forceRenderingOff;skin.forceRenderingOff=true;
            try{YanYanaFaceSeamRepair.Capture(actor,stage);}
            finally{skin.forceRenderingOff=prior;UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(baked);}
        }
        static IEnumerator PreviewSequence()
        {
            var rows=new List<string>();
            foreach(var actor in Actors())
            {
                var skin=Face(actor);if(!skin)continue;var original=skin.sharedMesh;int index=original.GetBlendShapeIndex("Blink");float prior=skin.GetBlendShapeWeight(index);var copy=UnityEngine.Object.Instantiate(original);
                try
                {
                    skin.SetBlendShapeWeight(index,100);yield return null;CaptureBaked(actor,skin,"blink-before");rows.Add(Repair(actor,skin,copy));skin.sharedMesh=copy;
                    foreach(float weight in new[]{0f,25f,50f,100f}){skin.SetBlendShapeWeight(index,weight);yield return null;CaptureBaked(actor,skin,"blink-preview-"+weight);}
                }
                finally{skin.sharedMesh=original;skin.SetBlendShapeWeight(index,prior);UnityEngine.Object.DestroyImmediate(copy);}
            }
            Directory.CreateDirectory(Output);File.WriteAllLines(Output+"/blink-preview.txt",rows);Debug.Log("EYELID_PREVIEW_COMPLETE");
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Apply Eyelid Surface Repair")]
        public static void Apply()
        {
            if(File.Exists(Output+"/blink-applied.txt"))throw new InvalidOperationException("Eyelid repair is already saved.");
            var copies=new List<(Mesh target,Mesh copy,string path)>();var rows=new List<string>{DateTime.UtcNow.ToString("O")};
            try
            {
                foreach(var actor in Actors())
                {
                    var skin=Face(actor);if(!skin)continue;string path=AssetDatabase.GetAssetPath(skin.sharedMesh);
                    if(!path.StartsWith("Assets/YanYana/Characters/RefreshedCast/"))throw new InvalidOperationException("Unexpected mesh: "+path);
                    var copy=UnityEngine.Object.Instantiate(skin.sharedMesh);copies.Add((skin.sharedMesh,copy,path));rows.Add(Repair(actor,skin,copy)+" | "+path);
                }
                if(copies.Count!=10)throw new InvalidOperationException("Expected 10 existing facial rigs, found "+copies.Count);
                foreach(var item in copies)
                {
                    string backup=Backup+"/"+item.path;Directory.CreateDirectory(Path.GetDirectoryName(backup));if(!File.Exists(backup))File.Copy(item.path,backup);
                    string name=item.target.name;EditorUtility.CopySerialized(item.copy,item.target);item.target.name=name;RebuildNativeBuffers(item.target);EditorUtility.SetDirty(item.target);
                }
                AssetDatabase.SaveAssets();File.WriteAllLines(Output+"/blink-applied.txt",rows);Debug.Log("EYELID_SURFACES_SAVED");
            }
            finally{foreach(var item in copies)UnityEngine.Object.DestroyImmediate(item.copy);}
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Use Single Frame Eyelids")]
        public static void SingleFrame()
        {
            var rows=new List<string>{DateTime.UtcNow.ToString("O")};
            foreach(var actor in Actors())
            {
                var skin=Face(actor);if(!skin)continue;var mesh=skin.sharedMesh;var frames=Frames(mesh);
                if(frames.Count(f=>f.name=="Blink")!=4)throw new InvalidOperationException("Expected corrected four-frame blink before conversion: "+actor.name);
                mesh.ClearBlendShapes();foreach(var frame in frames.Where(f=>f.name!="Blink"||f.weight==100))mesh.AddBlendShapeFrame(frame.name,frame.weight,frame.delta,frame.normal,frame.tangent);
                RebuildNativeBuffers(mesh);EditorUtility.SetDirty(mesh);rows.Add(AssetDatabase.GetAssetPath(mesh));
            }
            AssetDatabase.SaveAssets();File.WriteAllLines(Output+"/blink-single-frame.txt",rows);Debug.Log("EYELID_SINGLE_FRAMES_SAVED");
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Rebuild Saved Eyelid Buffers")]
        public static void RebuildBuffers()
        {
            if(File.Exists(Output+"/blink-buffers-rebuilt.txt"))throw new InvalidOperationException("Saved eyelid buffers already rebuilt.");
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Rebuild saved meshes in Edit Mode.");
            var receipt=File.ReadAllLines(Output+"/blink-single-frame.txt").Skip(1).Where(p=>!string.IsNullOrWhiteSpace(p)).ToArray();
            if(receipt.Length!=10)throw new InvalidOperationException("Expected ten corrected mesh paths.");
            var rows=new List<string>{DateTime.UtcNow.ToString("O")};
            foreach(string path in receipt)
            {
                if(!path.StartsWith("Assets/YanYana/Characters/RefreshedCast/"))throw new InvalidOperationException("Unexpected mesh: "+path);
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);RebuildNativeBuffers(mesh);EditorUtility.SetDirty(mesh);rows.Add(path);
            }
            AssetDatabase.SaveAssets();File.WriteAllLines(Output+"/blink-buffers-rebuilt.txt",rows);Debug.Log("EYELID_NATIVE_BUFFERS_REBUILT");
        }
        static void RebuildNativeBuffers(Mesh mesh)
        {
            var frames=Frames(mesh);var vertices=mesh.vertices;var normals=mesh.normals;var tangents=mesh.tangents;var colors=mesh.colors32;
            var weights=mesh.boneWeights;var bind=mesh.bindposes;var bounds=mesh.bounds;var format=mesh.indexFormat;var triangles=Enumerable.Range(0,mesh.subMeshCount).Select(mesh.GetTriangles).ToArray();
            var uvs=new List<Vector4>[8];var dimensions=new int[8];
            for(int ch=0;ch<8;ch++){uvs[ch]=new List<Vector4>();mesh.GetUVs(ch,uvs[ch]);dimensions[ch]=mesh.GetVertexAttributeDimension(UnityEngine.Rendering.VertexAttribute.TexCoord0+ch);}
            // A new native allocation must accompany the updated CPU topology.
            // CopySerialized alone left an incomplete eyelid draw in the recorded probe.
            mesh.Clear(false);mesh.indexFormat=format;mesh.vertices=vertices;mesh.normals=normals;mesh.tangents=tangents;if(colors.Length>0)mesh.colors32=colors;
            for(int ch=0;ch<8;ch++)if(uvs[ch].Count>0)
            {if(dimensions[ch]==2)mesh.SetUVs(ch,uvs[ch].Select(v=>new Vector2(v.x,v.y)).ToList());else if(dimensions[ch]==3)mesh.SetUVs(ch,uvs[ch].Select(v=>new Vector3(v.x,v.y,v.z)).ToList());else mesh.SetUVs(ch,uvs[ch]);}
            mesh.bindposes=bind;mesh.boneWeights=weights;mesh.subMeshCount=triangles.Length;for(int sub=0;sub<triangles.Length;sub++)mesh.SetTriangles(triangles[sub],sub);
            mesh.ClearBlendShapes();foreach(var f in frames)mesh.AddBlendShapeFrame(f.name,f.weight,f.delta,f.normal,f.tangent);mesh.bounds=bounds;mesh.UploadMeshData(false);
        }
    }
}
