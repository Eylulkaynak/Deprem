using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace YanYana.Editor
{
    // The FBX contains the north wall and one side wall. Finish the two open sides with inward-facing
    // surfaces: an exterior shoulder camera sees through its near wall, an interior camera sees a room.
    public static class YanYanaApartmentWalls
    {
        const string Shell="Dairenin tamamlanmış duvarları";

        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=YanYanaAdventureBuilder.ScenePath)throw new InvalidOperationException("Open Yan Yana first.");
            var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToLookup(t=>t.name);
            var room=all["HomeRoom"].Single();
            if(all[Shell].Any())return;
            Renderer Surface(string name)=>room.GetComponentsInChildren<MeshRenderer>(true).First(r=>r.name==name);
            var floor=Surface("Architecture_Floor").bounds;
            var back=Surface("Architecture_NorthWall");
            var side=Surface("Architecture_WestWall");
            var plinth=Surface("Skirting_North");
            // Account for the FBX's mirrored X axis and use the finished inside surfaces for the seams.
            float left=floor.center.x*2-side.bounds.min.x;
            float right=side.bounds.min.x;
            float far=back.bounds.min.z;
            float near=floor.center.z*2-far;
            float height=back.bounds.max.y;
            var parent=new GameObject(Shell).transform;
            parent.SetParent(room.parent,false);
            var door=all["Kapalı kapı"].Single();
            var leaf=door.GetComponent<MeshRenderer>();
            var aperture=leaf.bounds;
            var plaster=back.sharedMaterial;
            var trim=plinth.sharedMaterial;
            var glass=Surface("Window_Sky").sharedMaterial;
            var timber=Surface("Window_Sill").sharedMaterial;
            var knob=all["Kapı kolu"].First(t=>t.IsChildOf(door)).GetComponent<MeshRenderer>().sharedMaterial;
            var jamb=Surface("WindowFrame").sharedMaterial;


            void Face(string name,Vector3 at,Quaternion rotation,float width,float tall,Material finish,Transform owner=null)
            {
                var panel=GameObject.CreatePrimitive(PrimitiveType.Quad);
                panel.name=name;UnityEngine.Object.DestroyImmediate(panel.GetComponent<MeshCollider>());
                panel.transform.SetPositionAndRotation(at,rotation);
                panel.transform.localScale=new Vector3(width,tall,1);
                panel.transform.SetParent(owner?owner:parent,true);
                panel.layer=2;
                var renderer=panel.GetComponent<MeshRenderer>();renderer.sharedMaterial=finish;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
            }
            void Stop(string name,Vector3 pos,Vector3 size)
            {
                var block=new GameObject(name);block.transform.SetParent(parent,false);
                block.transform.position=pos;block.layer=2;
                block.AddComponent<BoxCollider>().size=size;
            }
            // Quad normals face local -Z. Each elevation is visible from the room, including its trims.
            var south=Quaternion.Euler(0,180,0);
            var west=Quaternion.Euler(0,-90,0);
            void Front(string name,float start,float end,float foot,float top,float depth,Material mat,Transform owner=null)
                =>Face(name,new Vector3((start+end)*.5f,(top+foot)*.5f,near+depth),south,end-start,top-foot,mat,owner);
            void West(string name,float start,float end,float foot,float top,float depth,Material mat)
                =>Face(name,new Vector3(left+depth,(foot+top)*.5f,(start+end)*.5f),west,end-start,top-foot,mat);
            float a=aperture.min.x,b=aperture.max.x,lintel=aperture.max.y;
            Front("Giriş duvarı · kısa dönüş",left,a,0,height,0,plaster);
            Front("Giriş duvarı · antre",b,right,0,height,0,plaster);
            Front("Giriş duvarı · kapı üstü",a,b,lintel,height,0,plaster);
            West("Sehpanın arkasındaki duvar",near,far,0,height,0,plaster);
            Face("Salon tavanı",new Vector3((left+right)*.5f,height,(near+far)*.5f),Quaternion.Euler(-90,0,0),right-left,far-near,plaster);
            Stop("Sehpa yan duvar sınırı",new Vector3(left-.04f,height*.5f,(near+far)*.5f),new Vector3(.08f,height,far-near));
            Stop("Antre duvar sınırı",new Vector3((right+b)*.5f,height*.5f,near-.04f),new Vector3(right-b,height,.08f));
            Stop("Antre sol dönüş sınırı",new Vector3((a+left)*.5f,height*.5f,near-.04f),new Vector3(a-left,height,.08f));
            float skirting=plinth.bounds.max.y;
            West("Sehpa duvarı · süpürgelik",near,far,0,skirting,.025f,trim);
            Front("Giriş süpürgeliği · sol",left,a-.055f,0,skirting,.025f,trim);
            Front("Giriş süpürgeliği · sağ",b+.055f,right,0,skirting,.025f,trim);
            float facingOffset=Mathf.Max(.05f,aperture.max.z-near+.015f);
            Front("Giriş sövesi · sol",a-.065f,a+.012f,0,lintel+.070f,facingOffset,timber);
            Front("Giriş sövesi · sağ",b-.012f,b+.065f,0,lintel+.070f,facingOffset,timber);
            Front("Giriş sövesi · üst",a-.065f,b+.065f,lintel-.006f,lintel+.070f,facingOffset+.003f,timber);
            // This face belongs to the functioning door. Opening the exit removes the leaf and exposes the stairs.
            Front("Daire kapısının iç yüzü",a,b,aperture.min.y,lintel,facingOffset-.010f,leaf.sharedMaterial,door);
            Front("Kapının üst tablası",a+.105f,b-.105f,lintel*.52f,lintel-.12f,facingOffset-.006f,jamb,door);
            Front("Kapının alt tablası",a+.105f,b-.105f,.12f,lintel*.46f,facingOffset-.006f,jamb,door);
            Front("Kapı kolunun iç aynası",b-.215f,b-.14f,.65f,.83f,facingOffset+.001f,timber,door);
            Front("Kapı kolunun iç yüzü",b-.29f,b-.158f,.728f,.758f,facingOffset+.005f,knob,door);
            // A high frosted landing window follows the frame and sash sizes already used in this apartment.
            float center=.52f,lo=center-.72f,hi=center+.72f,sill=1.39f,head=2.46f;
            West("Yan pencerenin kasası",lo,hi,sill,head,.024f,jamb);
            West("Yan pencere · sol cam",lo+.060f,center-.025f,sill+.055f,head-.055f,.028f,glass);
            West("Yan pencere · sağ cam",center+.025f,hi-.060f,sill+.055f,head-.055f,.028f,glass);
            West("Yan pencere · alt pervaz",lo-.034f,hi+.034f,sill-.05f,sill+.01f,.046f,timber);
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }
}