// Editor-only sleeve skinning evaluation; candidates are rendered before promotion.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaIntroSleeveProbe
    {
        const string Candidate="Assets/YanYana/Editor/IntroSleeveCandidate.asset";
        const string NormalCandidate="Assets/YanYana/Editor/IntroNormalCandidate.asset";
        const string Evidence="ClientExports/YanYana/IntroHandsReview/sleeves";
        static readonly HumanBodyBones[] Bones={HumanBodyBones.LeftUpperArm,HumanBodyBones.LeftLowerArm,HumanBodyBones.LeftHand,HumanBodyBones.RightUpperArm,HumanBodyBones.RightLowerArm,HumanBodyBones.RightHand};
        static Matrix4x4 Weighted(Matrix4x4[] matrices,BoneWeight w)
        {var m=Matrix4x4.zero;for(int j=0;j<16;j++)m[j]=matrices[w.boneIndex0][j]*w.weight0+matrices[w.boneIndex1][j]*w.weight1+matrices[w.boneIndex2][j]*w.weight2+matrices[w.boneIndex3][j]*w.weight3;return m;}
        static float Smooth(float low,float high,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(low,high,value));
        [Serializable]class FaceRegion{public int[] faces;}
        [Serializable]class VertexRegion{public int[] indices;}
        static BoneWeight WithoutLegs(BoneWeight weight,int hips)
        {
            if(weight.boneIndex0>=13)weight.boneIndex0=hips;if(weight.boneIndex1>=13)weight.boneIndex1=hips;if(weight.boneIndex2>=13)weight.boneIndex2=hips;if(weight.boneIndex3>=13)weight.boneIndex3=hips;
            return BlendWeight(weight,weight,0);
        }
        static BoneWeight BlendWeight(BoneWeight a,BoneWeight b,float amount)
        {
            var totals=new Dictionary<int,float>();void Add(int i,float x){if(!totals.ContainsKey(i))totals[i]=0;totals[i]+=x;}void One(BoneWeight w,float x){Add(w.boneIndex0,w.weight0*x);Add(w.boneIndex1,w.weight1*x);Add(w.boneIndex2,w.weight2*x);Add(w.boneIndex3,w.weight3*x);}One(a,1-amount);One(b,amount);var items=totals.Where(p=>p.Value>0).OrderByDescending(p=>p.Value).Take(4).ToArray();var ids=new int[4];var values=new float[4];float total=items.Sum(p=>p.Value);for(int i=0;i<items.Length;i++){ids[i]=items[i].Key;values[i]=items[i].Value/total;}return new BoneWeight{boneIndex0=ids[0],weight0=values[0],boneIndex1=ids[1],weight1=values[1],boneIndex2=ids[2],weight2=values[2],boneIndex3=ids[3],weight3=values[3]};
        }
        static Mesh StableTorso(SkinnedMeshRenderer skin,Animator animator,Vector3[] reference)
        {
            var source=skin.sharedMesh;var mesh=UnityEngine.Object.Instantiate(source);var v=source.vertices;var n=source.normals;var t=source.tangents;var weights=source.boneWeights;var matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*source.bindposes[i]).ToArray();var points=YanYanaEditableCharacterExport.EvaluateSurface(skin);var raw=AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaCharacterStyle.Root+"/Ada_Surface.asset").vertices;var selected=new HashSet<int>(YanYanaInteractionHands.Read("Ada").hands.SelectMany(h=>h.indices));var removed=new HashSet<int>(JsonUtility.FromJson<FaceRegion>(File.ReadAllText("ArtDirection/YanYana/Characters/Interaction/Ada_IntroSleeveFaces.json")).faces);var triangles=source.triangles;var sleeveVertices=new HashSet<int>(triangles.Where((id,i)=>removed.Contains(i/3)));var arms=new HashSet<int>(skin.bones.Select((b,i)=>(b,i)).Where(p=>p.b.name.Contains("Arm")||p.b.name.Contains("Shoulder")||p.b.name.Contains("Hand")).Select(p=>p.i));int spine=Array.IndexOf(skin.bones,animator.GetBoneTransform(HumanBodyBones.Spine));
            var hem=new HashSet<int>(JsonUtility.FromJson<VertexRegion>(File.ReadAllText("ArtDirection/YanYana/Characters/Interaction/Ada_CoatHemVertices.json")).indices);int hips=Array.IndexOf(skin.bones,animator.GetBoneTransform(HumanBodyBones.Hips));
            foreach(var group in Enumerable.Range(0,raw.Length).GroupBy(i=>raw[i]))
            {
                if(group.Any(selected.Contains))continue;int seed=group.First();var point=points[seed];float Segment(Vector3 a,Vector3 b){var d=b-a;return Vector3.Distance(point,a+d*Mathf.Clamp01(Vector3.Dot(point-a,d)/d.sqrMagnitude));}float near=float.PositiveInfinity;foreach(bool right in new[]{false,true}){var a=animator.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var b=animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var c=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);near=Mathf.Min(near,Mathf.Min(Segment(a.position,b.position),Segment(b.position,c.position)));}float body=Segment(new Vector3(.005f,.49f,.04f),new Vector3(.005f,.92f,.04f)),factor=Smooth(0,.11f,body-near);
                var old=weights[seed];bool isHem=group.Any(hem.Contains);var next=isHem?WithoutLegs(old,hips):old;bool garmentBody=(isHem||!group.Any(sleeveVertices.Contains))&&point.y>.43f&&point.y<.91f;if(garmentBody)next=BlendWeight(new BoneWeight{boneIndex0=hips,weight0=1},new BoneWeight{boneIndex0=spine,weight0=1},Smooth(.50f,.85f,point.y));if(arms.Contains(next.boneIndex0))next.weight0*=factor;if(arms.Contains(next.boneIndex1))next.weight1*=factor;if(arms.Contains(next.boneIndex2))next.weight2*=factor;if(arms.Contains(next.boneIndex3))next.weight3*=factor;float total=next.weight0+next.weight1+next.weight2+next.weight3;bool restoreBody=!group.Any(sleeveVertices.Contains)&&point.y>.43f&&point.y<.94f;float restore=restoreBody?Smooth(.43f,.47f,point.y)*(1-Smooth(.89f,.94f,point.y)):0;if(total>.99999f&&!isHem&&restore==0)continue;if(total<.00001f)next=new BoneWeight{boneIndex0=spine,weight0=1};else{next.weight0/=total;next.weight1/=total;next.weight2/=total;next.weight3/=total;next=BlendWeight(next,new BoneWeight{boneIndex0=spine,weight0=1},1-total);}var inverse=Weighted(matrices,next).inverse;
                foreach(int i in group){var c=inverse*Weighted(matrices,weights[i]);v[i]=inverse.MultiplyPoint3x4(Vector3.Lerp(points[i],reference[i],restore));n[i]=c.MultiplyVector(n[i]).normalized;var tangent=c.MultiplyVector(t[i]);t[i]=new Vector4(tangent.x,tangent.y,tangent.z,t[i].w);weights[i]=next;}
            }
            mesh.vertices=v;mesh.normals=n;mesh.tangents=t;mesh.boneWeights=weights;mesh.RecalculateBounds();return mesh;
        }
        static Mesh LoftCuffs(SkinnedMeshRenderer skin,Animator animator)
        {
            var source=skin.sharedMesh;var points=YanYanaEditableCharacterExport.EvaluateSurface(skin);var rawMesh=AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaCharacterStyle.Root+"/Ada_Surface.asset");var raw=rawMesh.vertices;var aliases=Enumerable.Range(0,raw.Length).GroupBy(i=>raw[i]).ToArray();var data=YanYanaInteractionHands.Read("Ada");var hands=new HashSet<int>(data.hands.SelectMany(h=>h.indices));
            var exported=JsonUtility.FromJson<YanYanaEditableCharacterExport.Character>(File.ReadAllText("ArtDirection/YanYana/Characters/ApprovedStyle/Ada.mesh.json")).surfaces[0].vertices;
            var parent=Enumerable.Range(0,raw.Length).ToArray();int Root(int i){while(parent[i]!=i){parent[i]=parent[parent[i]];i=parent[i];}return i;}
            var triangles=source.triangles;for(int i=0;i<triangles.Length;i+=3){int a=Root(triangles[i]);parent[Root(triangles[i+1])]=a;parent[Root(triangles[i+2])]=a;}
            var removed=new HashSet<int>(JsonUtility.FromJson<FaceRegion>(File.ReadAllText("ArtDirection/YanYana/Characters/Interaction/Ada_IntroCuffFaces.json")).faces);var kept=new HashSet<int>(triangles.Where((id,i)=>!removed.Contains(i/3)));
            var canonical=new int[raw.Length];var groups=new Dictionary<int,int[]>();foreach(var g in aliases){int key=g.First();groups[key]=g.ToArray();foreach(int i in g)canonical[i]=key;}var edges=new Dictionary<(int,int),int>();
            void Edge(int x,int y){x=canonical[x];y=canonical[y];if(x==y)return;var key=x<y?(x,y):(y,x);edges.TryGetValue(key,out int count);edges[key]=count+1;}
            for(int i=0;i<triangles.Length;i+=3)if(removed.Contains(i/3)){Edge(triangles[i],triangles[i+1]);Edge(triangles[i+1],triangles[i+2]);Edge(triangles[i+2],triangles[i]);}
            var neighbors=new Dictionary<int,List<int>>();foreach(var edge in edges.Where(e=>e.Value==1)){foreach(var pair in new[]{(edge.Key.Item1,edge.Key.Item2),(edge.Key.Item2,edge.Key.Item1)}){if(!neighbors.ContainsKey(pair.Item1))neighbors[pair.Item1]=new List<int>();neighbors[pair.Item1].Add(pair.Item2);}}
            var pending=new HashSet<int>(neighbors.Keys);var loops=new List<int[]>();while(pending.Count>0){int startId=pending.First(),previous=-1,current=startId;var loop=new List<int>();do{if(neighbors[current].Count!=2)throw new InvalidOperationException("Non-manifold cuff boundary");pending.Remove(current);loop.Add(groups[current].First(kept.Contains));int next=neighbors[current].First(i=>i!=previous);previous=current;current=next;}while(current!=startId);loops.Add(loop.ToArray());}
            var result=triangles.Where((id,index)=>!removed.Contains(index/3)).ToList();
            var v=source.vertices.ToList();var n=source.normals.ToList();var t=source.tangents.ToList();var uv=source.uv.ToList();var w=source.boneWeights.ToList();var matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*source.bindposes[i]).ToArray();var shapeAliases=new Dictionary<int,int>();
            foreach(var definition in data.hands)
            {
                bool right=definition.right;var selected=new HashSet<int>(definition.indices);var wrist=loops.Single(loop=>loop.Any(i=>groups[canonical[i]].Any(selected.Contains))).Select(i=>groups[canonical[i]].First(selected.Contains)).ToArray();var elbow=loops.Single(loop=>!loop.Any(i=>groups[canonical[i]].Any(hands.Contains))&&(right?exported[loop[0]].x>0:exported[loop[0]].x<0));
                if(wrist.Length<12||elbow.Length<12)throw new InvalidOperationException("Cuff borders: "+right+" wrist="+wrist.Length+" elbow="+elbow.Length);
                var upper=animator.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);int ui=Array.IndexOf(skin.bones,upper),li=Array.IndexOf(skin.bones,lower),hi=Array.IndexOf(skin.bones,hand);
                var start=elbow.Aggregate(Vector3.zero,(sum,i)=>sum+points[i])/elbow.Length;var end=wrist.Aggregate(Vector3.zero,(sum,i)=>sum+points[i])/wrist.Length;var d0=(end-start).normalized;var d1=d0;
                int[] Ordered(int[] loop,Vector3 center,Vector3 axis){var side=Vector3.ProjectOnPlane(Vector3.right,axis).normalized;var up=Vector3.Cross(axis,side);float area=0;for(int i=0;i<loop.Length;i++)area+=Vector3.Dot(Vector3.Cross(points[loop[i]]-center,points[loop[(i+1)%loop.Length]]-center),axis);if(area<0)Array.Reverse(loop);int first=Enumerable.Range(0,loop.Length).OrderBy(i=>Mathf.Atan2(Vector3.Dot(points[loop[i]]-center,up),Vector3.Dot(points[loop[i]]-center,side))).First();return Enumerable.Range(0,loop.Length).Select(i=>loop[(i+first)%loop.Length]).ToArray();}elbow=Ordered(elbow,start,d0);wrist=Ordered(wrist,end,d1);
                float[] Parameters(int[] loop){var values=new float[loop.Length+1];for(int i=0;i<loop.Length;i++)values[i+1]=values[i]+Vector3.Distance(points[loop[i]],points[loop[(i+1)%loop.Length]]);for(int i=1;i<values.Length;i++)values[i]/=values[values.Length-1];return values;}
                var elbowQ=Parameters(elbow);var wristQ=Parameters(wrist);
                (int a,float t) Locate(float[] q,float f){int a=0;while(a+1<q.Length-1&&q[a+1]<f)a++;return(a,Mathf.InverseLerp(q[a],q[a+1],f));}
                var fabric=uv[removed.SelectMany(f=>new[]{triangles[f*3],triangles[f*3+1],triangles[f*3+2]}).Where(i=>right?exported[i].x>0:exported[i].x<0).OrderBy(i=>Mathf.Abs(exported[i].y-.61f)).First()];var rings=new List<(int index,float angle)>[9];
                for(int ring=0;ring<9;ring++)
                {
                    rings[ring]=new List<(int,float)>();float f=ring/8f;int count=ring==0?elbow.Length:ring==8?wrist.Length:64;var direction=Vector3.Slerp(d0,d1,Smooth(.40f,.76f,f));var side=Vector3.ProjectOnPlane(Vector3.right,direction).normalized;var up=Vector3.Cross(direction,side).normalized;var center=Vector3.Lerp(start,end,f);
                    for(int j=0;j<count;j++)
                    {
                        int original=ring==0?elbow[j]:ring==8?wrist[j]:-1;float angle=-Mathf.PI+j*2*Mathf.PI/count;int index=v.Count;
                        if(original>=0){v.Add(source.vertices[original]);n.Add(source.normals[original]);t.Add(source.tangents[original]);w.Add(source.boneWeights[original]);uv.Add(fabric);shapeAliases[index]=original;}
                        else
                        {
                            var radial=side*Mathf.Cos(angle)+up*Mathf.Sin(angle);float radius=Mathf.Lerp(.050f,.036f,f);var point=center+radial*radius;Vector3 Contour(int[] loop,float[] q,Vector3 origin){var sample=Locate(q,j/(float)count);return Vector3.Lerp(points[loop[sample.a]],points[loop[(sample.a+1)%loop.Length]],sample.t)-origin;}if(f<.4f)point=Vector3.Lerp(center+Contour(elbow,elbowQ,start),point,Smooth(0,.4f,f));if(f>.65f)point=Vector3.Lerp(point,center+Contour(wrist,wristQ,end),Smooth(.65f,1,f));float e=1f,h=Smooth(.65f,1,f);var weight=new BoneWeight{boneIndex0=ui,weight0=(1-e)*(1-h),boneIndex1=li,weight1=e*(1-h),boneIndex2=hi,weight2=h};if(f<.4f){var q=Locate(elbowQ,j/(float)count);weight=BlendWeight(BlendWeight(source.boneWeights[elbow[q.a]],source.boneWeights[elbow[(q.a+1)%elbow.Length]],q.t),weight,Smooth(0,.4f,f));}var inverse=Weighted(matrices,weight).inverse;v.Add(inverse.MultiplyPoint3x4(point));n.Add(inverse.MultiplyVector(radial).normalized);var tangent=inverse.MultiplyVector(side).normalized;t.Add(new Vector4(tangent.x,tangent.y,tangent.z,1));w.Add(weight);uv.Add(fabric);
                        }
                        rings[ring].Add((index,ring==0?elbowQ[j]:ring==8?wristQ[j]:j/(float)count));
                    }
                }
                for(int ring=0;ring<8;ring++)
                {
                    var a=rings[ring];var b=rings[ring+1];int ai=0,bi=0;
                    void Face(int x,int y,int z){result.AddRange(new[]{x,y,z});}
                    while(ai<a.Count||bi<b.Count){float an=ai+1>=a.Count?a[0].angle+1:a[ai+1].angle,bn=bi+1>=b.Count?b[0].angle+1:b[bi+1].angle;if(ai<a.Count&&(bi==b.Count||an<bn)){Face(a[ai%a.Count].index,a[(ai+1)%a.Count].index,b[bi%b.Count].index);ai++;}else{Face(a[ai%a.Count].index,b[(bi+1)%b.Count].index,b[bi%b.Count].index);bi++;}}
                }
            }
            var positions=v.Select((point,i)=>Weighted(matrices,w[i]).MultiplyPoint3x4(point)).ToArray();var accum=new Vector3[v.Count];for(int i=0;i<result.Count;i+=3){int a=result[i],b=result[i+1],c=result[i+2];var normal=Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]);accum[a]+=normal;accum[b]+=normal;accum[c]+=normal;}var border=new HashSet<int>(loops.SelectMany(loop=>loop).SelectMany(i=>groups[canonical[i]]));foreach(var group in Enumerable.Range(0,v.Count).GroupBy(i=>v[i])){var normal=group.Aggregate(Vector3.zero,(sum,i)=>sum+accum[i]).normalized;foreach(int i in group)if(i>=source.vertexCount||border.Contains(i))n[i]=Weighted(matrices,w[i]).inverse.MultiplyVector(normal).normalized;}
            var mesh=new Mesh{indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};mesh.vertices=v.ToArray();mesh.normals=n.ToArray();mesh.tangents=t.ToArray();mesh.uv=uv.ToArray();mesh.boneWeights=w.ToArray();mesh.bindposes=source.bindposes;mesh.SetTriangles(result,0);
            for(int s=0;s<source.blendShapeCount;s++)for(int f=0;f<source.GetBlendShapeFrameCount(s);f++){var dv=new Vector3[v.Count];var dn=new Vector3[v.Count];var dt=new Vector3[v.Count];var bv=new Vector3[source.vertexCount];var bn=new Vector3[source.vertexCount];var bt=new Vector3[source.vertexCount];source.GetBlendShapeFrameVertices(s,f,bv,bn,bt);Array.Copy(bv,dv,bv.Length);Array.Copy(bn,dn,bn.Length);Array.Copy(bt,dt,bt.Length);foreach(var pair in shapeAliases){dv[pair.Key]=bv[pair.Value];dn[pair.Key]=bn[pair.Value];dt[pair.Key]=bt[pair.Value];}mesh.AddBlendShapeFrame(source.GetBlendShapeName(s),source.GetBlendShapeFrameWeight(s,f),dv,dn,dt);}mesh.RecalculateBounds();return mesh;
        }
        static void Solve(Transform upper,Transform lower,Transform hand,Vector3 goal,Vector3 hint)
        {
            float a=Vector3.Distance(upper.position,lower.position),b=Vector3.Distance(lower.position,hand.position);var direction=(goal-upper.position).normalized;float distance=Mathf.Clamp(Vector3.Distance(goal,upper.position),Mathf.Abs(a-b)+.001f,a+b-.001f);var bend=Vector3.ProjectOnPlane(hint,direction).normalized;float along=(a*a-b*b+distance*distance)/(2*distance);var elbow=upper.position+direction*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));upper.rotation=Quaternion.FromToRotation(lower.position-upper.position,elbow-upper.position)*upper.rotation;lower.rotation=Quaternion.FromToRotation(hand.position-lower.position,goal-lower.position)*lower.rotation;
        }
        static void Roll(Transform bone,Transform child,Vector3 guide,Vector3 direction)
        {var axis=child.position-bone.position;float angle=Vector3.SignedAngle(Vector3.ProjectOnPlane(bone.TransformDirection(guide),axis),Vector3.ProjectOnPlane(direction,axis),axis);bone.rotation=Quaternion.AngleAxis(angle,axis)*bone.rotation;}
        static void Pose(Animator animator,SkinnedMeshRenderer skin,YanYanaIntroArmPoseAuthoring.Settings settings,float height,bool guide)
        {
            foreach(bool right in new[]{false,true})
            {
                int o=right?3:0;var upper=animator.GetBoneTransform(Bones[o]);var lower=animator.GetBoneTransform(Bones[o+1]);var hand=animator.GetBoneTransform(Bones[o+2]);var def=settings.hands.hands.Single(h=>h.right==right);var grip=def.poses.Single(p=>p.name.EndsWith("_Loop"));skin.SetBlendShapeWeight(skin.sharedMesh.GetBlendShapeIndex(grip.name),100);
                Quaternion Rotation()=>Quaternion.LookRotation((hand.position-lower.position).normalized,Vector3.down)*Quaternion.Inverse(Quaternion.LookRotation(def.forward,def.normal));var root=animator.transform.root;var target=root.TransformPoint(new Vector3(right?.14f:-.14f,height,.18f));
                hand.rotation=Rotation();for(int pass=0;pass<6;pass++){Solve(upper,lower,hand,target-hand.TransformVector(grip.center),new Vector3(right?.65f:-.65f,-1,-.2f));hand.rotation=Rotation();}
                if(!guide)continue;float amount=Mathf.InverseLerp(.69f,.81f,height);var saved=lower.rotation;
                Roll(upper,lower,Vector3.Lerp(right?new Vector3(.5550413f,.0946633f,-.8264189f):new Vector3(-.3415713f,-.2454578f,-.9072373f),right?new Vector3(.8601391f,.0210695f,-.5096244f):new Vector3(-.2055688f,-.2169096f,-.9543019f),amount),Vector3.forward);lower.rotation=saved;
                Roll(lower,hand,Vector3.Lerp(right?new Vector3(.5907659f,.4603510f,-.6626258f):new Vector3(-.5372576f,.0576621f,-.8414448f),right?new Vector3(.2485341f,.3679782f,-.8960042f):new Vector3(.1318066f,-.1022289f,-.9859903f),amount),Vector3.up);hand.rotation=Rotation();
            }
        }

        static Mesh RelaxCloth(SkinnedMeshRenderer skin,Mesh source,IEnumerable<int> selected)
        {
            var mesh=UnityEngine.Object.Instantiate(source);var vertices=source.vertices;var normals=source.normals;var weights=source.boneWeights;var triangles=source.triangles;var points=YanYanaEditableCharacterExport.EvaluateSurface(skin,source);
            var matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*source.bindposes[i]).ToArray();var groups=Enumerable.Range(0,vertices.Length).GroupBy(i=>vertices[i]).Select(g=>g.ToArray()).ToArray();var canonical=new int[vertices.Length];for(int i=0;i<groups.Length;i++)foreach(int v in groups[i])canonical[v]=i;
            var handIndices=new HashSet<int>(YanYanaInteractionHands.Read("Ada").hands.SelectMany(h=>h.indices));var protectedGroups=new HashSet<int>(handIndices.Select(i=>canonical[i]));var chosen=new HashSet<int>(selected.Select(i=>canonical[i]).Where(i=>!protectedGroups.Contains(i)));var neighbors=Enumerable.Range(0,groups.Length).Select(i=>new HashSet<int>()).ToArray();
            for(int i=0;i<triangles.Length;i+=3)for(int j=0;j<3;j++){int a=canonical[triangles[i+j]],b=canonical[triangles[i+(j+1)%3]];if(a!=b){neighbors[a].Add(b);neighbors[b].Add(a);}}
            for(int pass=0;pass<2;pass++)foreach(int i in chosen.ToArray())foreach(int j in neighbors[i])if(!protectedGroups.Contains(j))chosen.Add(j);
            var positions=groups.Select(g=>points[g[0]]).ToArray();for(int iteration=0;iteration<18;iteration++)foreach(float amount in new[]{.5f,-.53f}){var next=(Vector3[])positions.Clone();foreach(int i in chosen)if(neighbors[i].Count>0){var average=neighbors[i].Aggregate(Vector3.zero,(sum,j)=>sum+positions[j])/neighbors[i].Count;next[i]=positions[i]+(average-positions[i])*amount;}positions=next;}
            foreach(int group in chosen)foreach(int i in groups[group])vertices[i]=Weighted(matrices,weights[i]).inverse.MultiplyPoint3x4(positions[group]);
            var accum=new Vector3[groups.Length];for(int i=0;i<triangles.Length;i+=3){int a=canonical[triangles[i]],b=canonical[triangles[i+1]],c=canonical[triangles[i+2]];var normal=Vector3.Cross(positions[b]-positions[a],positions[c]-positions[a]);accum[a]+=normal;accum[b]+=normal;accum[c]+=normal;}
            foreach(int group in chosen)foreach(int i in groups[group])normals[i]=Weighted(matrices,weights[i]).inverse.MultiplyVector(accum[group].normalized).normalized;
            mesh.vertices=vertices;mesh.normals=normals;mesh.RecalculateBounds();return mesh;
        }

        static void RenderPose(GameObject actor,SkinnedMeshRenderer skin,string name)
        {
            var baked=new Mesh();skin.BakeMesh(baked,true);var frozen=new GameObject("Native baked pose");frozen.transform.SetParent(skin.transform,false);frozen.AddComponent<MeshFilter>().sharedMesh=baked;frozen.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;skin.enabled=false;
            var go=new GameObject("Temporary sleeve inspection");var camera=go.AddComponent<Camera>();camera.enabled=false;camera.orthographic=true;camera.orthographicSize=.48f;camera.nearClipPlane=.01f;camera.farClipPlane=12;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.4f,.44f,.43f);
            try
            {
                foreach(var shot in new[]{("front",new Vector3(.7f,1.1f,2f)),("side",new Vector3(2f,1.2f,.2f)),("rear",new Vector3(-1.5f,1.1f,-2f))})
                {
                    camera.transform.position=actor.transform.TransformPoint(shot.Item2);camera.transform.LookAt(actor.transform.TransformPoint(new Vector3(0,.77f,.05f)));var rt=RenderTexture.GetTemporary(720,900,24);var previous=RenderTexture.active;var png=new Texture2D(720,900,TextureFormat.RGB24,false);
                    try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;png.ReadPixels(new Rect(0,0,720,900),0,0);png.Apply();File.WriteAllBytes(Evidence+"/"+name+"-"+shot.Item1+".png",png.EncodeToPNG());}
                    finally{camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(png);}
                }
            }
            finally{skin.enabled=true;UnityEngine.Object.DestroyImmediate(frozen);UnityEngine.Object.DestroyImmediate(baked);UnityEngine.Object.DestroyImmediate(go);}
        }

        [MenuItem("Tools/Yan Yana/QA/Probe Intro Sleeve Skinning")]
        public static void Probe()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");Directory.CreateDirectory(Evidence);
            var source=UnityEngine.Object.FindObjectsByType<Deprem.Story.StoryPlayerMovement>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(m=>m.name=="Ada").gameObject;
            var actor=UnityEngine.Object.Instantiate(source);actor.hideFlags=HideFlags.HideAndDontSave;var settings=YanYanaIntroArmPoseAuthoring.Read();Mesh normal=null,carry=null,torso=null,loft=null;
            try
            {
                actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);var animator=actor.GetComponentInChildren<Animator>();var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>();animator.Rebind();animator.SetInteger("Pose",0);animator.SetFloat("Speed",0);animator.Update(.1f);skin.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/YanYana/Editor/IntroNormalSource.asset");for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)skin.SetBlendShapeWeight(i,0);
                var reference=YanYanaEditableCharacterExport.EvaluateSurface(skin,AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaCharacterStyle.Root+"/Ada_Surface.asset"));var hem=JsonUtility.FromJson<VertexRegion>(File.ReadAllText("ArtDirection/YanYana/Characters/Interaction/Ada_CoatHemVertices.json")).indices;
                torso=StableTorso(skin,animator,reference);normal=RelaxCloth(skin,torso,hem);UnityEngine.Object.DestroyImmediate(torso);torso=null;
                skin.sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/YanYana/Editor/IntroSleeveSource.asset");for(int i=0;i<6;i++)animator.GetBoneTransform(Bones[i]).localPosition=settings.carryPositions[i];
                torso=StableTorso(skin,animator,reference);skin.sharedMesh=torso;Pose(animator,skin,settings,.75f,true);loft=LoftCuffs(skin,animator);carry=RelaxCloth(skin,loft,hem.Concat(Enumerable.Range(30432,loft.vertexCount-30432)));UnityEngine.Object.DestroyImmediate(torso);torso=null;UnityEngine.Object.DestroyImmediate(loft);loft=null;
                actor.transform.position=new Vector3(1000,0,1000);
                foreach(bool holding in new[]{true,false})foreach(float sample in new[]{.25f,.65f})
                {
                    skin.sharedMesh=holding?carry:normal;animator.Rebind();animator.SetInteger("Pose",0);animator.SetFloat("Speed",holding?0:1);animator.Update(sample);for(int i=0;i<6;i++)animator.GetBoneTransform(Bones[i]).localPosition=holding?settings.carryPositions[i]:settings.originalPositions[i];for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)skin.SetBlendShapeWeight(i,0);
                    if(holding)Pose(animator,skin,settings,sample<.5f?.69f:.81f,true);RenderPose(actor,skin,"stable-"+(holding?"carry":"walk")+"-"+sample.ToString("F2",System.Globalization.CultureInfo.InvariantCulture));
                }
                if(AssetDatabase.LoadAssetAtPath<Mesh>(Candidate))AssetDatabase.DeleteAsset(Candidate);carry.name="Ada_FittedSleeveCandidate";AssetDatabase.CreateAsset(carry,Candidate);carry=null;
                if(AssetDatabase.LoadAssetAtPath<Mesh>(NormalCandidate))AssetDatabase.DeleteAsset(NormalCandidate);normal.name="Ada_NormalSurfaceCandidate";AssetDatabase.CreateAsset(normal,NormalCandidate);normal=null;AssetDatabase.SaveAssets();
            }
            finally{UnityEngine.Object.DestroyImmediate(actor);if(normal)UnityEngine.Object.DestroyImmediate(normal);if(carry)UnityEngine.Object.DestroyImmediate(carry);if(torso)UnityEngine.Object.DestroyImmediate(torso);if(loft)UnityEngine.Object.DestroyImmediate(loft);}
        }

        static void CopyMesh(Mesh source,Mesh target)
        {
            var frames=new List<(string,float,Vector3[],Vector3[],Vector3[])>();for(int s=0;s<source.blendShapeCount;s++)for(int f=0;f<source.GetBlendShapeFrameCount(s);f++){var dv=new Vector3[source.vertexCount];var dn=new Vector3[source.vertexCount];var dt=new Vector3[source.vertexCount];source.GetBlendShapeFrameVertices(s,f,dv,dn,dt);frames.Add((source.GetBlendShapeName(s),source.GetBlendShapeFrameWeight(s,f),dv,dn,dt));}
            target.Clear(false);target.indexFormat=source.indexFormat;target.vertices=source.vertices;target.normals=source.normals;target.tangents=source.tangents;target.uv=source.uv;target.boneWeights=source.boneWeights;target.bindposes=source.bindposes;target.triangles=source.triangles;target.ClearBlendShapes();foreach(var f in frames)target.AddBlendShapeFrame(f.Item1,f.Item2,f.Item3,f.Item4,f.Item5);target.RecalculateBounds();target.UploadMeshData(false);EditorUtility.SetDirty(target);
        }
        [MenuItem("Tools/Yan Yana/Art/Apply Reviewed Intro Sleeves")]
        public static void ApplyCandidate()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");var source=AssetDatabase.LoadAssetAtPath<Mesh>(Candidate);if(source.vertexCount<=30432)throw new InvalidOperationException("Expected rebuilt sleeves");
            CopyMesh(source,AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaIntroArmPoseAuthoring.MeshPath));CopyMesh(AssetDatabase.LoadAssetAtPath<Mesh>(NormalCandidate),AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaIntroHandSeams.NormalMesh));AssetDatabase.SaveAssets();
        }
    }
}
