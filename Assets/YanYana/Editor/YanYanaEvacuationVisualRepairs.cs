// Editor-only modelling and validation of the existing evacuation characters.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    public static partial class YanYanaEvacuationVisualRepairs
    {
        public const string Output = "ClientExports/YanYana/EvacuationVisualRepairs";
        static readonly MethodInfo Solve = typeof(Deprem.Minigames.FirefighterExtinguishManager).GetMethod("SolveArm", BindingFlags.Static | BindingFlags.NonPublic);
        [Serializable] public class Weights { public int[] bones; public float[] weights; }
        [Serializable] public class Surface
        {
            public string character, mesh;
            public Vector3[] vertices, normals, bonePoints;
            public Vector2[] uv;
            public int[] triangles, parents;
            public string[] bones;
            public Weights[] weights;
            public Matrix4x4[] boneMatrices;
            public Vector3[] raw;
        }
        [Serializable] public class WeightField { public Weights[] weights; }
        [Serializable] public class Trial { public float spine=0,hips=22,head=12,foot=180,shin=0,thighForward=.28f,drop=.17f,back=.045f;public bool fit=true,legs=true,rolls=true,dual=false,torso=false,sculpt=false,squat=true,nape=true,paint=true;public string label="fitted-paint"; }
        [Serializable] public class Sculpt { public Vector3[] vertices; }
        static Trial trial;
        static bool candidates;
        [MenuItem("Tools/Yan Yana/QA/Preview Continuous Evacuation Poses")]
        public static void PreviewCandidates(){candidates=true;try{Inspect();}finally{candidates=false;}}

        [MenuItem("Tools/Yan Yana/QA/Inspect Evacuation Visual Anatomy")]
        public static void Inspect()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Inspect in Edit Mode.");
            Directory.CreateDirectory(Output);
            trial=File.Exists(Output+"/trial.json")?JsonUtility.FromJson<Trial>(File.ReadAllText(Output+"/trial.json")):new Trial();
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var camera = new GameObject("Visual anatomy preview").AddComponent<Camera>();
                SceneManager.MoveGameObjectToScene(camera.gameObject, scene);
                camera.scene = scene; camera.cameraType = CameraType.Preview;
                camera.orthographic = true; camera.nearClipPlane = .02f; camera.farClipPlane = 20;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.73f,.76f,.75f);
                var light = new GameObject("Preview light").AddComponent<Light>();
                SceneManager.MoveGameObjectToScene(light.gameObject, scene); light.type = LightType.Directional;
                light.intensity = 1.35f; light.transform.rotation = Quaternion.Euler(35,-25,0);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                SceneManager.MoveGameObjectToScene(floor,scene); floor.transform.position = new Vector3(0,-.025f,0);
                floor.transform.localScale = new Vector3(2,.05f,2);
                foreach (string who in new[]{"Ada","Efe"})
                {
                    var actor = UnityEngine.Object.Instantiate(YanYanaGaitReview.Actor(who));
                    SceneManager.MoveGameObjectToScene(actor, scene); actor.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                    actor.SetActive(true); var animator = YanYanaGaitReview.AnimatorFor(actor);
                    foreach (var b in actor.GetComponentsInChildren<Behaviour>(true)) b.enabled = b == animator;
                    foreach (var c in actor.GetComponentsInChildren<Collider>(true)) c.enabled = false;
                    animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.Rebind(); animator.SetInteger("Pose",0); animator.SetFloat("Speed",0);
                    animator.Play("Duruş ve yürüyüş",0,0); animator.Update(0);
                    if(candidates)
                    {
                        var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);var original=skin.sharedMesh;
                        foreach(int amount in new[]{80})
                        {
                            animator.Rebind();animator.Play("Duruş ve yürüyüş",0,0);animator.Update(0);
                            skin.sharedMesh=original;var fitted=Continuous(skin,who,amount);skin.sharedMesh=fitted;
                            animator.SetInteger("Pose",3);animator.SetFloat("QuakeCrouch",1);animator.Play("Parmakla kontrollü çöküş",0,0);animator.Update(.01f);PoseHands(actor,animator,who);
                            Capture(actor,camera,who,"continuous-"+amount);
                            animator.Rebind();animator.SetInteger("Pose",0);animator.Play("Duruş ve yürüyüş",0,0);animator.Update(0);
                            var hands=trial.fit?FitArms(skin,animator,who):YanYanaInteractionHands.Read(who);
                            if(trial.paint&&File.Exists(Output+"/"+who+"-painted.json"))skin.sharedMesh.boneWeights=JsonUtility.FromJson<WeightField>(File.ReadAllText(Output+"/"+who+"-painted.json")).weights.Select(w=>new BoneWeight{boneIndex0=w.bones[0],boneIndex1=w.bones[1],boneIndex2=w.bones[2],boneIndex3=w.bones[3],weight0=w.weights[0],weight1=w.weights[1],weight2=w.weights[2],weight3=w.weights[3]}).ToArray();
                            if(amount==80)Export(actor,who,"fitted-rest");
                            var rest=YanYanaEditableCharacterExport.EvaluateSurface(skin);Kneel(actor,animator,who,hands);if(trial.dual)ApplySculpt(skin,DualSurface(skin,rest));if(amount==80)Export(actor,who,"fitted-kneel");Capture(actor,camera,who,trial.label+"-kneel-"+amount);
                            if(trial.sculpt&&amount==80&&File.Exists(Output+"/"+who+"-sculpt.json")){ApplySculpt(skin,JsonUtility.FromJson<Sculpt>(File.ReadAllText(Output+"/"+who+"-sculpt.json")).vertices);Capture(actor,camera,who,trial.label+"-sculpt");}
                            skin.sharedMesh=original;UnityEngine.Object.DestroyImmediate(fitted);
                        }
                        UnityEngine.Object.DestroyImmediate(actor);continue;
                    }
                    Export(actor,who,"rest");
                    Capture(actor,camera,who,"rest");
                    animator.SetInteger("Pose",3); animator.SetFloat("QuakeCrouch",1);
                    animator.Play("Parmakla kontrollü çöküş",0,0); animator.Update(.01f);
                    Capture(actor,camera,who,"cover-without-hands");
                    PoseHands(actor,animator,who);
                    Export(actor,who,"cover");
                    Capture(actor,camera,who,"cover");
                    UnityEngine.Object.DestroyImmediate(actor);
                }
                File.WriteAllText(Output+"/inspection.txt","Preview only. Main scene and production assets were not changed.\n"+DateTime.Now.ToString("O"));
                Debug.Log("EVAC_VISUAL_ANATOMY exported to "+Output);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static Mesh Continuous(SkinnedMeshRenderer skin,string who,int amount)
        {
            var mesh=UnityEngine.Object.Instantiate(skin.sharedMesh);var old=mesh.boneWeights;var next=JsonUtility.FromJson<WeightField>(File.ReadAllText(Output+"/"+who+"-continuous-"+amount+".json")).weights.Select(w=>new BoneWeight{boneIndex0=w.bones[0],boneIndex1=w.bones[1],boneIndex2=w.bones[2],boneIndex3=w.bones[3],weight0=w.weights[0],weight1=w.weights[1],weight2=w.weights[2],weight3=w.weights[3]}).ToArray();
            var matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*mesh.bindposes[i]).ToArray();var v=mesh.vertices;var n=mesh.normals;var tangents=mesh.tangents;
            for(int i=0;i<v.Length;i++){var conversion=Weighted(matrices,next[i]).inverse*Weighted(matrices,old[i]);v[i]=conversion.MultiplyPoint3x4(v[i]);n[i]=conversion.MultiplyVector(n[i]).normalized;if(tangents.Length==v.Length){var t=conversion.MultiplyVector(tangents[i]);tangents[i]=new Vector4(t.x,t.y,t.z,tangents[i].w);}}
            mesh.vertices=v;mesh.normals=n;mesh.tangents=tangents;mesh.boneWeights=next;mesh.RecalculateBounds();return mesh;
        }

        static void Aim(Transform bone,Transform child,Vector3 direction)=>bone.rotation=Quaternion.FromToRotation(child.position-bone.position,direction)*bone.rotation;
        static void ApplySculpt(SkinnedMeshRenderer skin,Vector3[] points)
        {
            var mesh=skin.sharedMesh;var temporary=UnityEngine.Object.Instantiate(mesh);temporary.vertices=points;temporary.RecalculateNormals();var normals=temporary.normals;
            foreach(var group in Enumerable.Range(0,points.Length).GroupBy(i=>new Vector3(Mathf.Round(points[i].x*100000),Mathf.Round(points[i].y*100000),Mathf.Round(points[i].z*100000)))){var n=group.Aggregate(Vector3.zero,(p,i)=>p+normals[i]).normalized;foreach(int i in group)normals[i]=n;}
            var matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*mesh.bindposes[i]).ToArray();var w=mesh.boneWeights;var raw=mesh.vertices;
            for(int i=0;i<raw.Length;i++){var m=Weighted(matrices,w[i]).inverse;raw[i]=m.MultiplyPoint3x4(points[i]);normals[i]=m.MultiplyVector(normals[i]).normalized;}
            mesh.vertices=raw;mesh.normals=normals;mesh.RecalculateBounds();UnityEngine.Object.DestroyImmediate(temporary);
        }
        static YanYanaInteractionHands.Character FitArms(SkinnedMeshRenderer skin,Animator a,string who)
        {
            var mesh=skin.sharedMesh;var matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*mesh.bindposes[i]).ToArray();var original=mesh.boneWeights;var points=YanYanaEditableCharacterExport.EvaluateSurface(skin);var weights=mesh.boneWeights;var data=YanYanaInteractionHands.Read(who);
            foreach(bool right in new[]{false,true})
            {
                var upper=a.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=a.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var hand=a.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);var d=data.hands.Single(h=>h.right==right);var palm=hand.TransformPoint(d.palm);var poseCenters=d.poses.Select(p=>hand.TransformPoint(p.center)).ToArray();
                if(who=="Ada"){upper.position=right?new Vector3(.168f,.794f,-.024f):new Vector3(-.155f,.783f,.067f);lower.position=right?new Vector3(.177f,.663f,-.073f):new Vector3(-.183f,.646f,.049f);hand.position=right?new Vector3(.185f,.546f,-.088f):new Vector3(-.189f,.540f,.054f);}
                else{upper.position=right?new Vector3(.123f,.663f,-.087f):new Vector3(-.144f,.650f,0);lower.position=right?new Vector3(.145f,.540f,-.145f):new Vector3(-.182f,.526f,-.029f);hand.position=right?new Vector3(.156f,.451f,-.160f):new Vector3(-.199f,.429f,-.028f);}
                d.palm=hand.InverseTransformPoint(palm);for(int i=0;i<d.poses.Length;i++)d.poses[i].center=hand.InverseTransformPoint(poseCenters[i]);
                int ui=Array.IndexOf(skin.bones,upper),li=Array.IndexOf(skin.bones,lower),hi=Array.IndexOf(skin.bones,hand);var axis=(hand.position-lower.position).normalized;
                for(int i=0;i<weights.Length;i++)
                {
                    var w=weights[i];var entries=new[]{(w.boneIndex0,w.weight0),(w.boneIndex1,w.weight1),(w.boneIndex2,w.weight2),(w.boneIndex3,w.weight3)};float arm=entries.Where(e=>e.Item1==ui||e.Item1==li||e.Item1==hi).Sum(e=>e.Item2);if(arm<.00001f)continue;
                    float fore=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.055f,.055f,Vector3.Dot(points[i]-lower.position,axis)));float wrist=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.035f,.015f,Vector3.Dot(points[i]-hand.position,axis)));
                    var next=entries.Where(e=>e.Item1!=ui&&e.Item1!=li&&e.Item1!=hi).Concat(new[]{(ui,arm*(1-fore)*(1-wrist)),(li,arm*fore*(1-wrist)),(hi,arm*wrist)}).GroupBy(e=>e.Item1).Select(g=>(g.Key,g.Sum(e=>e.Item2))).OrderByDescending(e=>e.Item2).Take(4).ToArray();float sum=next.Sum(e=>e.Item2);Array.Resize(ref next,4);weights[i]=new BoneWeight{boneIndex0=next[0].Item1,boneIndex1=next[1].Item1,boneIndex2=next[2].Item1,boneIndex3=next[3].Item1,weight0=next[0].Item2/sum,weight1=next[1].Item2/sum,weight2=next[2].Item2/sum,weight3=next[3].Item2/sum};
                }
            }
            if(trial.legs)foreach(bool right in new[]{false,true})
            {
                var thigh=a.GetBoneTransform(right?HumanBodyBones.RightUpperLeg:HumanBodyBones.LeftUpperLeg);var knee=a.GetBoneTransform(right?HumanBodyBones.RightLowerLeg:HumanBodyBones.LeftLowerLeg);var foot=a.GetBoneTransform(right?HumanBodyBones.RightFoot:HumanBodyBones.LeftFoot);
                if(who=="Ada"){thigh.position=right?new Vector3(.112f,.470f,.037f):new Vector3(-.058f,.470f,.110f);knee.position=right?new Vector3(.177f,.265f,.012f):new Vector3(-.105f,.280f,.165f);foot.position=right?new Vector3(.190f,.064f,-.025f):new Vector3(-.119f,.069f,.180f);}
                else{thigh.position=right?new Vector3(.080f,.365f,-.048f):new Vector3(-.073f,.365f,.005f);knee.position=right?new Vector3(.115f,.215f,-.078f):new Vector3(-.108f,.222f,.055f);foot.position=right?new Vector3(.162f,.051f,-.096f):new Vector3(-.117f,.057f,.110f);}
            }
            if(trial.torso)
            {
                int spine=Array.IndexOf(skin.bones,a.GetBoneTransform(HumanBodyBones.Spine));
                for(int i=0;i<weights.Length;i++)
                {
                    if(points[i].y<(who=="Ada"?.46f:.30f)||points[i].y>(who=="Ada"?.91f:.75f))continue;var w=weights[i];var groups=new Dictionary<int,float>();
                    foreach(var e in new[]{(w.boneIndex0,w.weight0),(w.boneIndex1,w.weight1),(w.boneIndex2,w.weight2),(w.boneIndex3,w.weight3)}){string name=skin.bones[e.Item1].name;int bone=name.Contains("Arm")||name.Contains("Hand")||name.Contains("Leg")||name.Contains("Foot")?e.Item1:spine;if(!groups.ContainsKey(bone))groups[bone]=0;groups[bone]+=e.Item2;}
                    var next=groups.OrderByDescending(e=>e.Value).Select(e=>(e.Key,e.Value)).ToArray();Array.Resize(ref next,4);weights[i]=new BoneWeight{boneIndex0=next[0].Item1,boneIndex1=next[1].Item1,boneIndex2=next[2].Item1,boneIndex3=next[3].Item1,weight0=next[0].Item2,weight1=next[1].Item2,weight2=next[2].Item2,weight3=next[3].Item2};
                }
            }
            var v=mesh.vertices;var n=mesh.normals;var ts=mesh.tangents;var transform=skin.transform.worldToLocalMatrix;var conversions=original.Select(w=>transform*Weighted(matrices,w)).ToArray();
            for(int i=0;i<v.Length;i++){v[i]=conversions[i].MultiplyPoint3x4(v[i]);n[i]=conversions[i].MultiplyVector(n[i]).normalized;if(ts.Length==v.Length){var t=conversions[i].MultiplyVector(ts[i]);ts[i]=new Vector4(t.x,t.y,t.z,ts[i].w);}}
            mesh.vertices=v;mesh.normals=n;mesh.tangents=ts;mesh.boneWeights=weights;mesh.bindposes=skin.bones.Select(b=>b.worldToLocalMatrix*skin.transform.localToWorldMatrix).ToArray();mesh.RecalculateBounds();return data;
        }

        static Vector3[] DualSurface(SkinnedMeshRenderer skin,Vector3[] rest)
        {
            var mesh=skin.sharedMesh;var matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*mesh.bindposes[i]*skin.transform.worldToLocalMatrix).ToArray();var real=matrices.Select(m=>m.rotation).ToArray();var dual=matrices.Select((m,i)=>{Vector3 t=m.GetColumn(3);var q=new Quaternion(t.x,t.y,t.z,0)*real[i];return new Quaternion(q.x*.5f,q.y*.5f,q.z*.5f,q.w*.5f);}).ToArray();var weights=mesh.boneWeights;var output=new Vector3[rest.Length];
            for(int i=0;i<output.Length;i++)
            {
                var w=weights[i];var indices=new[]{w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3};var amounts=new[]{w.weight0,w.weight1,w.weight2,w.weight3};var r=Vector4.zero;var d=Vector4.zero;var reference=real[indices[0]];
                for(int j=0;j<4;j++){int b=indices[j];float f=amounts[j]*(Quaternion.Dot(reference,real[b])<0?-1:1);r+=new Vector4(real[b].x,real[b].y,real[b].z,real[b].w)*f;d+=new Vector4(dual[b].x,dual[b].y,dual[b].z,dual[b].w)*f;}
                float length=r.magnitude;r/=length;d/=length;d-=r*Vector4.Dot(r,d);var qr=new Quaternion(r.x,r.y,r.z,r.w);var qd=new Quaternion(d.x,d.y,d.z,d.w);var translation=qd*Quaternion.Inverse(qr);output[i]=qr*rest[i]+new Vector3(translation.x,translation.y,translation.z)*2;
            }
            return output;
        }

        static void Kneel(GameObject actor,Animator a,string who,YanYanaInteractionHands.Character hands)
        {
            var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);var rest=YanYanaEditableCharacterExport.EvaluateSurface(skin);
            if(trial.nape)
            {
                var temp=UnityEngine.Object.Instantiate(skin.sharedMesh);temp.vertices=rest;temp.RecalculateNormals();var normals=temp.normals;
                // Separate contacts above the ears keep each arm on its own side.
                // The old nape contacts crossed Ada's hands behind her head.
                foreach(bool right in new[]{false,true}){int index=who=="Ada"?(right?5129:26281):(right?5992:22584);bool primary=who=="Ada"?right:!right;var contact=actor.GetComponentsInChildren<Transform>(true).Single(t=>t.name==(primary?"Başta güvenli avuç teması · ":"İkinci koruyucu avuç · ")+who);contact.position=rest[index];contact.rotation=Quaternion.LookRotation(-normals[index]);}
                UnityEngine.Object.DestroyImmediate(temp);
            }
            var feet=new[]{a.GetBoneTransform(HumanBodyBones.LeftFoot),a.GetBoneTransform(HumanBodyBones.RightFoot)};var targets=feet.Select(f=>f.position).ToArray();var rotations=feet.Select(f=>f.rotation).ToArray();
            if(trial.squat)a.GetBoneTransform(HumanBodyBones.Hips).position+=new Vector3(0,-trial.drop,-trial.back)*(who=="Efe"?.85f:1);
            var hip=a.GetBoneTransform(HumanBodyBones.Hips);hip.rotation=Quaternion.AngleAxis(trial.hips,Vector3.right)*hip.rotation;
            var spine=a.GetBoneTransform(HumanBodyBones.Spine);spine.rotation=Quaternion.AngleAxis(trial.spine,Vector3.right)*spine.rotation;
            var head=a.GetBoneTransform(HumanBodyBones.Head);head.rotation=Quaternion.AngleAxis(trial.head,Vector3.right)*head.rotation;
            foreach(bool right in new[]{false,true})
            {
                var thigh=a.GetBoneTransform(right?HumanBodyBones.RightUpperLeg:HumanBodyBones.LeftUpperLeg);var shin=a.GetBoneTransform(right?HumanBodyBones.RightLowerLeg:HumanBodyBones.LeftLowerLeg);var foot=a.GetBoneTransform(right?HumanBodyBones.RightFoot:HumanBodyBones.LeftFoot);var footRotation=foot.rotation;
                if(trial.squat){Solve.Invoke(null,new object[]{thigh,shin,foot,targets[right?1:0],Vector3.forward});foot.rotation=rotations[right?1:0];}
                else{Aim(thigh,shin,new Vector3(right?.06f:-.06f,-1,trial.thighForward));Aim(shin,foot,new Vector3(0,trial.shin,-1));foot.rotation=Quaternion.AngleAxis(trial.foot,Vector3.right)*footRotation;}
                var d=hands.hands.Single(h=>h.right==right);var upper=a.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=a.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var hand=a.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
                bool primary=who=="Ada"?right:!right;var contact=actor.GetComponentsInChildren<Transform>(true).Single(t=>t.name==(primary?"Başta güvenli avuç teması · ":"İkinci koruyucu avuç · ")+who);
                var forward=Vector3.ProjectOnPlane(head.up,contact.forward).normalized;var rotation=Quaternion.LookRotation(forward,contact.forward)*Quaternion.Inverse(Quaternion.LookRotation(d.forward,d.normal));
                for(int i=0;i<6;i++){hand.rotation=rotation;Solve.Invoke(null,new object[]{upper,lower,hand,contact.position-hand.TransformVector(d.palm),new Vector3(right?.3f:-.3f,-.08f,1f)});hand.rotation=rotation;}
            }
            if(trial.rolls)OptimizeRolls(skin,a,rest,who);
        }

        static void OptimizeRolls(SkinnedMeshRenderer skin,Animator a,Vector3[] rest,string who)
        {
            var mesh=skin.sharedMesh;var vertices=mesh.vertices;var weights=mesh.boneWeights;var bind=mesh.bindposes;var triangles=mesh.triangles;
            foreach(bool right in new[]{false,true})
            {
                var upper=a.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);var lower=a.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);var hand=a.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);int ui=Array.IndexOf(skin.bones,upper),li=Array.IndexOf(skin.bones,lower);
                var ur=upper.rotation;var lr=lower.rotation;var hr=hand.rotation;var elbow=lower.position;var wrist=hand.position;var ua=(elbow-upper.position).normalized;var la=(wrist-elbow).normalized;
                var initial=YanYanaEditableCharacterExport.EvaluateSurface(skin);var fixedPoints=(Vector3[])initial.Clone();var map=new int[vertices.Length];Array.Fill(map,-1);var ids=new List<int>();var uw=new List<float>();var lw=new List<float>();var up=new List<Vector3>();var lp=new List<Vector3>();
                var oldUpper=upper.localToWorldMatrix*bind[ui];var oldLower=lower.localToWorldMatrix*bind[li];
                for(int i=0;i<weights.Length;i++)
                {
                    var w=weights[i];var entries=new[]{(w.boneIndex0,w.weight0),(w.boneIndex1,w.weight1),(w.boneIndex2,w.weight2),(w.boneIndex3,w.weight3)};float u=entries.Where(e=>e.Item1==ui).Sum(e=>e.Item2),l=entries.Where(e=>e.Item1==li).Sum(e=>e.Item2);if(u+l<.00001f)continue;
                    map[i]=ids.Count;ids.Add(i);uw.Add(u);lw.Add(l);up.Add(bind[ui].MultiplyPoint3x4(vertices[i]));lp.Add(bind[li].MultiplyPoint3x4(vertices[i]));fixedPoints[i]-=oldUpper.MultiplyPoint3x4(vertices[i])*u+oldLower.MultiplyPoint3x4(vertices[i])*l;
                }
                var edges=new HashSet<(int,int)>();for(int i=0;i<triangles.Length;i+=3)for(int j=0;j<3;j++){int x=triangles[i+j],y=triangles[i+(j+1)%3];if((map[x]>=0||map[y]>=0)&&Vector3.Distance(rest[x],rest[y])>.001f)edges.Add(x<y?(x,y):(y,x));}
                var pairs=edges.Select(e=>(e.Item1,e.Item2,length:Vector3.Distance(rest[e.Item1],rest[e.Item2]))).ToArray();var posed=(Vector3[])initial.Clone();
                double Score(float u,float l)
                {
                    upper.rotation=Quaternion.AngleAxis(u,ua)*ur;lower.position=elbow;lower.rotation=Quaternion.AngleAxis(l,la)*lr;hand.position=wrist;hand.rotation=hr;
                    var um=upper.localToWorldMatrix;var lm=lower.localToWorldMatrix;
                    for(int i=0;i<ids.Count;i++)posed[ids[i]]=fixedPoints[ids[i]]+um.MultiplyPoint3x4(up[i])*uw[i]+lm.MultiplyPoint3x4(lp[i])*lw[i];
                    double sum=0;foreach(var e in pairs){float ratio=Vector3.Distance(posed[e.Item1],posed[e.Item2])/e.length;sum+=(ratio-1)*(ratio-1)*e.length;}return sum;
                }
                double best=double.MaxValue;float bu=0,bl=0;
                for(int u=-180;u<180;u+=30)for(int l=-180;l<180;l+=30){double score=Score(u,l);if(score<best){best=score;bu=u;bl=l;}}
                float cu=bu,cl=bl;for(float u=cu-25;u<=cu+25;u+=5)for(float l=cl-25;l<=cl+25;l+=5){double score=Score(u,l);if(score<best){best=score;bu=u;bl=l;}}
                Score(bu,bl);File.AppendAllText(Output+"/rolls.txt",$"{who} {(right?"right":"left")} upper={bu} lower={bl} score={best}\n");
            }
        }

        static void PoseHands(GameObject actor,Animator animator,string who)
        {
            foreach (bool right in new[]{false,true})
            {
                var d=YanYanaInteractionHands.Read(who).hands.Single(h=>h.right==right);
                var upper=animator.GetBoneTransform(right?HumanBodyBones.RightUpperArm:HumanBodyBones.LeftUpperArm);
                var lower=animator.GetBoneTransform(right?HumanBodyBones.RightLowerArm:HumanBodyBones.LeftLowerArm);
                var hand=animator.GetBoneTransform(right?HumanBodyBones.RightHand:HumanBodyBones.LeftHand);
                bool primary=who=="Ada"?right:!right;
                var contact=actor.GetComponentsInChildren<Transform>(true).Single(t=>t.name==(primary?"Başta güvenli avuç teması · ":"İkinci koruyucu avuç · ")+who);
                var hint=actor.transform.TransformDirection(new Vector3(right?-.8f:.8f,.3f,.2f));
                for(int i=0;i<8;i++)
                {
                    Solve.Invoke(null,new object[]{upper,lower,hand,contact.position-hand.TransformVector(d.palm),hint});
                    var axis=hand.position-lower.position;
                    float angle=Vector3.SignedAngle(Vector3.ProjectOnPlane(hand.TransformDirection(d.normal),axis),Vector3.ProjectOnPlane(contact.forward,axis),axis);
                    lower.rotation=Quaternion.AngleAxis(angle,axis)*lower.rotation;
                }
            }
        }

        static void Export(GameObject actor,string who,string label)
        {
            var skin=actor.GetComponentsInChildren<SkinnedMeshRenderer>().First(s=>s.enabled);
            var mesh=skin.sharedMesh;
            var data=new Surface{character=who,mesh=AssetDatabase.GetAssetPath(mesh),
                vertices=YanYanaEditableCharacterExport.EvaluateSurface(skin),normals=mesh.normals,uv=mesh.uv,
                triangles=mesh.triangles,bones=skin.bones.Select(b=>b.name).ToArray(),bonePoints=skin.bones.Select(b=>b.position).ToArray(),
                parents=skin.bones.Select(b=>Array.IndexOf(skin.bones,b.parent)).ToArray(),
                weights=mesh.boneWeights.Select(w=>new Weights{bones=new[]{w.boneIndex0,w.boneIndex1,w.boneIndex2,w.boneIndex3},weights=new[]{w.weight0,w.weight1,w.weight2,w.weight3}}).ToArray(),raw=mesh.vertices,boneMatrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*mesh.bindposes[i]).ToArray()};
            File.WriteAllText(Output+"/"+who+"-"+label+".json",JsonUtility.ToJson(data));
        }

        static Matrix4x4 Weighted(Matrix4x4[] m,BoneWeight w)
        {
            var result=Matrix4x4.zero;
            for(int i=0;i<16;i++)result[i]=m[w.boneIndex0][i]*w.weight0+m[w.boneIndex1][i]*w.weight1+m[w.boneIndex2][i]*w.weight2+m[w.boneIndex3][i]*w.weight3;
            return result;
        }
        static void Capture(GameObject actor,Camera camera,string who,string label,bool normalizeFloor=true)
        {
            var frozen=new List<(SkinnedMeshRenderer skin,GameObject go,Mesh mesh)>();
            try
            {
                foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s=>s.enabled).ToArray())
                {
                    var mesh=UnityEngine.Object.Instantiate(skin.sharedMesh); var matrices=skin.bones.Select((b,i)=>b.localToWorldMatrix*mesh.bindposes[i]).ToArray();
                    var weights=mesh.boneWeights; var normals=YanYanaEditableCharacterExport.EvaluateBlendSurface(skin,true);
                    mesh.vertices=YanYanaEditableCharacterExport.EvaluateSurface(skin,includeBlendShapes:true);
                    mesh.ClearBlendShapes();
                    mesh.normals=normals.Select((n,i)=>Weighted(matrices,weights[i]).MultiplyVector(n).normalized).ToArray();mesh.RecalculateBounds();
                    var go=new GameObject("Posed surface");SceneManager.MoveGameObjectToScene(go,actor.scene);
                    go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterials=skin.sharedMaterials;
                    skin.enabled=false;frozen.Add((skin,go,mesh));
                }
                var points=frozen.SelectMany(p=>{var v=p.mesh.vertices;return p.mesh.triangles.Distinct().Select(i=>v[i]);}).ToArray();
                float bottom=normalizeFloor?points.Min(p=>p.y):0; foreach(var f in frozen)f.go.transform.position=Vector3.down*bottom;
                var bounds=new Bounds(points[0]-Vector3.up*bottom,Vector3.zero);foreach(var p in points)bounds.Encapsulate(p-Vector3.up*bottom);
                camera.orthographicSize=Mathf.Max(.65f,bounds.size.y*.64f);
                foreach(string side in new[]{"rear","side","front"})
                {
                    camera.transform.position=bounds.center+(side=="rear"?new Vector3(.25f,.3f,-3):side=="front"?new Vector3(.25f,.3f,3):new Vector3(3,.3f,0));camera.transform.LookAt(bounds.center);
                    YanYanaGaitReview.Render(camera,Output+"/"+who+"-"+label+"-"+side+".png",640,800);
                }
            }
            finally{foreach(var f in frozen){f.skin.enabled=true;UnityEngine.Object.DestroyImmediate(f.go);UnityEngine.Object.DestroyImmediate(f.mesh);}}
        }
    }
}
