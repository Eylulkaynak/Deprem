using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    internal static class YanYanaRoomInk
    {
        const string Path=YanYanaApartmentArt.Root+"/SalonRenderer.asset";
        const string Title="Salonun çizgi tonu";
        internal static int Slot()
        {
            var source=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Path);
            if(!source)return YanYanaScenePolish.InkSlot();
            var pipeline=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            var slots=new SerializedObject(pipeline).FindProperty("m_RendererDataList");
            return Enumerable.Range(0,slots.arraySize).Single(i=>slots.GetArrayElementAtIndex(i).objectReferenceValue==source);
        }

        internal static void Apply(GameObject flow)
        {
            var render=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Path);
            if(!render)
            {
                if(!AssetDatabase.CopyAsset(YanYanaActivityPresentation.RendererPath,Path))throw new InvalidOperationException(Path);
                render=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Path);
            }
            var contour=render.rendererFeatures.OfType<FullScreenPassRendererFeature>().Single(f=>f.name=="Contour Ink");
            string inkPath=YanYanaApartmentArt.Root+"/Surfaces/Salon çizgisi.mat";
            var ink=AssetDatabase.LoadAssetAtPath<Material>(inkPath);
            if(!ink){ink=new Material(contour.passMaterial);AssetDatabase.CreateAsset(ink,inkPath);}
            ink.SetColor("_InkColor",new Color(.16f,.115f,.095f,.49f));ink.SetFloat("_Width",2.65f);ink.SetFloat("_Crease",.35f);
            contour.requirements=ScriptableRenderPassInput.Depth;
            contour.passMaterial=ink;
            EditorUtility.SetDirty(ink);EditorUtility.SetDirty(contour);EditorUtility.SetDirty(render);
            int roomSlot=-1;
            foreach(string platform in new[]{"Mobile","PC"})
            {
                var profile=AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/"+platform+"_RPAsset.asset");
                var serialized=new SerializedObject(profile);var slots=serialized.FindProperty("m_RendererDataList");
                int index=Enumerable.Range(0,slots.arraySize).FirstOrDefault(i=>slots.GetArrayElementAtIndex(i).objectReferenceValue==render);
                if(slots.GetArrayElementAtIndex(index).objectReferenceValue!=render)
                {
                    index=slots.arraySize;slots.InsertArrayElementAtIndex(index);
                    slots.GetArrayElementAtIndex(index).objectReferenceValue=render;serialized.ApplyModifiedProperties();
                }
                if(roomSlot!=-1 && roomSlot!=index)throw new InvalidOperationException("Renderer slots differ across platforms");
                roomSlot=index;
            }
            var components=flow.GetComponents<ScriptMachine>();
            var bench=components.Single(m=>m.graph!=null && m.graph.units.OfType<InvokeMember>().Any(u=>u.member.name=="SetRenderer") && m.graph.title!=Title);
            var original=bench.graph.units.OfType<InvokeMember>().Single(u=>u.member.name=="SetRenderer");
            var selection=(SelectUnit)original.inputParameters[0].connection.source.unit;
            int closeSlot=Convert.ToInt32(YanYanaActivityPresentation.Constant(selection.ifTrue));
            var camera=flow.scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Camera>(true)).Single(c=>c.CompareTag("MainCamera")).GetUniversalAdditionalCameraData();
            camera.SetRenderer(roomSlot);
            camera.antialiasing = AntialiasingMode.None;
            EditorUtility.SetDirty(camera);
            var old=components.SingleOrDefault(m=>m.graph?.title==Title);
            if(old)old.nest.embed=new FlowGraph {title=Title};
            var g=old?new YanYanaGraphAuthor(old):new YanYanaGraphAuthor(flow,Title);
            const string previous="Salon - son kamera";
            g.Initial(previous,-1);
            var phase=g.Var("Phase");
            var workspace=g.Var("Workspace");
            var home=g.Binary<And>(g.Binary<Less>(phase,3),g.Binary<Equal>(workspace,""));
            var sibling=g.Binary<And>(g.Binary<Equal>(phase,2),g.Binary<Equal>(workspace,"sibling"));
            var paintedStreet=g.Binary<And>(g.Binary<GreaterOrEqual>(phase,4),g.Binary<LessOrEqual>(phase,8));
            var softInk=g.Binary<Or>(g.Binary<Or>(home,sibling),paintedStreet);
            var desired=g.Choose(g.Var("UsingFlashlightCamera"),closeSlot,g.Choose(softInk,roomSlot,YanYanaScenePolish.InkSlot()));
            var frame=g.Add(new Unity.VisualScripting.LateUpdate());
            var changed=g.Branch(frame.trigger,g.Negate(g.Binary<Equal>(desired,g.Var(previous))));
            var applied=g.Do(changed.ifTrue,typeof(UniversalAdditionalCameraData),"SetRenderer",camera,new[]{typeof(int)},desired);
            g.SetVar(applied,previous,desired);g.Dirty();
        }
    }
}
