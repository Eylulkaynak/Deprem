// Editor authoring only. The scene runs native Cinemachine/particles and graph nodes.
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;
using Unity.VisualScripting;

namespace YanYana.Editor
{
    public static partial class YanYanaAdventureBuilder
    {
        const string AftershockPresentationTitle = "Birlikte dışarı · görünen ara sarsıntı";

        [MenuItem("Tools/Yan Yana/Art/Repair Together Outside Aftershock")]
        public static void RepairTogetherOutsideAftershock()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.path != ScenePath)
                throw new InvalidOperationException("Open Adventure in Edit Mode.");
            HydrateQuakeContext();
            foreach (var old in flow.GetComponents<ScriptMachine>().Where(m => m.graph.title == AftershockPresentationTitle).ToArray())
                UnityEngine.Object.DestroyImmediate(old);

            const string profilePath = Root + "Animation/EvacuationAftershockNoise.asset";
            var profile = AssetDatabase.LoadAssetAtPath<NoiseSettings>(profilePath);
            if (!profile) { profile = ScriptableObject.CreateInstance<NoiseSettings>(); AssetDatabase.CreateAsset(profile, profilePath); }
            NoiseSettings.NoiseParams Channel(float frequency, float amplitude) => new NoiseSettings.NoiseParams { Frequency = frequency, Amplitude = amplitude, Constant = true };
            profile.PositionNoise = new[] { new NoiseSettings.TransformNoiseParams { X = Channel(5.3f, .034f), Y = Channel(7.1f, .019f), Z = Channel(4.3f, .008f) } };
            profile.OrientationNoise = new[] { new NoiseSettings.TransformNoiseParams { X = Channel(4.1f, .32f), Y = Channel(5.7f, .22f), Z = Channel(6.3f, .65f) } };
            EditorUtility.SetDirty(profile);
            var shot = QuakeFind("Yakından incele · aftershock").GetComponent<CinemachineCamera>();
            var noise = shot.GetComponent<CinemachineBasicMultiChannelPerlin>();
            if (!noise) noise = shot.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
            noise.NoiseProfile = profile; noise.AmplitudeGain = 0; noise.FrequencyGain = 1;
            EditorUtility.SetDirty(noise);

            const string detailName = "EVAC · ara sarsıntı tozu ve sesi";
            foreach (var old in QuakeAll<Transform>().Where(t => t.name == detailName).ToArray())
                UnityEngine.Object.DestroyImmediate(old.gameObject);
            var details = new GameObject(detailName); details.transform.SetParent(presentation.transform, false);
            details.transform.position = new Vector3(-3.15f, 1.35f, -4.45f);
            var sound = details.AddComponent<AudioSource>();
            sound.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "Audio/QuakeRoomRumble.wav");
            if (!sound.clip) throw new InvalidOperationException("Aftershock rumble clip missing.");
            sound.playOnAwake = false; sound.loop = true; sound.volume = .28f; sound.spatialBlend = 0;
            var source = QuakeFind("Sarsıntıda kısa stilize toz").GetComponent<ParticleSystem>();
            var dust = UnityEngine.Object.Instantiate(source, details.transform);
            dust.name = "Merdiven sahanlığında ince toz";
            dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            dust.transform.localPosition = Vector3.zero; dust.transform.localRotation = Quaternion.Euler(90, 0, 0); dust.transform.localScale = Vector3.one;
            var config = dust.main; config.loop = true; config.playOnAwake = true; config.duration = 1;
            config.startLifetime = new ParticleSystem.MinMaxCurve(.65f, 1.05f);
            config.startSpeed = new ParticleSystem.MinMaxCurve(.03f, .12f);
            config.startSize = new ParticleSystem.MinMaxCurve(.018f, .045f);
            config.startColor = new Color(.76f, .65f, .47f, .5f);
            config.gravityModifier = .08f; config.maxParticles = 35; config.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = dust.emission; emission.enabled = true; emission.SetBursts(Array.Empty<ParticleSystem.Burst>()); emission.rateOverTime = 16;
            var shape = dust.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(1.4f, .65f, .05f);
            dust.gameObject.SetActive(false);

            var g = new YanYanaGraphAuthor(flow, AftershockPresentationTitle);
            g.Initial("EvacAfterShake", 0f);
            object phase = EvacPhase(g, 31);
            object shaking = And(g, phase, Is(g, g.Var("EvacAfterRising", flow), false));
            var active = g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger, And(g, shaking, EvacUnpaused(g)));
            var amount = g.Call(typeof(Mathf), "MoveTowards", null, new[] { typeof(float), typeof(float), typeof(float) },
                g.Var("EvacAfterShake", flow), 1f, g.Binary<ScalarMultiply>(g.Get(typeof(Time), "deltaTime"), 4f)).result;
            var p = g.SetVar(active.ifTrue, "EvacAfterShake", amount);
            var camera = g.Branch(p, Is(g, g.Var("ReducedMotion", flow), false));
            g.Set(camera.ifTrue, typeof(CinemachineBasicMultiChannelPerlin), "AmplitudeGain", noise, g.Var("EvacAfterShake", flow));
            g.Set(camera.ifFalse, typeof(CinemachineBasicMultiChannelPerlin), "AmplitudeGain", noise, 0f);
            p = g.SetVar(active.ifFalse, "EvacAfterShake", 0f);
            g.Set(p, typeof(CinemachineBasicMultiChannelPerlin), "AmplitudeGain", noise, 0f);
            g.Active(g.Add(new Unity.VisualScripting.Update()).trigger, dust.gameObject, And(g, shaking, EvacUnpaused(g)));
            var audible = g.Branch(g.Add(new Unity.VisualScripting.Update()).trigger, And(g, And(g, shaking, EvacUnpaused(g)), g.Var("Sound", flow)));
            var quiet = g.Branch(audible.ifTrue, Is(g, g.Get(typeof(AudioSource), "isPlaying", sound), false));
            g.Do(quiet.ifTrue, typeof(AudioSource), "Play", sound, NoArgs);
            g.Do(audible.ifFalse, typeof(AudioSource), "Pause", sound, NoArgs);
            g.Dirty();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("EVAC_AFTERSHOCK_REPAIRED: camera noise, falling dust and rumble follow the same phase, pause and completion gates.");
        }
    }
}
