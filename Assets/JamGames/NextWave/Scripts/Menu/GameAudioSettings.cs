using UnityEngine;
using UnityEngine.SceneManagement;

namespace CivilGameJam.Menu
{
    /// <summary>One master volume for the menu and every gameplay audio source.</summary>
    public static class GameAudioSettings
    {
        public const string MasterVolumeKey = "CivilGameJam.Audio.MasterVolume";

        public static float MasterVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(MasterVolumeKey, 1f));

        private static bool ownsListener;
        private static float previousVolume;

        private static void OnSceneChanged(Scene previous, Scene current)
        {
            if (current.name == "NextWaveMenu" || current.name == "NextWaveCards") return;
            AudioListener.volume = previousVolume;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            ownsListener = false;
        }

        public static void ApplySavedVolume()
        {
            if (!ownsListener)
            {
                previousVolume = AudioListener.volume;
                SceneManager.activeSceneChanged += OnSceneChanged;
                ownsListener = true;
            }
            AudioListener.volume = previousVolume * MasterVolume;
        }

        public static void SetMasterVolume(float volume)
        {
            volume = Mathf.Clamp01(volume);
            if (volume <= .0001f) volume = 0f;
            else if (volume >= .9999f) volume = 1f;
            AudioListener.volume = previousVolume * volume;
            PlayerPrefs.SetFloat(MasterVolumeKey, volume);
        }

        public static void Save() => PlayerPrefs.Save();
    }
}
