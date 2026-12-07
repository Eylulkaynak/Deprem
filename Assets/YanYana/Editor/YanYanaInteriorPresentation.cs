// Editor authoring only. The saved scene owns the camera and interaction presentation.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static class YanYanaInteriorPresentation
    {
        const string Evidence = "ClientExports/YanYana/InteriorReview";
        static T[] All<T>() where T : UnityEngine.Object => UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        static Transform Find(string name) => All<Transform>().Single(t => t.name == name);
        static object Constant(ValueInput input) => input.hasValidConnection && input.connection.source.unit is Literal literal ? literal.value : input.unit.defaultValues.TryGetValue(input.key,out var value) ? value : null;
        static void Hide(Transform root)
        {
            foreach(var r in root.GetComponentsInChildren<Renderer>(true)) { Undo.RecordObject(r,"Replace preparation prop surface"); r.enabled=false; }
        }
        static Transform Model(string name, Transform parent, Vector3 position, Quaternion? rotation = null)
        {
            var old=parent.Find("Art · " + name); if(old) Undo.DestroyObjectImmediate(old.gameObject);
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/YanYana/Art/Models/Crafted"+name+".fbx");
            if(!asset) throw new InvalidOperationException("Missing crafted prop: "+name);
            // A one-mesh FBX stores its unit/axis conversion on its root Transform.
            // Keep that imported Transform intact beneath a scene-owned placement root.
            var go=new GameObject("Art · "+name);Undo.RegisterCreatedObjectUndo(go,"Author crafted preparation props");
            PrefabUtility.InstantiatePrefab(asset,go.transform);
            go.transform.SetPositionAndRotation(position,rotation??Quaternion.identity);go.transform.localScale=Vector3.one;
            go.transform.SetParent(parent,true);
            foreach(var r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterials=r.sharedMaterials.Select(m => AssetDatabase.LoadAssetAtPath<Material>("Assets/YanYana/Art/Materials/"+m.name.Split('.')[0]+".mat") ?? m).ToArray();
            return go.transform;
        }
        static Bounds VisibleBounds(Transform root)
        {
            var renderers=root.GetComponentsInChildren<Renderer>(true).Where(r=>r.enabled).ToArray();
            var bounds=renderers[0].bounds;foreach(var r in renderers.Skip(1))bounds.Encapsulate(r.bounds);return bounds;
        }
        static void PackedDevice(string key)
        {
            var item=Find("Yerleşim · "+key);var pad=item.Find("Yumuşak eşya altlığı").GetComponent<Renderer>().bounds;
            Hide(item);var previous=item.Find("Art · PackedDevice");if(previous)Undo.DestroyObjectImmediate(previous.gameObject);
            var root=new GameObject("Art · PackedDevice").transform;Undo.RegisterCreatedObjectUndo(root.gameObject,"Keep packed equipment visually consistent");
            root.SetParent(item,false);root.SetPositionAndRotation(item.position,Quaternion.identity);
            if(key=="Radio")
            {
                Model("RadioPackedBody",root,root.position);Model("RadioDial",root,root.position+new Vector3(.094f,.04f,0));root.rotation=Quaternion.Euler(0,180,0);
            }
            else
            {
                Model("FlashlightGrip",root,root.position);
                Model("FlashlightHead",root,root.position+new Vector3(0,.031f,.19f));
                Model("FlashlightLid",root,root.position+new Vector3(0,.06f,-.018f));
                Model("FlashlightSwitch",root,root.position+new Vector3(0,.118f,.163f));
            }
            var b=VisibleBounds(root);float fit=Mathf.Min((pad.size.x-.005f)/b.size.x,(pad.size.z-.005f)/b.size.z,.12f/b.size.y);
            root.localScale*=fit;b=VisibleBounds(root);root.position+=new Vector3(pad.center.x-b.center.x,pad.max.y+.001f-b.min.y,pad.center.z-b.center.z);
        }

        [MenuItem("Tools/Yan Yana/Art/Author Interior Preparation Presentation")]
        public static void Author()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path!=YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Open Adventure in Edit mode.");
            var radio=Find("Radyonun bütün çalışma parçaları");
            Hide(radio);
            Model("RadioBody",radio,Find("Radyonun ayar yüzü").position);
            var dial=Find("Frekans düğmesi"); Model("RadioDial",dial,dial.position);
            foreach(string name in new[]{"Frekans göstergesi","Yayın netleşti"}) Find(name).GetComponent<Renderer>().enabled=true;
            var needle=Find("Frekans göstergesi");Undo.RecordObject(needle,"Slim radio frequency marker");needle.localScale=new Vector3(.004f,.003f,.028f);
            var marker=needle.Find("Art · Frekans ibresi");
            if(!marker){var go=new GameObject("Art · Frekans ibresi",typeof(MeshFilter),typeof(MeshRenderer));Undo.RegisterCreatedObjectUndo(go,"Keep the moving tuning needle above the window");marker=go.transform;marker.SetParent(needle,false);}
            marker.localPosition=Vector3.up*4;marker.GetComponent<MeshFilter>().sharedMesh=needle.GetComponent<MeshFilter>().sharedMesh;
            marker.GetComponent<Renderer>().sharedMaterial=needle.GetComponent<Renderer>().sharedMaterial;marker.GetComponent<Renderer>().enabled=true;needle.GetComponent<Renderer>().enabled=false;

            var mechanism=Find("Fenerin pil yuvası ve gerçek anahtarı");
            foreach(var child in mechanism.Cast<Transform>().ToArray())
                if(child.name=="Gövde tabanı" || child.name=="Gövde kenarı" || child.name=="Lamba başlığı" || child.name=="Mercek" || child.name.StartsWith("Fenerin kauçuk")) Hide(child);
            Model("FlashlightGrip",mechanism,mechanism.position);
            var head=mechanism.Cast<Transform>().Single(t=>t.name=="Lamba başlığı");
            Model("FlashlightHead",mechanism,head.position+Vector3.forward*.012f);
            foreach(var pair in new[]{("Kaydırılabilir pil kapağı","FlashlightLid"),("Gerçek açma anahtarı","FlashlightSwitch"),("AA pil 1","Battery"),("AA pil 2","Battery")})
            {
                var root=Find(pair.Item1);Hide(root);Model(pair.Item2,root,root.position);
            }

            var bag=Find("PackingBagShell");Hide(bag);Hide(Find("Çantanın alt dolgusu"));Hide(Find("Çanta içi"));
            Model("PackingBag",bag,bag.position);
            var lining=AssetDatabase.LoadAssetAtPath<Material>("Assets/YanYana/Art/Materials/YY_cream.mat");
            foreach(var tile in Find("Çantanın gerçek yerleşim alanı").Cast<Transform>().Where(t=>t.name.StartsWith("Kumaş bölme ")))
            {
                Undo.RecordObjects(new UnityEngine.Object[]{tile,tile.GetComponent<Renderer>()},"Sew the packing grid into the lining");
                tile.GetComponent<Renderer>().enabled=false;
            }
            foreach(var pair in new[]{("BackpackTrialFront","BagFront"),("BackpackTrialBack","BagBack")})
            {
                var root=Find(pair.Item1);Hide(root);Model(pair.Item2,root,root.position);
            }
            var zipper=Find("Çantanın sürüklenen fermuarı");Hide(zipper);Model("BagZipper",zipper,zipper.position);
            PackedDevice("Radio");PackedDevice("Flashlight");
            // A solid full-shelf picking box must not cover the first-aid pouch on its open shelf.
            var shelf=Find("Hazırlanabilir raf");var shelfHit=shelf.GetComponent<BoxCollider>();
            Undo.RecordObject(shelfHit,"Leave the first aid shelf reachable");
            var shelfBounds=shelfHit.bounds;var aid=Find("Odada bulunacak · FirstAid").GetComponent<Collider>().bounds;
            var maxHeight=Mathf.Min(shelfBounds.max.y,aid.min.y-.035f);
            var low=shelf.InverseTransformPoint(new Vector3(shelfBounds.center.x,shelfBounds.min.y,shelfBounds.center.z));
            var high=shelf.InverseTransformPoint(new Vector3(shelfBounds.center.x,maxHeight,shelfBounds.center.z));
            shelfHit.center=new Vector3(shelfHit.center.x,(low.y+high.y)*.5f,shelfHit.center.z);shelfHit.size=new Vector3(shelfHit.size.x,Mathf.Abs(high.y-low.y),shelfHit.size.z);
            var course=Find("Efe’nin minder geçidi").gameObject;
            var flow=SceneManager.GetActiveScene().GetRootGameObjects().Single(o=>o.name.StartsWith("01 Akış"));
            foreach(var machine in All<ScriptMachine>().Where(m=>m.graph!=null&&!m.graph.variables.IsDefined("InteriorCourseV1")))
            {
                var calls=machine.graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="SetActive"&&Constant(u.target) as GameObject==course).ToArray();
                if(calls.Length==0)continue;
                Undo.RecordObject(machine,"Clear the finished carrying course from preparation");var graph=new YanYanaGraphAuthor(machine);
                foreach(var call in calls)
                {
                    var input=call.inputParameters[0];object previous=input.hasValidConnection?(object)input.connection.source:call.defaultValues[input.key];
                    if(input.hasValidConnection)machine.graph.valueConnections.Remove(input.connection);
                    graph.Bind(input,graph.Binary<And>(previous,graph.Binary<Equal>(graph.Var("IntroDone",flow),0)));
                }
                machine.graph.variables.Set("InteriorCourseV1",true);graph.Dirty();
            }
            YanYanaHomeFraming.Author();
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            Preview();YanYanaPreparationPolish.CaptureViews("crafted");
        }

        [MenuItem("Tools/Yan Yana/QA/Preview Interior Camera Candidates")]
        public static void Preview()
        {
            Directory.CreateDirectory(Evidence);
            var camera = Camera.main;
            var position = camera.transform.position; var rotation = camera.transform.rotation;
            var target = camera.targetTexture; var active = RenderTexture.active;
            bool ortho = camera.orthographic; float fov = camera.fieldOfView; float aspect = camera.aspect;
            var rt = RenderTexture.GetTemporary(540, 960, 24);
            try
            {
                int i = 0;
                foreach (float x in new[]{0f, 1.75f, -1.6f})
                {
                    camera.transform.SetPositionAndRotation(new Vector3(x, 5.6f, -2.85f), Quaternion.Euler(65,0,0));
                    camera.orthographic = false; camera.fieldOfView = 58; camera.aspect = 9f/16f;
                    camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
                    var png = new Texture2D(540,960,TextureFormat.RGB24,false);
                    png.ReadPixels(new Rect(0,0,540,960),0,0); png.Apply();
                    File.WriteAllBytes(Evidence + "/candidate-" + i++ + ".png",png.EncodeToPNG());
                    UnityEngine.Object.DestroyImmediate(png);
                }
                var roots = new[]{"Fenerin pil yuvası ve gerçek anahtarı","Kaydırılabilir pil kapağı","AA pil 1","Gerçek açma anahtarı","Radyonun bütün çalışma parçaları","Çantanın gerçek yerleşim alanı","Çantanın kapanan dış yüzü"};
                File.WriteAllLines(Evidence + "/prop-transforms.txt", roots.SelectMany(n => Find(n).GetComponentsInChildren<Transform>(true)).Select(t =>
                {
                    var r=t.GetComponent<Renderer>(); var b=r ? r.bounds : new Bounds();
                    return t.name + " | pos " + t.position.ToString("F4") + " | rot " + t.eulerAngles.ToString("F2") + " | scale " + t.lossyScale.ToString("F4") + (r ? " | bounds " + b.center.ToString("F4") + " / " + b.size.ToString("F4") + " | visible " + r.enabled : "");
                }));
            }
            finally
            {
                camera.transform.SetPositionAndRotation(position,rotation); camera.orthographic=ortho; camera.fieldOfView=fov; camera.aspect=aspect;
                camera.targetTexture=target; RenderTexture.active=active; RenderTexture.ReleaseTemporary(rt);
            }
        }
    }
}
