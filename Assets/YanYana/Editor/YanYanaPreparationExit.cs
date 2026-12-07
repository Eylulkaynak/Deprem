using System;
using System.Linq;
using System.Collections.Generic;
using Deprem.Story;
using TMPro;
using Unity.VisualScripting;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaPreparationExit
    {
        // Loaded before the saved workspace is dispatched. The old shelf and table
        // workspace names fall through to Explore, keeping the player's other choices.
        internal static void RetireToyDelivery(YanYanaGraphAuthor graph, CustomEvent migrate)
        {
            FinishFittedBackpack(graph);
            ShowFittedBackpackGoal(graph.Owner);
            graph.Initial("IntroDone", 1);
            graph.Initial("IntroStage", 4);
            graph.Initial("IntroCourseCleared", 1);
            var old = graph.Graph.controlConnections.SingleOrDefault(c => c.source == migrate.trigger);
            if (old != null)
            {
                if (old.destination.unit is SetVariable set &&
                    Equals(YanYanaActivityPresentation.Constant(set.name), "IntroCourseCleared")) return;
                graph.Graph.controlConnections.Remove(old);
            }
            var cleared = graph.SetVar(migrate.trigger, "IntroCourseCleared", 1);
            var finished = graph.SetVar(cleared, "IntroStage", 4);
            graph.SetVar(finished, "IntroDone", 1);
            graph.Dirty();
        }

        static void ShowFittedBackpackGoal(GameObject flow)
        {
            var machine = flow.GetComponents<ScriptMachine>().Single(m => m.graph.title == "Hazırladığın çantayla gerçekten yürü · 1");
            const string version = "ShowWornBackpackGoal";
            if (machine.graph.variables.IsDefined(version)) return;
            var g = new YanYanaGraphAuthor(machine);
            var caption = g.Graph.units.OfType<SetMember>().Single(s => s.member.name == "text" &&
                Equals(YanYanaActivityPresentation.Constant(s.input), "Çantan hazır"));
            var refresh = g.Event("RefreshCarryGoal");
            var ready = g.Branch(refresh.trigger, g.Binary<And>(g.Binary<Equal>(g.Var("Phase"), 0),
                g.Binary<Equal>(g.Var("BagReady"), 1)));
            g.Link(ready.ifTrue, caption.assign);
            g.Graph.variables.Set(version, true);
            g.Dirty();
        }

        static void FinishFittedBackpack(YanYanaGraphAuthor graph)
        {
            const string version = "ReadyWhenBackpackFits";
            if (graph.Graph.variables.IsDefined(version)) return;
            var check = graph.Graph.units.OfType<CustomEvent>().Single(e =>
                Equals(YanYanaActivityPresentation.Constant(e.name), "CheckBagStraps"));
            var bothStraps = (If)graph.Graph.controlConnections.Single(c => c.source == check.trigger).destination.unit;
            graph.Graph.controlConnections.Remove(graph.Graph.controlConnections.Single(c => c.source == bothStraps.ifTrue));
            ControlOutput Wear(ControlOutput path)
            {
                path = graph.SetVar(path, "BagCarryActive", 0);
                path = graph.SetVar(path, "BagCarryStep", 2);
                path = graph.SetVar(path, "BagCarried", 1);
                return graph.SetVar(path, "BagReady", 1);
            }
            graph.Send(Wear(bothStraps.ifTrue), graph.Owner, "Explore");

            // Old checkpoints could be saved after the straps but before either footprint.
            var restore = graph.Event("RestorePhysicalObjects");
            var fitted = graph.Binary<And>(graph.Binary<Equal>(graph.Var("BagClosed"), 1),
                graph.Binary<And>(graph.Binary<Equal>(graph.Var("BagStrapLeft"), 1), graph.Binary<Equal>(graph.Var("BagStrapRight"), 1)));
            var unfinished = graph.Binary<And>(graph.Binary<Equal>(graph.Var("Phase"), 0), graph.Binary<Equal>(graph.Var("BagReady"), 0));
            var old = graph.Branch(restore.trigger, graph.Binary<And>(fitted, unfinished));
            var oldBench = graph.Branch(Wear(old.ifTrue), graph.Binary<Equal>(graph.Var("SavedWorkspace"), "bagfit"));
            graph.SetVar(oldBench.ifTrue, "SavedWorkspace", "");
            graph.Graph.variables.Set(version, true);
            graph.Dirty();
        }

        [MenuItem("Tools/Yan Yana/Gameplay/Start At Family Preparation")]
        public static void StartAtPreparation()
        {
            var scene = SceneManager.GetActiveScene();
            if (Application.isPlaying || scene.path != YanYanaAdventureBuilder.ScenePath)
                throw new InvalidOperationException("Open the adventure scene in Edit mode.");
            var flow = scene.GetRootGameObjects().Single(root => root.name.StartsWith("01 Akış"));
            var migration = (from machine in flow.GetComponents<ScriptMachine>()
                             from ev in machine.graph.units.OfType<CustomEvent>()
                             where Equals(YanYanaActivityPresentation.Constant(ev.name), "MigrateIntroSave")
                             select (machine, ev)).Single();
            Undo.RecordObjects(new UnityEngine.Object[]{migration.machine, flow.GetComponent<Variables>()}, "Start at family preparation");
            RetireToyDelivery(new YanYanaGraphAuthor(migration.machine), migration.ev);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        // Keep the original saved workspace key readable, including saves inside the retired activity.
        internal static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            var roots=scene.GetRootGameObjects();
            var flow=roots.Single(r=>r.name.StartsWith("01 Akış"));
            var nodes=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToLookup(t=>t.name);
            nodes["Efe’nin küçük köprü oyunu"].Single().gameObject.SetActive(false);
            var done=nodes["PreparationDone"].Single().GetComponentInChildren<TMP_Text>(true);
            done.text="Hazırlığı bitir";
            foreach(var machine in flow.GetComponents<ScriptMachine>())
            {
                var g=new YanYanaGraphAuthor(machine);
                var check=g.Graph.units.OfType<CustomEvent>().FirstOrDefault(e=>Equals(YanYanaActivityPresentation.Constant(e.name),"BeginSiblingCheck"));
                if(check!=null) AllowSiblingApproach(g,check);
                if(g.Graph.title=="Deprem etkileşimi · korunma akışı")
                    StageQuakeEntry(g,who=>nodes["Anchor_Cover"+who].Single().position);
                foreach(var send in g.Graph.units.OfType<TriggerCustomEvent>().Where(e=>Equals(YanYanaActivityPresentation.Constant(e.name),"ToyBridge")).ToArray())
                {
                    // Both the preparation button and the bridge checkpoint advance to the earthquake.
                    var link=g.Graph.controlConnections.Single(c=>c.destination==send.enter);
                    var before=link.source;
                    g.Graph.controlConnections.Remove(link);
                    g.Link(g.SetVar(before,"IntroCourseCleared",1),send.enter);
                    g.Replace(send.name,"BeginQuake");
                }
                foreach(var unit in g.Graph.units)
                {
                    if(unit is Literal literal && literal.value is string text)literal.value=CurrentText(text);
                    foreach(string k in unit.defaultValues.Keys.ToArray())
                        if(unit.defaultValues[k] is string label)unit.defaultValues[k]=CurrentText(label);
                }
                g.Dirty();
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }

        // Meet on the side Ada is already approaching from. The former fixed offset could fall
        // behind the table or on the far side of Efe, leaving the story locked after the quake.
        static void AllowSiblingApproach(YanYanaGraphAuthor graph, CustomEvent check)
        {
            const string marker = "SiblingApproachFromEitherSide";
            if (graph.Graph.variables.IsDefined(marker)) return;
            var path = new HashSet<IUnit>();
            var open = new Queue<IUnit>();
            open.Enqueue(check);
            while (open.Count > 0)
            {
                var unit = open.Dequeue();
                if (!path.Add(unit)) continue;
                foreach (var edge in graph.Graph.controlConnections.Where(c => c.source.unit == unit))
                    open.Enqueue(edge.destination.unit);
            }
            var walk = path.OfType<InvokeMember>().Single(u => u.member.name == "TrySetDestination");
            var wait = path.OfType<WaitUntilUnit>().Single();
            var face = path.OfType<InvokeMember>().Single(u => u.member.name == "FaceTowards" &&
                YanYanaActivityPresentation.Constant(u.target) is StoryPlayerMovement);
            var ada = (StoryPlayerMovement)YanYanaActivityPresentation.Constant(face.target);
            var sibling = (StorySiblingFollower)YanYanaActivityPresentation.Constant(
                path.OfType<InvokeMember>().Single(u => u.member.name == "SetFollowing").target);
            var adaPosition = graph.Get(typeof(Transform), "position", ada.transform);
            var siblingPosition = graph.Get(typeof(Transform), "position", sibling.transform);
            var goal = graph.Call(typeof(Vector3), "MoveTowards", null,
                new[]{typeof(Vector3),typeof(Vector3),typeof(float)}, siblingPosition, adaPosition, .49f);
            graph.Replace(walk.inputParameters[0], goal.result);
            var gap = graph.Call(typeof(Vector3), "Distance", null,
                new[]{typeof(Vector3),typeof(Vector3)}, adaPosition, siblingPosition);
            var close = graph.Binary<Less>(gap.result,.64f);
            var clock = graph.Get(typeof(Time), "time");
            ControlOutput Unplug(ControlInput target)
            {
                var connection = graph.Graph.controlConnections.Single(c => c.destination == target);
                var source = connection.source;
                graph.Graph.controlConnections.Remove(connection);
                return source;
            }
            graph.Initial("SiblingApproachDeadline",0f);
            graph.Initial("SiblingApproachStarted",false);
            graph.Link(graph.SetVar(Unplug(walk.enter),"SiblingApproachDeadline",graph.Binary<ScalarSum>(clock,9f)),walk.enter);
            graph.Link(graph.SetVar(Unplug(wait.enter),"SiblingApproachStarted",walk.result),wait.enter);
            var finished = graph.Binary<Or>(graph.Negate(graph.Var("SiblingApproachStarted")),
                graph.Binary<Greater>(clock,graph.Var("SiblingApproachDeadline")));
            graph.Replace(wait.condition, graph.Binary<Or>(close,finished));
            var reached = graph.Branch(Unplug(face.enter), close);
            graph.Link(reached.ifTrue,face.enter);
            var retry = graph.SetVar(reached.ifFalse,"Busy",false);
            graph.Send(retry,graph.Owner,"Explore");
            graph.Graph.variables.Set(marker,true);
        }

        internal static void StageQuakeEntry(YanYanaGraphAuthor graph, Func<string,Vector3> coverPosition)
        {
            if(graph.Graph.variables.IsDefined("ChildrenAtShelterEntrance")) return;
            // BeginQuake used to inherit the walk to the toy table. The preparation
            // button and old saves can now arrive from anywhere in the room.
            foreach(string who in new[]{"Ada","Efe"})
            {
                var floor=coverPosition(who)+Vector3.back*1.05f;
                var facing=Quaternion.Euler(0,180,0);
                var setters=graph.Graph.units.OfType<SetVariable>();
                var start=setters.Single(v=>Equals(YanYanaActivityPresentation.Constant(v.name),"QStart"+who));
                var rotation=setters.Single(v=>Equals(YanYanaActivityPresentation.Constant(v.name),"QRotation"+who));
                var pose=graph.Graph.units.OfType<InvokeMember>().Single(v=>v.member.name=="SetAuthoredPose" &&
                    YanYanaActivityPresentation.Constant(v.target) is Component actor && actor.name==who);
                graph.Replace(start.input,floor);
                graph.Replace(rotation.input,facing);
                graph.Replace(pose.inputParameters[0],graph.Var("QStart"+who));
                graph.Replace(pose.inputParameters[1],graph.Var("QRotation"+who));
            }
            graph.Graph.variables.Set("ChildrenAtShelterEntrance",true);
        }

        public static void BakePlayability()
        {
            var scene=EditorSceneManager.OpenScene(YanYanaAdventureBuilder.ScenePath);
            Apply();
            YanYanaCarryEase.Apply();
            YanYanaMotionRepair.Apply();
            YanYanaApartmentWalls.Apply();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new System.IO.IOException("Could not save Yan Yana");
            AssetDatabase.SaveAssets();
            MinigameSceneCatalog.PublishBuildSettings();
            Debug.Log("Saved Yan Yana playability and Eşik build scenes.");
        }
        static string CurrentText(string text)
        {
            if(text=="Köprüyü kur" || text=="Efe ile oyuna geç" || text=="Efe’ye oyuncak köprüsünü kur")return "Hazırlığı bitir";
            if(text.Contains("Köprü kurabilir miyiz?"))return "Efe: Hazırım!";
            if(text.Contains("Köprüyü hazırlıklardan sonra"))return "Efe: Çantamız masada!";
            return text;
        }
    }
}
