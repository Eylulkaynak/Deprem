using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace YanYana.Editor
{
    // All mesh bindings, contact positions and input graphs are saved in the scene.
    internal static class YanYanaPackingArt
    {
        const string Art = "Assets/YanYana/Art/";
        const string Model = Art + "Models/FamilyPackingKit.fbx";
        const string Prefix = "Kanvas · ";
        internal static readonly (string key,int width,int depth)[] Supplies = {
            ("Water",1,3),("Radio",3,2),("Flashlight",1,2),("FirstAid",2,2),("Blanket",2,2),
            ("Food",2,1),("FamilyCard",1,1),("Whistle",1,1),("ComfortFox",1,2)
        };

        internal sealed class Kit
        {
            readonly Dictionary<string,MeshFilter> parts;
            readonly Material material;

            internal Kit(string modelPath=Model)
            {
                const string path=Art+"Materials/YY_FamilyPackingPrint.mat";
                var print=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Textures/FamilyPackingPrint.png");
                if (!print) throw new InvalidOperationException("The family packing print is missing.");
                material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material)
                {
                    material=new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(material,path);
                }
                if (material.GetTexture("_BaseMap")!=print || !Mathf.Approximately(material.GetFloat("_Smoothness"),.19f))
                {
                    material.SetTexture("_BaseMap",print);material.SetColor("_BaseColor",Color.white);
                    material.SetFloat("_Smoothness",.19f);material.SetFloat("_Metallic",0);
                    EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);
                }
                var importer=(ModelImporter)AssetImporter.GetAtPath(modelPath);
                var id=new AssetImporter.SourceAssetIdentifier(typeof(Material),"YY_FamilyPackingPrint");
                if (!importer.GetExternalObjectMap().TryGetValue(id,out var assigned) || assigned!=material)
                {
                    importer.AddRemap(id,material);importer.importAnimation=false;importer.SaveAndReimport();
                }
                parts=AssetDatabase.LoadAssetAtPath<GameObject>(modelPath).GetComponentsInChildren<MeshFilter>(true).ToDictionary(m=>m.name);
            }

            internal MeshRenderer Mesh(Transform parent,string part,Vector3 where,Quaternion orientation)
            {
                var source=parts[part];
                var t=parent.Find(Prefix+part);
                if (!t)
                {
                    t=new GameObject(Prefix+part,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                    t.SetParent(parent,false);
                }
                t.gameObject.layer=2;
                t.SetPositionAndRotation(where,orientation*source.transform.rotation);
                // Several original props have the FBX axis conversion or nonuniform table dimensions on their roots.
                var local=t.localRotation;var size=source.transform.lossyScale;
                t.localScale=new Vector3(size.x/parent.TransformVector(local*Vector3.right).magnitude,
                    size.y/parent.TransformVector(local*Vector3.up).magnitude,size.z/parent.TransformVector(local*Vector3.forward).magnitude);
                t.GetComponent<MeshFilter>().sharedMesh=source.sharedMesh;
                var r=t.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.enabled=true;
                return r;
            }

            internal MeshRenderer Fit(Transform parent,string part,Vector3 baseCenter,Vector3 limit,Quaternion rotation)
            {
                var r=Mesh(parent,part,baseCenter,rotation);var b=r.bounds;
                r.transform.localScale*=Mathf.Min(limit.x/b.size.x,limit.y/b.size.y,limit.z/b.size.z);
                b=r.bounds;r.transform.position+=baseCenter-new Vector3(b.center.x,b.min.y,b.center.z);
                return r;
            }
        }

        static MeshRenderer[] Originals(Transform parent)
        {
            return parent.GetComponentsInChildren<MeshRenderer>(true).Where(r=>!r.name.StartsWith(Prefix,StringComparison.Ordinal)).ToArray();
        }

        static void Hide(IEnumerable<MeshRenderer> renderers)
        {
            foreach(var r in renderers.Where(r=>r.enabled))
            {
                r.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(r);EditorUtility.SetDirty(r);
            }
        }

        static Bounds BoundsOf(IEnumerable<MeshRenderer> renderers)
        {
            var list=renderers.ToArray();var b=list[0].bounds;
            foreach(var r in list.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        static Quaternion DisplayAngle(string key)
        {
            var upright=Quaternion.AngleAxis(180,Vector3.up)*Quaternion.AngleAxis(90,Vector3.right);
            switch(key)
            {
                case "ComfortFox": case "FirstAid": case "Water": return upright;
                case "Food": return upright*Quaternion.AngleAxis(-90,Vector3.up);
                default:return Quaternion.identity;
            }
        }

        static void ReplaceRoomSupply(Kit kit,Transform owner,string key)
        {
            var old=Originals(owner);
            var b=BoundsOf(old);Hide(old);
            var limit=b.size;
            // A folded blanket can lie across the sofa in either direction.
            var rot=key=="Blanket" && limit.z>limit.x ? Quaternion.AngleAxis(90,Vector3.up) : DisplayAngle(key);
            kit.Fit(owner,key,new Vector3(b.center.x,b.min.y,b.center.z),limit+new Vector3(0,.002f,0),rot);
        }

        static void DressInspection(Kit kit,Transform owner,string key,bool opened)
        {
            var old=Originals(owner);
            var body=old.Single(r=>r.name==(key=="Water"?"Bottle":"Food")).bounds;
            if(key=="Water" && !opened) body.Encapsulate(old.Single(r=>r.name=="Cap").bounds);
            if(key=="Water" && opened) body.Encapsulate(old.Single(r=>r.name=="ExposedBottleMouth").bounds);
            // The opened bottle's detached cap is a distinct object on the worktop.
            Hide(old.Where(r=>!(opened && key=="Water" && r.name=="Cap")));
            var rot=key=="Food" ? Quaternion.AngleAxis(180,Vector3.up)*Quaternion.AngleAxis(90,Vector3.right) : DisplayAngle(key);
            var r=kit.Mesh(owner,key+(opened?"Open":""),body.center,rot);
            r.transform.localScale*=key=="Food" ? .253f/r.bounds.size.x : body.size.y/r.bounds.size.y;
            var visible=r.bounds;
            r.transform.position+=new Vector3(body.center.x-visible.center.x,body.min.y-visible.min.y,body.center.z-visible.center.z);
        }

        [MenuItem("Tools/Yan Yana/Art/Prepare the Family Packing Table")]
        public static void ApplyBatch()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Edit mode required.");
            var scene=EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);
            var nodes=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToLookup(t=>t.name);
            Transform Find(string name)=>nodes[name].Single();
            Dress(scene.GetRootGameObjects().Single(go=>go.name.StartsWith("01 Akış")),Find);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Saving the packing table failed.");
            AssetDatabase.SaveAssets();
            Debug.Log("Family packing table saved with nine supplies and placement feedback.");
        }

        internal static void Dress(GameObject flow,Func<string,Transform> find)
        {
            var kit=new Kit();var none=Quaternion.identity;
            var facing=Quaternion.AngleAxis(180,Vector3.up);
            var first=find("Kumaş bölme 0 0").GetComponent<Renderer>().bounds;
            var last=find("Kumaş bölme 4 5").GetComponent<Renderer>().bounds;
            var middle=(first.center+last.center)*.5f;
            var interior=find("Çantanın gerçek yerleşim alanı");
            Hide(Originals(interior));
            kit.Mesh(interior,"OpenBag",new Vector3(middle.x,first.max.y-.018f,middle.z),facing);
            var cloth=find("Düzenleme bezi");var panel=cloth.GetComponent<MeshRenderer>().bounds;
            Hide(new[]{cloth.GetComponent<MeshRenderer>()});
            kit.Mesh(cloth,"SortingCloth",new Vector3(panel.center.x,panel.max.y-.009f,panel.center.z),none);
            foreach(var s in Supplies)
            {
                var item=find("Yerleşim · "+s.key);
                var pad=item.Find("Yumuşak eşya altlığı").GetComponent<MeshRenderer>().bounds;
                Hide(Originals(item));
                float bottom=pad.min.y+.0006f;
                kit.Fit(item,s.key,new Vector3(pad.center.x,bottom,pad.center.z),
                    new Vector3(s.width*.095f-.007f,.105f,s.depth*.095f-.007f),facing);
                var hit=item.GetComponent<BoxCollider>();
                // A shared picking plane keeps the blanket's handle from intercepting the next row.
                hit.center=item.InverseTransformPoint(new Vector3(pad.center.x,bottom+.040f,pad.center.z));
                hit.size=new Vector3(pad.size.x,.016f,pad.size.z);
                var print=find("Beze basılı · "+s.key);
                Hide(Originals(print));
                var stamp=kit.Mesh(print,"Stamp"+s.key,new Vector3(item.position.x,panel.max.y+.001f,item.position.z),facing);
                stamp.shadowCastingMode=ShadowCastingMode.Off;stamp.receiveShadows=false;
                if(s.key!="Radio" && s.key!="Flashlight") ReplaceRoomSupply(kit,find("Odada bulunacak · "+s.key),s.key);
            }
            foreach(string key in new[]{"Water","Food"})for(int i=0;i<2;i++) DressInspection(kit,find("İncelenen "+key+" "+i),key,i==0);
            var clasp=find("Çantayı kapatma tokası");var tab=clasp.GetComponent<MeshRenderer>().bounds;
            Hide(new[]{clasp.GetComponent<MeshRenderer>()});
            kit.Fit(clasp,"ClosePull",new Vector3(tab.center.x,tab.min.y,tab.center.z),new Vector3(.063f,.042f,.095f),facing);
            var front=find("BackpackTrialFront");Hide(Originals(front));kit.Mesh(front,"ClosedBag",front.position,none);
            var lid=find("Çantanın kapanan dış yüzü");var closed=Originals(lid);var bounds=BoundsOf(closed);Hide(closed);
            kit.Fit(lid,"ClosedBag",new Vector3(bounds.center.x,bounds.min.y,bounds.center.z),bounds.size,none);
            var worn=find("Ada’nın hazırlayıp taşıdığı çanta");
            var outer=Originals(worn).Where(r=>r.name!="PaddedBack" && !r.name.StartsWith("PaddedStrap")).ToArray();
            var wornBox=BoundsOf(outer);Hide(outer);
            kit.Fit(worn,"ClosedBag",new Vector3(wornBox.center.x,wornBox.min.y,wornBox.center.z),wornBox.size,
                Quaternion.AngleAxis(-90,Vector3.right)*Quaternion.AngleAxis(180,Vector3.up));
            var shot=find("Yakından incele · bag").GetComponent<CinemachineCamera>();
            var angle=Quaternion.Euler(32f,2f,0);
            var focus=new Vector3(middle.x,panel.max.y+.043f,middle.z-.69f);
            shot.transform.SetPositionAndRotation(focus-angle*Vector3.forward*3.22f,angle);
            var lens=shot.Lens;lens.FieldOfView=34;shot.Lens=lens;
            YanYanaMotionPresentationAuthoring.PatchLens(flow,shot,34);EditorUtility.SetDirty(shot);
            YanYanaPackingFeedback.Apply(flow,find,kit,first);
        }
    }
}
