using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Deprem.Learning
{
    [Serializable] internal sealed class QuizCategory
    {
        public string id, title;
    }

    [Serializable] internal sealed class QuizCategories
    {
        public QuizCategory[] categories;
    }

    [Serializable] internal sealed class QuizPlayer
    {
        public int number, score;
        public bool ready;
    }

    [Serializable] internal sealed class QuizQuestion
    {
        public string situation, prompt, explanation;
        public string[] choices;
        public int correct;
    }

    [Serializable] internal sealed class QuizRoom
    {
        public string code, mode, category, phase, revision;
        public bool isHost, selfReady;
        public int selfNumber, selfChoice, votes, required, answered, questionIndex, questionCount;
        public double serverTime, deadline;
        public QuizPlayer[] players;
        public QuizQuestion question;
    }

    // HTTP requests are independent of page coroutines. Room credentials live only in memory.
    public sealed class LearningQuizClient : MonoBehaviour
    {
        [Serializable] private sealed class CreateRequest { public string category, mode; }
        [Serializable] private sealed class ReadyRequest { public bool ready; }
        [Serializable] private sealed class AnswerRequest { public int question, choice; }
        [Serializable] private sealed class NextRequest { public int question; }
        [Serializable] private sealed class Reply { public bool ok; public string error; }

        private const string Api = "/v1/quiz/";
        private string endpoint, credential;
        private UnityWebRequest active;
        private Coroutine request;
        private double receivedAt, nextPoll;
        internal bool Busy { get; private set; }
        internal string Error { get; private set; }
        internal QuizCategory[] Categories { get; private set; } = Array.Empty<QuizCategory>();
        internal QuizRoom Room { get; private set; }
        internal event Action Changed;
        internal int SecondsLeft => Room == null || Room.deadline <= 0 ? 0 : Math.Max(0,
            (int)Math.Ceiling(Room.deadline - Room.serverTime - (Time.realtimeSinceStartupAsDouble - receivedAt)));

        internal void UseEndpoint(string address)
        {
            if (endpoint == address) return;
            Stop();
            endpoint = address;
            Categories = Array.Empty<QuizCategory>();
        }

        internal void LoadCategories() => Send<QuizCategories>("GET", "categories", null, data =>
        {
            Categories = data.categories ?? Array.Empty<QuizCategory>();
            if (Categories.Length == 0) Error = "Yarış kategorileri alınamadı.";
            return true;
        });

        internal void Create(string category, string mode) =>
            Enter("rooms", new CreateRequest { category = category, mode = mode });

        internal void Join(string code) => Enter("rooms/" + code + "/join", null);

        private void Enter(string path, object payload)
        {
            if (Busy || Room != null) return;
            if (credential == null)
            {
                var bytes = new byte[32];
                using (var random = System.Security.Cryptography.RandomNumberGenerator.Create()) random.GetBytes(bytes);
                credential = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            }
            Send<QuizRoom>("POST", path, payload, Apply);
        }

        internal void Ready() => Act("ready", new ReadyRequest { ready = !Room.selfReady });
        internal void StartRace() => Act("start", null);
        internal void Next() => Act("next", new NextRequest { question = Room.questionIndex });
        internal void Answer(int question, int choice) => Act("answer", new AnswerRequest { question = question, choice = choice });
        private void Act(string action, object payload)
        {
            if (Room != null) Send<QuizRoom>("POST", "rooms/" + Room.code + "/" + action, payload, Apply);
        }

        internal void Leave(Action completed)
        {
            var code = Room?.code;
            var token = credential;
            Stop();
            completed();

            if (string.IsNullOrEmpty(code) || string.IsNullOrEmpty(token) ||
                !LearningOnlineClient.ValidateEndpoint(endpoint, Application.isEditor || Debug.isDebugBuild, out var address))
                return;

            // Closing on the server is best effort. Its reply never changes the next room.
            var web = new UnityWebRequest(address + Api + "rooms/" + code + "/leave", "POST")
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{}")),
                timeout = 8,
                redirectLimit = 0
            };
            web.SetRequestHeader("Content-Type", "application/json");
            web.SetRequestHeader("Authorization", "Bearer " + token);
            try { web.SendWebRequest().completed += _ => web.Dispose(); }
            catch (InvalidOperationException) { web.Dispose(); }
        }

        private bool Apply(QuizRoom snapshot)
        {
            if (string.IsNullOrEmpty(snapshot.code) || snapshot.players == null)
            {
                Error = "Oda bilgileri alınamadı.";
                return true;
            }
            bool changed = Room?.revision != snapshot.revision;
            Room = snapshot;
            receivedAt = Time.realtimeSinceStartupAsDouble;
            return changed;
        }

        private void Update()
        {
            if (Room == null || request != null || Time.realtimeSinceStartupAsDouble < nextPoll) return;
            Send<QuizRoom>("GET", "rooms/" + Room.code, null, Apply, polling: true);
        }

        private void Send<T>(string method, string path, object payload, Func<T, bool> accept, bool polling = false) where T : class
        {
            if (Busy) return;
            if (!LearningOnlineClient.ValidateEndpoint(endpoint, Application.isEditor || Debug.isDebugBuild, out var address))
            {
                Error = "Yarış sunucusu ayarlanmamış.";
                Changed?.Invoke();
                return;
            }
            CancelRequest();
            active = new UnityWebRequest(address + Api + path, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = 8, redirectLimit = 0 };
            if (method == "POST")
            {
                string json = payload == null ? "{}" : JsonUtility.ToJson(payload);
                active.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                active.SetRequestHeader("Content-Type", "application/json");
            }
            if (credential != null) active.SetRequestHeader("Authorization", "Bearer " + credential);
            Busy = !polling;
            request = StartCoroutine(Receive(active, accept, polling));
        }

        private IEnumerator Receive<T>(UnityWebRequest web, Func<T, bool> accept, bool polling) where T : class
        {
            UnityWebRequestAsyncOperation operation = null;
            try { operation = web.SendWebRequest(); }
            catch (InvalidOperationException) { }
            yield return operation;
            string previousError = Error;
            bool notify = !polling;
            T response = null;
            if (operation != null && web.result == UnityWebRequest.Result.Success)
            {
                Error = null;
                try { response = JsonUtility.FromJson<T>(web.downloadHandler.text); }
                catch (ArgumentException) { }
                if (response == null) Error = "Yarış sunucusunun yanıtı okunamadı.";
            }
            else
            {
                Error = "Yarış sunucusuna ulaşılamıyor. Bağlantını kontrol et.";
                if (operation != null)
                {
                    try { Error = JsonUtility.FromJson<Reply>(web.downloadHandler.text)?.error ?? Error; }
                    catch (ArgumentException) { }
                    if (Room != null && (web.responseCode == 401 || web.responseCode == 403 && polling || web.responseCode == 404))
                    {
                        Room = null;
                        credential = null;
                        Error = "Oda kapandı veya süresi doldu.";
                    }
                }
            }
            web.Dispose();
            active = null;
            request = null;
            Busy = false;
            nextPoll = Time.realtimeSinceStartupAsDouble + (Error == null ? .85 : 2.5);
            if (response != null) notify |= accept(response);
            if (notify || Error != previousError) Changed?.Invoke();
        }

        private void CancelRequest()
        {
            if (request != null) StopCoroutine(request);
            request = null;
            active?.Abort();
            active?.Dispose();
            active = null;
        }

        internal void Stop()
        {
            CancelRequest();
            credential = null;
            Room = null;
            Error = null;
            Busy = false;
        }

        private void OnDisable() => Stop();
    }
}
