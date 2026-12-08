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
        private string familyEndpoint = "";
        private string quizEndpoint = "";
        private int timeout = 15;
        [MenuItem("Tools/Deprem App/Family/Service Configuration")]
        public static void Open() => GetWindow<LearningFamilySetup>("Veli bağlantısı");
        private void OnEnable()
        {
            if (File.Exists(Path))
            {
                var data = JsonUtility.FromJson<LearningFamilyConfig>(File.ReadAllText(Path));
                familyEndpoint = data?.serviceUrl ?? ""; timeout = data?.timeoutSeconds ?? 15;
            }
            if (File.Exists(RacePath))
                quizEndpoint = JsonUtility.FromJson<OnlineConfig>(File.ReadAllText(RacePath))?.baseUrl ?? "";
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("Mobil veli hizmeti", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Veli adresi boşsa veli kaydı, ilerleme paylaşımı ve sıralamalı yarış kapalıdır. Kodlu bilgi yarışması kendi HTTPS adresini kullanır.", MessageType.Info);
            familyEndpoint = EditorGUILayout.TextField("Veli hizmeti", familyEndpoint);
            quizEndpoint = EditorGUILayout.TextField("Bilgi yarışması", quizEndpoint);
            timeout = EditorGUILayout.IntSlider("Zaman aşımı (saniye)", timeout, 5, 30);
            bool valid = ValidStoreOrigins(familyEndpoint.Trim().TrimEnd('/'), quizEndpoint.Trim().TrimEnd('/'));
            if (!valid) EditorGUILayout.HelpBox("Bilgi yarışması için HTTPS adresi girin. Veli hizmeti açıksa iki adres eşleşmelidir.", MessageType.Error);
            using (new EditorGUI.DisabledScope(!valid))
                if (GUILayout.Button("Mobil bağlantı ayarını kaydet"))
                {
                    File.WriteAllText(Path, JsonUtility.ToJson(new LearningFamilyConfig { serviceUrl = LearningFamilyConfig.NormalizeEndpoint(familyEndpoint, false), timeoutSeconds = timeout }, true));
                    File.WriteAllText(RacePath, JsonUtility.ToJson(new OnlineConfig { baseUrl = LearningFamilyConfig.NormalizeEndpoint(quizEndpoint, false) }, true));
                    AssetDatabase.ImportAsset(Path); AssetDatabase.ImportAsset(RacePath);
                    Debug.Log("[Deprem App] Veli ve yarış adresleri kaydedildi.");
                }
        }
        private static bool IsStoreOrigin(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == "https" && !uri.IsLoopback && uri.HostNameType == UriHostNameType.Dns
            && uri.Host.Contains(".") && uri.UserInfo.Length == 0 && uri.AbsolutePath == "/" && uri.Query.Length == 0 && uri.Fragment.Length == 0;
        private static bool ValidStoreOrigins(string family, string quiz) => IsStoreOrigin(quiz)
            && (string.IsNullOrWhiteSpace(family) || string.Equals(family, quiz, StringComparison.OrdinalIgnoreCase));
        internal static void ValidateStore()
        {
            var family = JsonUtility.FromJson<LearningFamilyConfig>(File.ReadAllText(Path)).serviceUrl?.TrimEnd('/');
            var race = JsonUtility.FromJson<OnlineConfig>(File.ReadAllText(RacePath)).baseUrl?.TrimEnd('/');
            if (!ValidStoreOrigins(family, race))
                throw new BuildFailedException("Bilgi yarışması için canlı bir HTTPS adresi ayarlayın. Veli hizmeti açıksa iki adres eşleşmelidir. Tools/Deprem App/Family/Service Configuration");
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
