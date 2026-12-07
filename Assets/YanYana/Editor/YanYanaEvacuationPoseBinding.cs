// Focused Editor migration: native clips and scene graphs, no new player behaviour.
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaAdventureBuilder
    {
        static object EvacBoundValue(FlowGraph graph,ValueInput input)
        {
            var connection=graph.valueConnections.FirstOrDefault(c=>c.destination==input);
            if(connection!=null)return connection.source.unit is Literal literal?literal.value:(object)connection.source;
            return input.unit.defaultValues.TryGetValue(input.key,out var value)?value:null;
        }
        [MenuItem("Tools/Yan Yana/Art/Bind Explicit Evacuation Pose Samples")]
        public static void BindExplicitEvacuationPoseSamples()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");HydrateQuakeContext();var intro=flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");var g=new YanYanaGraphAuthor(intro);int changed=0;
            foreach(string who in new[]{"Ada","Efe"})
            {
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaEvacuationVisualRepairs.ProtectionMesh(who));if(!mesh)throw new InvalidOperationException("Bake explicit samples first.");
                var set=g.Graph.units.OfType<SetMember>().Single(u=>u.member.name=="sharedMesh"&&EvacBoundValue(g.Graph,u.input) is Mesh old&&old.name==who+"_EvacProtection");
                var edge=g.Graph.valueConnections.SingleOrDefault(c=>c.destination==set.input);
                if(edge!=null&&edge.source.unit is Literal literal)literal.value=mesh;else set.defaultValues[set.input.key]=mesh;changed++;
            }
            g.Dirty();var scene=SceneManager.GetActiveScene();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();Debug.Log("EVAC explicit native pose meshes bound="+changed);
        }
        [MenuItem("Tools/Yan Yana/Art/Bind Evacuation Push Surface")]
        public static void BindEvacuationPushSurface()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");HydrateQuakeContext();var scene=SceneManager.GetActiveScene();
            var intro=flow.GetComponents<ScriptMachine>().Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");var g=new YanYanaGraphAuthor(intro);
            if(Variables.Object(flow).IsDefined("EvacPushSurfaceV1"))throw new InvalidOperationException("Push surface already bound; update the asset.");
            var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaEvacuationVisualRepairs.PushFitMesh);if(!mesh)throw new InvalidOperationException("Fit the push surface first.");var settings=YanYanaEvacuationVisualRepairs.ReadPush();
            var normal=AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaIntroHandSeams.NormalMesh);var firstArm=cast["Ada"].GetComponentInChildren<Animator>().GetBoneTransform(HumanBodyBones.LeftUpperArm);
            var restore=g.Graph.units.OfType<SetMember>().Single(u=>u.member.name=="sharedMesh"&&EvacBoundValue(g.Graph,u.input) as Mesh==normal&&g.Graph.controlConnections.Any(c=>c.source==u.assigned&&c.destination.unit is SetMember nextPosition&&nextPosition.member.name=="localPosition"&&EvacBoundValue(g.Graph,nextPosition.target) as Transform==firstArm));
            var before=g.Graph.controlConnections.Where(c=>c.destination==restore.assign).ToArray();var next=g.Graph.controlConnections.Single(c=>c.source==restore.assigned).destination;
            for(int i=0;i<6;i++){if(!(next.unit is SetMember position)||position.member.name!="localPosition")throw new InvalidOperationException("Unexpected intro restoration chain.");next=g.Graph.controlConnections.Single(c=>c.source==position.assigned).destination;}
            var choose=g.Branch(null,g.Binary<Greater>(g.Var("EvacBoxAmount",flow),0f));foreach(var edge in before){g.Graph.controlConnections.Remove(edge);g.Link(edge.source,choose.enter);}
            g.Link(choose.ifFalse,restore.assign);var skin=cast["Ada"].GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);
            // Explicitly use all four weights: Auto corrupted the native rendered mesh despite correct CPU skinning.
            skin.quality=SkinQuality.Bone4;EditorUtility.SetDirty(skin);
            var originalBones=settings.bonePaths.Select(path=>cast["Ada"].transform.Find(path)).ToArray();var p=g.Set(choose.ifTrue,typeof(SkinnedMeshRenderer),"bones",skin,originalBones.Concat(originalBones).ToArray());p=g.Set(p,typeof(SkinnedMeshRenderer),"sharedMesh",skin,mesh);for(int i=0;i<settings.paths.Length;i++)p=g.Set(p,typeof(Transform),"localPosition",cast["Ada"].transform.Find(settings.paths[i]),settings.positions[i]);
            if(mesh.GetBlendShapeIndex(YanYanaEvacuationVisualRepairs.PushShape)>=0)p=g.Do(p,typeof(SkinnedMeshRenderer),"SetBlendShapeWeight",skin,new[]{typeof(int),typeof(float)},mesh.GetBlendShapeIndex(YanYanaEvacuationVisualRepairs.PushShape),g.Binary<ScalarMultiply>(g.Var("EvacBoxAmount",flow),100f));g.Link(p,next);
            var animator=cast["Ada"].GetComponentInChildren<Animator>();int patched=0;
            foreach(var machine in flow.GetComponents<ScriptMachine>().Where(m=>m.graph.title.StartsWith(EvacPrefix)))
            {
                var edit=new YanYanaGraphAuthor(machine);
                foreach(var call in edit.Graph.units.OfType<InvokeMember>().Where(u=>u.member.name=="TransformPoint"||u.member.name=="TransformVector").ToArray())
                {
                    var target=EvacBoundValue(edit.Graph,call.target) as Transform;bool right=target==animator.GetBoneTransform(HumanBodyBones.RightHand);if(!right&&target!=animator.GetBoneTransform(HumanBodyBones.LeftHand))continue;
                    var port=call.inputParameters[0];foreach(var edge in edit.Graph.valueConnections.Where(c=>c.destination==port).ToArray())edit.Graph.valueConnections.Remove(edge);edit.Bind(port,settings.hands.hands.Single(h=>h.right==right).palm);patched++;
                }
                edit.Dirty();
            }
            if(patched<4)throw new InvalidOperationException("Missing evacuation palm constraints: "+patched);
            var restoreNext=g.Graph.controlConnections.Single(c=>c.source==restore.assigned);var restoreDestination=restoreNext.destination;g.Graph.controlConnections.Remove(restoreNext);g.Link(g.Set(restore.assigned,typeof(SkinnedMeshRenderer),"bones",skin,originalBones),restoreDestination);
            g.Initial("EvacPushSurfaceV1",true);g.Dirty();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        }
        [MenuItem("Tools/Yan Yana/Art/Bind Native Evacuation Protection")]
        public static void BindNativeEvacuationProtection()
        {
            if(EditorApplication.isPlaying)throw new InvalidOperationException("Edit Mode only.");
            HydrateQuakeContext();var scene=SceneManager.GetActiveScene();var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ScriptMachine>(true)).ToArray();
            var intro=all.Single(m=>m.graph.title=="Bizim mahalle · hafif kutuyu iki farklı yoldan taşı");var g=new YanYanaGraphAuthor(intro);
            if(Variables.Object(flow).IsDefined("EvacNativeProtectionV1"))throw new InvalidOperationException("Native protection is already bound; update assets in place.");
            var late=g.Graph.units.OfType<Unity.VisualScripting.LateUpdate>().Single();var old=g.Graph.controlConnections.Single(c=>c.source==late.trigger);var restore=old.destination;g.Graph.controlConnections.Remove(old);
            var phase=g.Branch(late.trigger,Is(g,g.Var("Phase",flow),31));var p=phase.ifTrue;
            foreach(string who in new[]{"Ada","Efe"})
            {
                var skin=cast[who].GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);var folder=YanYanaEvacuationVisualRepairs.AssetFolder;
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(YanYanaEvacuationVisualRepairs.ProtectionMesh(who));var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(folder+"/"+who+"_Protection.anim");if(!mesh||!clip)throw new InvalidOperationException("Missing protection assets for "+who);
                p=g.Set(p,typeof(SkinnedMeshRenderer),"sharedMesh",skin,mesh);
                p=g.Do(p,typeof(AnimationClip),"SampleAnimation",clip,new[]{typeof(GameObject),typeof(float)},cast[who],g.Var("EvacAfterAmount",flow));
            }
            g.SetVar(p,"EvacProtectionApplied",true,flow);
            var release=g.Branch(phase.ifFalse,g.Var("EvacProtectionApplied",flow));p=release.ifTrue;
            foreach(string who in new[]{"Ada","Efe"})
            {
                var data=YanYanaEvacuationVisualRepairs.ReadBake(who);var skin=cast[who].GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);
                p=g.Set(p,typeof(SkinnedMeshRenderer),"sharedMesh",skin,AssetDatabase.LoadAssetAtPath<Mesh>(data.sourceMesh));
                for(int i=0;i<data.paths.Length;i++)
                {
                    var target=string.IsNullOrEmpty(data.paths[i])?cast[who].transform:cast[who].transform.Find(data.paths[i]);if(!target)throw new InvalidOperationException(data.paths[i]);
                    p=g.Set(p,typeof(Transform),"localPosition",target,data.originalPositions[i]);
                    p=g.Set(p,typeof(Transform),"localRotation",target,data.originalRotations[i]);
                }
            }
            p=g.SetVar(p,"EvacProtectionApplied",false,flow);g.Link(p,restore);g.Link(release.ifFalse,restore);
            g.Initial("EvacNativeProtectionV1",true);g.Initial("EvacProtectionApplied",false);
            int disabled=0;
            foreach(string who in new[]{"Ada","Efe"})
            foreach(var machine in cast[who].GetComponentsInChildren<ScriptMachine>(true).Where(m=>m.graph.title=="Başını koruyan el ve gerçek tutunma teması"))
            {
                foreach(var literal in machine.graph.units.OfType<Literal>().Where(l=>l.value is int n&&n==31)){literal.value=-31;disabled++;}
                foreach(var unit in machine.graph.units)foreach(var key in unit.defaultValues.Keys.ToArray())if(unit.defaultValues[key] is int n&&n==31){unit.defaultValues[key]=-31;disabled++;}
                EditorUtility.SetDirty(machine);
            }
            if(disabled==0)throw new InvalidOperationException("Expected old aftershock hand-IK branches.");
            g.Dirty();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();Debug.Log("EVAC_NATIVE_PROTECTION_BOUND: two native clips follow the production drag amount; old home protection remains scoped to Phase 1. Retired aftershock comparisons="+disabled);
        }
    }
}
