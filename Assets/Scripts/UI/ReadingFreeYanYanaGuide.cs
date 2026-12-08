using System;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

namespace Deprem.Accessibility
{
    // Reads the authored graph's state. Never advances a task, resets idle time or writes a save.
    public sealed class ReadingFreeYanYanaGuide : MonoBehaviour
    {
        private VariableDeclarations state;
        [SerializeField] private GameObject flow;
        [SerializeField] private Transform boxHandle;
        private RectTransform canvas;
        private ReadingFreeIcon hand, ring;
        [SerializeField] private TMP_Text gesture;
        [SerializeField] private Transform authoredCue;
        private string lastGesture, normalizedGesture = "";
        private void Start()
        {
            if (!flow)
            {
                // Older, unbaked editor scenes still support the guide.
                foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (t.gameObject.scene != gameObject.scene) continue;
                    if (t.name.StartsWith("01 Akış")) flow = t.gameObject;
                    else if (t.name == "On saniyede dikkat, yirmi beşte hareket") authoredCue = t;
                    else if (t.name == "Kutuyu kavrama noktası") boxHandle = t;
                    else if (t.name == "Hareket ipucu") gesture = t.GetComponentInChildren<TMP_Text>(true);
                }
            }
            if (!flow) { enabled = false; return; }
            state = Variables.Object(flow);
            var go=new GameObject("Immediate picture guide",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));go.transform.SetParent(transform,false);
            go.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;go.GetComponent<Canvas>().sortingOrder=80;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1080,1920);scaler.matchWidthOrHeight=.5f;
            canvas=(RectTransform)go.transform; hand=ReadingFree3D.NewIcon(canvas,"Gesture hand");ring=ReadingFree3D.NewIcon(canvas,"Target ring");
            hand.rectTransform.sizeDelta=new Vector2(92,92);ring.rectTransform.sizeDelta=new Vector2(88,88);
        }
        private T Read<T>(string key,T fallback=default)=>state!=null&&state.IsDefined(key)&&state.Get(key) is T value?value:fallback;
        private void LateUpdate()
        {
            if (hand==null) return;
            int phase = Read("Phase", 0);
            bool show=Time.timeScale>0f&&!Read("Paused",true)&&!Read("Busy",false)&&phase<8&&Camera.main!=null;
            Vector3? world=null;string workspace=Read("Workspace","");
            if (show && phase == 0 && Read("IntroDone",0)==0) world=Read("IntroCuePosition",Vector3.zero);
            if (show && world==null && Read("HandContact",false))
            {
                Transform target=Read<Transform>("ActiveHandTarget");
                if(target!=null&&target.gameObject.activeInHierarchy) world=target.position;
            }
            Vector3 screen=Vector3.zero;
            if(show&&authoredCue!=null&&authoredCue.gameObject.activeInHierarchy) screen=authoredCue.position;
            else if(show&&world.HasValue) screen=Camera.main.WorldToScreenPoint(world.Value);
            else show=false;
            if(screen.z<0 || !Screen.safeArea.Contains((Vector2)screen))show=false;
            hand.gameObject.SetActive(show);ring.gameObject.SetActive(show);if(!show)return;
            string source = gesture != null ? gesture.text : "";
            if (source != lastGesture) { normalizedGesture = ReadingFree3D.Normalize(source); lastGesture = source; }
            string hint = normalizedGesture;
            float t=Mathf.Repeat(Time.time,2)/2,travel=Mathf.SmoothStep(0,1,Mathf.Clamp01(t*1.5f));
            Vector3 delta=hint.Contains("asagi")?Vector3.down*Screen.height*.05f:hint.Contains("yukari")?Vector3.up*Screen.height*.05f:
                hint.Contains("saga")?Vector3.right*Screen.width*.10f:hint.Contains("sola")?Vector3.left*Screen.width*.10f:Vector3.zero;
            if(workspace=="intro" && boxHandle!=null)
                delta=Camera.main.WorldToScreenPoint(boxHandle.position)-screen;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,screen+delta*travel,null,out var point);
            hand.rectTransform.anchoredPosition=point;hand.Set(hint.Contains("basili")?"hold":"hand");
            hand.rectTransform.localScale=Vector3.one*(delta==Vector3.zero?1-.10f*Mathf.Sin(t*Mathf.PI*2):1);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas,screen+delta,null,out point);ring.rectTransform.anchoredPosition=point;ring.Set("target");
        }
    }
}
