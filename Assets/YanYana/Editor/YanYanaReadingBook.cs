using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace YanYana.Editor
{
    internal static class YanYanaReadingBook
    {
        const float Width=.156f, HalfHeight=.112f;
        internal static void Bind(Transform book, out Transform left, out Transform right)
        {
            var print=YanYanaApartmentArt.Finish("Adanın Ağaçları · baskı","FFFBEF",YanYanaApartmentArt.Root+"/Surfaces/KitapBaskisi.png");
            var cloth=YanYanaApartmentArt.Finish("Kitabın yeşil keteni","36594C");
            var pages=YanYanaApartmentArt.Finish("Kitabın sayfa kesiti","E9D9B8");
            var thread=YanYanaApartmentArt.Finish("Kitabın şirazesi","A68A61");
            foreach(var mat in new[]{print,cloth,pages,thread})mat.SetFloat("_Cull",0);
            Transform Half(bool isLeft)
            {
                var half=new GameObject(isLeft?"Sol kanat":"Sağ kanat",typeof(MeshFilter),typeof(MeshRenderer)).transform;
                half.SetParent(book,false);
                half.GetComponent<MeshFilter>().sharedMesh=MakeLeaf(isLeft);
                half.GetComponent<MeshRenderer>().sharedMaterials=new[]{cloth,pages,thread,print};
                return half;
            }
            left=Half(true);right=Half(false);
        }

        static Mesh MakeLeaf(bool left)
        {
            string path=YanYanaApartmentArt.Root+"/Surfaces/"+(left?"KitapSol":"KitapSag")+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(mesh)return mesh;
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var indices=Enumerable.Range(0,4).Select(_=>new List<int>()).ToArray();
            int side=left?-1:1;
            Vector3 P(float x,float y,float z)=>new Vector3(side*x,y,z);
            void Quad(int sub,Vector3 a,Vector3 b,Vector3 c,Vector3 d,int atlas=0,bool outside=false)
            {
                int i=vertices.Count;
                foreach(var v in new[]{a,b,c,d})
                {
                    vertices.Add(v);
                    float u=left?1-Mathf.Abs(v.x)/Width:Mathf.Abs(v.x)/Width;
                    if(outside)u=1-u;
                    uv.Add(new Vector2((atlas+.004f+u*.992f)*.25f,Mathf.Lerp(.006f,.994f,Mathf.InverseLerp(-HalfHeight,HalfHeight,v.z))));
                }
                indices[sub].AddRange(side>0?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
            }
            // Curved paper signatures meet at the sewn gutter. The cover extends beyond the text block.
            float LeafY(float x)=>.012f+.008f*Mathf.Exp(-x*45)-.003f*x/Width;
            const float inset=.0034f;
            for(int n=0;n<12;n++)
            {
                float a=inset+(Width-2*inset)*n/12f,b=inset+(Width-2*inset)*(n+1)/12f;
                float z=HalfHeight-inset;
                Quad(3,P(a,LeafY(a),-z),P(a,LeafY(a),z),P(b,LeafY(b),z),P(b,LeafY(b),-z),left?0:1);
                foreach(float edge in new[]{-z,z})
                {
                    Quad(1,P(a,.002f,edge),P(b,.002f,edge),P(b,LeafY(b),edge),P(a,LeafY(a),edge));
                    for(int line=1;line<=3;line++)
                    {
                        float y=.002f+line*.0021f;
                        Quad(2,P(a,y,edge*1.0006f),P(b,y,edge*1.0006f),P(b,y+.00024f,edge*1.0006f),P(a,y+.00024f,edge*1.0006f));
                    }
                }
            }
            float outer=Width-inset, h=HalfHeight-inset;
            Quad(1,P(outer,.002f,-h),P(outer,.002f,h),P(outer,LeafY(outer),h),P(outer,LeafY(outer),-h));
            const float y0=-.004f,y1=.002f;
            Quad(3,P(0,y0,-HalfHeight),P(Width,y0,-HalfHeight),P(Width,y0,HalfHeight),P(0,y0,HalfHeight),left?2:3,true);
            Quad(0,P(0,y1,-HalfHeight),P(0,y1,HalfHeight),P(Width,y1,HalfHeight),P(Width,y1,-HalfHeight));
            foreach(float z in new[]{-HalfHeight,HalfHeight})Quad(0,P(0,y0,z),P(0,y1,z),P(Width,y1,z),P(Width,y0,z));
            foreach(float x in new[]{0f,Width})Quad(0,P(x,y0,-HalfHeight),P(x,y0,HalfHeight),P(x,y1,HalfHeight),P(x,y1,-HalfHeight));
            mesh=new Mesh{name=left?"Sol cilt ve forma":"Sağ cilt ve forma"};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.subMeshCount=4;
            for(int i=0;i<4;i++)mesh.SetTriangles(indices[i],i);
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
            return mesh;
        }
    }
}

