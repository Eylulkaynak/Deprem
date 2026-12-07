using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace YanYana.Editor
{
    // All meshes, materials and interaction bindings are authored into the Unity project in Edit mode.
    internal static class YanYanaActivityPresentation
    {
        internal const string RendererPath = "Assets/YanYana/Art/YanYanaDayRenderer.asset";
        const string LibraryPath = "Assets/YanYana/Art/YanYanaWorkshop.asset";
        const string Illustrations = "Assets/LearningApp/Resources/LearningApp/";
        static readonly (string key,string art)[] Supplies = {
            ("Water","FieldItems/item-water"),("Radio","FieldItems/item-radio"),("Flashlight","FieldItems/item-flashlight"),
            ("FirstAid","FieldItems/item-first-aid"),("Blanket","FieldItems/item-blanket"),("Food","FieldItems/item-snack"),
            ("FamilyCard","Art/item-meet-family"),("Whistle","FieldItems/item-whistle"),("ComfortFox","FieldItems/item-toy")
        };
        static Dictionary<string,UnityEngine.Object> library;

        static Color Paint(string hex)
        {
            if (!UnityEngine.ColorUtility.TryParseHtmlString("#"+hex,out var colour)) throw new ArgumentException(hex);
            return colour;
        }

        internal static int ConfigureDaylight(Camera camera)
        {
            var sun = camera.transform.parent.GetComponentsInChildren<Light>(true).Single(l => l.name == "Ada ışığı");
            sun.color = Paint("FFF7ED"); sun.intensity = 1.43f; sun.shadowStrength = .65f;
            sun.shadows = LightShadows.Hard;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Paint("D5E9FA"); RenderSettings.ambientEquatorColor = Paint("DEE7E8");
            RenderSettings.ambientGroundColor = Paint("ACBFCA"); RenderSettings.ambientIntensity = .99f;
            RenderSettings.fogColor = camera.backgroundColor = Paint("DAEEF8");
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/YanYana/Art/YanYanaColor.asset");
            profile.TryGet<Tonemapping>(out var tone); tone.mode.Override(TonemappingMode.Neutral);
            if (!profile.TryGet<ColorAdjustments>(out var grade))
            {
                grade = profile.Add<ColorAdjustments>(); AssetDatabase.AddObjectToAsset(grade,profile);
            }
            grade.postExposure.Override(.14f); grade.saturation.Override(16f); grade.contrast.Override(5f);
            EditorUtility.SetDirty(grade); EditorUtility.SetDirty(tone); EditorUtility.SetDirty(profile);

            // Only this scene's camera selects this renderer. Other games keep their own ink and contact shadows.
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (!renderer)
            {
                if (!AssetDatabase.CopyAsset("Assets/Story/Generated/AidDesk/AidDeskInkRenderer.asset",RendererPath))
                    throw new InvalidOperationException("Cannot create the daylight renderer.");
                renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            }
            library = null;
            ConfigureCartoonOutline(renderer);
            foreach (var ao in renderer.rendererFeatures.Where(f => f && f.name == "Courtyard contact shadows"))
            { ao.SetActive(false); EditorUtility.SetDirty(ao); }
            renderer.SetDirty(); EditorUtility.SetDirty(renderer);
            foreach (var name in new[]{"Mobile_RPAsset","PC_RPAsset"})
            {
                var pipeline = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/"+name+".asset"));
                var list = pipeline.FindProperty("m_RendererDataList");
                if (Enumerable.Range(0,list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == renderer)) continue;
                int slot = list.arraySize++; list.GetArrayElementAtIndex(slot).objectReferenceValue = renderer;
                pipeline.ApplyModifiedPropertiesWithoutUndo();
            }
            var scene = camera.gameObject.scene;
            foreach (var machine in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ScriptMachine>(true)))
            {
                if (machine.graph == null) continue;
                foreach (var set in machine.graph.units.OfType<SetMember>().Where(s => s.member.name == "intensity" && Constant(s.target) as Light == sun))
                {
                    if (!(Constant(set.input) is float old)) continue;
                    float next = Mathf.Approximately(old,1.05f) ? 1.43f : Mathf.Approximately(old,.58f) ? .99f : Mathf.Approximately(old,.43f) ? .86f : old;
                    if (old == next) continue;
                    if (set.input.hasValidConnection) ((Literal)set.input.connection.source.unit).value = next;
                    else set.defaultValues[set.input.key] = next;
                    EditorUtility.SetDirty(machine);
                }
            }
            return YanYanaScenePolish.InkSlot();
        }

        [MenuItem("Tools/Yan Yana/Art/Apply Cartoon Outline")]
        public static void ApplyCartoonOutline()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            ConfigureCartoonOutline(renderer);
            AssetDatabase.SaveAssetIfDirty(AssetDatabase.LoadMainAssetAtPath(LibraryPath));
            AssetDatabase.SaveAssetIfDirty(renderer);
        }

        static void ConfigureCartoonOutline(UniversalRendererData renderer)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/YanYana/Art/Shaders/CartoonOutline.shader");
            if (!shader || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("The Yan Yana cartoon outline shader could not be loaded.");
            LoadLibrary();
            var contour = renderer.rendererFeatures.OfType<FullScreenPassRendererFeature>().Single(f => f.name == "Contour Ink");
            var ink = GetMaterial("Daylight outline", shader);
            ink.shader = shader;
            ink.SetColor("_InkColor", Color.black);
            ink.SetFloat("_Width", 4.8f);
            ink.SetFloat("_Crease", .90f);
            contour.passMaterial = ink;
            contour.fetchColorBuffer = false;
            contour.requirements = ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal;
            contour.SetActive(true);
            EditorUtility.SetDirty(ink);
            EditorUtility.SetDirty(contour);
            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
        }

        internal static object Constant(ValueInput port)
        {
            if (port == null) return null;
            if (port.hasValidConnection) return (port.connection.source.unit as Literal)?.value;
            return port.unit.defaultValues.TryGetValue(port.key,out var value) ? value : null;
        }

        static void LoadLibrary()
        {
            if (library != null) return;
            var baseMaterial = AssetDatabase.LoadAssetAtPath<Material>(LibraryPath);
            if (!baseMaterial)
            {
                baseMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name="YanYanaWorkshop" };
                baseMaterial.SetColor("_BaseColor",Paint("F8F3E6")); baseMaterial.SetFloat("_Smoothness",.18f);
                AssetDatabase.CreateAsset(baseMaterial,LibraryPath);
            }
            library = AssetDatabase.LoadAllAssetsAtPath(LibraryPath).Where(a => a).ToDictionary(a => a.name);
        }
        static Material GetMaterial(string name,Shader shader)
        {
            if (library.TryGetValue(name,out var stored)) return (Material)stored;
            var material = new Material(shader) { name=name };
            AssetDatabase.AddObjectToAsset(material,LibraryPath); library.Add(name,material); return material;
        }
        static Material Swatch(string name,string srgb)
        {
            var m = GetMaterial(name,Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor",Paint(srgb)); m.SetFloat("_Smoothness",.19f); EditorUtility.SetDirty(m); return m;
        }

        static Vector2[] Points(params float[] coords)
        {
            var result = new Vector2[coords.Length/2];
            for (int i=0;i<result.Length;i++) result[i]=new Vector2(coords[2*i],coords[2*i+1]);
            return result;
        }
        static Vector2[] Arc(float radius,float first,float last)
        {
            var points = new Vector2[25];
            for (int i=0;i<points.Length;i++)
            {
                float a=Mathf.Lerp(first,last,i/24f)*Mathf.Deg2Rad;
                points[i]=new Vector2(Mathf.Sin(a),Mathf.Cos(a))*radius;
            }
            return points;
        }
        static Mesh SurfaceMesh(string name,float weight,params Vector2[][] strokes)
        {
            if (library.TryGetValue(name,out var saved)) return (Mesh)saved;
            var vertices=new List<Vector3>(); var faces=new List<int>(); var uv=new List<Vector2>();
            void Quad(Vector2 a,Vector2 b,Vector2 c,Vector2 d)
            {
                int v=vertices.Count;
                foreach (var p in new[]{a,b,c,d}) { vertices.Add(new Vector3(p.x,0,p.y)); uv.Add(p+Vector2.one*.5f); }
                faces.AddRange(new[]{v,v+1,v+2,v,v+2,v+3});
            }
            if(strokes.Length==0) Quad(new Vector2(-.5f,-.5f),new Vector2(-.5f,.5f),new Vector2(.5f,.5f),new Vector2(.5f,-.5f));
            foreach (var stroke in strokes)
            for (int i=1;i<stroke.Length;i++)
            {
                var a=stroke[i-1];var b=stroke[i];var axis=(b-a).normalized;
                var side=new Vector2(-axis.y,axis.x)*weight*.5f;
                a-=axis*weight*.16f; b+=axis*weight*.16f;
                Quad(a+side,b+side,b-side,a-side);
            }
            var mesh=new Mesh { name=name }; mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); AssetDatabase.AddObjectToAsset(mesh,LibraryPath); library.Add(name,mesh); return mesh;
        }
        static Transform Print(Transform parent,string name,Mesh mesh,Material material,Vector3 pos,float width,float depth,float yaw=0)
        {
            var mark=parent.Find(name);
            if (!mark) mark=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
            mark.SetParent(null,true); mark.SetPositionAndRotation(pos,Quaternion.Euler(0,yaw,0)); mark.localScale=new Vector3(width,1,depth); mark.SetParent(parent,true);
            mark.gameObject.layer=2; mark.GetComponent<MeshFilter>().sharedMesh=mesh;
            var r=mark.GetComponent<MeshRenderer>(); r.sharedMaterial=material; r.shadowCastingMode=ShadowCastingMode.Off; r.receiveShadows=false;
            return mark;
        }
        static Vector3 Top(Transform t)
        {
            var b=t.GetComponent<Renderer>().bounds; return new Vector3(b.center.x,b.max.y+.0015f,b.center.z);
        }
        static Material Illustration(string path)
        {
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Illustrations+path+".png");
            if (!texture) throw new InvalidOperationException("Missing activity illustration: "+path);
            var m=GetMaterial("Print "+texture.name,Shader.Find("Universal Render Pipeline/Lit"));
            m.SetTexture("_BaseMap",texture); m.SetColor("_BaseColor",Color.white); m.SetFloat("_Smoothness",.08f);
            m.SetFloat("_AlphaClip",1); m.SetFloat("_Cutoff",.42f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType","TransparentCutout"); m.renderQueue=(int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m); return m;
        }

        internal static void DressActivities(GameObject flow,Func<string,Transform> find)
        {
            var cream=Swatch("Chalk","FFF5DC"); var ink=Swatch("Indigo","294E6B"); var blue=Swatch("Cornflower","76ACD3");
            var lagoon=Swatch("Lagoon","2F8D82"); var mint=Swatch("Celadon","A5D9CB"); var coral=Swatch("Vermilion","D95840");
            var amber=Swatch("Apricot","E7A343"); var linen=Swatch("Linen","EAE2D3");
            var panel=SurfaceMesh("Printed square",0);
            var arrow=SurfaceMesh("Slide arrow",.105f,Points(-.42f,0,.37f,0),Points(.12f,.27f,.40f,0,.12f,-.27f));
            var power=SurfaceMesh("Power switch",.11f,Arc(.36f,42,318),Points(0,.48f,0,.03f));
            var loop=SurfaceMesh("Open circle",.10f,Arc(.37f,0,360));
            var diamond=SurfaceMesh("Diamond stitch",.105f,Points(0,.41f,.37f,0,0,-.41f,-.37f,0,0,.41f));
            var bag=SurfaceMesh("Pocket print",.085f,Points(-.34f,-.35f,-.34f,.11f,-.25f,.25f,.25f,.25f,.34f,.11f,.34f,-.35f,-.34f,-.35f),Points(-.14f,.26f,-.12f,.43f,.12f,.43f,.14f,.26f),Points(-.21f,-.13f,.21f,-.13f));
            var turn=SurfaceMesh("Turning arrow",.10f,Arc(.34f,-115,145),Points(.40f,-.04f,.20f,-.30f,.07f,-.03f));

            var lid=find("Kaydırılabilir pil kapağı"); Print(lid,"Kapak üzerindeki kaydırma oku",arrow,cream,Top(lid),.068f,.053f);
            var button=find("Gerçek açma anahtarı"); Print(button,"Açma simgesi",power,cream,Top(button),.032f,.032f);
            var radio=find("Radyonun bütün çalışma parçaları"); var needle=find("Frekans göstergesi");
            var radioPalette=new[]{
                ("YY_coral",Swatch("Radio marine enamel","286781")),("YY_cream",Swatch("Radio ivory enamel","EAE7D5")),
                ("YY_navy",Swatch("Radio grille","203D50")),("YY_black",Swatch("Radio rubber","172D3F")),
                ("YY_tealDark",Swatch("Radio dial face","266C72"))
            };
            foreach(var part in new[]{(radio,"CraftedRadioBody"),(find("Yerleşim · Radio"),"CraftedRadioPackedBody")})
            {
                var casing=part.Item1.GetComponentsInChildren<MeshRenderer>(true).SingleOrDefault(r=>r.enabled && r.TryGetComponent<MeshFilter>(out var mf)
                    && AssetDatabase.GetAssetPath(mf.sharedMesh).EndsWith("/"+part.Item2+".fbx",StringComparison.OrdinalIgnoreCase));
                if(!casing) continue;
                casing.sharedMaterials=casing.sharedMaterials.Select(m=>radioPalette
                    .FirstOrDefault(pair=>m && m.name.StartsWith(pair.Item1,StringComparison.Ordinal)).Item2??m).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(casing);
            }
            var radioWindow=find("Frekans çizgisi"); var reference=find("Anchor_RadioWork").position;
            var scaleFace=radio.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r=>r.enabled && r.name.IndexOf("DialWindow",StringComparison.OrdinalIgnoreCase)>=0);
            float dialHeight=scaleFace ? scaleFace.bounds.max.y+.001f : Top(needle).y+.004f;
            float trackZ=radioWindow.position.z;
            var bandPos=new Vector3(reference.x-.14f+.28f*120/180f,dialHeight,trackZ);
            Print(radio,"Net yayın aralığı",panel,Swatch("Tuning band","43B380"),bandPos,.28f*16f/180f,.032f);
            var marker=needle.Find("Art · Frekans ibresi");
            if(marker) { marker.GetComponent<Renderer>().sharedMaterial=coral; var pos=marker.position; pos.y=Mathf.Max(pos.y,dialHeight+.002f); marker.position=pos; }
            var knob=find("Frekans düğmesi"); MarkTouchSize(knob,.155f,.155f);
            AlignRadioHit(flow,find("Ayarlanabilir radyo"),find("Ayar yüzü"),knob);

            foreach (string key in new[]{"Water","Food"})
            {
                var tray=find("Ambalaj incelemesi · "+key); var mat=tray.Find("Temiz karşılaştırma yüzeyi");
                mat.GetComponent<Renderer>().sharedMaterial=key=="Water"?Swatch("Ice porcelain","D9EFF1"):linen;
                var pocket=tray.Find("Seçtiğin malzemenin yeri"); pocket.GetComponent<Renderer>().sharedMaterial=lagoon;
                Print(pocket,"Çantaya ayrılan malzeme",bag,cream,Top(pocket),.14f,.14f);
                var wheel=tray.Find("Ambalajı çevir · "+key); var handle=wheel.Find("Döndürme tutacağı");
                wheel.GetComponent<Renderer>().sharedMaterial=coral;
                Print(wheel,"İnceleme yönü",turn,cream,(handle ? Top(handle) : Top(wheel))+Vector3.up*.001f,.100f,.100f);
                MarkTouchSize(wheel,.185f,.175f);
                foreach (var text in tray.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (!text.text.Contains("09 /")) continue;
                    text.name=text.text.Contains("2026")?"KKTC_Örnek tarih":"KKTC_Paketin tarihi";
                    text.enabled=true; text.color=Paint("294A60"); text.fontStyle=FontStyles.Bold;
                }
                foreach(var item in tray.Cast<Transform>().Where(t=>t.name.StartsWith("İncelenen ")))
                {
                    FixSupplyRelease(item.GetComponent<ScriptMachine>(),flow);
                    foreach(var r in item.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if(key=="Water" && r.name=="Label") r.sharedMaterial=blue;
                        if(key=="Water" && r.name=="Cap") r.sharedMaterial=ink;
                        if(key=="Food" && r.name=="Food" && r.sharedMaterials.Length==1) r.sharedMaterial=amber;
                        if(r.name=="OpenTear") r.sharedMaterial=ink;
                    }
                    if(key=="Food")
                    {
                        var wrapper=item.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r=>r.name=="Food" && r.GetComponent<MeshFilter>());
                        if(wrapper)
                        {
                            var b=wrapper.bounds;
                            var seam=Swatch("Baked biscuit seal","A85735");
                            foreach(var edge in new[]{-1,1})
                            {
                                var seal=Print(item,"Paket kıvrımı "+edge,panel,seam,new Vector3(b.center.x,b.center.y+edge*b.size.y*.39f,b.min.z-.001f),b.size.x*.93f,b.size.y*.075f);
                                seal.rotation=Quaternion.Euler(-90,0,0);
                            }
                            // Printed across the front face; both wrappers carry the same product illustration.
                            var front=Print(item,"Tahıl paketi etiketi",panel,Illustration("FieldItems/item-snack"),
                                new Vector3(b.center.x,b.center.y,b.min.z-.002f),b.size.x*.71f,b.size.y*.79f);
                            front.rotation=Quaternion.Euler(-90,0,0);
                        }
                    }
                }
                InspectTurn(wheel.GetComponent<ScriptMachine>(),key,flow);
            }
            if(Variables.Object(flow).IsDefined("BlanketFoldStep"))
            {
                var blanket=find("İki kez katlanan battaniye");
                foreach(var r in blanket.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if(r.name=="Battaniye kumaşı") r.sharedMaterial=blue;
                    if(r.name=="Battaniye kenar dikişi") r.sharedMaterial=ink;
                    if(r.name=="Battaniye dokuma çizgisi") r.sharedMaterial=cream;
                }
                foreach(var pair in new[]{("Battaniye sol köşesi","Battaniye ilk kat hedefi",loop),("Battaniye alt köşesi","Battaniye ikinci kat hedefi",diamond)})
                {
                    var from=find(pair.Item1); var to=find(pair.Item2);
                    from.GetComponent<Renderer>().sharedMaterial=coral; to.GetComponent<Renderer>().sharedMaterial=lagoon;
                    Print(from,"Köşe işareti",pair.Item3,cream,Top(from),.045f,.045f);
                    Print(to,"Eş köşe işareti",pair.Item3,cream,Top(to),.048f,.048f); MarkTouchSize(from,.115f,.118f);
                }
            }
            DressPacking(flow,find,panel,cream,linen,ink,mint);
            DressMap(find,panel,ink,cream,lagoon,amber);
            DressFieldActivities(find,panel,arrow,loop,cream,ink,blue,lagoon,coral);
            FrameWorktables(flow,find);
            FitWorktablesBelowCutout(flow,find);
            ActivityHeader(flow,find);
            FrameFromTheRoom(flow,find);
            YanYanaPackingArt.Dress(flow,find);
            YanYanaFlashlightBench.Dress(flow,find);
            YanYanaRadioBench.Dress(flow,find);
            YanYanaFamilyTables.Dress(flow,find);
            YanYanaPreparationExit.Apply();
            YanYanaCarryEase.Apply();
            YanYanaMotionRepair.Apply();
            YanYanaApartmentWalls.Apply();
        }

        static void FitWorktablesBelowCutout(GameObject flow,Func<string,Transform> find)
        {
            var framing=flow.GetComponents<ScriptMachine>().SingleOrDefault(m=>m.graph?.title=="Ev hazırlığı · açık kadraj ve dokunma alanı");
            if(!framing || framing.graph.variables.IsDefined("WorktableSafeArea")) return;
            var g=new YanYanaGraphAuthor(framing);
            g.Initial("WorktableCloseup",false);
            var visibility=g.Event("WorktableBodies",arguments:1);
            g.SetVar(visibility.trigger,"WorktableCloseup",visibility.argumentPorts[0]);
            var view=g.Graph.units.OfType<SetMember>().Single(u=>u.member.targetType==typeof(Camera) && u.member.name=="rect");
            var layout=(SelectUnit)view.input.connection.source.unit;
            var area=g.Get(typeof(Screen),"safeArea"); var height=g.Get(typeof(Screen),"height");
            var topMargin=g.Binary<ScalarSubtract>(1f,g.Binary<ScalarDivide>(g.Get(typeof(Rect),"yMax",area),height));
            // On a notched screen the HUD is already inset. Keep the top pieces and their
            // touch targets below Back while using the complete viewport on an uncut screen.
            var top=g.Binary<ScalarSubtract>(1f,g.Call(typeof(Mathf),"Min",null,new[]{typeof(float),typeof(float)},.22f,g.Binary<ScalarMultiply>(topMargin,1.3f)).result);
            var safer=g.Call(typeof(Rect),"MinMaxRect",null,new[]{typeof(float),typeof(float),typeof(float),typeof(float)},
                0f,0f,1f,top).result;
            var work=g.Add(new SelectUnit());g.Bind(work.condition,g.Var("WorktableCloseup"));g.Bind(work.ifTrue,safer);g.Bind(work.ifFalse,new Rect(0,0,1,1));
            if(layout.ifFalse.hasValidConnection) g.Graph.valueConnections.Remove(layout.ifFalse.connection);
            g.Bind(layout.ifFalse,work.selection);

            var canvas=find("Güvenli ekran alanı").GetComponentInParent<Canvas>().rootCanvas;
            var band=new GameObject("Tezgâh üst kenarı",typeof(RectTransform),typeof(Image));
            var edge=(RectTransform)band.transform; edge.SetParent(canvas.transform,false); edge.SetAsFirstSibling();
            edge.anchorMin=new Vector2(0,1);edge.anchorMax=Vector2.one;edge.offsetMin=edge.offsetMax=Vector2.zero;
            var image=band.GetComponent<Image>(); image.color=Paint("DDEFF6"); image.raycastTarget=false; band.SetActive(false);
            var follows=g.Graph.controlConnections.Single(c=>c.source==view.assigned); var next=follows.destination; g.Graph.controlConnections.Remove(follows);
            var path=g.Active(view.assigned,band,g.Binary<And>(g.Var("WorktableCloseup"),g.Binary<Greater>(topMargin,.002f)));
            var bottom=g.Call(typeof(Vector2),"op_Multiply",null,new[]{typeof(Vector2),typeof(float)},Vector2.up,top).result;
            path=g.Set(path,typeof(RectTransform),"anchorMin",edge,bottom);g.Link(path,next);
            g.Graph.variables.Set("WorktableSafeArea",true);g.Dirty();
        }

        static void FrameFromTheRoom(GameObject flow,Func<string,Transform> find)
        {
            var views=flow.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<CinemachineCamera>(true)).ToArray();
            var home=views.SingleOrDefault(c=>c.name=="Ev hazırlığı · açık oyun alanı");
            if(home)
            {
                var machine=flow.GetComponents<ScriptMachine>().Single(m=>m.graph?.title=="Ev hazırlığı · açık kadraj ve dokunma alanı");
                var graph=new YanYanaGraphAuthor(machine);
                if(!graph.Graph.variables.IsDefined("ShoulderView"))
                {
                    // Retain the original room and HUD state machine. Native Cinemachine now
                    // owns the travelling camera and its perspective lens.
                    var setters=graph.Graph.units.OfType<SetMember>().Where(s=>
                        s.member.name=="position" && Constant(s.target) as Transform==home.transform ||
                        s.member.name=="Lens" && Constant(s.target) as CinemachineCamera==home).ToArray();
                    foreach(var setter in setters)
                    {
                        var into=graph.Graph.controlConnections.Single(c=>c.destination==setter.assign).source;
                        var next=graph.Graph.controlConnections.Single(c=>c.source==setter.assigned).destination;
                        graph.Graph.units.Remove(setter); graph.Link(into,next);
                    }
                    var viewport=graph.Graph.units.OfType<SetMember>().Single(s=>s.member.name=="rect" && s.member.targetType==typeof(Camera));
                    var select=(SelectUnit)viewport.input.connection.source.unit;
                    if(select.ifTrue.hasValidConnection) graph.Graph.valueConnections.Remove(select.ifTrue.connection);
                    graph.Bind(select.ifTrue,new Rect(0,0,1,1));
                    graph.Graph.variables.Set("ShoulderView",true);graph.Dirty();
                }
                foreach(var band in new[]{"Ev üst bilgi zemini","Ev alt kontrol zemini"}) find(band).GetComponent<Image>().enabled=false;
                var subject=views.Single(c=>c.name=="Ada ile odada gezin").Follow;
                home.Follow=subject; home.LookAt=subject;
                var follow=home.GetComponent<CinemachineFollow>(); if(!follow) follow=home.gameObject.AddComponent<CinemachineFollow>();
                follow.TrackerSettings.BindingMode=Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
                follow.TrackerSettings.PositionDamping=new Vector3(.22f,.2f,.22f);
                // Both ends of the apartment are lined with worktables. Film each one from
                // the open aisle; the shoulder moves continuously as Ada crosses the room.
                var west=new Vector3(2.25f,1.20f,-3.55f);
                var east=new Vector3(-3.12f,1.20f,-2.72f);
                follow.FollowOffset=Vector3.Lerp(west,east,Mathf.InverseLerp(-2.3f,2.6f,subject.position.x));
                if(!graph.Graph.variables.IsDefined("RoomAisle"))
                {
                    var update=graph.Add(new Unity.VisualScripting.Update());
                    var active=graph.Branch(update.trigger,graph.Get(typeof(GameObject),"activeInHierarchy",home.gameObject));
                    var x=graph.Get(typeof(Vector3),"x",graph.Get(typeof(Transform),"position",subject));
                    var side=graph.Call(typeof(Mathf),"InverseLerp",null,new[]{typeof(float),typeof(float),typeof(float)},-2.3f,2.6f,x).result;
                    var offset=graph.Call(typeof(Vector3),"Lerp",null,new[]{typeof(Vector3),typeof(Vector3),typeof(float)},west,east,side).result;
                    graph.Set(active.ifTrue,typeof(CinemachineFollow),"FollowOffset",follow,offset);
                    graph.Graph.variables.Set("RoomAisle",true);graph.Dirty();
                }
                var aim=home.GetComponent<CinemachineRotationComposer>(); if(!aim) aim=home.gameObject.AddComponent<CinemachineRotationComposer>();
                aim.Damping=new Vector2(.16f,.18f);aim.TargetOffset=new Vector3(0,.06f,0);
                var composition=aim.Composition;composition.ScreenPosition=new Vector2(-.075f,0);aim.Composition=composition;
                home.transform.SetPositionAndRotation(subject.position+follow.FollowOffset,Quaternion.LookRotation(-follow.FollowOffset));
                var lens=home.Lens;lens.ModeOverride=LensSettings.OverrideModes.Perspective;lens.FieldOfView=70;lens.NearClipPlane=.045f;home.Lens=lens;
                var safe=flow.GetComponents<ScriptMachine>().Single(m=>m.graph?.title=="Çentik ve sistem çubuklarından uzak arayüz");
                if(!safe.graph.variables.IsDefined("RoomLens"))
                {
                    var g=new YanYanaGraphAuthor(safe);
                    var width=g.Graph.units.OfType<SetVariable>().Single(v=>Equals(Constant(v.name),"Width"));
                    var incoming=g.Graph.controlConnections.Single(c=>c.destination==width.assign);
                    var previous=incoming.source;g.Graph.controlConnections.Remove(incoming);
                    var aspect=g.Binary<ScalarDivide>(g.Get(typeof(Screen),"width"),g.Get(typeof(Screen),"height"));
                    var limited=g.Call(typeof(Mathf),"Min",null,new[]{typeof(float),typeof(float)},9f/16f,aspect).result;
                    var horizontal=Camera.VerticalToHorizontalFieldOfView(lens.FieldOfView,9f/16f);
                    var fov=g.Call(typeof(Camera),"HorizontalToVerticalFieldOfView",null,new[]{typeof(float),typeof(float)},horizontal,limited).result;
                    var set=g.Add(new SetMember(new Member(typeof(LensSettings),"FieldOfView")){chainable=true});
                    g.Bind(set.target,g.Get(typeof(CinemachineCamera),"Lens",home));g.Bind(set.input,fov);g.Link(previous,set.assign);
                    g.Link(g.Set(set.assigned,typeof(CinemachineCamera),"Lens",home,set.targetOutput),width.assign);
                    g.Graph.variables.Set("RoomLens",true);g.Dirty();
                }
                EditorUtility.SetDirty(home); EditorUtility.SetDirty(follow);EditorUtility.SetDirty(aim);
            }
            // During preparation the floor and the items accept taps. Keep the existing
            // character picking rules for meeting Efe, sheltering and evacuation.
            var bodies=flow.GetComponents<ScriptMachine>().Single(m=>m.graph?.title=="Deprem etkileşimi · bedenler, kadraj ve sarsıntı");
            if(!bodies.graph.variables.IsDefined("PreparationItemPicking"))
            {
                var g=new YanYanaGraphAuthor(bodies);
                var cast=flow.scene.GetRootGameObjects().Single(r=>r.name.StartsWith("03 Karakterler")).transform;
                var colliders=new[]{"Ada","Efe"}.SelectMany(name=>cast.Find(name).GetComponents<Collider>()).ToArray();
                var outsidePreparation=g.Binary<Or>(g.Binary<NotEqual>(g.Var("Phase",flow),0),g.Binary<NotEqual>(g.Var("IntroDone",flow),1));
                var setters=g.Graph.units.OfType<SetMember>().Where(s=>s.member.name=="enabled" && colliders.Contains(Constant(s.target) as Collider)).ToArray();
                if(setters.Length==0) throw new InvalidOperationException("The preparation characters have no picking owner.");
                foreach(var setter in setters)
                {
                    var original=setter.input.connection.source;
                    g.Graph.valueConnections.Remove(setter.input.connection);
                    g.Bind(setter.input,g.Binary<And>(original,outsidePreparation));
                }
                g.Graph.variables.Set("PreparationItemPicking",true);g.Dirty();
            }
            if(!bodies.graph.variables.IsDefined("QuakeAdaGesture"))
            {
                var g=new YanYanaGraphAuthor(bodies);
                var cast=flow.scene.GetRootGameObjects().Single(r=>r.name.StartsWith("03 Karakterler")).transform;
                var sibling=cast.Find("Efe").GetComponents<Collider>();
                var outsideQuake=g.Binary<NotEqual>(g.Var("Phase",flow),1);
                foreach(var pick in g.Graph.units.OfType<SetMember>().Where(s=>s.member.name=="enabled" && sibling.Contains(Constant(s.target) as Collider)).ToArray())
                {
                    var original=pick.input.connection.source;g.Graph.valueConnections.Remove(pick.input.connection);
                    g.Bind(pick.input,g.Binary<And>(original,outsideQuake));
                }
                g.Graph.variables.Set("QuakeAdaGesture",true);g.Dirty();
            }
            var family = flow.scene.GetRootGameObjects().Single(r => r.name.StartsWith("03 Karakterler")).transform;
            YanYanaTapNavigationAuthoring.EnablePreparationGuidePicking(flow, bodies, family.Find("Efe").gameObject);
            void Desk(string station,Vector3 focus,float pitch,float yaw,float distance)
            {
                var c=views.SingleOrDefault(v=>v.name=="Yakından incele · "+station);
                if(!c) return;
                var rotation=Quaternion.Euler(pitch,yaw,0);
                c.transform.SetPositionAndRotation(focus-rotation*Vector3.forward*distance,rotation);
                var lens=c.Lens;lens.ModeOverride=LensSettings.OverrideModes.Perspective;lens.NearClipPlane=.035f;c.Lens=lens;
                EditorUtility.SetDirty(c);
            }
            var bag=find("Anchor_BagWork").position;
            Desk("bag",new Vector3(bag.x,.80f,-2.68f),32,170,2.63f);
            Desk("bagfit",new Vector3(bag.x,.86f,-2.25f),30,171,2.13f);
            Desk("radio",find("Anchor_RadioWork").position+Vector3.up*.115f,28,8,1.10f);
            Desk("flashlight",find("Anchor_FlashlightWork").position+new Vector3(-.026f,.083f,.015f),27,-22,1.26f);
            foreach(string key in new[]{"Water","Food"})
                Desk("supply"+key,find("Ambalaj incelemesi · "+key).position+new Vector3(0,.15f,-.06f),27,4,1.72f);
            if(Variables.Object(flow).IsDefined("BlanketFoldStep"))
                Desk("blanket",find("İki kez katlanan battaniye").position+new Vector3(0,.015f,0),30,5,1.90f);
            Desk("map",find("Harita tahtası").GetComponent<Renderer>().bounds.center+Vector3.up*.085f,28,21,2.19f);
            var card=find("Odada bulunacak · FamilyCard");
            var table=find("PackingBench_Pad").GetComponent<Renderer>().bounds;
            card.position=new Vector3(table.max.x-.22f,card.position.y,bag.z-.08f);
            YanYanaAdventureBuilder.FrameReliefSupplies(views.Single(v=>v.name=="Yakından incele · relief"),
                YanYanaAdventureBuilder.ReliefSupplyOrigin(find("Street_Aid").position));
            foreach(var c in views.Where(v=>v.name.StartsWith("Yakından incele · ") && new[]{"bridge","broadcast","family","hose"}.Any(key=>v.name.EndsWith("· "+key))))
            {
                if(Vector3.Angle(c.transform.forward,Vector3.down)>51f) continue;
                float distance=c.name.EndsWith("bridge") || c.name.EndsWith("hose") ? 1.60f : 2.7f;
                Desk(c.name.Substring("Yakından incele · ".Length),c.transform.position+c.transform.forward*distance,28,c.transform.eulerAngles.y,distance);
            }
            void Place(string name,Vector3 eye,Vector3 focus)
            {
                var t=views.Single(v=>v.name==name).transform;
                t.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye,Vector3.up));
                EditorUtility.SetDirty(t);
            }
            Place("Deprem · oda içinden başlangıç",new Vector3(2.48f,1.70f,-3.82f),new Vector3(.66f,.70f,-1.1f));
            Place("Safety_Camera_box_place",new Vector3(-3.70f,1.26f,-1.65f),new Vector3(-3.22f,.45f,.02f));
            Place("EVAC · Yusuf geçiş planı",new Vector3(-5.45f,1.72f,-12f),new Vector3(-1.65f,.24f,-8.55f));
            YanYanaAdventureBuilder.FrameAidTables(views.Single(v=>v.name=="Yakından incele · aid"),find("Street_Aid").position);
            foreach(var street in views.Where(v=>v.name.StartsWith("EVAC · ") || v.name.StartsWith("Yakından incele · reunion")))
            {
                if(street.name=="EVAC · merdiven")
                {
                    Place(street.name,YanYanaAdventureBuilder.EvacStairEye,YanYanaAdventureBuilder.EvacStairFocus);
                    continue;
                }
                var t=street.transform;
                if(t.position.y<=2.75f || t.forward.y>=-.1f) continue;
                // Preserve the original street landmark and its distance while filming
                // the route at pedestrian height. The actors still enter from the same side.
                var focus=t.position+t.forward*((.52f-t.position.y)/t.forward.y);
                Place(street.name,new Vector3(t.position.x,2.18f,t.position.z),focus);
            }
            var walk=flow.GetComponents<ScriptMachine>().SingleOrDefault(m=>m.graph?.title=="Taşıma denemesinde sıradaki ayak izi ve Ada aynı kadrajda");
            if(walk)
            {
                var shot=views.Single(c=>c.name=="Çantayla yürü · görünen ayak izleri");
                var lens=shot.Lens;lens.FieldOfView=72;shot.Lens=lens;EditorUtility.SetDirty(shot);
                var shoulder=new Vector3(.80f,1.58f,-3.95f);
                var g=new YanYanaGraphAuthor(walk);
                var position=g.Graph.units.OfType<SetMember>().Single(s=>s.member.name=="position" && Constant(s.target) as Transform==shot.transform);
                var add=(InvokeMember)position.input.connection.source.unit;var offset=add.inputParameters[1];
                if(offset.hasValidConnection)g.Graph.valueConnections.Remove(offset.connection);
                g.Bind(offset,shoulder);
                var subject=views.Single(c=>c.name=="Ada ile odada gezin").Follow.parent;
                var focus=Vector3.Lerp(subject.position,find("Çanta taşıma adımı 0").position,.5f);
                shot.transform.SetPositionAndRotation(focus+shoulder,Quaternion.LookRotation(Vector3.up*.25f-shoulder));
                g.Dirty();
            }
        }

        static void FrameWorktables(GameObject flow,Func<string,Transform> find)
        {
            const string title="Çalışma masasının görüşü";
            if (flow.GetComponents<ScriptMachine>().Any(m=>m.graph?.title==title)) return;
            var g=new YanYanaGraphAuthor(flow,title);
            var cast=flow.scene.GetRootGameObjects().Single(r=>r.name.StartsWith("03 Karakterler"));
            var on=g.Event("WorktableBodies",arguments:1);
            var path=on.trigger;
            foreach(Transform actor in cast.transform)
            {
                if(!new[]{"Ada","Efe","Bora","Derya","Emre"}.Contains(actor.name)) continue;
                foreach(var r in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r=>!r.forceRenderingOff))
                    path=g.Set(path,typeof(Renderer),"forceRenderingOff",r,on.argumentPorts[0]);
            }
            const string check="WorktableOpened";
            var open=g.Event("OpenWork",arguments:3); g.Send(open.trigger,flow,check,open.argumentPorts[0]);
            var restore=g.Event("RestorePhysicalObjects"); g.Send(restore.trigger,flow,check,g.Var("Workspace",flow));
            var checkEvent=g.Event(check,arguments:1);
            var stations=new SwitchOnString{options=new List<string>{"map","radio","flashlight","blanket","bag","bagfit","supplyWater","supplyFood"}};
            g.Add(stations); g.Bind(stations.selector,checkEvent.argumentPorts[0]); g.Link(checkEvent.trigger,stations.enter);
            foreach(var branch in stations.branches) g.Send(branch.Value,flow,"WorktableBodies",true);
            g.Send(stations.@default,flow,"WorktableBodies",false);
            g.Send(g.Event("LeaveWorkspace",arguments:1).trigger,flow,"WorktableBodies",false);
            g.Send(g.Event("Explore").trigger,flow,"WorktableBodies",false);
            g.Dirty();
        }

        static void MarkTouchSize(Transform t,float x,float z)
        {
            var hit=t.GetComponent<BoxCollider>(); if(!hit) return;
            var s=t.lossyScale; var size=hit.size;
            size.x=Mathf.Max(size.x,x/Mathf.Abs(s.x)); size.z=Mathf.Max(size.z,z/Mathf.Abs(s.z)); hit.size=size;
        }

        static void AlignRadioHit(GameObject flow,Transform receiver,Transform fascia,Transform knob)
        {
            // The overview uses the replacement table model. Its original imported collider
            // was lower than the visible radio and the dial intercepted room taps.
            var box=receiver.GetComponent<BoxCollider>(); var dial=knob.GetComponent<BoxCollider>();
            var body=fascia.GetComponent<Renderer>().bounds; body.Expand(new Vector3(.10f,.12f,.10f));
            var local=new Bounds(receiver.InverseTransformPoint(body.center),Vector3.zero);
            foreach(int x in new[]{-1,1}) foreach(int y in new[]{-1,1}) foreach(int z in new[]{-1,1})
                local.Encapsulate(receiver.InverseTransformPoint(body.center+Vector3.Scale(body.extents,new Vector3(x,y,z))));
            box.center=local.center; box.size=local.size; box.enabled=true; dial.enabled=false;
            const string title="Radyonun gövdesine dokun";
            if(flow.GetComponents<ScriptMachine>().Any(m=>m.graph?.title==title)) return;
            var g=new YanYanaGraphAuthor(flow,title);
            const string check="UseRadioDial"; var change=g.Event(check,arguments:1);
            var detailed=change.argumentPorts[0];
            var path=g.Set(change.trigger,typeof(Collider),"enabled",box,g.Binary<Equal>(detailed,false));
            g.Set(path,typeof(Collider),"enabled",dial,detailed);
            var open=g.Event("OpenWork",arguments:3); g.Send(open.trigger,flow,check,g.Binary<Equal>(open.argumentPorts[0],"radio"));
            g.Send(g.Event("RestorePhysicalObjects").trigger,flow,check,g.Binary<Equal>(g.Var("Workspace"),"radio"));
            g.Send(g.Event("LeaveWorkspace",arguments:1).trigger,flow,check,false);
            g.Send(g.Event("Explore").trigger,flow,check,false);
            g.Dirty();
        }

        static void ActivityHeader(GameObject flow,Func<string,Transform> find)
        {
            var header=find("Tek amaç");
            var ordinary=header.Find("Sahnede karakter ve görev") as RectTransform;
            if(!ordinary)
            {
                ordinary=new GameObject("Sahnede karakter ve görev",typeof(RectTransform)).GetComponent<RectTransform>();
                ordinary.SetParent(header,false); ordinary.SetAsFirstSibling();
                ordinary.anchorMin=Vector2.zero; ordinary.anchorMax=Vector2.one; ordinary.offsetMin=ordinary.offsetMax=Vector2.zero;
                foreach(var name in new[]{"BİZİM MAHALLE","Aktif karakter portresi","Ada","Efe’nin yanına git"})
                    header.Find(name).SetParent(ordinary,false);
            }
            var chapter=ordinary.Find("BİZİM MAHALLE").GetComponent<TextMeshProUGUI>();
            var originalGoal=header.GetComponentsInChildren<TextMeshProUGUI>(true).Single(t=>t.name.StartsWith("Efe’nin yanına"));
            var label=header.Find("KKTC_Etkinlik adımı")?.GetComponent<TextMeshProUGUI>();
            if(!label) { label=UnityEngine.Object.Instantiate(chapter,header,false); label.name="KKTC_Etkinlik adımı"; }
            label.raycastTarget=false; label.fontSize=17; label.characterSpacing=0; label.color=Paint("27617B");
            label.enabled=true; label.gameObject.SetActive(false);
            var goal=header.Find("KKTC_Tezgâh amacı")?.GetComponent<TextMeshProUGUI>();
            if(!goal) { goal=UnityEngine.Object.Instantiate(originalGoal,header,false); goal.name="KKTC_Tezgâh amacı"; }
            goal.raycastTarget=false; goal.color=Paint("1C364B"); goal.enabled=true; goal.gameObject.SetActive(false);
            var picture=header.Find("Etkinliğin resmi")?.GetComponent<RawImage>();
            if(!picture)
            {
                picture=new GameObject("Etkinliğin resmi",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
                picture.transform.SetParent(header,false);
            }
            var rect=picture.rectTransform; rect.anchorMin=rect.anchorMax=new Vector2(0,.5f);
            rect.offsetMin=new Vector2(12,-31); rect.offsetMax=new Vector2(74,31);
            picture.raycastTarget=false; picture.gameObject.SetActive(false);

            const string title="Tezgahtaki eşya ve ilerleme";
            var existingCard=flow.GetComponents<ScriptMachine>().SingleOrDefault(m=>m.graph?.title==title);
            if(existingCard && existingCard.graph.variables.IsDefined("StationCardPanels")) return;
            if(existingCard) UnityEngine.Object.DestroyImmediate(existingCard);
            var g=new YanYanaGraphAuthor(flow,title);
            ValueOutput Choose(object condition,object yes,object no)
            {
                var pick=g.Add(new SelectUnit()); g.Bind(pick.condition,condition);
                g.Bind(pick.ifTrue,yes); g.Bind(pick.ifFalse,no); return pick.selection;
            }
            ValueOutput Is(string key,int value)=>g.Binary<Equal>(g.Var(key),value);
            const string refresh="DrawStationHeader";
            var open=g.Event("OpenWork",arguments:3); g.Send(open.trigger,flow,refresh,open.argumentPorts[0]);
            g.Send(g.Event("LeaveWorkspace",arguments:1).trigger,flow,refresh,"");
            g.Send(g.Event("Explore").trigger,flow,refresh,"");
            foreach(string evt in new[]{"RestorePhysicalObjects","CommitCheckpoint","RestorePacking","RestoreBagTrial","RestoreBlanketFolds","RefreshFlashlight","TuneRadio"})
                g.Send(g.Event(evt).trigger,flow,refresh,g.Var("Workspace"));
            var drawing=g.Event(refresh,arguments:1);
            var keys=new List<string>{"flashlight","radio","supplyWater","supplyFood","blanket","map","bag","bagfit"};
            var work=g.Add(new SwitchOnString{options=keys}); g.Bind(work.selector,drawing.argumentPorts[0]); g.Link(drawing.trigger,work.enter);
            const string display="SetStationCard";
            var show=g.Event(display,arguments:4);
            var path=g.Active(show.trigger,picture.gameObject,show.argumentPorts[0]);
            path=g.Active(path,label.gameObject,show.argumentPorts[0]);
            path=g.Active(path,goal.gameObject,show.argumentPorts[0]);
            // The earthquake graph toggles the individual legacy labels as its phase changes.
            // A scene-owned parent keeps that behavior from reinstating them over a workbench.
            path=g.Active(path,ordinary.gameObject,g.Binary<Equal>(show.argumentPorts[0],false));
            var visible=g.Branch(path,show.argumentPorts[0]);
            path=g.Set(visible.ifTrue,typeof(RawImage),"texture",picture,show.argumentPorts[1]);
            path=g.Set(path,typeof(TMP_Text),"text",label,show.argumentPorts[2]);
            g.Set(path,typeof(TMP_Text),"text",goal,show.argumentPorts[3]);
            Texture2D Picture(string item)=>AssetDatabase.LoadAssetAtPath<Texture2D>(Illustrations+"FieldItems/item-"+item+".png");
            g.Send(work.@default,flow,display,false,Picture("emergency-bag"),"","");
            void Card(string key,string item,object text,object task)=>g.Send(work.branches.Single(b=>b.Key==key).Value,flow,display,true,Picture(item),text,task);
            var bothCells=g.Binary<And>(g.Binary<Greater>(g.Var("FSlotAOwner"),0),g.Binary<Greater>(g.Var("FSlotBOwner"),0));
            Card("flashlight","flashlight","El feneri",Choose(Is("FlashlightReady",1),"Fener çalışıyor",Choose(bothCells,
                Choose(Is("FCoverOpen",1),"Kapağı yerine kaydır","Anahtarı dene"),Choose(Is("FCoverOpen",1),"Pilleri yuvaya yerleştir","Pil kapağını kaydır"))));
            Card("radio","radio","El radyosu",Choose(Is("RadioReady",1),"Yayın net","İbreyi yeşil banda getir"));
            Card("supplyWater","water",Choose(Is("SupplyViewedWater",1),"Su · 2 / 2","Su · 1 / 2"),Choose(Is("SupplyViewedWater",1),"Kapağı kapalı şişeyi ayır","Şişeleri çevir ve incele"));
            Card("supplyFood","snack",Choose(Is("SupplyViewedFood",1),"Yiyecek · 2 / 2","Yiyecek · 1 / 2"),Choose(Is("SupplyViewedFood",1),"Sağlam paketi ayır","Paketleri çevir ve incele"));
            Card("blanket","blanket",Choose(Is("BlanketFoldStep",0),"Battaniye · 1 / 2","Battaniye · 2 / 2"),Choose(Is("BlanketFoldStep",0),"İki daireyi üst üste getir",Choose(Is("BlanketFoldStep",1),"İki baklavayı üst üste getir","Battaniye katlandı")));
            Card("map","map","Aile planı",Choose(Is("FamilyPlan",1),"Buluşma yerine ulaştın","Aile taşını ağaca götür"));
            object found=0,packed=0;
            foreach(var item in Supplies)
            {
                found=g.Binary<ScalarSum>(found,g.Var("Found."+item.key));
                packed=g.Binary<ScalarSum>(packed,Choose(g.Binary<GreaterOrEqual>(g.Var("Pack."+item.key+".X"),0),1,0));
            }
            // Cached only while the bag is opened or its contents change.
            g.Initial("WorkshopFound",0f);
            path=g.SetVar(work.branches.Single(b=>b.Key=="bag").Value,"WorkshopFound",found);
            var count=g.Call(typeof(string),"Format",null,new[]{typeof(string),typeof(object)},"Çanta · {0} / 9",packed).result;
            g.Send(path,flow,display,true,Picture("emergency-bag"),count,Choose(g.Binary<Equal>(g.Var("WorkshopFound"),0f),"Odadan malzeme topla",Choose(g.Binary<Equal>(packed,9f),"Çantayı kapat","Eşyaları çantaya yerleştir")));
            Card("bagfit","emergency-bag","Çanta denemesi",Choose(g.Binary<Less>(g.Var("BagZipStep"),6),"Fermuarı kapat","Askıları ayarla"));
            g.Graph.variables.Set("StationCardPanels",true);
            g.Dirty();

            foreach (var machine in flow.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ScriptMachine>(true)))
            {
                if(machine.graph==null) continue;
                var existing=new YanYanaGraphAuthor(machine);
                foreach(var set in existing.Graph.units.OfType<SetMember>().Where(s=>s.member.name=="text" && Equals(Constant(s.input),"Eşyayı çantaya sürükle")).ToArray())
                {
                    var choice=existing.Add(new SelectUnit()); existing.Bind(choice.condition,existing.Binary<Equal>(existing.Var("WorkshopFound",flow),0f));
                    existing.Bind(choice.ifTrue,"Geri dön · odadan eşya topla"); existing.Bind(choice.ifFalse,"Eşyayı çantaya sürükle");
                    if(set.input.hasValidConnection) existing.Graph.valueConnections.Remove(set.input.connection);
                    existing.Bind(set.input,choice.selection); EditorUtility.SetDirty(machine);
                }
                foreach(var unit in existing.Graph.units.ToArray())
                {
                    const string old="Efe: Çevirerek deneyelim. Üst üste gelmesinler.";
                    const string update="Efe: Odada topladıkların bu beze gelir.";
                    if(unit is Literal literal && Equals(literal.value,old)) { literal.value=update; EditorUtility.SetDirty(machine); }
                    foreach(var key in unit.defaultValues.Keys.Where(k=>Equals(unit.defaultValues[k],old)).ToArray())
                    { unit.defaultValues[key]=update; EditorUtility.SetDirty(machine); }
                }
            }
        }

        static void FixSupplyRelease(ScriptMachine machine,GameObject flow)
        {
            const string version="ReleaseSupplyTap";
            var g=new YanYanaGraphAuthor(machine); if(g.Graph.variables.IsDefined(version)) return;
            var up=g.Add(new OnPointerUp()); g.Bind(up.target,machine.gameObject);
            var same=g.Binary<Equal>(g.Var("Finger",machine.gameObject),g.Get(typeof(PointerEventData),"pointerId",up.data));
            var release=g.Branch(up.trigger,g.Binary<And>(same,g.Binary<Equal>(g.Get(typeof(PointerEventData),"dragging",up.data),false)));
            var p=g.SetVar(release.ifTrue,"Held",false,machine.gameObject); p=g.SetVar(p,"Dragging",false,flow); g.SetVar(p,"Finger",-999,machine.gameObject);
            g.Graph.variables.Set(version,true); g.Dirty();
        }

        static void InspectTurn(ScriptMachine machine,string key,GameObject flow)
        {
            const string version="InspectSealByTurning";
            var g=new YanYanaGraphAuthor(machine);
            if(!g.Graph.variables.IsDefined("InspectionCardOnRelease"))
            {
                var end=g.Add(new OnEndDrag()); g.Bind(end.target,machine.gameObject);
                g.Send(end.trigger,flow,"DrawStationHeader",g.Var("Workspace",flow));
                g.Graph.variables.Set("InspectionCardOnRelease",true); g.Dirty();
            }
            if(g.Graph.variables.IsDefined(version)) return;
            var angle=g.Graph.units.OfType<SetVariable>().Single(v=>Equals(Constant(v.name),"Angle"));
            var drag=g.Graph.units.OfType<OnDrag>().Single();
            var delta=g.Get(typeof(Vector2),"x",g.Get(typeof(PointerEventData),"delta",drag.data));
            var fraction=g.Binary<ScalarDivide>(delta,g.Get(typeof(Screen),"width"));
            var degrees=g.Binary<ScalarMultiply>(fraction,360f);
            var next=g.Binary<ScalarSum>(g.Var("Angle",machine.gameObject),degrees);
            g.Graph.valueConnections.Remove(angle.input.connection); g.Bind(angle.input,next);
            var seen=g.Graph.units.OfType<SetVariable>().Single(v=>Equals(Constant(v.name),"SupplyViewed"+key));
            var link=g.Graph.controlConnections.Single(c=>c.destination==seen.assign); var prior=link.source; g.Graph.controlConnections.Remove(link);
            var rotation=g.Call(typeof(Mathf),"DeltaAngle",null,new[]{typeof(float),typeof(float)},0f,g.Var("Angle",machine.gameObject)).result;
            var magnitude=g.Call(typeof(Mathf),"Abs",null,new[]{typeof(float)},rotation).result;
            var gate=g.Branch(prior,g.Binary<GreaterOrEqual>(magnitude,26f)); g.Link(gate.ifTrue,seen.assign);
            g.Graph.variables.Set(version,true); g.Dirty();
        }

        static void DressPacking(GameObject flow,Func<string,Transform> find,Mesh quad,Material chalk,Material linen,Material ink,Material mint)
        {
            var cloth=find("Düzenleme bezi"); cloth.GetComponent<Renderer>().sharedMaterial=linen;
            var lining=find("Çanta içi"); lining.GetComponent<Renderer>().sharedMaterial=ink;
            var pale=Swatch("Pale seafoam","D8EADD");
            for(int y=0;y<6;y++) for(int x=0;x<5;x++)
                find("Kumaş bölme "+x+" "+y).GetComponent<Renderer>().sharedMaterial=((x+y)%2==0)?mint:pale;
            const string name="Çanta bezinde toplanacak eşyalar";
            var machine=flow.GetComponents<ScriptMachine>().SingleOrDefault(m=>m.graph?.title==name);
            var g=machine?null:new YanYanaGraphAuthor(flow,name);
            var printed=cloth.parent.Find(name);
            if(!printed){printed=new GameObject(name).transform;printed.SetParent(cloth.parent,false);printed.gameObject.SetActive(false);}
            if(g!=null)
            {
                var open=g.Event("OpenWork",arguments:3);
                g.Active(open.trigger,printed.gameObject,g.Binary<Equal>(open.argumentPorts[0],"bag"));
                g.Active(g.Event("LeaveWorkspace",arguments:1).trigger,printed.gameObject,false);
                g.Active(g.Event("Explore").trigger,printed.gameObject,false);
                var restore=g.Event("RestorePhysicalObjects");
                g.Active(restore.trigger,printed.gameObject,g.Binary<Equal>(g.Var("Workspace",flow),"bag"));
            }
            var path=g?.Event("RestorePacking").trigger;
            foreach(var entry in Supplies)
            {
                var item=find("Yerleşim · "+entry.key); var at=new Vector3(item.position.x,Top(cloth).y,item.position.z);
                var pad=item.Find("Yumuşak eşya altlığı").GetComponent<Renderer>().bounds;
                var hit=item.GetComponent<BoxCollider>();
                // Touch the actual fabric footprint. A tall invisible box over the front row
                // otherwise catches taps on the supplies behind it when viewed from the bench.
                hit.center=item.InverseTransformPoint(new Vector3(pad.center.x,pad.max.y+.020f,pad.center.z));
                var dimensions=item.InverseTransformVector(new Vector3(pad.size.x,.025f,pad.size.z));
                hit.size=new Vector3(Mathf.Abs(dimensions.x),Mathf.Abs(dimensions.y),Mathf.Abs(dimensions.z));
                var print=Print(printed,"Beze basılı · "+entry.key,quad,Illustration(entry.art),at,.167f,.167f,180);
                if(g!=null) path=g.Active(path,print.gameObject,g.Binary<Equal>(g.Var("Found."+entry.key,flow),0));
            }
            g?.Dirty();
            var zip=find("Fermuarın sonraki ilmeği");zip.GetComponent<Renderer>().sharedMaterial=Swatch("Apricot","E7A343");
            foreach(string side in new[]{"Left","Right"})
            {
                var zone=find("Rahat askı bölgesi · "+side); zone.GetComponent<Renderer>().sharedMaterial=mint;
                Print(zone,"Dokuma ayar çizgileri",SurfaceMesh("Buckle notches",.11f,Points(-.32f,-.32f,-.32f,.32f),Points(.32f,-.32f,.32f,.32f)),ink,Top(zone),.074f,.049f);
            }
        }

        static void DressMap(Func<string,Transform> find,Mesh quad,Material ink,Material chalk,Material lagoon,Material amber)
        {
            var board=find("Ailecek denenen resimli mahalle planı");
            var buildings=board.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Yüksek bina").ToArray();
            var roofs=board.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Çatı").ToArray();
            var wallColours=new[]{Swatch("Town chalk","E6C99E"),Swatch("Town blue","80B4C1"),Swatch("Town sage","99B9A1")};
            var tile=Swatch("Clay tile","BF6046");
            for(int h=0;h<buildings.Length;h++)
            {
                var house=buildings[h];
                var b=house.bounds;
                house.sharedMaterial=wallColours[h%wallColours.Length];
                var eave=roofs.OrderBy(r=>(r.bounds.center-b.center).sqrMagnitude).First();
                eave.sharedMaterial=tile;
                var gable=eave.transform.Find("Kiremit çatı");
                if(!gable) { gable=new GameObject("Kiremit çatı",typeof(MeshRenderer),typeof(MeshFilter)).transform; gable.SetParent(eave.transform,false); }
                gable.localPosition=Vector3.up*.49f; gable.localRotation=Quaternion.identity;
                gable.localScale=new Vector3(1.02f,2.8f,1.02f);
                gable.gameObject.layer=2; gable.GetComponent<MeshFilter>().sharedMesh=Gable();
                gable.GetComponent<MeshRenderer>().sharedMaterial=tile;
                var windows=SurfaceMesh("House windows",.115f,Points(-.30f,.22f,-.30f,-.13f),Points(0,.22f,0,-.13f),Points(.30f,.22f,.30f,-.13f));
                var print=Print(house.transform,"Cephe pencereleri",windows,chalk,new Vector3(b.center.x,b.center.y,b.min.z-.001f),b.size.x*.90f,b.size.y*.89f);
                print.rotation=Quaternion.Euler(-90,0,0);
            }
            var token=find("Haritadaki aile taşı"); token.GetComponent<Renderer>().sharedMaterial=amber; MarkTouchSize(token,.132f,.132f);
            var feet=SurfaceMesh("Walking footprints",.23f,Points(-.19f,-.30f,-.22f,.09f),Points(.20f,-.03f,.17f,.35f));
            Print(token,"Aile taşının ayak izleri",feet,ink,Top(token),.055f,.055f);
            var target=board.Find("Plan karesi 11");
            target.GetComponent<Renderer>().sharedMaterial=Swatch("Park grass","84BA87");
            var tree=board.Find("Ağacın tacı"); tree.GetComponent<Renderer>().sharedMaterial=Swatch("Park canopy","3D885E");
            foreach(var tuft in new[]{("Yan dal",new Vector3(-.29f,-.03f,.1f),.76f),("Üst dal",new Vector3(.18f,.23f,.04f),.70f)})
            {
                var leaf=tree.Find(tuft.Item1);
                if(!leaf) { leaf=new GameObject(tuft.Item1,typeof(MeshFilter),typeof(MeshRenderer)).transform; leaf.SetParent(tree,false); }
                leaf.localPosition=tuft.Item2; leaf.localScale=Vector3.one*tuft.Item3; leaf.gameObject.layer=2;
                leaf.GetComponent<MeshFilter>().sharedMesh=tree.GetComponent<MeshFilter>().sharedMesh;
                leaf.GetComponent<MeshRenderer>().sharedMaterial=Swatch("Park young leaves","70AA74");
            }
            var meeting=SurfaceMesh("Meeting point",.092f,Points(-.46f,-.46f,-.24f,-.24f,-.24f,-.38f),Points(.46f,-.46f,.24f,-.24f,.38f,-.24f),Points(-.46f,.46f,-.24f,.24f,-.38f,.24f),Points(.46f,.46f,.24f,.24f,.24f,.38f));
            Print(target,"Ağacın buluşma işareti",meeting,ink,Top(target),.196f,.196f);
            var lane=SurfaceMesh("Street centre line",.05f,Points(0,-.45f,0,-.19f),Points(0,.19f,0,.45f));
            var accessible=new HashSet<int>(Enumerable.Range(0,12).Where(i=>!buildings.Any(b=>Vector2.Distance(new Vector2(b.bounds.center.x,b.bounds.center.z),new Vector2(board.Find("Plan karesi "+i).position.x,board.Find("Plan karesi "+i).position.z))<.07f)));
            foreach(int i in accessible)
            {
                var square=board.Find("Plan karesi "+i); var top=Top(square);
                foreach(int next in new[]{i%3<2?i+1:-1,i+3}) if(accessible.Contains(next))
                {
                    var other=Top(board.Find("Plan karesi "+next));
                    Print(square,"Komşu yol · "+next,lane,lagoon,(top+other)*.5f,.115f,.126f,next==i+1?90:0);
                }
            }
        }

        static Mesh Gable()
        {
            const string name="Toy house roof";
            if(library.TryGetValue(name,out var saved)) return (Mesh)saved;
            var a=new Vector3(-.5f,0,-.5f); var b=new Vector3(.5f,0,-.5f); var c=new Vector3(0,1,-.5f);
            var back=Vector3.forward;
            var vertices=new[]{a,c,b,a+back,b+back,c+back,a,a+back,c+back,c,c,c+back,b+back,b};
            var mesh=new Mesh{name=name,vertices=vertices,triangles=new[]{0,1,2,3,4,5,6,7,8,6,8,9,10,11,12,10,12,13}};
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); AssetDatabase.AddObjectToAsset(mesh,LibraryPath); library.Add(name,mesh); return mesh;
        }

        static void DressFieldActivities(Func<string,Transform> find,Mesh quad,Mesh arrow,Mesh ring,Material chalk,Material ink,Material blue,Material lagoon,Material coral)
        {
            var river=find("Oyun nehri"); river.GetComponent<Renderer>().sharedMaterial=blue;
            var rails=SurfaceMesh("Bridge socket",.07f,Points(-.44f,-.48f,-.44f,-.29f),Points(.44f,-.48f,.44f,-.29f),Points(-.44f,.48f,-.44f,.29f),Points(.44f,.48f,.44f,.29f));
            for(int i=0;i<3;i++) Print(river,"Tahta yatağı · "+i,rails,chalk,Top(river)+Vector3.right*((i-1)*.20f),.18f,.26f);
            var valve=find("Su vanası"); var hand=valve.GetComponent<Renderer>();
            if(hand) Print(valve,"Vananın dönüş yönü",SurfaceMesh("Valve arrow",.1f,Arc(.38f,-100,155),Points(.35f,-.13f,.16f,-.35f,.03f,-.13f)),chalk,Top(valve),hand.bounds.size.x*.85f,hand.bounds.size.z*.85f);
            var port=find("İdil’in hortum bağlantısı"); if(port.TryGetComponent<Renderer>(out var metal)) metal.sharedMaterial=lagoon;
            foreach(int i in new[]{0,1,2})
            {
                var dest=find("İhtiyaç simgesi "+i); var token=find("Taşınan ihtiyaç işareti "+i);
                foreach(var role in new[]{dest,token})
                {
                    var plate=role.Find("Simge zemini"); var r=plate.GetComponent<Renderer>();r.sharedMaterial=new[]{blue,coral,lagoon}[i];
                    Print(plate,"İhtiyaç işaretinin çerçevesi",ring,chalk,Top(plate),r.bounds.size.x*1.11f,r.bounds.size.z*1.11f);
                }
            }
            foreach(int i in new[]{0,1}) find("Doğrulama yuvası "+i).GetComponent<Renderer>().sharedMaterial=i==0?blue:lagoon;
        }
    }
}
