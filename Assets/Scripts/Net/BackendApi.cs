using System;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace Survivors
{
    /// <summary>Backend відмовив або недоступний. Message можна показувати гравцеві.</summary>
    public class BackendException : Exception
    {
        public BackendException(string message) : base(message) { }
    }

    /// <summary>Сесія закінчилася: лишається тільки ввійти знову.</summary>
    public sealed class SignedOutException : BackendException
    {
        public SignedOutException() : base("Сеанс закінчився, увійдіть знову") { }
    }

#pragma warning disable 649 // поля заповнює JsonUtility, тому імена — як у JSON
    [Serializable]
    public sealed class Profile
    {
        public string userId, displayName;
        public int level;
        public long experience, nextLevelExperience;
    }

    /// <summary>Рядок історії матчів: підсумок і власні показники гравця.</summary>
    [Serializable]
    public sealed class HistoryEntry
    {
        public string matchId, outcome, finishedAt, hero, finalStatus;
        public long durationMs, damageDealt, survivalTimeMs;
        public int wavesReached, kills, experienceGained, goldGained;
    }

    [Serializable]
    public sealed class HistoryPage
    {
        public HistoryEntry[] items;
        public long totalItems;
    }

    [Serializable]
    public sealed class PlayerStats
    {
        public int matchesPlayed, matchesWon;
        public long totalKills, totalDamageDealt, bestSurvivalMs;
    }

    /// <summary>Рівень героя і його дерево (GET /heroes). nextLevelExperience = 0 — рівень найвищий.</summary>
    [Serializable]
    public sealed class HeroProgress
    {
        public string hero;
        public int level, points, spent, talents;
        public long experience, levelExperience, nextLevelExperience;
    }

    [Serializable]
    public sealed class HeroesInfo
    {
        public int maxLevel;
        public HeroProgress[] heroes;

        public HeroProgress For(string hero) =>
            Array.Find(heroes ?? Array.Empty<HeroProgress>(), h => h.hero == hero) ?? new HeroProgress { hero = hero, level = 1 };
    }

    [Serializable]
    public sealed class TalentsRequest
    {
        public int talents;
    }

    [Serializable]
    public sealed class LobbyMember
    {
        public string userId, displayName, hero;
        public bool ready, host;
    }

    [Serializable]
    public sealed class MatchTicket
    {
        public string matchId, serverHost, connectToken;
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

    [Serializable]
    public sealed class ShopItem
    {
        public string code;
        public int price;
        public bool owned;
    }

    /// <summary>Що вдягнено на героя; порожній рядок — нічого.</summary>
    [Serializable]
    public sealed class HeroLoadout
    {
        public string hero, weapon, amulet;
    }

    [Serializable]
    public sealed class ShopInfo
    {
        public long gold;
        public ShopItem[] items;
        public HeroLoadout[] loadouts;

        public ShopItem Item(string code) => Array.Find(items, i => i.code == code);
        public HeroLoadout For(string hero) => Array.Find(loadouts, l => l.hero == hero);
    }

    [Serializable]
    public sealed class MatchDetails
    {
        [Serializable]
        public sealed class Participant
        {
            public string userId;
            public int goldGained;
        }

        public string status;
        public Participant[] participants;
    }
#pragma warning restore 649

    /// <summary>
    /// REST API backend-а: акаунт, магазин і лобі. Access token живе 15 хвилин і лише в пам'яті; коли він
    /// закінчується, запит сам повторюється з новим. Довгий refresh token змінюється при кожному використанні,
    /// тому про новий одразу повідомляємо через <c>onNewRefreshToken</c> — його треба зберегти.
    /// </summary>
    public sealed class BackendApi
    {
        [Serializable] private class RegisterRequest { public string username, email, password, displayName; }
        [Serializable] private class LoginRequest { public string login, password; }
        [Serializable] private class RefreshRequest { public string refreshToken; }
        [Serializable] private class TokenPair { public string accessToken, refreshToken; }
        [Serializable] private class RegisterResponse { public string userId; }
        [Serializable] private class ReadyRequest { public bool ready; }
        [Serializable] private class HeroRequest { public string hero; }
        [Serializable] private class LoadoutRequest { public string weapon, amulet; }
        [Serializable] private class Problem { public string detail, code; }

        private readonly string api;
        private readonly Action<string> onNewRefreshToken;
        private string accessToken, refreshToken;
        private Task refreshing; // одне оновлення на всіх: вдруге використаний refresh token backend вважає вкраденим

        public BackendApi(string baseUrl, Action<string> onNewRefreshToken)
        {
            api = Normalize(baseUrl) + "/api/v1/";
            this.onNewRefreshToken = onNewRefreshToken;
        }

        /// <summary>
        /// Друг диктує адресу як «192.168.0.15:8080» — без схеми й порту теж має працювати.
        /// </summary>
        /// <summary>Адреса без «/api/v1/» — для повідомлень гравцеві.</summary>
        private string Host => api.Substring(0, api.Length - "/api/v1/".Length).Replace("http://", "");

        public static string Normalize(string address)
        {
            string url = address.Trim().TrimEnd('/');
            if (url.Contains("://")) return url; // повну адресу лишаємо як є
            return "http://" + url + (url.Contains(":") ? "" : ":8080");
        }

        // ------------------------------------------------------------------------------------
        // Акаунт
        // ------------------------------------------------------------------------------------

        public async Task Register(string username, string email, string password, string displayName)
        {
            await Send<RegisterResponse>("POST", "auth/register", new RegisterRequest
            {
                username = username, email = email, password = password, displayName = displayName,
            }, false);
            await Login(username, password);
        }

        public async Task Login(string login, string password) =>
            Use(await Send<TokenPair>("POST", "auth/login", new LoginRequest { login = login, password = password }, false));

        /// <summary>Вхід без пароля — за токеном, збереженим минулого разу.</summary>
        public Task Resume(string savedRefreshToken)
        {
            refreshToken = savedRefreshToken;
            return Refresh();
        }

        public Task Logout() => Send<Problem>("POST", "auth/logout", new RefreshRequest { refreshToken = refreshToken }, false);

        private async Task Refresh()
        {
            refreshing ??= DoRefresh();
            try
            {
                await refreshing;
            }
            finally
            {
                refreshing = null;
            }
        }

        private async Task DoRefresh() =>
            Use(await Send<TokenPair>("POST", "auth/refresh", new RefreshRequest { refreshToken = refreshToken }, false));

        private void Use(TokenPair tokens)
        {
            accessToken = tokens.accessToken;
            refreshToken = tokens.refreshToken;
            onNewRefreshToken(refreshToken);
        }

        public Task<Profile> GetProfile() => Get<Profile>("profiles/me");

        // ------------------------------------------------------------------------------------
        // Магазин: кожна дія повертає новий стан, тож баланс клієнт сам не рахує
        // ------------------------------------------------------------------------------------

        public Task<ShopInfo> GetShop() => Get<ShopInfo>("shop");
        public Task<ShopInfo> Buy(string item) => Post<ShopInfo>("shop/items/" + item + "/buy", null);
        public Task<ShopInfo> Equip(string hero, string weapon, string amulet) =>
            Post<ShopInfo>("shop/loadouts/" + hero, new LoadoutRequest { weapon = weapon, amulet = amulet });

        public Task<MatchDetails> GetMatch(string matchId) => Get<MatchDetails>("matches/" + matchId);
        public Task<HeroesInfo> GetHeroes() => Get<HeroesInfo>("heroes");
        public Task<HeroesInfo> SetTalents(string hero, int talents) =>
            Post<HeroesInfo>("heroes/" + hero + "/talents", new TalentsRequest { talents = talents });
        public Task<HistoryPage> GetHistory(string userId, int size) => Get<HistoryPage>($"players/{userId}/matches?size={size}");
        public Task<PlayerStats> GetStats(string userId) => Get<PlayerStats>($"players/{userId}/stats");

        // ------------------------------------------------------------------------------------
        // Лобі
        // ------------------------------------------------------------------------------------

        public Task<LobbyInfo> CreateLobby() => Post<LobbyInfo>("lobbies", null);
        public Task<LobbyInfo> JoinLobby(string code) => Post<LobbyInfo>(Lobby(code) + "/join", null);
        public Task<LobbyInfo> GetLobby(string code) => Get<LobbyInfo>(Lobby(code));
        public Task<LobbyInfo> SetReady(string code, bool ready) => Post<LobbyInfo>(Lobby(code) + "/ready", new ReadyRequest { ready = ready });
        public Task<LobbyInfo> SetHero(string code, string hero) => Post<LobbyInfo>(Lobby(code) + "/hero", new HeroRequest { hero = hero });
        public Task StartMatch(string code) => Post<LobbyInfo>(Lobby(code) + "/start", null);
        public Task LeaveLobby(string code) => Post<LobbyInfo>(Lobby(code) + "/leave", null);

        private static string Lobby(string code) => "lobbies/" + UnityWebRequest.EscapeURL(code.Trim());

        // ------------------------------------------------------------------------------------

        private Task<T> Get<T>(string path) where T : class => Send<T>("GET", path, null, true);
        private Task<T> Post<T>(string path, object body) where T : class => Send<T>("POST", path, body, true);

        private async Task<T> Send<T>(string method, string path, object body, bool signed) where T : class
        {
            (long status, string text) = await Exchange(method, path, body, signed);
            if (status == 401 && signed)
            {
                await Refresh();
                (status, text) = await Exchange(method, path, body, true);
            }
            if (status == 0) throw new BackendException($"Сервер {Host} не відповідає. Перевірте, що його запущено, і адресу в налаштуваннях.");
            if (status >= 200 && status < 300) return string.IsNullOrEmpty(text) ? null : JsonUtility.FromJson<T>(text);
            throw Explain(status, text);
        }

        private async Task<(long status, string text)> Exchange(string method, string path, object body, bool signed)
        {
            using var request = new UnityWebRequest(api + path, method) { timeout = 10, downloadHandler = new DownloadHandlerBuffer() };
            if (method == "POST")
            {
                string json = body == null ? "{}" : JsonUtility.ToJson(body);
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            if (signed) request.SetRequestHeader("Authorization", "Bearer " + accessToken);
            UnityWebRequestAsyncOperation operation = request.SendWebRequest();
            while (!operation.isDone) await Task.Yield();
            return (request.responseCode, request.downloadHandler.text);
        }

        private static BackendException Explain(long status, string body)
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
                case "INVALID_REFRESH_TOKEN": return new SignedOutException();
                case "BAD_CREDENTIALS": return new BackendException("Неправильний логін або пароль");
                case "USERNAME_TAKEN": return new BackendException("Такий логін уже зайнято");
                case "EMAIL_TAKEN": return new BackendException("На цю пошту вже є акаунт");
                case "PASSWORD_TOO_LONG": return new BackendException("Пароль задовгий");
                case "VALIDATION_FAILED": return new BackendException("Перевірте, чи правильно заповнено поля");
                case "NOT_ENOUGH_GOLD": return new BackendException("Не вистачає золота");
                case "ALREADY_OWNED": return new BackendException("Цей предмет уже куплено");
                case "LOBBY_NOT_FOUND": return new BackendException("Лобі з таким кодом немає");
                case "LOBBY_FULL": return new BackendException("У лобі вже чотири гравці");
                case "LOBBY_IN_MATCH": return new BackendException("Матч у цьому лобі вже триває");
                case "NOT_ALL_READY": return new BackendException("Ще не всі готові");
            }
            if (status == 429) return new BackendException("Забагато спроб, зачекайте хвилину");
            return new BackendException($"Помилка сервера {status}: {problem?.detail}");
        }
    }
}
