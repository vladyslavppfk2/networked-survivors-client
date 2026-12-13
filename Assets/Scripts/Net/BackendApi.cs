using System;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Survivors
{
    /// <summary>Backend відмовив або недоступний. Message можна показувати гравцеві.</summary>
    public sealed class BackendException : Exception
    {
        public BackendException(string message) : base(message) { }
    }

#pragma warning disable 649 // поля заповнює JsonUtility, тому імена — як у JSON
    [Serializable]
    public sealed class LobbyMember
    {
        public string userId, displayName, hero;
        public bool ready, host;
    }

    [Serializable]
    public sealed class MatchTicket
    {
        public string serverHost, connectToken;
        public int serverPort;
    }

    [Serializable]
    public sealed class LobbyInfo
    {
        public string lobbyCode, state;
        public LobbyMember[] members;
        public MatchTicket matchTicket;

        public bool InMatch => state == "IN_MATCH" && !string.IsNullOrEmpty(matchTicket?.connectToken);
    }
#pragma warning restore 649

    /// <summary>
    /// REST API backend-а: гостьовий акаунт і лобі. У прототипі на кожен запуск гри створюється новий
    /// гість — так на одному комп'ютері можна відкрити кілька клієнтів. Справжній вхід — окремий крок.
    /// </summary>
    public sealed class BackendApi
    {
        [Serializable] private class RegisterRequest { public string username, email, password, displayName; }
        [Serializable] private class LoginRequest { public string login, password; }
        [Serializable] private class LoginResponse { public string accessToken; }
        [Serializable] private class RegisterResponse { public string userId; }
        [Serializable] private class ReadyRequest { public bool ready; }
        [Serializable] private class HeroRequest { public string hero; }
        [Serializable] private class Problem { public string detail, code; }

        private readonly string api;
        private string accessToken;

        public string UserId { get; private set; }

        public BackendApi(string baseUrl) => api = baseUrl.TrimEnd('/') + "/api/v1/";

        public async Task SignInAsGuest(string displayName)
        {
            string username = "guest_" + Guid.NewGuid().ToString("N").Substring(0, 16);
            string password = Guid.NewGuid().ToString("N");
            UserId = (await Post<RegisterResponse>("auth/register", new RegisterRequest
            {
                username = username, email = username + "@example.com", password = password, displayName = displayName,
            })).userId;
            accessToken = (await Post<LoginResponse>("auth/login", new LoginRequest { login = username, password = password })).accessToken;
        }

        public Task<LobbyInfo> CreateLobby() => Post<LobbyInfo>("lobbies", null);
        public Task<LobbyInfo> JoinLobby(string code) => Post<LobbyInfo>(Lobby(code) + "/join", null);
        public Task<LobbyInfo> GetLobby(string code) => Send<LobbyInfo>("GET", Lobby(code), null);
        public Task<LobbyInfo> SetReady(string code, bool ready) => Post<LobbyInfo>(Lobby(code) + "/ready", new ReadyRequest { ready = ready });
        public Task<LobbyInfo> SetHero(string code, string hero) => Post<LobbyInfo>(Lobby(code) + "/hero", new HeroRequest { hero = hero });
        public Task StartMatch(string code) => Post<LobbyInfo>(Lobby(code) + "/start", null);
        public Task LeaveLobby(string code) => Post<LobbyInfo>(Lobby(code) + "/leave", null);

        private static string Lobby(string code) => "lobbies/" + UnityWebRequest.EscapeURL(code.Trim());

        private Task<T> Post<T>(string path, object body) where T : class => Send<T>("POST", path, body);

        private async Task<T> Send<T>(string method, string path, object body) where T : class
        {
            using var request = new UnityWebRequest(api + path, method) { timeout = 10, downloadHandler = new DownloadHandlerBuffer() };
            if (method == "POST")
            {
                string json = body == null ? "{}" : JsonUtility.ToJson(body);
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            if (accessToken != null) request.SetRequestHeader("Authorization", "Bearer " + accessToken);

            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            while (!operation.isDone) await Task.Yield();

            string text = request.downloadHandler.text;
            if (request.result == UnityWebRequest.Result.Success)
                return string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<T>(text);
            if (request.responseCode == 0) throw new BackendException("Сервер недоступний: " + api);
            throw new BackendException(Explain(request.responseCode, text));
        }

        private static string Explain(long status, string body)
        {
            Problem problem = null;
            try
            {
                problem = JsonUtility.FromJson<Problem>(body);
            }
            catch (ArgumentException)
            {
                // Відповідь не JSON — покажемо лише код.
            }
            switch (problem?.code)
            {
                case "LOBBY_NOT_FOUND": return "Лобі з таким кодом немає";
                case "LOBBY_FULL": return "У лобі вже чотири гравці";
                case "LOBBY_IN_MATCH": return "Матч у цьому лобі вже триває";
                case "NOT_ALL_READY": return "Ще не всі готові";
            }
            if (status == 429) return "Забагато спроб, зачекайте хвилину";
            return $"Помилка сервера {status}: {problem?.detail}";
        }
    }
}
