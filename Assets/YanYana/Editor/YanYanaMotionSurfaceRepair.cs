// Offline authoring only. Native skin weights and constraints require no gameplay C#.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaMotionSurfaceRepair
    {
        const string DirectoryPath=".codex_tmp/cast_motion_review_20261012/motion-repair-backup";
        [Serializable] sealed class Template {public Vector3[] positions;}
        static void Backup(string path)
        {
            string target=DirectoryPath+"/"+path;Directory.CreateDirectory(Path.GetDirectoryName(target));
            if(!File.Exists(target))File.Copy(path,target);
        }
        static Matrix4x4 Blend(BoneWeight w,Matrix4x4[] poses)
        {var m=new Matrix4x4();for(int i=0;i<16;i++)m[i]=poses[w.boneIndex0][i]*w.weight0+poses[w.boneIndex1][i]*w.weight1+poses[w.boneIndex2][i]*w.weight2+poses[w.boneIndex3][i]*w.weight3;return m;}
        static float Weight(BoneWeight w,int bone)=>(w.boneIndex0==bone?w.weight0:0)+(w.boneIndex1==bone?w.weight1:0)+(w.boneIndex2==bone?w.weight2:0)+(w.boneIndex3==bone?w.weight3:0);
        static Mesh Original(YanYanaCastAssets.Source record)=>AssetDatabase.LoadAllAssetsAtPath(record.mesh.path).OfType<Mesh>().First(m=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string guid,out long id);return id==record.mesh.id;});

        internal static int Stitch(Mesh mesh,Mesh original,SkinnedMeshRenderer skin,Transform actor)
        {
            // UV seams retain separate indices, but must share deformation. Prefer an
            // existing contact vertex so authored palm locations and curl shapes stay exact.
            var points=YanYanaEditableCharacterExport.EvaluateSurface(skin,original).Select(actor.InverseTransformPoint).ToArray();var weights=mesh.boneWeights;var raw=mesh.vertices;
            var used=new HashSet<int>(mesh.triangles.Where(i=>i<original.vertexCount));var contact=new HashSet<int>();
            string identity=YanYanaResidentWorkshop.Identity(actor.name);
            if(new[]{"Ada","Elif","Lale"}.Contains(identity))contact.UnionWith(YanYanaInteractionHands.Read("Ada").hands.SelectMany(h=>h.indices));
            if(identity=="Efe")contact.UnionWith(YanYanaInteractionHands.Read("Efe").hands.SelectMany(h=>h.indices));
            var bins=new Dictionary<Vector3Int,List<List<int>>>();var aliases=new List<List<int>>();
            foreach(int i in used)
            {
                var p=points[i];var key=new Vector3Int(Mathf.FloorToInt(p.x*10000),Mathf.FloorToInt(p.y*10000),Mathf.FloorToInt(p.z*10000));List<int> match=null;
                for(int x=-1;x<=1&&match==null;x++)for(int y=-1;y<=1&&match==null;y++)for(int z=-1;z<=1&&match==null;z++)
                    if(bins.TryGetValue(key+new Vector3Int(x,y,z),out var groups))match=groups.FirstOrDefault(g=>(points[g[0]]-p).sqrMagnitude<9e-10f);
                if(match==null){match=new List<int>();aliases.Add(match);if(!bins.TryGetValue(key,out var groups))bins[key]=groups=new List<List<int>>();groups.Add(match);}match.Add(i);
            }
            var frames=new List<(string name,float value,Vector3[] dv)>();
            for(int s=0;s<mesh.blendShapeCount;s++)for(int f=0;f<mesh.GetBlendShapeFrameCount(s);f++){var dv=new Vector3[mesh.vertexCount];mesh.GetBlendShapeFrameVertices(s,f,dv,null,null);frames.Add((mesh.GetBlendShapeName(s),mesh.GetBlendShapeFrameWeight(s,f),dv));}
            if(contact.Count>0)
            {
                var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();var originalWeights=original.boneWeights;
                foreach(var side in new[]{(HumanBodyBones.LeftHand,HumanBodyBones.LeftLowerArm),(HumanBodyBones.RightHand,HumanBodyBones.RightLowerArm)})
                {
                    var hand=animator.GetBoneTransform(side.Item1);var lower=animator.GetBoneTransform(side.Item2);int hi=Array.IndexOf(skin.bones,hand),li=Array.IndexOf(skin.bones,lower);
                    var boundary=aliases.Where(g=>g.Any(contact.Contains)&&g.Any(i=>!contact.Contains(i))).Select(g=>g.First(contact.Contains)).Where(i=>Weight(originalWeights[i],hi)>.8f).ToArray();if(boundary.Length<3)continue;
                    var wrist=boundary.Select(i=>points[i]).Aggregate(Vector3.zero,(a,b)=>a+b)/boundary.Length;var axis=actor.InverseTransformVector(hand.position-lower.position).normalized;
                    foreach(int i in used)
                    {
                        if(contact.Contains(i)||Weight(originalWeights[i],li)<.4f)continue;var d=points[i]-wrist;float along=Vector3.Dot(d,axis);if(along<-.04f||along>.02f||Vector3.ProjectOnPlane(d,axis).magnitude>.075f)continue;
                        float amount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.04f,-.003f,along));var old=Blend(weights[i],poses);var next=new BoneWeight{boneIndex0=hi,weight0=amount,boneIndex1=li,weight1=1-amount};var inverse=Blend(next,poses).inverse;
                        raw[i]=inverse.MultiplyPoint3x4(old.MultiplyPoint3x4(raw[i]));foreach(var f in frames)f.dv[i]=inverse.MultiplyVector(old.MultiplyVector(f.dv[i]));weights[i]=next;
                    }
                }
            }
            int count=0;
            foreach(var group in aliases.Where(g=>g.Count>1))
            {
                int reference=group.FirstOrDefault(contact.Contains);if(!group.Contains(reference)||!contact.Contains(reference))reference=group[0];
                if(group.All(i=>weights[i].Equals(weights[reference]))&&(!contact.Contains(reference)||group.All(i=>(raw[i]-raw[reference]).sqrMagnitude<1e-12f)))continue;
                // Coincident lips/eyelids may intentionally have different expressions.
                if(!contact.Contains(reference)&&frames.Any(f=>group.Any(i=>(f.dv[i]-f.dv[reference]).sqrMagnitude>1e-10f)))continue;
                foreach(int i in group)if(i!=reference&&!contact.Contains(i))
                {raw[i]=raw[reference];weights[i]=weights[reference];foreach(var f in frames)f.dv[i]=f.dv[reference];count++;}
            }
            mesh.vertices=raw;mesh.boneWeights=weights;mesh.ClearBlendShapes();foreach(var f in frames)mesh.AddBlendShapeFrame(f.name,f.value,f.dv,null,null);return count;
        }

        internal static int FlexibleCollars(Mesh mesh,SkinnedMeshRenderer skin,Transform actor)
        {
            int slot=Array.FindIndex(skin.sharedMaterials,m=>m&&m.name=="CleanFootwear_Upper");if(slot<0)return 0;
            var template=JsonUtility.FromJson<Template>(File.ReadAllText("ArtDirection/YanYana/Characters/SurfaceRepair/CleanSneaker.json")).positions;
            int start=mesh.vertexCount-2*template.Length;if(start<0)throw new InvalidOperationException("Unexpected shoe topology");
            var raw=mesh.vertices;var weights=mesh.boneWeights;var poses=skin.bones.Select((b,i)=>b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
            var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));
            var footBones=new[]{HumanBodyBones.LeftFoot,HumanBodyBones.RightFoot};var legBones=new[]{HumanBodyBones.LeftLowerLeg,HumanBodyBones.RightLowerLeg};int changed=0;
            for(int side=0;side<2;side++)
            {
                int foot=Array.IndexOf(skin.bones,animator.GetBoneTransform(footBones[side])),leg=Array.IndexOf(skin.bones,animator.GetBoneTransform(legBones[side]));
                for(int j=0;j<template.Length;j++)
                {
                    float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.10f,.15f,template[j].y));if(blend<=0)continue;
                    int i=start+side*template.Length+j;var p=Blend(weights[i],poses).MultiplyPoint3x4(raw[i]);
                    var next=new BoneWeight{boneIndex0=foot,weight0=1-blend,boneIndex1=leg,weight1=blend};
                    raw[i]=Blend(next,poses).inverse.MultiplyPoint3x4(p);weights[i]=next;changed++;
                }
            }
            mesh.vertices=raw;mesh.boneWeights=weights;return changed;
        }

        static void FitBackpack(Transform actor,Animator animator,List<string> report)
        {
            var bag=actor.Find("BackpackClosed");if(!bag)return;
            // Imported bag pivot is at its bottom. Fit the render bounds to the torso,
            // then bind to Chest so breathing and walking carry it with the body.
            var renderers=bag.GetComponentsInChildren<Renderer>();if(renderers.Length==0)return;
            var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);
            var chest=animator.GetBoneTransform(HumanBodyBones.Chest);if(!chest)chest=animator.GetBoneTransform(HumanBodyBones.Spine);var hips=animator.GetBoneTransform(HumanBodyBones.Hips);
            var target=Vector3.Lerp(chest.position,hips.position,.22f)-actor.forward*(bounds.size.z*.38f+.12f*actor.lossyScale.y);
            Undo.RecordObject(bag,"Fit carried backpack to torso");bag.position+=target-bounds.center;bag.SetParent(chest,true);PrefabUtility.RecordPrefabInstancePropertyModifications(bag);report.Add(actor.name+": fitted backpack to chest");
        }
        static void SleeveConstraints(Transform actor,Animator animator,List<string> report)
        {
            foreach(bool right in new[]{false,true})
            {
                string side=right?"Sağ":"Sol";var elbow=animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm).Find(side+" kumaş dirseği");var cuff=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand).Find(side+" kumaş bileği");if(!elbow||!cuff)continue;
                Transform Target(Transform joint)
                {var target=new GameObject(joint.name+" yön hedefi").transform;target.SetParent(joint.parent,false);target.localPosition=joint.localPosition;return target;}
                var elbowTarget=Target(elbow);var cuffTarget=Target(cuff);
                foreach(var spec in new[]{(elbow,cuffTarget,Vector3.forward),(cuff,elbowTarget,Vector3.back)})
                {
                    var constraint=spec.Item1.GetComponent<AimConstraint>();if(!constraint)constraint=Undo.AddComponent<AimConstraint>(spec.Item1.gameObject);constraint.constraintActive=false;constraint.locked=false;
                    constraint.SetSources(new List<ConstraintSource>{new ConstraintSource{sourceTransform=spec.Item2,weight=1}});constraint.aimVector=spec.Item3;constraint.upVector=Vector3.up;
                    constraint.worldUpType=AimConstraint.WorldUpType.ObjectRotationUp;constraint.worldUpObject=actor;constraint.worldUpVector=Vector3.up;constraint.rotationOffset=Vector3.zero;constraint.weight=1;constraint.locked=true;constraint.constraintActive=true;EditorUtility.SetDirty(constraint);PrefabUtility.RecordPrefabInstancePropertyModifications(constraint);
                }
                report.Add("Idil: native "+side+" sleeve aim constraints, original cuff offset retained");
            }
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Repair Motion Seams")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();if(EditorApplication.isPlaying||scene.path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Open the saved Adventure in Edit Mode");
            if(File.Exists(DirectoryPath+"/applied.txt"))throw new InvalidOperationException("Repair already applied; review the receipt before reauthoring.");
            Backup(scene.path);var sources=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));var rows=new List<string>();
            var root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;
            foreach(Transform actor in root)
            {
                string name=YanYanaResidentWorkshop.Identity(actor.name);var animator=actor.GetComponentsInChildren<Animator>(true).FirstOrDefault(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));if(!animator)continue;
                foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor)))
                {
                    string path=AssetDatabase.GetAssetPath(skin.sharedMesh);if(!path.StartsWith(YanYanaCastAssets.Root))continue;Backup(path);var mesh=skin.sharedMesh;
                    var record=sources.sources.First(s=>s.actor==actor.name&&s.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));
                    if(name=="Ada")YanYanaSurfaceRepair.RelaxClothing(mesh,skin,actor);
                    int seams=Stitch(mesh,Original(record),skin,actor),collars=FlexibleCollars(mesh,skin,actor);
                    YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);skin.sharedMesh=null;skin.sharedMesh=mesh;EditorUtility.SetDirty(skin);
                    rows.Add(actor.name+" / "+skin.name+": seam vertices="+seams+", flexible collar vertices="+collars);
                }
                FitBackpack(actor,animator,rows);if(name=="Idil")SleeveConstraints(actor,animator,rows);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);File.WriteAllLines(DirectoryPath+"/applied.txt",rows);
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Restore Incomplete Motion Repair")]
        public static void RestoreIncomplete()
        {
            if(EditorApplication.isPlaying||File.Exists(DirectoryPath+"/applied.txt"))throw new InvalidOperationException("Only an incomplete Edit Mode repair can be restored.");
            foreach(string backup in Directory.GetFiles(DirectoryPath+"/Assets","*",SearchOption.AllDirectories))
            {
                string path=backup.Substring(DirectoryPath.Length+1).Replace('\\','/');if(path.EndsWith(".unity"))continue;File.Copy(backup,path,true);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            }
            EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath,OpenSceneMode.Single);
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Preserve Authored Contacts")]
        public static void PreserveContacts()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");
            var scene=SceneManager.GetActiveScene();var root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;
            var sources=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));
            foreach(string name in new[]{"Ada","Efe","Elif","Lale"})
            {
                var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();var mesh=skin.sharedMesh;
                var original=Original(sources.sources.First(s=>s.actor==actor.name&&s.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor)));
                var indices=YanYanaInteractionHands.Read(name=="Efe"?"Efe":"Ada").hands.SelectMany(h=>h.indices).Distinct();var raw=mesh.vertices;var before=original.vertices;
                if(name=="Ada"||name=="Efe")foreach(int i in indices)raw[i]=before[i];mesh.vertices=raw;
                int stitched=Stitch(mesh,original,skin,actor);YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);
                File.AppendAllText(DirectoryPath+"/contact-fix.txt",name+": preserved original grip vertices; attached seam copies="+stitched+"\n");
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Close Child Neck Surfaces")]
        public static void CloseNecks()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");var scene=SceneManager.GetActiveScene();var root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;
            string records="ArtDirection/YanYana/Characters/CastRefreshSources.json";Backup(records);var manifest=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText(records));
            foreach(string name in new[]{"Ece","Mina"})
            {
                var actor=root.Cast<Transform>().First(t=>YanYanaResidentWorkshop.Identity(t.name)==name);var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));
                var source=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s=>s.enabled&&s.name=="Ece_Wardrobe"&&YanYanaCastAssets.VisibleBranch(s.transform,actor));var mesh=source.sharedMesh;
                var neck=animator.GetBoneTransform(HumanBodyBones.Neck);var head=animator.GetBoneTransform(HumanBodyBones.Head);int ni=Array.IndexOf(source.bones,neck),hi=Array.IndexOf(source.bones,head);
                var np=actor.InverseTransformPoint(neck.position);var hp=actor.InverseTransformPoint(head.position);float scale=Vector3.Distance(np,hp)/.0623f;
                var poses=source.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
                var points=YanYanaEditableCharacterExport.EvaluateSurface(source).Select(actor.InverseTransformPoint).ToArray();var originalRaw=mesh.vertices;var originalWeights=mesh.boneWeights;
                var aliases=new Dictionary<Vector3Int,int>();var map=new int[points.Length];var representative=new List<int>();
                for(int i=0;i<points.Length;i++){var p=points[i];var key=new Vector3Int(Mathf.RoundToInt(p.x*10000),Mathf.RoundToInt(p.y*10000),Mathf.RoundToInt(p.z*10000));if(!aliases.TryGetValue(key,out int id)){id=representative.Count;aliases[key]=id;representative.Add(i);}map[i]=id;}
                var edges=new Dictionary<(int,int),int>();var triangles=mesh.GetTriangles(0);
                for(int i=0;i<triangles.Length;i+=3)for(int j=0;j<3;j++){int a=map[triangles[i+j]],b=map[triangles[i+(j+1)%3]];var edge=(Mathf.Min(a,b),Mathf.Max(a,b));edges[edge]=edges.TryGetValue(edge,out int count)?count+1:1;}
                var adjacent=new Dictionary<int,List<int>>();foreach(var edge in edges.Where(e=>e.Value==1).Select(e=>e.Key)){if(!adjacent.ContainsKey(edge.Item1))adjacent[edge.Item1]=new List<int>();if(!adjacent.ContainsKey(edge.Item2))adjacent[edge.Item2]=new List<int>();adjacent[edge.Item1].Add(edge.Item2);adjacent[edge.Item2].Add(edge.Item1);}
                var remaining=new HashSet<int>(adjacent.Keys);var loops=new List<List<int>>();
                while(remaining.Count>0){var group=new List<int>();var pending=new Stack<int>();pending.Push(remaining.First());while(pending.Count>0){int id=pending.Pop();if(!remaining.Remove(id))continue;group.Add(id);foreach(int next in adjacent[id])pending.Push(next);}if(group.All(i=>adjacent[i].Count==2))loops.Add(group);}
                var opening=loops.Where(g=>g.Count>50&&g.Average(i=>points[representative[i]].y)>np.y&&g.Max(i=>points[representative[i]].x)-g.Min(i=>points[representative[i]].x)>.15f*scale).OrderByDescending(g=>g.Count).First();
                var ordered=new List<int>();int previous=-1,current=opening[0];do{ordered.Add(representative[current]);int next=adjacent[current].First(n=>n!=previous);previous=current;current=next;}while(current!=opening[0]&&ordered.Count<opening.Count+1);
                if(ordered.Count!=opening.Count)throw new InvalidOperationException(name+": hood rim is not a closed loop");
                var raw=new List<Vector3>();var weights=new List<BoneWeight>();var skinTriangles=new List<int>();var clothTriangles=new List<int>();
                int Add(Vector3 p,BoneWeight w){int id=raw.Count;raw.Add(Blend(w,poses).inverse.MultiplyPoint3x4(p));weights.Add(w);return id;}
                BoneWeight SkinWeight(float t)=>new BoneWeight{boneIndex0=ni,weight0=1-t,boneIndex1=hi,weight1=t};
                const int sides=40,rings=8;
                for(int r=0;r<rings;r++)for(int j=0;j<sides;j++)
                {float t=r/(float)(rings-1),angle=j*Mathf.PI*2/sides;var center=Vector3.Lerp(np-Vector3.up*.012f*scale,hp+Vector3.up*.04f*scale,t);var p=center+new Vector3(Mathf.Cos(angle)*Mathf.Lerp(.047f,.056f,t)*scale,0,Mathf.Sin(angle)*Mathf.Lerp(.037f,.041f,t)*scale);Add(p,SkinWeight(Mathf.SmoothStep(0,1,t)));}
                for(int r=0;r<rings-1;r++)for(int j=0;j<sides;j++){int a=r*sides+j,b=r*sides+(j+1)%sides,c=a+sides,d=b+sides;skinTriangles.AddRange(new[]{a,c,b,b,c,d});}
                for(int end=0;end<2;end++){int row=end*(rings-1),center=Add(end==0?np-Vector3.up*.012f*scale:hp+Vector3.up*.04f*scale,SkinWeight(end));for(int j=0;j<sides;j++){int a=row*sides+j,b=row*sides+(j+1)%sides;skinTriangles.AddRange(end==0?new[]{center,a,b}:new[]{center,b,a});}}
                int outer=raw.Count;foreach(int i in ordered){raw.Add(originalRaw[i]);weights.Add(originalWeights[i]);}
                int inner=raw.Count;foreach(int i in ordered){var direction=Vector3.ProjectOnPlane(points[i]-hp,Vector3.up).normalized;Add(hp-Vector3.up*.012f*scale+new Vector3(direction.x*.043f*scale,0,direction.z*.033f*scale),SkinWeight(.5f));}
                for(int i=0;i<ordered.Count;i++){int j=(i+1)%ordered.Count;clothTriangles.AddRange(new[]{outer+i,outer+j,inner+i,outer+j,inner+j,inner+i});}
                string folder=YanYanaCastAssets.Root+"/"+name,path=folder+"/NeckLining.asset";var lining=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(!lining){lining=new Mesh{name="Neck and hood inner lining"};AssetDatabase.CreateAsset(lining,path);}lining.Clear();lining.SetVertices(raw);lining.SetUVs(0,Enumerable.Repeat(Vector2.zero,raw.Count).ToList());lining.bindposes=mesh.bindposes;lining.boneWeights=weights.ToArray();lining.subMeshCount=2;lining.SetTriangles(skinTriangles,0);lining.SetTriangles(clothTriangles,1);
                var child=source.transform.parent.Find("Closed neck and hood lining");if(!child){child=new GameObject("Closed neck and hood lining").transform;child.SetParent(source.transform.parent,false);}var renderer=child.GetComponent<SkinnedMeshRenderer>();if(!renderer)renderer=child.gameObject.AddComponent<SkinnedMeshRenderer>();renderer.bones=source.bones;renderer.rootBone=source.rootBone;renderer.sharedMesh=lining;renderer.updateWhenOffscreen=true;
                Material Material(string label,Color color,int cull){string p=folder+"/"+label+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(p);if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,p);}material.name=label;material.SetColor("_BaseColor",color);material.SetFloat("_Smoothness",.1f);material.SetFloat("_Cull",cull);EditorUtility.SetDirty(material);return material;}
                renderer.sharedMaterials=new[]{Material("NeckSkin",name=="Mina"?new Color(.63f,.46f,.33f):new Color(.76f,.61f,.47f),2),Material("HoodLining",name=="Mina"?new Color(.15f,.32f,.40f):new Color(.43f,.23f,.61f),0)};
                YanYanaCastAssets.RecalculatePosedNormals(lining,renderer,actor);EditorUtility.SetDirty(lining);EditorUtility.SetDirty(renderer);
                string relative=AnimationUtility.CalculateTransformPath(child,actor);var record=manifest.sources.FirstOrDefault(s=>s.actor==actor.name&&s.renderer==relative);if(record==null){record=new YanYanaCastAssets.Source{actor=actor.name,renderer=relative,enabled=true};manifest.sources.Add(record);}
                YanYanaCastAssets.AssetRef Ref(UnityEngine.Object o){AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string guid,out long id);return new YanYanaCastAssets.AssetRef{path=AssetDatabase.GetAssetPath(o),id=id};}
                record.mesh=Ref(lining);record.materials=renderer.sharedMaterials.Select(Ref).ToArray();
            }
            File.WriteAllText(records,JsonUtility.ToJson(manifest,true));AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Finish Child Fittings")]
        public static void FinishChildFittings()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");var scene=SceneManager.GetActiveScene();var root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;
            var manifest=JsonUtility.FromJson<YanYanaCastAssets.Manifest>(File.ReadAllText("ArtDirection/YanYana/Characters/CastRefreshSources.json"));
            foreach(Transform actor in root)
            {
                string name=YanYanaResidentWorkshop.Identity(actor.name);var animator=actor.GetComponentsInChildren<Animator>(true).FirstOrDefault(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));if(!animator)continue;
                var bag=actor.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="BackpackClosed"&&YanYanaCastAssets.VisibleBranch(t,actor));
                if(bag)
                {
                    var renderers=bag.GetComponentsInChildren<Renderer>();Bounds Bounds(){var b=renderers[0].bounds;foreach(var r in renderers.Skip(1))b.Encapsulate(r.bounds);return b;}
                    var hips=animator.GetBoneTransform(HumanBodyBones.Hips);var neck=animator.GetBoneTransform(HumanBodyBones.Neck);float torso=Vector3.Distance(hips.position,neck.position);
                    bag.rotation=actor.rotation*Quaternion.Euler(0,180,0);bag.localScale*=torso*.95f/Bounds().size.y;
                    bag.position+=Vector3.Lerp(hips.position,neck.position,.6f)-actor.forward*torso*.40f-Bounds().center;EditorUtility.SetDirty(bag);PrefabUtility.RecordPrefabInstancePropertyModifications(bag);
                }
                if(name!="Can")continue;var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();var mesh=skin.sharedMesh;
                var record=manifest.sources.First(s=>s.actor==actor.name&&s.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));var original=Original(record);int count=original.vertexCount;
                var raw=mesh.vertices.Take(count).ToArray();var uv=mesh.uv.Take(count).ToArray();var weights=mesh.boneWeights.Take(count).ToArray();var binds=mesh.bindposes;var shapes=new List<(string name,float weight,Vector3[] dv)>();
                for(int s=0;s<mesh.blendShapeCount;s++)for(int f=0;f<mesh.GetBlendShapeFrameCount(s);f++){var dv=new Vector3[mesh.vertexCount];mesh.GetBlendShapeFrameVertices(s,f,dv,null,null);shapes.Add((mesh.GetBlendShapeName(s),mesh.GetBlendShapeFrameWeight(s,f),dv.Take(count).ToArray()));}
                // This child's original sneakers are intact; retain that complete connected
                // footwear instead of combining two different shoe surfaces above the ankle.
                mesh.Clear(false);mesh.ClearBlendShapes();mesh.vertices=raw;mesh.uv=uv;mesh.boneWeights=weights;mesh.bindposes=binds;mesh.subMeshCount=original.subMeshCount;for(int s=0;s<original.subMeshCount;s++)mesh.SetTriangles(original.GetTriangles(s),s);
                foreach(var f in shapes)mesh.AddBlendShapeFrame(f.name,f.weight,f.dv,null,null);skin.sharedMaterials=skin.sharedMaterials.Take(record.materials.Length).ToArray();YanYanaCastAssets.RecalculatePosedNormals(mesh,skin,actor);EditorUtility.SetDirty(mesh);EditorUtility.SetDirty(skin);PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
            }
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
    }
}
