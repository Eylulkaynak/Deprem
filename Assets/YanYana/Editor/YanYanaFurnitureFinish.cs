using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace YanYana.Editor
{
    internal static class YanYanaFurnitureFinish
    {
        const string Directory=YanYanaApartmentArt.Root+"/Surfaces/";

        // Source models use a swatch atlas. Keep it on hardware and feet, and give the
        // wood and upholstery their own metre-scaled grain coordinates at authoring time.
        internal static void Project(Transform placed,string name,Material surface,Material trim,float bottom,bool fabric)
        {
            var f=placed.GetComponentInChildren<MeshFilter>();
            var r=f.GetComponent<MeshRenderer>();
            string path=Directory+name+".asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh)
            {
                var src=f.sharedMesh;
                var p=src.vertices;var n=src.normals;var uv=src.uv;
                var verts=new List<Vector3>();var normals=new List<Vector3>();var coords=new List<Vector2>();
                var fine=new List<int>();var hardware=new List<int>();
                var bounds=r.bounds;
                foreach(var sub in Enumerable.Range(0,src.subMeshCount))
                {
                    var triangles=src.GetTriangles(sub);
                    for(int i=0;i<triangles.Length;i+=3)
                    {
                        int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                        var A=f.transform.TransformPoint(p[a]);var B=f.transform.TransformPoint(p[b]);var C=f.transform.TransformPoint(p[c]);
                        var center=(A+B+C)/3;
                        bool finish=(center.y-bounds.min.y)/bounds.size.y>=bottom;
                        var face=Vector3.Cross(B-A,C-A).normalized;
                        for(int k=0;k<3;k++)
                        {
                            int index=triangles[i+k];(finish?fine:hardware).Add(verts.Count);
                            verts.Add(p[index]);normals.Add(n[index]);
                            var v=f.transform.TransformPoint(p[index])-bounds.min;
                            Vector2 tex;
                            if(!finish)tex=uv[index];
                            else if(Mathf.Abs(face.y)>.62f)tex=new Vector2(v.x,v.z);
                            else if(Mathf.Abs(face.x)>Mathf.Abs(face.z))tex=new Vector2(v.z,v.y);
                            else tex=new Vector2(v.x,v.y);
                            if(finish && !fabric && Mathf.Abs(face.y)<.62f && center.y<bounds.max.y-.17f)
                                tex=new Vector2(v.y,tex.x);
                            coords.Add(finish?tex*(fabric?2.1f:.82f):tex);
                        }
                    }
                }
                mesh=new Mesh{name=name};mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetUVs(0,coords);
                mesh.subMeshCount=2;mesh.SetTriangles(fine,0);mesh.SetTriangles(hardware,1);
                mesh.RecalculateTangents();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
            }
            f.sharedMesh=mesh;r.sharedMaterials=new[]{surface,trim};
            PrefabUtility.RecordPrefabInstancePropertyModifications(f);PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }

        internal static void OpenDrapes(Transform placed)
        {
            var f=placed.GetComponentInChildren<MeshFilter>();
            string path=Directory+"Açık keten perdeler.asset";
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(!mesh)
            {
                var original=f.sharedMesh;mesh=Object.Instantiate(original);mesh.name="Açık keten perdeler";
                int fabric=System.Array.FindIndex(f.GetComponent<MeshRenderer>().sharedMaterials,m=>m.name.Contains("keten"));
                if(fabric<0)throw new System.InvalidOperationException("Perdenin kumaş malzemesi eksik.");
                var v=mesh.vertices;
                var indices=mesh.GetTriangles(fabric).Distinct().ToArray();
                var xs=indices.Select(i=>f.transform.TransformPoint(v[i]).x).ToArray();
                float left=xs.Min(),right=xs.Max(),middle=(left+right)*.5f;
                foreach(int i in indices)
                {
                    var point=f.transform.TransformPoint(v[i]);float jamb=point.x<middle?left:right;
                    point.x=Mathf.Lerp(jamb,point.x,.44f);v[i]=f.transform.InverseTransformPoint(point);
                }
                mesh.vertices=v;mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
            }
            f.sharedMesh=mesh;PrefabUtility.RecordPrefabInstancePropertyModifications(f);
        }
    }
}
