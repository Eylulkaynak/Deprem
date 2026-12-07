// Offline mesh/material authoring. This file belongs in an Editor folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaCastAssets
    {
        public const string Root = "Assets/YanYana/Characters/RefreshedCast";
        const string Records = "ArtDirection/YanYana/Characters/CastRefreshSources.json";
        const string Report = "ClientExports/YanYana/CharacterRefresh";
        [Serializable] public class AssetRef { public string path; public long id; }
        [Serializable] public class Source { public string actor, renderer; public AssetRef mesh; public AssetRef[] materials; public bool enabled; }
        [Serializable] public class Manifest { public List<Source> sources = new List<Source>(); }
        sealed class Look
        {
            public string name, top, trousers, hair, trim;
            public float width, jaw, crown, sweep, build, skin;
            public Look(string n,string t,string p,string h,float w,float j,float c,float s,float b=1,float complexion=1,string accent="E8DFCC")
            {name=n;top=t;trousers=p;hair=h;width=w;jaw=j;crown=c;sweep=s;build=b;skin=complexion;trim=accent;}
        }
        static readonly Look[] Looks =
        {
            new Look("Ada","BD803C","476D76","382721",1,1,1,0),
            new Look("Efe","379292","45526B","493021",1,1,1,0),
            new Look("Derya","B86F60","465D64","49342E",1,1,1,0),
            new Look("Emre","38576B","737467","392B25",1.02f,1.07f,.92f,0,1.02f),
            new Look("Yusuf","738272","454D52","B5B4AA",.93f,.93f,.65f,-.015f,1.01f,.96f),
            new Look("Idil","BD453D","3A4955","372927",1,1,1,0),
            new Look("Bora","DC833C","3E5361","29282B",1,1,1,0),
            new Look("Yardım bekleyen komşu 0","8187AD","455766","726667",1.08f,1.1f,.72f,-.025f,1.06f,.92f),
            new Look("Yardım bekleyen komşu 1","916B4A","D1BF96","443B35",1.12f,1.18f,.48f,.018f,1.12f,.87f),
            new Look("Yardım bekleyen komşu 2","67877B","64586A","643C2D",.94f,.89f,1.1f,.025f,.96f),
            new Look("Deniz","BB7151","3F6070","322C28",.9f,.88f,.74f,.025f,.95f,.91f),
            new Look("Asli","457E84","C6BAA0","302B29",.90f,.86f,.75f,-.026f,.95f,.93f),
            new Look("Ozan","76596D","45576A","4B3327",.91f,.82f,1.1f,-.035f,.94f,.98f),
            new Look("Selma","64899B","435967","68402F",1.08f,1.13f,.87f,.022f,1.08f,.9f),
            new Look("Mert","C39245","42566B","514637",1.11f,1.16f,.54f,.04f,1.13f,.96f),
            new Look("Gul","578779","665469","AAA79A",1.05f,1.07f,.77f,-.02f,1.02f,.98f),
            new Look("Cem","678394","908978","272626",1.0f,1.1f,.39f,-.04f,1.08f,.80f),
            new Look("Nermin","C7847C","536076","7A4A34",.94f,.91f,1.16f,-.018f,1.02f,.96f),
            new Look("Orhan","577165","C8B89D","91928A",.94f,.92f,.43f,.013f,.98f,.93f),
            new Look("Suna","9A819F","56586B","292929",1.1f,1.02f,.68f,.035f,1.13f,.85f),
            new Look("Kemal","85606E","696D67","B2B1AA",.9f,.89f,1f,-.02f,.97f,.94f),
            new Look("Ali","7C7467","4D6472","CAC6B9",1.1f,1.16f,.72f,.025f,1.08f,.88f),
            new Look("Mina","4D8D9B","AD9777","2C292C",.93f,.88f,.78f,.025f,.97f,.82f),
            new Look("Can","B95E4B","415F78","815F3C",1.10f,1.08f,.60f,-.024f,1.05f),
            new Look("Elif","B478A0","5C647F","593726",1.07f,1.13f,1.2f,-.022f,1.04f,.98f),
            new Look("Arda","D2A14E","4F7184","302C2A",.93f,.91f,.72f,.015f,.98f,.90f),
            new Look("Lale","7F9E74","635C77","905F3E",.91f,.86f,.73f,.026f,.94f),
            new Look("Umut","608AB0","B6A385","292927",1.04f,1.14f,.44f,-.02f,1.10f,.84f),
            new Look("Ece","AD77BD","555B77","3D2F2B",1.04f,1.08f,1.05f,.008f),
            new Look("Aylin","668878","4B6070","3B2925",.96f,.90f,1.10f,.025f,.98f,.94f),
            new Look("Zeynep","477E92","48596D","70472E",.94f,.92f,.77f,-.024f,.96f,.93f),
            new Look("Eren","D58B45","435569","342D29",1.04f,1.10f,.78f,.022f,1.05f,.92f,"314C61")
        };
        static string Safe(string s) => string.Concat(s.Select(c=>char.IsLetterOrDigit(c)?c:'_'));
        static string Identity(string s) => s.StartsWith("Yardım")?s:YanYanaResidentWorkshop.Identity(s);
        internal static bool VisibleBranch(Transform part,Transform actor)
        {for(var p=part;p&&p!=actor;p=p.parent)if(!p.gameObject.activeSelf)return false;return true;}
        static AssetRef Reference(UnityEngine.Object o)
        {AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string guid,out long id);return new AssetRef{path=AssetDatabase.GUIDToAssetPath(guid),id=id};}
        static T Resolve<T>(AssetRef r) where T:UnityEngine.Object => AssetDatabase.LoadAllAssetsAtPath(r.path).OfType<T>().First(o=>{AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o,out string g,out long id);return id==r.id;});
        static Color Hex(string s){ColorUtility.TryParseHtmlString("#"+s,out var c);return c;}
        static T Save<T>(T obj,string path) where T:UnityEngine.Object
        {
            var existing=AssetDatabase.LoadAssetAtPath<T>(path);
            if(!existing){AssetDatabase.CreateAsset(obj,path);return obj;}
            if(obj is Mesh generated&&existing is Mesh mesh)
            {
                // CopySerialized can leave the native skinned vertex buffer stale in this
                // Unity version. Rebuild every buffer explicitly while retaining the GUID.
                mesh.Clear(false);mesh.indexFormat=generated.indexFormat;mesh.name=generated.name;
                mesh.vertices=generated.vertices;mesh.normals=generated.normals;mesh.tangents=generated.tangents;mesh.uv=generated.uv;mesh.colors=generated.colors;
                mesh.boneWeights=generated.boneWeights;mesh.bindposes=generated.bindposes;mesh.subMeshCount=generated.subMeshCount;
                for(int s=0;s<generated.subMeshCount;s++)mesh.SetTriangles(generated.GetTriangles(s),s);
                mesh.ClearBlendShapes();
                for(int s=0;s<generated.blendShapeCount;s++)for(int f=0;f<generated.GetBlendShapeFrameCount(s);f++)
                {
                    var dv=new Vector3[generated.vertexCount];var dn=new Vector3[dv.Length];var dt=new Vector3[dv.Length];generated.GetBlendShapeFrameVertices(s,f,dv,dn,dt);
                    mesh.AddBlendShapeFrame(generated.GetBlendShapeName(s),generated.GetBlendShapeFrameWeight(s,f),dv,dn,dt);
                }
                mesh.RecalculateBounds();
            }
            else EditorUtility.CopySerialized(obj,existing);
            UnityEngine.Object.DestroyImmediate(obj);EditorUtility.SetDirty(existing);return existing;
        }
        static Material QuietMaterial(Material original,string path,float complexion=1)
        {
            var m=new Material(original);m.name=Path.GetFileNameWithoutExtension(path);
            if(m.HasProperty("_BumpScale"))m.SetFloat("_BumpScale",0);
            m.DisableKeyword("_NORMALMAP");m.DisableKeyword("_DETAIL_MULX2");m.DisableKeyword("_DETAIL_SCALED");
            if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",.15f);
            if(m.HasProperty("_SpecularHighlights")){m.SetFloat("_SpecularHighlights",0);m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");}
            if(m.HasProperty("_BaseColor")&&complexion<1)m.SetColor("_BaseColor",m.GetColor("_BaseColor")*new Color(complexion,Mathf.Pow(complexion,1.35f),Mathf.Pow(complexion,1.55f),1));
            return Save(m,path);
        }
        static Matrix4x4 PoseMatrix(SkinnedMeshRenderer skin,Mesh mesh,Transform root,int index)
            =>root.worldToLocalMatrix*skin.bones[index].localToWorldMatrix*mesh.bindposes[index];
        static float Smooth(float lo,float hi,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,x));
        static float Gaussian(float x,float c,float size)=>Mathf.Exp(-Mathf.Pow((x-c)/size,2));
        static Vector3 Morph(Vector3 p,Vector3 head,float headSize,float bodySize,Look look,float headWeight,float handWeight)
        {
            var q=p;float t=(p.y-head.y)/headSize;float h=Smooth(-.05f,.12f,t)*Mathf.Max(headWeight,Smooth(.20f,.4f,t));
            float width=look.width+(look.jaw-look.width)*Gaussian(t,.15f,.23f);
            q.x=head.x+(p.x-head.x)*Mathf.Lerp(1,width,h);
            // Distinct crown height and sweep are continuous through the forehead.
            float crown=Smooth(.60f,.92f,t);float above=Mathf.Max(0,t-.56f);
            q.y+=headSize*(look.crown-1)*(above-.16f*(1-Mathf.Exp(-above/.16f)));
            q.x+=look.sweep*crown; q.z+=(look.jaw-1)*headSize*.12f*Gaussian(t,.20f,.22f)*h;
            float nose=Gaussian(p.x,head.x,headSize*.10f)*Gaussian(t,.36f,.08f)*Smooth(head.z+.04f,head.z+headSize*.20f,p.z);
            q.z+=(look.jaw-1)*.08f*nose;
            float body=(1-h)*(1-handWeight)*Gaussian(p.x,head.x,.33f*bodySize)*Gaussian(p.y,head.y*.68f,bodySize*.26f);
            q.x+= (p.x-head.x)*(look.build-1)*body;
            q.z+= (p.z-head.z)*(look.build-1)*body*.60f;
            return q;
        }
        static float Weight(BoneWeight w,SkinnedMeshRenderer skin,Func<string,bool> match)
        {
            float result=0;
            if(w.weight0>0&&match(skin.bones[w.boneIndex0].name))result+=w.weight0;
            if(w.weight1>0&&match(skin.bones[w.boneIndex1].name))result+=w.weight1;
            if(w.weight2>0&&match(skin.bones[w.boneIndex2].name))result+=w.weight2;
            if(w.weight3>0&&match(skin.bones[w.boneIndex3].name))result+=w.weight3;
            return result;
        }
        static string PointKey(Vector3 p,float scale)=>Mathf.RoundToInt(p.x*scale)+","+Mathf.RoundToInt(p.y*scale)+","+Mathf.RoundToInt(p.z*scale);

        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Apply Cast Assets")]
        public static void Apply() => ApplyCast(null);

        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Repair Eren")]
        public static void RepairEren() => ApplyCast("Eren");
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Repair Aylin")]
        public static void RepairAylin() => ApplyCast("Aylin");
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Repair Hands")]
        public static void RepairHands(){ApplyCast("Aylin");ApplyCast("Ece");ApplyCast("Mina");}
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Repair Mina")]
        public static void RepairMina()=>ApplyCast("Mina");

        static void ApplyCast(string actorFilter)
        {
            if(EditorApplication.isPlaying||SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Open YanYana_Adventure in Edit Mode.");
            var root=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;
            Directory.CreateDirectory(Root);Directory.CreateDirectory(Report);
            if(actorFilter==null)InstallBackgroundChildren(root);
            var manifest=File.Exists(Records)?JsonUtility.FromJson<Manifest>(File.ReadAllText(Records)):new Manifest();
            var report=new List<string>{"Character surfaces authored in Edit Mode; original assets, skeletons, animation bindings and shape names retained."};
            foreach(Transform actor in root)
            {
                var look=Looks.FirstOrDefault(s=>s.name==Identity(actor.name));if(look==null)continue;
                if(actorFilter!=null&&look.name!=actorFilter)continue;
                string folder=Root+"/"+Safe(look.name);Directory.CreateDirectory(folder);
                var animator=actor.GetComponentsInChildren<Animator>(true).FirstOrDefault(a=>VisibleBranch(a.transform,actor));if(!animator||!animator.isHuman)throw new InvalidOperationException(actor.name+": humanoid missing");
                foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(!skin.sharedMesh||!VisibleBranch(skin.transform,actor))continue;
                    string relative=AnimationUtility.CalculateTransformPath(skin.transform,actor);
                    var record=manifest.sources.FirstOrDefault(r=>r.actor==actor.name&&r.renderer==relative);
                    if(record==null){record=new Source{actor=actor.name,renderer=relative,mesh=Reference(skin.sharedMesh),materials=skin.sharedMaterials.Select(Reference).ToArray(),enabled=skin.enabled};manifest.sources.Add(record);}
                    else if(!AssetDatabase.GetAssetPath(skin.sharedMesh).StartsWith(Root)&&Reference(skin.sharedMesh).path!=record.mesh.path)
                    {record.mesh=Reference(skin.sharedMesh);record.materials=skin.sharedMaterials.Select(Reference).ToArray();}
                    var original=Resolve<Mesh>(record.mesh);var mats=record.materials.Select(Resolve<Material>).ToArray();
                    string key=Safe(relative);var materialList=mats.Select((m,i)=>QuietMaterial(m,folder+"/"+key+"_Original_"+i+".mat",i==0?look.skin:1)).ToList();
                    Undo.RecordObject(skin,"Refresh character appearance");
                    // Preserve the independently authored firefighter's hand-contact geometry.
                    if(look.name=="Idil"||look.name=="Bora"){skin.sharedMaterials=materialList.ToArray();EditorUtility.SetDirty(skin);PrefabUtility.RecordPrefabInstancePropertyModifications(skin);continue;}
                    if(look.name=="Eren"&&skin.name.EndsWith("_Wardrobe")){skin.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(skin);report.Add("Eren: removed intersecting vest shell; garment follows original body skin.");continue;}
                    var mesh=new Mesh{indexFormat=original.indexFormat,name=look.name+"_"+key};
                    mesh.vertices=original.vertices;mesh.uv=original.uv;mesh.bindposes=original.bindposes;mesh.boneWeights=original.boneWeights;
                    var raw=original.vertices;var weights=original.boneWeights;
                    var posed=YanYanaEditableCharacterExport.EvaluateSurface(skin,original).Select(actor.InverseTransformPoint).ToArray();
                    var head=actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position);
                    float top=posed.Max(p=>p.y),bottom=posed.Min(p=>p.y);float height=Mathf.Max(.8f,top-bottom);float headSize=Mathf.Max(.25f,top-head.y);
                    var matrices=Enumerable.Range(0,skin.bones.Length).Select(i=>PoseMatrix(skin,original,actor,i)).ToArray();
                    var inverse=new Matrix4x4[raw.Length];var headWeights=new float[raw.Length];var handWeights=new float[raw.Length];
                    for(int i=0;i<raw.Length;i++)
                    {
                        var w=weights[i];var a=matrices[w.boneIndex0];var b=matrices[w.boneIndex1];var c=matrices[w.boneIndex2];var d=matrices[w.boneIndex3];var blend=new Matrix4x4();
                        for(int v=0;v<16;v++)blend[v]=a[v]*w.weight0+b[v]*w.weight1+c[v]*w.weight2+d[v]*w.weight3;
                        inverse[i]=blend.inverse;headWeights[i]=Weight(w,skin,n=>n=="Head");handWeights[i]=Weight(w,skin,n=>n.Contains("Hand")||n.Contains("Finger")||n.Contains("Thumb"));
                        raw[i]+=inverse[i].MultiplyVector(Morph(posed[i],head,headSize,height,look,headWeights[i],handWeights[i])-posed[i]);
                    }
                    mesh.vertices=raw;
                    // Keep facial animation correct after the sculpt by transforming every shape delta.
                    mesh.ClearBlendShapes();var shapeHashes=new int[raw.Length];var authoredShapes=new List<Vector3[]>();
                    for(int s=0;s<original.blendShapeCount;s++)for(int f=0;f<original.GetBlendShapeFrameCount(s);f++)
                    {
                        var dv=new Vector3[raw.Length];original.GetBlendShapeFrameVertices(s,f,dv,null,null);
                        for(int i=0;i<dv.Length;i++)
                        {
                            unchecked{shapeHashes[i]=shapeHashes[i]*397+Mathf.RoundToInt(dv[i].x*100000)+Mathf.RoundToInt(dv[i].y*100000)*31+Mathf.RoundToInt(dv[i].z*100000)*997;}
                            var delta=inverse[i].inverse.MultiplyVector(dv[i]);
                            dv[i]=inverse[i].MultiplyVector(Morph(posed[i]+delta,head,headSize,height,look,headWeights[i],handWeights[i])-Morph(posed[i],head,headSize,height,look,headWeights[i],handWeights[i]));
                        }
                        mesh.AddBlendShapeFrame(original.GetBlendShapeName(s),original.GetBlendShapeFrameWeight(s,f),dv,null,null);
                        authoredShapes.Add(dv);
                    }
                    bool body=original.vertexCount>20000&&!skin.name.EndsWith("_Wardrobe");
                    if((body||skin.name=="Arda_Wardrobe")&&!mats[0].name.Contains("portable approved palette"))ApplyWardrobePalette(materialList[0],original,look);
                    if(look.name=="Mina"&&skin.name=="Ece_Wardrobe")
                    {
                        var hoodie=materialList[0];hoodie.shader=Shader.Find("YanYana/Approved Wardrobe");
                        string maskPath=Root+"/PlainGarmentRegions.asset";var mask=AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
                        if(!mask){mask=new Texture2D(1,1,TextureFormat.RGBA32,false,true){name="Plain garment region"};mask.SetPixel(0,0,Color.red);mask.Apply();AssetDatabase.CreateAsset(mask,maskPath);}
                        hoodie.SetTexture("_WardrobeRegions",mask);hoodie.SetFloat("_WardrobeMode",2);
                        hoodie.SetFloat("_GreyAmount",0);hoodie.SetFloat("_MaskDebug",0);
                        var colour=Hex(look.top)*.72f;colour.a=1;hoodie.SetColor("_WardrobeColor",colour);EditorUtility.SetDirty(hoodie);
                    }
                    if(skin.name.EndsWith("_Wardrobe"))
                    {
                        for(int m=0;m<mats.Length;m++)
                        {
                            string label=mats[m].name.ToLowerInvariant();
                            if(label.Contains("denim cloth")||label.Contains("skirt hem"))
                            {materialList[m].SetColor("_BaseColor",Hex(look.trousers));EditorUtility.SetDirty(materialList[m]);}
                        }
                    }
                    var groups=Enumerable.Range(0,materialList.Count).Select(i=>new List<int>()).ToArray();
                    var duplicate=new HashSet<string>();int removed=0;
                    float quantize=100000f/Mathf.Max(1,original.bounds.size.magnitude);
                    for(int sub=0;sub<original.subMeshCount;sub++)
                    {
                        var tris=original.GetTriangles(sub);
                        bool dropVest=look.name=="Kemal"&&skin.name.EndsWith("_Wardrobe")&&(mats[sub].name.Contains("knitted")||mats[sub].name.Contains("ribbing"));
                        if(dropVest){removed+=tris.Length/3;continue;}
                        for(int t=0;t<tris.Length;t+=3)
                        {
                            int a=tris[t],b=tris[t+1],c=tris[t+2];var ids=new[]{PointKey(raw[a],quantize)+":"+shapeHashes[a],PointKey(raw[b],quantize)+":"+shapeHashes[b],PointKey(raw[c],quantize)+":"+shapeHashes[c]};Array.Sort(ids,StringComparer.Ordinal);string signature=sub+"/"+string.Join("|",ids);
                            var cross=Vector3.Cross(raw[b]-raw[a],raw[c]-raw[a]);
                            // Teeth, lips and mouth lining can be collapsed only in the neutral pose.
                            bool degenerate=cross.sqrMagnitude<1e-18f&&!authoredShapes.Any(d=>Vector3.Cross(raw[b]+d[b]-raw[a]-d[a],raw[c]+d[c]-raw[a]-d[a]).sqrMagnitude>=1e-18f);
                            if(degenerate||!duplicate.Add(signature)){removed++;continue;}
                            groups[sub].Add(a);groups[sub].Add(b);groups[sub].Add(c);
                        }
                    }
                    // Empty groups are retained to keep all blend-shape and material bindings stable.
                    mesh.subMeshCount=groups.Length;for(int i=0;i<groups.Length;i++)mesh.SetTriangles(groups[i],i,false);
                    mesh.RecalculateNormals();SmoothSeams(mesh);mesh.RecalculateTangents();mesh.RecalculateBounds();
                    if((look.name=="Aylin"&&body)||((look.name=="Ece"||look.name=="Mina")&&skin.name.EndsWith("_Wardrobe")))YanYanaHandSurfaceRepair.Repair(mesh,skin,actor,materialList,folder);
                    // Some workshop children split head and clothed body into two skins.
                    // The actual foot-bearing surface, not the renderer name or vertex count,
                    // determines which mesh receives the cloth/footwear repair.
                    float footHeight=Mathf.Min(actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position).y,actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightFoot).position).y);
                    bool footSurface=posed.Min(p=>p.y)<footHeight+.02f&&posed.Max(p=>p.y)-posed.Min(p=>p.y)>.35f;
                    if(footSurface&&look.name!="Ada"&&look.name!="Efe")
                    {
                        YanYanaSurfaceRepair.Repair(mesh,skin,actor,materialList,folder);
                        // A few quiet leather/canvas colours keep footwear consistent with each outfit.
                        var shoeColour=Color.Lerp(Hex(look.trousers),Hex(look.hair),.38f)*.55f;shoeColour.a=1;
                        materialList[materialList.Count-3].SetColor("_BaseColor",shoeColour);
                    }
                    RecalculatePosedNormals(mesh,skin,actor);
                    RestoreCollapsedShapeNormals(mesh,skin,actor);
                    var authored=Save(mesh,folder+"/"+key+".asset");skin.sharedMesh=null;skin.sharedMesh=authored;skin.sharedMaterials=materialList.ToArray();skin.enabled=record.enabled;
                    EditorUtility.SetDirty(skin);PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                    report.Add(look.name+" / "+skin.name+": "+original.vertexCount+" vertices, "+original.blendShapeCount+" preserved shapes; removed duplicate/degenerate or intersecting garment triangles="+removed);
                }
            }
            File.WriteAllText(Records,JsonUtility.ToJson(manifest,true));
            RefineTextureImports(root);
            StabilizeShading();
            FitHairAccessories();
            int staleOverrides=YanYanaCharacterRefresh.StaleMaterialOverrides(true);
            YanYanaNeighborhoodPortraits.ApplyToCast(root, actorFilter);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            report.Add("Removed obsolete prefab material array overrides="+staleOverrides);
            File.WriteAllLines(Report+"/authoring"+(actorFilter==null?"":"-"+actorFilter)+".txt",report);Debug.Log("CHARACTER_CAST_REFRESHED "+report.Count+" surfaces");
        }
        internal static void RecalculatePosedNormals(Mesh mesh,SkinnedMeshRenderer skin,Transform actor)
        {
            // Inverse-skinned bind geometry can fold at joint blends. Its geometric normals
            // do not describe the visible garment. Derive normals on the authored pose,
            // then take them back through the same weighted bone transform.
            var posed=new Mesh{indexFormat=mesh.indexFormat};
            try
            {
                posed.vertices=YanYanaEditableCharacterExport.EvaluateSurface(skin,mesh).Select(actor.InverseTransformPoint).ToArray();
                posed.triangles=mesh.triangles;posed.RecalculateNormals();SmoothSeams(posed);
                var normals=posed.normals;var weights=mesh.boneWeights;
                var matrices=skin.bones.Select((b,i)=>actor.worldToLocalMatrix*b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
                for(int i=0;i<normals.Length;i++)
                {
                    var w=weights[i];var blend=new Matrix4x4();
                    for(int j=0;j<16;j++)blend[j]=matrices[w.boneIndex0][j]*w.weight0+matrices[w.boneIndex1][j]*w.weight1+matrices[w.boneIndex2][j]*w.weight2+matrices[w.boneIndex3][j]*w.weight3;
                    normals[i]=blend.inverse.MultiplyVector(normals[i]).normalized;
                }
                mesh.normals=normals;mesh.RecalculateTangents();
            }
            finally{UnityEngine.Object.DestroyImmediate(posed);}
        }
        internal static int RestoreCollapsedShapeNormals(Mesh mesh,SkinnedMeshRenderer skin,Transform actor)
        {
            var normals=mesh.normals;var pending=new HashSet<int>(mesh.triangles.Where(i=>normals[i].sqrMagnitude<.5f));int count=pending.Count;
            if(count==0)return 0;var raw=mesh.vertices;var posed=UnityEngine.Object.Instantiate(mesh);
            try
            {
                posed.ClearBlendShapes();
                for(int s=0;s<mesh.blendShapeCount&&pending.Count>0;s++)
                {
                    var delta=new Vector3[raw.Length];mesh.GetBlendShapeFrameVertices(s,mesh.GetBlendShapeFrameCount(s)-1,delta,null,null);
                    posed.vertices=raw.Select((v,i)=>v+delta[i]).ToArray();RecalculatePosedNormals(posed,skin,actor);var calculated=posed.normals;
                    foreach(int i in pending.ToArray())if(calculated[i].sqrMagnitude>.5f){normals[i]=calculated[i];pending.Remove(i);}
                }
                mesh.normals=normals;mesh.RecalculateTangents();
            }
            finally{UnityEngine.Object.DestroyImmediate(posed);}
            return count-pending.Count;
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Fit Hair Accessories")]
        public static void FitHairAccessories()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Leave Play Mode before authoring.");
            var scene=SceneManager.GetActiveScene();
            var root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;
            foreach(Transform actor in root)
            {
                var hats=actor.GetComponentsInChildren<Transform>(true).Where(t=>t.name=="YYWardrobe_NeighborSunHat"&&VisibleBranch(t,actor));
                foreach(var hat in hats)
                {
                    var animator=actor.GetComponentsInChildren<Animator>(true).First(a=>VisibleBranch(a.transform,actor));
                    var head=actor.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.Head).position);
                    var crown=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&VisibleBranch(s.transform,actor))
                        .SelectMany(s=>YanYanaEditableCharacterExport.EvaluateSurface(s)).Select(actor.InverseTransformPoint)
                        .Where(p=>Mathf.Abs(p.x-head.x)<.12f&&Mathf.Abs(p.z-head.z)<.15f).Max(p=>p.y);
                    var brim=hat.GetComponentsInChildren<MeshFilter>().First(f=>f.name=="HatBrim");
                    float brimHeight=brim.sharedMesh.vertices.Select(v=>actor.InverseTransformPoint(brim.transform.TransformPoint(v))).Min(p=>p.y);
                    float adjustment=crown-.08f-brimHeight;
                    if(Mathf.Abs(adjustment)<.0001f)continue;
                    Undo.RecordObject(hat,"Fit hat to authored hairstyle");
                    hat.position+=actor.TransformVector(Vector3.up*adjustment);
                    EditorUtility.SetDirty(hat);PrefabUtility.RecordPrefabInstancePropertyModifications(hat);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
        static void ApplyWardrobePalette(Material material,Mesh mesh,Look look)
        {
            string family=null;
            if(mesh.name.Contains("Komsu")||mesh.name.Contains("Ada"))family="Ada";
            if(mesh.name.Contains("Can")||mesh.name.Contains("Efe"))family="Efe";
            if(mesh.name.Contains("Baba")||mesh.name.Contains("Emre")||mesh.name=="Arda_Wardrobe"||new[]{"Deniz","Kemal","Eren","Ali","Yusuf"}.Contains(look.name))family="Emre";
            if(mesh.name.Contains("Anne")||mesh.name.Contains("Derya")||new[]{"Zeynep","Gul"}.Contains(look.name))family="Derya";
            if(family==null)return;
            var template=AssetDatabase.LoadAssetAtPath<Material>(YanYanaCharacterStyle.Root+"/"+family+"_ClothesAndFace_0.mat");
            material.shader=Shader.Find("YanYana/Approved Wardrobe");
            var sourceTexture=template.GetTexture("_BaseMap");string sourcePath=AssetDatabase.GetAssetPath(sourceTexture);
            string quietPath=Root+"/Textures/"+Path.GetFileNameWithoutExtension(sourcePath)+"_"+AssetDatabase.AssetPathToGUID(sourcePath).Substring(0,8)+Path.GetExtension(sourcePath);
            var quietTexture=AssetDatabase.LoadAssetAtPath<Texture>(quietPath);var baseTexture=quietTexture?quietTexture:sourceTexture;
            material.SetTexture("_BaseMap",baseTexture);material.SetTexture("_MainTex",baseTexture);
            var semantic=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"/RegionMasks/"+family+"_SemanticRegions.png");
            material.SetTexture("_WardrobeRegions",semantic?semantic:AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/YanYana/Art/Textures/"+family+"_WardrobeRegions.png"));
            material.SetColor("_WardrobeColor",Hex(look.top));material.SetFloat("_WardrobeMode",(semantic?10:0)+(family=="Ada"?3:family=="Efe"?4:family=="Derya"?1:0));
            material.SetFloat("_GreyAmount",1);material.SetColor("_GreyColor",Hex(look.hair));material.SetFloat("_MaskDebug",0);
            EditorUtility.SetDirty(material);
        }
        [MenuItem("Tools/Yan Yana/Art/Character Refresh/Refine Semantic Palettes")]
        public static void RefineSemanticPalettes()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode required");
            foreach(string path in AssetDatabase.FindAssets("t:Texture2D",new[]{Root+"/RegionMasks"}).Select(AssetDatabase.GUIDToAssetPath))
            {var importer=(TextureImporter)AssetImporter.GetAtPath(path);importer.sRGBTexture=false;importer.mipmapEnabled=true;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.maxTextureSize=2048;importer.filterMode=FilterMode.Trilinear;importer.SaveAndReimport();}
            var manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(Records));var root=SceneManager.GetActiveScene().GetRootGameObjects().First(g=>g.name.StartsWith("03 Karakterler")).transform;
            foreach(Transform actor in root)
            {
                var look=Looks.FirstOrDefault(l=>l.name==Identity(actor.name));if(look==null||look.name=="Idil"||look.name=="Bora")continue;
                foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s=>s.enabled&&VisibleBranch(s.transform,actor)))
                {
                    var source=manifest.sources.FirstOrDefault(s=>s.actor==actor.name&&s.renderer==AnimationUtility.CalculateTransformPath(skin.transform,actor));if(source==null)continue;var original=Resolve<Mesh>(source.mesh);
                    if((original.vertexCount>20000&&!skin.name.EndsWith("_Wardrobe"))||skin.name=="Arda_Wardrobe")ApplyWardrobePalette(skin.sharedMaterials[0],original,look);
                }
            }
            AssetDatabase.SaveAssets();
        }
        static void InstallBackgroundChildren(Transform root)
        {
            // These residents have no hand-contact scenes. Keep their existing story roots
            // and retain the old visual as an inactive, recoverable prefab override.
            foreach(var spec in new[]{(name:"Mina",source:"Ece",height:1.17f),(name:"Umut",source:"Arda",height:1.24f)})
            {
                var actor=root.Cast<Transform>().First(t=>Identity(t.name)==spec.name);
                if(actor.Find("Cast visual"))continue;
                var old=actor.Find("Visual");if(!old)throw new InvalidOperationException(spec.name+": expected visual missing");
                var oldAnimator=old.GetComponent<Animator>();
                var visual=(GameObject)PrefabUtility.InstantiatePrefab(YanYanaResidentWorkshop.Prefab(spec.source),actor);
                visual.name="Cast visual";visual.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);visual.transform.localScale=Vector3.one;
                var animator=visual.GetComponent<Animator>();animator.runtimeAnimatorController=oldAnimator.runtimeAnimatorController;animator.Rebind();animator.Update(0);
                var points=visual.GetComponentsInChildren<SkinnedMeshRenderer>().SelectMany(s=>YanYanaEditableCharacterExport.EvaluateSurface(s)).Select(actor.InverseTransformPoint).ToArray();
                float factor=spec.height/(points.Max(v=>v.y)-points.Min(v=>v.y));visual.transform.localScale=Vector3.one*factor;
                visual.transform.localPosition=Vector3.up*(.004f-points.Min(v=>v.y)*factor);
                old.gameObject.SetActive(false);PrefabUtility.RecordPrefabInstancePropertyModifications(old.gameObject);
                EditorUtility.SetDirty(visual);PrefabUtility.RecordPrefabInstancePropertyModifications(visual.transform);PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            }
        }
        static void RefineTextureImports(Transform root)
        {
            string folder=Root+"/Textures";Directory.CreateDirectory(folder);
            var materials=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(s=>s.sharedMaterials).Where(m=>m&&AssetDatabase.GetAssetPath(m).StartsWith(Root)).Distinct().ToArray();
            var copies=new Dictionary<Texture,Texture>();
            foreach(var material in materials)
            {
                if(!material.HasProperty("_BaseMap"))continue;var texture=material.GetTexture("_BaseMap");if(!texture)continue;
                if(!copies.TryGetValue(texture,out var clean))
                {
                    string source=AssetDatabase.GetAssetPath(texture);string destination=source.StartsWith(folder)?source:folder+"/"+Path.GetFileNameWithoutExtension(source)+"_"+AssetDatabase.AssetPathToGUID(source).Substring(0,8)+Path.GetExtension(source);
                    if(source!=destination&&!File.Exists(destination)&&!AssetDatabase.CopyAsset(source,destination))throw new IOException(source);
                    var importer=(TextureImporter)AssetImporter.GetAtPath(destination);
                    importer.maxTextureSize=1024;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.mipmapEnabled=true;importer.mipmapFilter=TextureImporterMipFilter.BoxFilter;importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=4;importer.mipMapBias=.25f;
                    importer.SaveAndReimport();clean=AssetDatabase.LoadAssetAtPath<Texture>(destination);copies.Add(texture,clean);
                }
                material.SetTexture("_BaseMap",clean);if(material.HasProperty("_MainTex"))material.SetTexture("_MainTex",clean);EditorUtility.SetDirty(material);
            }
        }
        internal static void SmoothSeams(Mesh mesh)
        {
            var vertices=mesh.vertices;var normals=mesh.normals;float q=1000000/Mathf.Max(1,mesh.bounds.size.magnitude);var bins=new Dictionary<string,List<int>>();
            for(int i=0;i<vertices.Length;i++){string key=PointKey(vertices[i],q);if(!bins.TryGetValue(key,out var b)){b=new List<int>();bins.Add(key,b);}b.Add(i);}
            var smooth=(Vector3[])normals.Clone();
            foreach(var bucket in bins.Values)foreach(int i in bucket){var n=Vector3.zero;foreach(int j in bucket)if(Vector3.Dot(normals[i],normals[j])>.5f)n+=normals[j];if(n.sqrMagnitude>0)smooth[i]=n.normalized;}
            mesh.normals=smooth;
        }
        static void StabilizeShading()
        {
            // Interleaved AO is deterministic. Blue-noise AO visibly crawls in close-ups without temporal accumulation.
            var renderer=AssetDatabase.LoadAssetAtPath<ScriptableRendererData>("Assets/Settings/PC_Renderer.asset");
            foreach(var feature in renderer.rendererFeatures.Where(f=>f&&f.GetType().Name=="ScreenSpaceAmbientOcclusion"))
            {
                var so=new SerializedObject(feature);so.FindProperty("m_Settings.AOMethod").intValue=1;so.FindProperty("m_Settings.Samples").intValue=0;so.FindProperty("m_Settings.BlurQuality").intValue=0;so.FindProperty("m_Settings.Intensity").floatValue=.32f;so.FindProperty("m_Settings.Radius").floatValue=.18f;so.ApplyModifiedPropertiesWithoutUndo();EditorUtility.SetDirty(feature);
            }
            var camera=Camera.main;if(camera){var data=camera.GetUniversalAdditionalCameraData();data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;data.antialiasingQuality=AntialiasingQuality.High;EditorUtility.SetDirty(data);}
        }
    }
}
