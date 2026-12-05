using System.IO;
using System;
using Deprem.Learning;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Deprem.Learning.Editor
{
    public sealed class LearningFamilySetup : EditorWindow
    {
        private const string Path = "Assets/LearningApp/Resources/LearningApp/FamilyConnection.json";
        private const string RacePath = "Assets/LearningApp/Resources/LearningApp/OnlineConfig.json";
        private string endpoint = "";
        private int timeout = 15;
        [MenuItem("Tools/Deprem App/Family/Service Configuration")]
        public static void Open() => GetWindow<LearningFamilySetup>("Veli bağlantısı");
        private void OnEnable()
        {
            if (!File.Exists(Path)) return;
            var data = JsonUtility.FromJson<LearningFamilyConfig>(File.ReadAllText(Path));
            endpoint = data?.serviceUrl ?? ""; timeout = data?.timeoutSeconds ?? 15;
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("Mobil veli hizmeti", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Veli ve yarış hizmetlerinin ortak HTTPS adresini girin. Boş ayarda Editor iki hizmet için 127.0.0.1:8787 kullanır.", MessageType.Info);
            endpoint = EditorGUILayout.TextField("HTTPS hizmet adresi", endpoint);
            timeout = EditorGUILayout.IntSlider("Zaman aşımı (saniye)", timeout, 5, 30);
            bool valid = string.IsNullOrWhiteSpace(endpoint) || IsStoreOrigin(endpoint);
            if (!valid) EditorGUILayout.HelpBox("HTTPS adresi kullanın. Adreste parola, sorgu veya fragment bulunamaz.", MessageType.Error);
            using (new EditorGUI.DisabledScope(!valid))
                if (GUILayout.Button("Mobil bağlantı ayarını kaydet"))
                {
                    File.WriteAllText(Path, JsonUtility.ToJson(new LearningFamilyConfig { serviceUrl = LearningFamilyConfig.NormalizeEndpoint(endpoint, false), timeoutSeconds = timeout }, true));
                    File.WriteAllText(RacePath, JsonUtility.ToJson(new OnlineConfig { baseUrl = LearningFamilyConfig.NormalizeEndpoint(endpoint, false) }, true));
                    AssetDatabase.ImportAsset(Path); AssetDatabase.ImportAsset(RacePath);
                    Debug.Log("[Deprem App] Veli ve yarış adresleri kaydedildi.");
                }
        }
        private static bool IsStoreOrigin(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == "https" && !uri.IsLoopback && uri.HostNameType == UriHostNameType.Dns
            && uri.Host.Contains(".") && uri.UserInfo.Length == 0 && uri.AbsolutePath == "/" && uri.Query.Length == 0 && uri.Fragment.Length == 0;
        internal static void ValidateStore()
        {
            var family = JsonUtility.FromJson<LearningFamilyConfig>(File.ReadAllText(Path)).serviceUrl?.TrimEnd('/');
            var race = JsonUtility.FromJson<OnlineConfig>(File.ReadAllText(RacePath)).baseUrl?.TrimEnd('/');
            if (!IsStoreOrigin(family) || !string.Equals(family, race, StringComparison.OrdinalIgnoreCase))
                throw new BuildFailedException("Veli ve yarış hizmetlerinin ortak canlı HTTPS adresini Tools/Deprem App/Family/Service Configuration ekranında ayarlayın.");
            foreach (var file in new[] { "gizlilik", "eula", "hesap-silme", "destek", "atiflar" })
                if (Resources.Load<TextAsset>("LearningApp/Legal/" + file) == null)
                    throw new BuildFailedException("Eksik mağaza belgesi: " + file);
        }
    }
    internal sealed class LearningStoreBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report)
        {
            if ((report.summary.options & BuildOptions.Development) == 0 &&
                (report.summary.platform == BuildTarget.iOS || (report.summary.platform == BuildTarget.Android && EditorUserBuildSettings.buildAppBundle)))
                LearningFamilySetup.ValidateStore();
        }
    }
}
