// Editor-only visual inspection. Uses the saved meshes and Animator controllers without modifying them.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static class YanYanaCastMotionReview
    {
        const string Output = "ClientExports/YanYana/CharacterRefresh/MotionReview";
        const string Temp = ".codex_tmp/cast_motion_review_20261012";
        const string Ffmpeg = ".codex_tmp/kktc_visual_20260908/video_deps/imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe";
        const int Width = 1920, Height = 1080, Fps = 30, FrameCount = 240;
        static IEnumerator<object> run;
        static bool record;
        static bool ownsAnimationMode;
        static string[] filter;
        static readonly List<string> rows = new List<string>();
        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        [Serializable] class ActorReport
        {
            public string actor, controller, avatar;
            public string[] meshes, clips;
            public float speed, savedNavigationSpeed, height;
            public bool stationaryCharacterWalkProbe;
            public int frames, finiteSamples;
            public float minSurfaceY = float.PositiveInfinity, maxLowestSurfaceY = float.NegativeInfinity;
        }

        [MenuItem("Tools/Yan Yana/QA/Inspect All Cast In Motion")]
        public static void InspectAll() => Start(false, null);
        [MenuItem("Tools/Yan Yana/QA/Preview Cast Motion Recording")]
        public static void Preview() => Start(true, new[] { "Ada", "Eren", "Ece", "Aylin" });
        [MenuItem("Tools/Yan Yana/QA/Probe Native Cast Motion")]
        public static void Probe() => Start(true, new[] { "Ada" });
        [MenuItem("Tools/Yan Yana/QA/Record All Cast In Motion")]
        public static void RecordAll() => Start(true, null);
        [MenuItem("Tools/Yan Yana/QA/Cancel Cast Motion Review")]
        public static void Cancel()
        {
            EditorApplication.update -= Tick;
            if (run != null) { run.Dispose(); run = null; }
            if(ownsAnimationMode){AnimationMode.StopAnimationMode();ownsAnimationMode=false;}
            AssemblyReloadEvents.beforeAssemblyReload -= Cancel;
        }

        static void Start(bool movie, string[] names)
        {
            if (EditorApplication.isPlaying || EditorApplication.isCompiling) throw new InvalidOperationException("Review from stable Edit Mode.");
            if (run != null) throw new InvalidOperationException("A cast review is already running.");
            if (SceneManager.GetActiveScene().path != YanYanaAdventureBuilder.ScenePath) throw new InvalidOperationException("Open the adventure scene first.");
            if(AnimationMode.InAnimationMode())throw new InvalidOperationException("Finish the active animation preview before this review.");
            AnimationMode.StartAnimationMode();ownsAnimationMode=true;
            Directory.CreateDirectory(Output); Directory.CreateDirectory(Temp);
            record = movie; filter = names; rows.Clear();
            rows.Add("Unity preview of actual saved SkinnedMeshRenderers and native Animator controllers. No geometry/normal recomputation or asset edits. This isolates visual deformation from gameplay interaction logic.");
            run = Sequence().GetEnumerator();
            AssemblyReloadEvents.beforeAssemblyReload += Cancel;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if(run==null)return;
            try { if (!run.MoveNext()) { Cancel(); File.AppendAllLines(Output + "/review.txt", new[] { "COMPLETE " + DateTime.UtcNow.ToString("O") }); } }
            catch (Exception e)
            {
                Cancel(); File.AppendAllText(Output + "/review.txt", "\nFAILED " + e); UnityEngine.Debug.LogException(e);
            }
            EditorApplication.QueuePlayerLoopUpdate();
        }

        static IEnumerable<object> Sequence()
        {
            var cast = SceneManager.GetActiveScene().GetRootGameObjects().Single(g => g.name.StartsWith("03 Karakterler")).transform;
            var actors = cast.Cast<Transform>().Where(t => t.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s => s.enabled && YanYanaCastAssets.VisibleBranch(s.transform, t))).ToArray();
            File.WriteAllLines(Output + "/cast.txt", actors.Select(t => t.name));
            if (actors.Length != 32) throw new InvalidOperationException("Expected all 32 cast members; found " + actors.Length);
            if (!actors.Select(t => t.name).SequenceEqual(File.ReadAllLines(Temp + "/label-actors.txt"))) throw new InvalidOperationException("Video labels do not match the current scene order.");
            for (int index = 0; index < actors.Length; index++)
            {
                var source = actors[index]; string identity = YanYanaResidentWorkshop.Identity(source.name);
                if (filter != null && !filter.Contains(identity)) continue;
                string key = index.ToString("D2") + "_" + string.Concat(identity.Select(c => char.IsLetterOrDigit(c) ? c : '_'));
                string folder = Output + "/" + key; Directory.CreateDirectory(folder);
                using (var review = new Subject(source, folder, index, record))
                {
                    for (int frame = 0; frame < FrameCount; frame++)
                    {
                        float t = frame / (float)Fps;
                        review.Advance(t);
                        bool sample = frame % 30 == 0 || frame == FrameCount - 1;
                        if (record || sample) review.Render(t, frame, sample);
                        if (sample)
                        {
                            review.Measure(frame);
                            File.WriteAllText(Output + "/progress.txt", $"{index + 1}/32 {source.name} frame={frame}/{FrameCount} movie={record}");
                        }
                        yield return null;
                    }
                    review.Complete();
                    rows.Add(source.name + " | " + review.Summary);
                    File.WriteAllLines(Output + "/review.txt", rows);
                }
            }
        }

        sealed class Subject : IDisposable
        {
            readonly Scene scene;
            readonly GameObject actor;
            readonly Animator animator;
            readonly SkinnedMeshRenderer[] skins;
            readonly int[][] usedVertices;
            readonly PlayableGraph graph;
            readonly AnimatorControllerPlayable controller;
            readonly Camera camera;
            readonly RenderTexture bodyTarget, detailTarget;
            readonly Texture2D composite;
            readonly Mesh baked = new Mesh();
            readonly List<UnityEngine.Object> transient = new List<UnityEngine.Object>();
            readonly ActorReport report;
            readonly string folder;
            readonly StringBuilder metrics = new StringBuilder("frame,skin,lowestY,highestY,finite\n");
            readonly Process encoder;
            readonly StreamWriter encoderLog;
            readonly bool hasSpeed;
            float travel;
            bool encoderClosed;

            public string Summary => $"controller={report.controller} speed={report.speed:F3} frames={report.frames} visibleSkins={skins.Length} surfaceY=[{report.minSurfaceY:F4},{report.maxLowestSurfaceY:F4}]";

            public Subject(Transform source, string destination, int index, bool movie)
            {
                folder = destination; scene = EditorSceneManager.NewPreviewScene();
                try
                {
                actor = UnityEngine.Object.Instantiate(source.gameObject);
                SceneManager.MoveGameObjectToScene(actor, scene);
                actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                // The preview runs native animation only. All gameplay and navigation stay in the saved scene.
                foreach (var behaviour in actor.GetComponentsInChildren<Behaviour>(true)) if (!(behaviour is Animator)) behaviour.enabled = false;
                foreach (var c in actor.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                actor.SetActive(true);
                animator = actor.GetComponentsInChildren<Animator>(true).First(a => YanYanaCastAssets.VisibleBranch(a.transform, actor.transform));
                foreach (var other in actor.GetComponentsInChildren<Animator>(true)) other.enabled = other == animator;
                if (!animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman || !animator.runtimeAnimatorController) throw new InvalidOperationException(source.name + ": invalid animation setup.");
                var savedController = animator.runtimeAnimatorController;
                animator.runtimeAnimatorController = null; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                graph = PlayableGraph.Create("Cast visual review " + source.name); graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                controller = AnimatorControllerPlayable.Create(graph, savedController);
                AnimationPlayableOutput.Create(graph, "Saved character controller", animator).SetSourcePlayable(controller); graph.Play();
                hasSpeed = Enumerable.Range(0, controller.GetParameterCount()).Any(i => controller.GetParameter(i).name == "Speed");
                if (!hasSpeed) throw new InvalidOperationException(source.name + ": controller has no Speed parameter.");
                controller.SetFloat("Speed", 0); graph.Evaluate(0);
                skins = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.enabled && YanYanaCastAssets.VisibleBranch(s.transform, actor.transform)).ToArray();
                foreach (var skin in skins) { skin.updateWhenOffscreen = true; skin.forceRenderingOff = false; skin.forceMatrixRecalculationPerRender = true; skin.vertexBufferTarget |= GraphicsBuffer.Target.Raw; }
                usedVertices = skins.Select(s => s.sharedMesh.triangles.Distinct().ToArray()).ToArray();
                var points = skins.SelectMany((skin, k) => { var v = YanYanaEditableCharacterExport.EvaluateSurface(skin); return usedVertices[k].Select(i => v[i]).ToArray(); }).ToArray();
                var nav = source.GetComponent<NavMeshAgent>();
                float savedSpeed = nav ? nav.speed : 0;
                float speed = savedSpeed > .01f ? savedSpeed : .65f;
                report = new ActorReport { actor = source.name, controller = AssetDatabase.GetAssetPath(savedController), avatar = AssetDatabase.GetAssetPath(animator.avatar), speed = speed,
                    savedNavigationSpeed = savedSpeed, stationaryCharacterWalkProbe = savedSpeed <= .01f,
                    height = points.Max(p => p.y) - points.Min(p => p.y), meshes = skins.Select(s => AssetDatabase.GetAssetPath(s.sharedMesh)).ToArray(), clips = savedController.animationClips.Select(AssetDatabase.GetAssetPath).Distinct().ToArray() };
                camera = NewObject("Motion inspection camera").AddComponent<Camera>(); camera.scene = scene; camera.cameraType = CameraType.Preview;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.60f, .66f, .64f);
                camera.nearClipPlane = .02f; camera.farClipPlane = 80; camera.orthographic = true; camera.allowHDR = false; camera.allowMSAA = true;
                var data = camera.GetUniversalAdditionalCameraData(); data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High; data.renderPostProcessing = true;
                Light(new Vector3(35,-25,0), 1.3f, new Color(1,.95f,.89f), true);
                Light(new Vector3(20,150,0), .65f, new Color(.82f,.9f,1), false);
                Floor();
                bodyTarget = Target(800, Height); detailTarget = Target(1120, 540); composite = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                if (movie)
                {
                    string video = Path.GetFullPath(folder + "/motion.mp4");
                    string label = Path.GetFullPath(Temp + "/labels/" + index.ToString("D2") + ".png");
                    if (!File.Exists(label)) throw new FileNotFoundException("Missing video label", label);
                    encoderLog = new StreamWriter(folder + "/encoder.log");
                    encoder = new Process { StartInfo = new ProcessStartInfo { FileName = Path.GetFullPath(Ffmpeg), UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true,
                        Arguments = "-hide_banner -loglevel warning -y -f rawvideo -pixel_format rgb24 -video_size " + Width + "x" + Height + " -framerate " + Fps + " -i pipe:0 -i \"" + label + "\" -filter_complex \"[0:v]vflip[v];[v][1:v]overlay=0:0:format=auto,format=yuv420p[out]\" -map \"[out]\" -an -c:v libx264 -preset fast -crf 18 -movflags +faststart \"" + video + "\"" } };
                    encoder.ErrorDataReceived += (s,e) => { if (e.Data != null) { lock (encoderLog) { encoderLog.WriteLine(e.Data); encoderLog.Flush(); } } };
                    encoder.Start(); encoder.BeginErrorReadLine();
                }
                }
                catch { try { Dispose(); } catch { } throw; }
            }

            GameObject NewObject(string name) { var go = new GameObject(name); SceneManager.MoveGameObjectToScene(go, scene); return go; }
            void Light(Vector3 angles, float intensity, Color color, bool shadow)
            {
                var l = NewObject("Inspection light").AddComponent<Light>(); l.type = LightType.Directional; l.color = color; l.intensity = intensity;
                l.shadows = shadow ? LightShadows.Soft : LightShadows.None; l.shadowBias = .001f; l.shadowNormalBias = .005f; l.transform.rotation = Quaternion.Euler(angles);
            }
            void Floor()
            {
                var tile = new Texture2D(64,64,TextureFormat.RGB24,true); var p = new Color[64*64];
                for (int y=0;y<64;y++) for(int x=0;x<64;x++) p[y*64+x] = (x==0||y==0) ? new Color(.45f,.53f,.50f) : new Color(.64f,.70f,.65f);
                tile.SetPixels(p); tile.Apply(); tile.wrapMode = TextureWrapMode.Repeat; tile.filterMode = FilterMode.Trilinear; tile.anisoLevel = 4; transient.Add(tile);
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); mat.SetTexture("_BaseMap", tile); mat.SetTextureScale("_BaseMap",new Vector2(80,80)); mat.SetFloat("_Smoothness",0); transient.Add(mat);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); SceneManager.MoveGameObjectToScene(floor, scene); floor.name = "Stationary contact grid";
                floor.transform.position = new Vector3(0,-.035f,10); floor.transform.localScale = new Vector3(60,.07f,60); floor.GetComponent<Renderer>().sharedMaterial = mat;
            }
            static RenderTexture Target(int w,int h) { var rt = new RenderTexture(w,h,24,RenderTextureFormat.ARGB32) { antiAliasing = 1 }; rt.Create(); return rt; }
            public void Advance(float time)
            {
                float blend = Mathf.SmoothStep(0,1,Mathf.Clamp01((time-.3f)/.7f)); float speed = report.speed*blend;
                controller.SetFloat("Speed",speed);
                AnimationMode.BeginSampling();
                try{AnimationMode.SamplePlayableGraph(graph,0,time+1f/Fps);}
                finally{AnimationMode.EndSampling();}
                travel += speed/Fps;
                actor.transform.position = new Vector3(0,0,travel);
            }
            public void Render(float time, int frame, bool sample)
            {
                float h = report.height; float angle = time<2 ? 28 : Mathf.Lerp(28,210,Mathf.SmoothStep(0,1,(time-2)/5));
                RenderPanel(bodyTarget, 0,0, actor.transform.position+Vector3.up*h*.51f, angle, h*.61f, .10f);
                if(time<4)
                    RenderPanel(detailTarget, 800,540, actor.transform.position+Vector3.up*h*.83f, angle+155, h*.28f, .04f);
                else
                {
                    bool left=time<6;
                    var focus=actor.transform.position+new Vector3((left?1:-1)*h*.205f,h*.455f,0);
                    RenderPanel(detailTarget,800,540,focus,left?48:-48,h*.135f,.08f);
                }
                RenderPanel(detailTarget, 800,0, actor.transform.position+Vector3.up*h*.15f, time<4?48:115, h*.20f, .15f);
                composite.Apply(false);
                if (encoder != null)
                {
                    if (encoder.HasExited) throw new InvalidOperationException("Video encoder stopped: " + File.ReadAllText(folder+"/encoder.log"));
                    var bytes = composite.GetRawTextureData<byte>().ToArray(); encoder.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
                }
                if (sample) File.WriteAllBytes(folder+"/frame-"+frame.ToString("D3")+".jpg",composite.EncodeToJPG(94));
                report.frames++;
            }
            void RenderPanel(RenderTexture target,int x,int y,Vector3 focus,float angle,float size,float elevation)
            {
                var direction = Quaternion.Euler(0,angle,0)*new Vector3(0,elevation,4);
                camera.transform.position = focus+direction; camera.transform.LookAt(focus); camera.orthographicSize=size;
                var prior = RenderTexture.active;
                try { camera.targetTexture=target; camera.aspect=target.width/(float)target.height; camera.ResetProjectionMatrix(); camera.Render(); RenderTexture.active=target; composite.ReadPixels(new Rect(0,0,target.width,target.height),x,y,false); }
                finally { camera.targetTexture=null; RenderTexture.active=prior; }
            }
            public void Measure(int frame)
            {
                float min=float.PositiveInfinity;
                for(int k=0;k<skins.Length;k++)
                {
                    var skin=skins[k]; var vertices=YanYanaEditableCharacterExport.EvaluateSurface(skin); float low=float.PositiveInfinity,high=float.NegativeInfinity; bool finite=true;
                    foreach(int i in usedVertices[k])
                    {
                        var v=vertices[i]; finite&=float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z); low=Mathf.Min(low,v.y); high=Mathf.Max(high,v.y);
                    }
                    if(!finite) throw new InvalidOperationException(report.actor+": non-finite moving skin");
                    metrics.AppendLine(string.Join(",",frame,skin.name,low.ToString("F5",Invariant),high.ToString("F5",Invariant),finite)); min=Mathf.Min(min,low); report.finiteSamples++;
                    if(frame==60)
                    {
                        using(var buffer=skin.GetVertexBuffer())
                        {
                            var raw=new float[buffer.count*buffer.stride/4];buffer.GetData(raw);int stride=buffer.stride/4;float gpuMin=float.PositiveInfinity,delta=0;
                            foreach(int i in usedVertices[k])if(i*stride+2<raw.Length)
                            {
                                var v=skin.transform.TransformPoint(new Vector3(raw[i*stride],raw[i*stride+1],raw[i*stride+2]));gpuMin=Mathf.Min(gpuMin,v.y);
                                if(vertices[i].y<report.height*.65f)delta=Mathf.Max(delta,Vector3.Distance(v,vertices[i]));
                            }
                            File.AppendAllText(folder+"/gpu-check.txt",$"frame={frame} skin={skin.name} stride={buffer.stride} cpuMin={low:F6} gpuMin={gpuMin:F6} lowerBodyDelta={delta:F6}\n");
                        }
                    }
                }
                report.minSurfaceY=Mathf.Min(report.minSurfaceY,min); report.maxLowestSurfaceY=Mathf.Max(report.maxLowestSurfaceY,min);
            }
            void CloseEncoder()
            {
                if(encoder==null||encoderClosed)return; encoderClosed=true; encoder.StandardInput.Close();
                if(!encoder.WaitForExit(15000)) { encoder.Kill(); throw new TimeoutException("Video encoder did not finish."); }
                encoderLog.Flush(); if(encoder.ExitCode!=0)throw new InvalidOperationException("Video encoder failed with "+encoder.ExitCode);
            }
            public void Complete()
            {
                CloseEncoder(); File.WriteAllText(folder+"/metrics.csv",metrics.ToString()); File.WriteAllText(folder+"/actor.json",JsonUtility.ToJson(report,true));
            }
            public void Dispose()
            {
                try { CloseEncoder(); }
                finally
                {
                    encoder?.Dispose(); encoderLog?.Dispose(); if(graph.IsValid())graph.Destroy();
                    if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);
                    foreach(var o in transient)if(o)UnityEngine.Object.DestroyImmediate(o);
                    if(bodyTarget){bodyTarget.Release();UnityEngine.Object.DestroyImmediate(bodyTarget);} if(detailTarget){detailTarget.Release();UnityEngine.Object.DestroyImmediate(detailTarget);}
                    if(composite)UnityEngine.Object.DestroyImmediate(composite); UnityEngine.Object.DestroyImmediate(baked);
                }
            }
        }
    }
}
