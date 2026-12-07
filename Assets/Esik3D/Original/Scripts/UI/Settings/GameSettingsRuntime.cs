using System.Collections.Generic;
using AfetUyanisi.Core;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace AfetUyanisi.UI
{
    /// <summary>
    /// AyarlarÄ±n oyunun her sahnesinde geÃ§erli olmasÄ± iÃ§in ilk sahneden Ã¶nce kurulan tek DontDestroyOnLoad nesnesi:
    ///  â€¢ Ses: Resources/AfetUyanisiSettings/SettingsMixer'Ä±n Music ve SFX gruplarÄ±nÄ±n dÃ¼zeyi (MusicVolume / SfxVolume).
    ///    Ã‡Ä±kÄ±ÅŸÄ± atanmamÄ±ÅŸ her AudioSource bir gruba yÃ¶nlendirilir: GameAudio'nun mÃ¼zik kanalÄ± (Loop_music, MUS_* klipleri)
    ///    Music'e, geri kalan her ÅŸey (ortam, efekt, arayÃ¼z, sahnelerdeki kaynaklar) SFX'e. Ses kodunun kendisi deÄŸiÅŸmez.
    ///  â€¢ ParlaklÄ±k: en Ã¼stte (sÄ±ralama 32760) tam ekran bir katman, oyunun gÃ¶rÃ¼ntÃ¼sÃ¼nÃ¼ Ã§arpar (BrightnessOverlay shader'Ä±).
    ///  â€¢ Ekran: kayÄ±tlÄ± Ã§Ã¶zÃ¼nÃ¼rlÃ¼k ve tam ekran tercihi aÃ§Ä±lÄ±ÅŸta bir kez uygulanÄ±r (yalnÄ±zca oyun build'inde).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameSettingsRuntime : MonoBehaviour
    {
        private const string ResourceFolder = "AfetUyanisiSettings/";
        private const string MusicParam = "MusicVolume", SfxParam = "SfxVolume";
        private const float ScanSeconds = 0.5f;

        private static GameSettingsRuntime instance;

        private AudioMixer mixer;
        private AudioMixerGroup musicGroup, sfxGroup;
        private GameAudioRuntime gameAudio;
        private readonly List<AudioSource> gameAudioSources = new List<AudioSource>();
        private float nextScanAt;
        private Image overlay;
        private Material overlayMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        internal static void CloseEmbeddedSession()
        {
            if (instance == null) return;
            instance.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(instance.gameObject);
            instance = null;
        }

        internal static void Bootstrap()
        {
            if (instance != null) return;
            var go = new GameObject("GameSettings");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<GameSettingsRuntime>();

        }

        private void Awake()
        {
            mixer = Resources.Load<AudioMixer>(ResourceFolder + "SettingsMixer");
            if (mixer != null)
            {
                musicGroup = Group("Music");
                sfxGroup = Group("SFX");
            }
            else Debug.LogWarning("[Ayarlar] SettingsMixer bulunamadÄ±; mÃ¼zik/efekt dÃ¼zeyi uygulanamaz.", this);
            BuildOverlay();
        }

        private AudioMixerGroup Group(string name)
        {
            var groups = mixer.FindMatchingGroups(name);
            return groups.Length > 0 ? groups[0] : null;
        }

        private void OnEnable()
        {
            GameSettings.Changed += Apply;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            GameSettings.Changed -= Apply;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        // AudioMixer.SetFloat Awake'te bazen baÅŸlangÄ±Ã§ anlÄ±k gÃ¶rÃ¼ntÃ¼sÃ¼ne yenik dÃ¼ÅŸer; Start'ta uygula.
        private void Start()
        {
            Apply();
            RouteAll();
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (isActiveAndEnabled && AfetUyanisi.Core.GameSceneRouter.IsGameScene(scene)) RouteAll();
        }

        private void LateUpdate()
        {
            // GameAudio kaynaklarÄ±nÄ± Ã§almaya baÅŸladÄ±klarÄ± karede yÃ¶nlendir (ilk efekt tam seste kaÃ§masÄ±n).
            if (gameAudio == null) gameAudio = FindAnyObjectByType<GameAudioRuntime>();
            if (gameAudio != null)
            {
                gameAudio.GetComponentsInChildren(true, gameAudioSources);
                foreach (var source in gameAudioSources) Route(source);
            }
            if (Time.unscaledTime >= nextScanAt) RouteAll();
        }

        private void OnApplicationQuit() => GameSettings.Save();

        // ------------------------------------------------------------------ ses

        private void RouteAll()
        {
            nextScanAt = Time.unscaledTime + ScanSeconds;
            if (mixer == null) return;
            foreach (var source in FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Route(source);
        }

        private void Route(AudioSource source)
        {
            if (source == null || source.outputAudioMixerGroup != null || musicGroup == null || sfxGroup == null) return;
            source.outputAudioMixerGroup = IsMusic(source) ? musicGroup : sfxGroup;
        }

        private static bool IsMusic(AudioSource source)
        {
            if (source.gameObject.name == "Loop_" + GameAudio.MusicChannel) return true;
            return source.clip != null && source.clip.name.StartsWith("MUS_");
        }

        private void Apply()
        {
            if (mixer != null)
            {
                mixer.SetFloat(MusicParam, ToDecibel(GameSettings.MusicVolume));
                mixer.SetFloat(SfxParam, ToDecibel(GameSettings.SfxVolume));
            }
            ApplyBrightness(GameSettings.Brightness);
        }

        /// <summary>0â€“1 doÄŸrusal dÃ¼zeyi desibele Ã§evirir (0 â†’ -80 dB, sessiz).</summary>
        private static float ToDecibel(float linear) => linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;

        // ------------------------------------------------------------------ parlaklÄ±k

        private void BuildOverlay()
        {
            var shader = Resources.Load<Shader>(ResourceFolder + "BrightnessOverlay");
            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("[Ayarlar] BrightnessOverlay shader'Ä± yok; parlaklÄ±k uygulanamaz.", this);
                return;
            }
            overlayMaterial = new Material(shader) { name = "BrightnessOverlay (runtime)" };

            var canvasGo = new GameObject("BrightnessCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;

            var imageGo = new GameObject("Brightness", typeof(RectTransform));
            imageGo.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)imageGo.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            overlay = imageGo.AddComponent<Image>();
            overlay.material = overlayMaterial;
            overlay.raycastTarget = false;
            ApplyBrightness(GameSettings.Brightness);
        }

        private void ApplyBrightness(float brightness)
        {
            if (overlay == null) return;
            bool neutral = Mathf.Abs(brightness - 1f) < 0.005f;
            overlay.gameObject.SetActive(!neutral);
            if (neutral) return;

            // DoÄŸrusal renk uzayÄ±nda kÃ¶ÅŸe rengi gama â†’ doÄŸrusal Ã§evrilir; Ã§arpÄ±m bÃ¶ylece gama uzayÄ±nda "Ã—parlaklÄ±k" olur.
            if (brightness < 1f)
            {
                overlayMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.DstColor);
                overlayMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                overlay.color = new Color(brightness, brightness, brightness, 1f);
            }
            else
            {
                // SonuÃ§ = alttaki Ã— (1 + c): c, doÄŸrusal uzayda istenen Ã§arpanÄ±n 1 fazlasÄ± (en Ã§ok 1, yani Ã—2).
                float add = QualitySettings.activeColorSpace == ColorSpace.Linear
                    ? Mathf.Min(1f, Mathf.Pow(brightness, 2.2f) - 1f)
                    : brightness - 1f;
                float c = QualitySettings.activeColorSpace == ColorSpace.Linear ? Mathf.LinearToGammaSpace(add) : add;
                overlayMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.DstColor);
                overlayMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                overlay.color = new Color(c, c, c, 1f);
            }
            overlay.SetMaterialDirty();
        }

        private void OnDestroy()
        {
            if (overlayMaterial != null) Destroy(overlayMaterial);
            if (instance == this) instance = null;
        }
    }
}
