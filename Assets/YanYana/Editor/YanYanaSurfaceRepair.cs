// Editor-only authoring. Bakes repaired cloth and footwear into the existing skin asset.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace YanYana.Editor
{
    public static class YanYanaSurfaceRepair
    {
        const string TemplatePath="ArtDirection/YanYana/Characters/SurfaceRepair/CleanSneaker.json";
        [Serializable] sealed class Group { public int[] triangles; }
        [Serializable] sealed class Template { public Vector3[] positions; public Group[] groups; }
        sealed class Shape { public string name;public float weight;public Vector3[] delta; }
        struct Added { public int a,b;public float t; }

        static Matrix4x4 Blend(BoneWeight w,Matrix4x4[] poses)
        {
            var m=new Matrix4x4();
            for(int i=0;i<16;i++)m[i]=poses[w.boneIndex0][i]*w.weight0+poses[w.boneIndex1][i]*w.weight1+poses[w.boneIndex2][i]*w.weight2+poses[w.boneIndex3][i]*w.weight3;
            return m;
        }
        static float Smooth(float a,float b,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));
        static float Protected(BoneWeight w,bool[] protectedBones)
            =>(protectedBones[w.boneIndex0]?w.weight0:0)+(protectedBones[w.boneIndex1]?w.weight1:0)+(protectedBones[w.boneIndex2]?w.weight2:0)+(protectedBones[w.boneIndex3]?w.weight3:0);
        static BoneWeight Interpolate(BoneWeight a,BoneWeight b,float t)
        {
            var values=new Dictionary<int,float>();
            void Add(int index,float value){if(value<=0)return;values[index]=values.TryGetValue(index,out float old)?old+value:value;}
            Add(a.boneIndex0,a.weight0*(1-t));Add(a.boneIndex1,a.weight1*(1-t));Add(a.boneIndex2,a.weight2*(1-t));Add(a.boneIndex3,a.weight3*(1-t));
            Add(b.boneIndex0,b.weight0*t);Add(b.boneIndex1,b.weight1*t);Add(b.boneIndex2,b.weight2*t);Add(b.boneIndex3,b.weight3*t);
            var sorted=values.OrderByDescending(v=>v.Value).Take(4).ToArray();float sum=sorted.Sum(v=>v.Value);
            int Index(int n)=>n<sorted.Length?sorted[n].Key:0;float Weight(int n)=>n<sorted.Length?sorted[n].Value/sum:0;
            return new BoneWeight{boneIndex0=Index(0),boneIndex1=Index(1),boneIndex2=Index(2),boneIndex3=Index(3),weight0=Weight(0),weight1=Weight(1),weight2=Weight(2),weight3=Weight(3)};
        }

        static Vector3[] SmoothGarment(Vector3[] points,BoneWeight[] weights,int[] triangles,bool[] protectedBones,float height)
        {
            var bins=new Dictionary<Vector3Int,int>();var alias=new int[points.Length];var positions=new List<Vector3>();var source=new List<int>();
            for(int i=0;i<points.Length;i++)
            {
                var p=points[i];var key=new Vector3Int(Mathf.RoundToInt(p.x*100000),Mathf.RoundToInt(p.y*100000),Mathf.RoundToInt(p.z*100000));
                if(!bins.TryGetValue(key,out int index)){index=positions.Count;bins.Add(key,index);positions.Add(p);source.Add(i);}alias[i]=index;
            }
            var adjacent=positions.Select(p=>new HashSet<int>()).ToArray();
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=alias[triangles[i]],b=alias[triangles[i+1]],c=alias[triangles[i+2]];
                if(a!=b){adjacent[a].Add(b);adjacent[b].Add(a);}if(a!=c){adjacent[a].Add(c);adjacent[c].Add(a);}if(b!=c){adjacent[b].Add(c);adjacent[c].Add(b);}
            }
            var neighbors=adjacent.Select(a=>a.ToArray()).ToArray();var original=positions.ToArray();var current=positions.ToArray();var next=new Vector3[current.Length];var masks=new float[current.Length];
            float floor=points.Min(p=>p.y);
            for(int i=0;i<current.Length;i++)masks[i]=Smooth(.375f,.435f,(current[i].y-floor)/height)*(1-Smooth(.68f,.72f,(current[i].y-floor)/height))*Mathf.Pow(1-Protected(weights[source[i]],protectedBones),4);
            // Two opposite smoothing passes remove short folds without shrinking the garment.
            for(int iteration=0;iteration<40;iteration++)foreach(float factor in new[]{.5f,-.53f})
            {
                for(int i=0;i<current.Length;i++)
                {
                    var near=neighbors[i];if(masks[i]==0||near.Length==0){next[i]=current[i];continue;}
                    var average=Vector3.zero;foreach(int j in near)average+=current[j];average/=near.Length;
                    next[i]=current[i]+(average-current[i])*(masks[i]*factor);
                }
                var swap=current;current=next;next=swap;
            }
            return points.Select((p,i)=>p+current[alias[i]]-original[alias[i]]).ToArray();
        }

        internal static void RelaxClothing(Mesh mesh,SkinnedMeshRenderer skin,Transform actor)
        {
            var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));
            var protectedTransforms=new[]{HumanBodyBones.Head,HumanBodyBones.LeftHand,HumanBodyBones.RightHand}.Select(animator.GetBoneTransform).ToArray();
            var protect=skin.bones.Select(b=>protectedTransforms.Any(p=>b==p||b.IsChildOf(p))).ToArray();
            var points=YanYanaEditableCharacterExport.EvaluateSurface(skin,mesh).Select(actor.InverseTransformPoint).ToArray();
            var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
            var weights=mesh.boneWeights;var smooth=SmoothGarment(points,weights,mesh.triangles,protect,points.Max(p=>p.y)-points.Min(p=>p.y));var raw=mesh.vertices;
            for(int i=0;i<raw.Length;i++)if(Protected(weights[i],protect)<.9f)raw[i]+=Blend(weights[i],poses).inverse.MultiplyVector(smooth[i]-points[i]);
            mesh.vertices=raw;
        }

        public static void Repair(Mesh mesh,SkinnedMeshRenderer skin,Transform actor,List<Material> materials,string folder)
        {
            var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>YanYanaCastAssets.VisibleBranch(a.transform,actor));
            var head=animator.GetBoneTransform(HumanBodyBones.Head);var leftHand=animator.GetBoneTransform(HumanBodyBones.LeftHand);var rightHand=animator.GetBoneTransform(HumanBodyBones.RightHand);
            var protectedBones=skin.bones.Select(b=>b==head||b.IsChildOf(head)||b==leftHand||b.IsChildOf(leftHand)||b==rightHand||b.IsChildOf(rightHand)).ToArray();
            var poses=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
            var originalPoints=YanYanaEditableCharacterExport.EvaluateSurface(skin,mesh).Select(actor.InverseTransformPoint).ToArray();
            var actorPoints=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&YanYanaCastAssets.VisibleBranch(s.transform,actor)).SelectMany(s=>YanYanaEditableCharacterExport.EvaluateSurface(s,s==skin?mesh:s.sharedMesh)).Select(actor.InverseTransformPoint).ToArray();
            float height=actorPoints.Max(p=>p.y)-actorPoints.Min(p=>p.y),scale=height/1.71f;
            bool highTop=skin.name=="Ece_Wardrobe";
            var originalWeights=mesh.boneWeights;var points=SmoothGarment(originalPoints,originalWeights,mesh.triangles,protectedBones,height).ToList();
            var raw=mesh.vertices.ToList();var uv=mesh.uv.ToList();var weights=originalWeights.ToList();int originalCount=raw.Count;
            for(int i=0;i<raw.Count;i++)raw[i]+=Blend(weights[i],poses).inverse.MultiplyVector(points[i]-originalPoints[i]);
            var shapeFrames=new List<Shape>();
            for(int s=0;s<mesh.blendShapeCount;s++)for(int f=0;f<mesh.GetBlendShapeFrameCount(s);f++)
            {var delta=new Vector3[originalCount];mesh.GetBlendShapeFrameVertices(s,f,delta,null,null);shapeFrames.Add(new Shape{name=mesh.GetBlendShapeName(s),weight=mesh.GetBlendShapeFrameWeight(s,f),delta=delta});}
            var feet=new[]{animator.GetBoneTransform(HumanBodyBones.LeftFoot),animator.GetBoneTransform(HumanBodyBones.RightFoot)};
            var toes=new[]{animator.GetBoneTransform(HumanBodyBones.LeftToes),animator.GetBoneTransform(HumanBodyBones.RightToes)};
            var footCenters=feet.Select(f=>actor.InverseTransformPoint(f.position)).ToArray();
            var centers=(Vector3[])footCenters.Clone();
            var floors=new float[2];var cuts=new float[2];
            int Side(Vector3 p)=>Mathf.Abs(p.x-footCenters[0].x)<Mathf.Abs(p.x-footCenters[1].x)?0:1;
            for(int foot=0;foot<2;foot++)
            {
                int side=foot;floors[foot]=originalPoints.Where(p=>Side(p)==side).Min(p=>p.y);cuts[foot]=floors[foot]+(highTop?.226f:.137f)*scale;
                var band=originalPoints.Where(p=>Side(p)==side&&p.y>=cuts[foot]&&p.y<=cuts[foot]+.025f*scale).ToArray();
                if(band.Length<6)throw new InvalidOperationException(actor.name+": cannot identify trouser cuff");
                centers[foot]=new Vector3((band.Min(p=>p.x)+band.Max(p=>p.x))*.5f,floors[foot],(band.Min(p=>p.z)+band.Max(p=>p.z))*.5f);
            }
            var added=new List<Added>();var intersections=new Dictionary<(int,int,int),int>();
            int Crossing(int a,int b,int foot)
            {
                var key=(Mathf.Min(a,b),Mathf.Max(a,b),foot);if(intersections.TryGetValue(key,out int known))return known;
                float t=(cuts[foot]-points[a].y)/(points[b].y-points[a].y);var p=Vector3.Lerp(points[a],points[b],t);var w=Interpolate(weights[a],weights[b],t);int index=raw.Count;
                points.Add(p);weights.Add(w);uv.Add(Vector2.Lerp(uv[a],uv[b],t));raw.Add(Blend(w,poses).inverse.MultiplyPoint3x4(p));added.Add(new Added{a=a,b=b,t=t});intersections.Add(key,index);return index;
            }
            var groups=new List<List<int>>();
            for(int sub=0;sub<mesh.subMeshCount;sub++)
            {
                var indices=mesh.GetTriangles(sub);var result=new List<int>();
                for(int i=0;i<indices.Length;i+=3)
                {
                    var triangle=new[]{indices[i],indices[i+1],indices[i+2]};int foot=Side((points[triangle[0]]+points[triangle[1]]+points[triangle[2]])/3);var polygon=new List<int>(4);
                    for(int j=0;j<3;j++)
                    {
                        int a=triangle[j],b=triangle[(j+1)%3];bool insideA=points[a].y>=cuts[foot],insideB=points[b].y>=cuts[foot];
                        if(insideA)polygon.Add(a);if(insideA!=insideB)polygon.Add(Crossing(a,b,foot));
                    }
                    for(int j=1;j<polygon.Count-1;j++)
                    {
                        int a=polygon[0],b=polygon[j],c=polygon[j+1];
                        if(Vector3.Cross(points[b]-points[a],points[c]-points[a]).sqrMagnitude<1e-16f)continue;
                        result.Add(a);result.Add(b);result.Add(c);
                    }
                }
                groups.Add(result);
            }
            var template=JsonUtility.FromJson<Template>(File.ReadAllText(TemplatePath));int firstShoeGroup=groups.Count;for(int i=0;i<3;i++)groups.Add(new List<int>());
            for(int foot=0;foot<2;foot++)
            {
                int bone=Array.IndexOf(skin.bones,feet[foot]);if(bone<0)throw new InvalidOperationException(actor.name+": foot absent from skin bones");
                var direction=toes[foot]?actor.InverseTransformVector(toes[foot].position-feet[foot].position):Vector3.forward;direction.y=0;
                if(direction.z<0)direction=-direction;
                if(direction.sqrMagnitude<.0001f)direction=Vector3.forward;var rotation=Quaternion.LookRotation(direction.normalized,Vector3.up);var inverse=poses[bone].inverse;int offset=raw.Count;
                foreach(var v in template.positions)
                {
                    var shaped=v;if(highTop)shaped.y+=.103f*Smooth(.108f,.158f,v.y);
                    var p=centers[foot]+rotation*(shaped*scale);points.Add(p);raw.Add(inverse.MultiplyPoint3x4(p));uv.Add(new Vector2(v.x/.15f+.5f,v.z/.24f+.5f));weights.Add(new BoneWeight{boneIndex0=bone,weight0=1});added.Add(new Added{a=-1,b=-1});
                }
                for(int i=0;i<3;i++)if(!highTop||i!=2)groups[firstShoeGroup+i].AddRange(template.groups[i].triangles.Select(t=>t+offset));
            }
            foreach(var spec in new[]{("Upper",new Color(.105f,.15f,.20f)),("Sole",new Color(.77f,.75f,.66f)),("Laces",new Color(.84f,.82f,.73f))})
            {
                string path=folder+"/CleanFootwear_"+spec.Item1+".mat";var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!material){material=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(material,path);}
                material.name="CleanFootwear_"+spec.Item1;material.SetColor("_BaseColor",spec.Item2);material.SetFloat("_Smoothness",.14f);EditorUtility.SetDirty(material);materials.Add(material);
            }
            var bindposes=mesh.bindposes;mesh.Clear(false);mesh.ClearBlendShapes();mesh.indexFormat=raw.Count>65535?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(raw);mesh.SetUVs(0,uv);mesh.boneWeights=weights.ToArray();mesh.bindposes=bindposes;mesh.subMeshCount=groups.Count;
            for(int i=0;i<groups.Count;i++)mesh.SetTriangles(groups[i],i,false);
            foreach(var shape in shapeFrames)
            {
                var delta=new Vector3[raw.Count];Array.Copy(shape.delta,delta,originalCount);
                for(int i=0;i<added.Count;i++){var source=added[i];if(source.a>=0)delta[originalCount+i]=Vector3.Lerp(delta[source.a],delta[source.b],source.t);}
                mesh.AddBlendShapeFrame(shape.name,shape.weight,delta,null,null);
            }
            mesh.RecalculateNormals();mesh.RecalculateBounds();YanYanaCastAssets.SmoothSeams(mesh);mesh.RecalculateTangents();
        }
    }
}
