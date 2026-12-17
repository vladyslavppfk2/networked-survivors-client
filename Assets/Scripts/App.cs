using System;
using System.Threading.Tasks;
using Survivors.Protocol;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Головний компонент: вхід → меню → лобі → матч → результати. Арена лежить у сцені, а гравців,
    /// ворогів і снаряди вона створює з префабів, коли починається матч.
    /// </summary>
    public sealed class App : MonoBehaviour
    {
        public enum Screen { Login, Menu, Lobby, Match }

        private const float LobbyPollInterval = 1f;

        /// <summary>Куди цілиться власний гравець, радіани. Тут, бо потрібне щокадру, а не раз на тік.</summary>
        public static float AimAngle { get; private set; }

        public Screen Current { get; private set; } = Screen.Login;
        public bool Busy { get; private set; }
        public string Error { get; private set; } = "";
        public LobbyInfo Lobby { get; private set; }
        public MatchClient Match { get; private set; }
        public ArenaView Arena => arena;
        public BackendApi Backend { get; private set; }

        public bool ShowDiagnostics => options.Auto && !options.Clean;
        /// <summary>Матч без інтерфейсу — для запису відео на фон меню (-clean).</summary>
        public bool CleanView => options.Clean;
        /// <summary>Налаштування — одні на меню й паузу в матчі.</summary>
        public SettingsScreen Screens { get; private set; }

        public Profile Profile { get; private set; }
        public ShopInfo Shop { get; private set; }
        /// <summary>Золото за щойно зіграний матч; null — backend ще не прийняв звіт.</summary>
        public int? EarnedGold { get; private set; }

        public string ServerUrl;
        /// <summary>Обраний герой, номер у Heroes.All. Пам'ятаємо між запусками.</summary>
        public int Hero { get; private set; }

        [SerializeField] private ArenaView arena;

        private Camera cam;
        private Vector3 menuCameraPosition;
        private Menu menu;
        private Hud hud;
        private MenuBackground background;
        private LaunchOptions options;
        private float nextLobbyPoll;
        private string matchId;
        private bool goldAsked, pollFailed;
        private Task poll = Task.CompletedTask;
        private string playedLobby; // лобі, з якого вже зайшли в поточний матч

        private void Awake()
        {
            cam = Camera.main;
            menuCameraPosition = cam.transform.position;
            options = LaunchOptions.Parse(Environment.GetCommandLineArgs());
            ServerUrl = options.Server ?? PlayerPrefs.GetString("server", "http://127.0.0.1:8080");
            Hero = Heroes.IndexOf(options.Hero ?? PlayerPrefs.GetString("hero", "ARCHER"));
            Screens = new SettingsScreen(this);
            background = new MenuBackground(gameObject);
            menu = new Menu(this, background, Screens);
            hud = new Hud(this);
            GameSettings.ApplyFrameRate();
            if (options.Auto) gameObject.AddComponent<AutoPilot>().Begin(this, options);
            else if (HasSavedLogin) Resume();
        }

        private void Update()
        {
            Sound.Music(Current == Screen.Match && Match?.Result == null ? "music_battle" : "music_menu");
            background.Update(Current != Screen.Match);
            if (Current == Screen.Lobby && !Busy && poll.IsCompleted && Time.unscaledTime >= nextLobbyPoll) poll = PollLobby();
            if (Current != Screen.Match) return;

            Match.Update(Time.unscaledDeltaTime, SampleInput);
            if (Match.Map != null && !arena.Playing) arena.Begin(Match, cam);
            if (arena.Playing)
            {
                UpdateAim();
                arena.Render();
            }
            hud.HandleKeys();
            if (Match.Result != null && !goldAsked)
            {
                goldAsked = true;
                AskForGold(matchId);
            }
        }

        private void OnGUI()
        {
            Ui.Begin();
            if (Current == Screen.Match) hud.Draw();
            else menu.Draw();
        }

        private void OnDestroy() => Match?.Dispose();

        // ------------------------------------------------------------------------------------
        // Керування
        // ------------------------------------------------------------------------------------

        private InputCommand SampleInput()
        {
            if (options.Auto) return AutoPilot.Decide(Match);
            var move = new Vector2(
                Axis(KeyCode.A, KeyCode.LeftArrow, KeyCode.D, KeyCode.RightArrow),
                Axis(KeyCode.S, KeyCode.DownArrow, KeyCode.W, KeyCode.UpArrow)).normalized;
            return new InputCommand
            {
                MoveX = Mathf.RoundToInt(move.x * 127), MoveY = Mathf.RoundToInt(move.y * 127),
                Aim = InputCommand.AimFromRadians(AimAngle),
                // Клік по картці апгрейду чи в меню паузи — це вибір, а не постріл; поза ними стріляємо далі.
                Buttons = Input.GetMouseButton(0) && !hud.PointerOverUi ? InputCommand.Fire : 0,
            };
        }

        private static float Axis(KeyCode minus, KeyCode minusAlt, KeyCode plus, KeyCode plusAlt) =>
            (Input.GetKey(plus) || Input.GetKey(plusAlt) ? 1 : 0) - (Input.GetKey(minus) || Input.GetKey(minusAlt) ? 1 : 0);

        private void UpdateAim()
        {
            if (options.Auto)
            {
                AimAngle = InputCommand.AimToRadians(AutoPilot.LastAim);
                return;
            }
            Vector2 direction = (Vector2)cam.ScreenToWorldPoint(Input.mousePosition) - Match.MyPosition;
            if (direction.sqrMagnitude > 0.01f) AimAngle = Mathf.Atan2(direction.y, direction.x);
        }

        // ------------------------------------------------------------------------------------
        // Акаунт
        // ------------------------------------------------------------------------------------

        // На диску — лише refresh token і адреса сервера, який його видав. Пароль не зберігається ніде.
        private string TokenKey => "refresh" + options.Profile;
        private string TokenServerKey => "refreshServer" + options.Profile;

        public bool HasSavedLogin => PlayerPrefs.GetString(TokenKey) != "" && PlayerPrefs.GetString(TokenServerKey) == ServerUrl;
        public string SavedName => PlayerPrefs.GetString("name" + options.Profile);

        public void Login(string login, string password) => SignIn(api => api.Login(login, password));

        public void Register(string username, string email, string password, string displayName) =>
            SignIn(api => api.Register(username, email, password, displayName));

        public void Resume() => SignIn(api => api.Resume(PlayerPrefs.GetString(TokenKey)));

        /// <summary>Одноразовий акаунт для перевірок без людини; на диск не потрапляє.</summary>
        public void PlayAsGuest(string displayName)
        {
            string username = "guest_" + Guid.NewGuid().ToString("N").Substring(0, 16);
            Register(username, username + "@example.com", Guid.NewGuid().ToString("N"), displayName);
        }

        private void SignIn(Func<BackendApi, Task> how) => Run(async () =>
        {
            string server = ServerUrl.Trim();
            var api = new BackendApi(server, token => SaveLogin(server, token));
            await how(api);
            Backend = api;
            await RefreshAccount();
            menu.Login.ForgetPassword();
            // Боти запускаються з -server і не мають міняти адресу, яку бачить гравець.
            if (options.Server == null) PlayerPrefs.SetString("server", server);
            PlayerPrefs.SetString("name" + options.Profile, Profile.displayName);
            Current = Screen.Menu;
        });

        private void SaveLogin(string server, string token)
        {
            if (options.Auto && options.Profile == "") return; // одноразовий гість
            PlayerPrefs.SetString(TokenServerKey, server);
            PlayerPrefs.SetString(TokenKey, token);
            PlayerPrefs.Save(); // одразу: старий токен уже недійсний, а гру можуть закрити будь-коли
        }

        public void Logout() => Run(async () =>
        {
            BackendApi api = Backend;
            ForgetLogin();
            await api.Logout();
        });

        private void ForgetLogin()
        {
            SaveLogin("", "");
            Backend = null;
            Lobby = null;
            menu.CloseScreens();
            hud.ClosePause();
            if (Current == Screen.Match) LeaveMatch();
            Current = Screen.Login;
        }

        private async Task RefreshAccount()
        {
            Profile = await Backend.GetProfile();
            Shop = await Backend.GetShop();
            HeroLevels = await Backend.GetHeroes();
        }

        /// <summary>Рівні героїв і їхні дерева прокачки.</summary>
        public HeroesInfo HeroLevels { get; private set; } = new HeroesInfo();

        public void SetTalents(string hero, int talents) => Run(async () => HeroLevels = await Backend.SetTalents(hero, talents));
        public void OpenTalents() => menu.Talents.Show();
        public void OpenHeroes() => menu.ShowHeroes();

        // ------------------------------------------------------------------------------------
        // Магазин
        // ------------------------------------------------------------------------------------

        public void OpenShop() => menu.Shop.Show();
        public void OpenHistory() => menu.History.Show();

        public HistoryPage History { get; private set; }
        public PlayerStats Stats { get; private set; }

        public void LoadHistory() => Run(async () =>
        {
            History = null;
            Stats = await Backend.GetStats(Profile.userId);
            History = await Backend.GetHistory(Profile.userId, 10);
        });

        public void Buy(string item) => Run(async () =>
        {
            Shop = await Backend.Buy(item);
            Sound.Play("coins", 0.8f, 0);
        });

        public void Equip(string hero, string weapon, string amulet) =>
            Run(async () => Shop = await Backend.Equip(hero, weapon, amulet));

        /// <summary>Звіт про матч іде до backend-а від ігрового сервера, тож золото з'являється за мить після кінця.</summary>
        private async void AskForGold(string match)
        {
            for (int attempt = 0; attempt < 15 && match == matchId; attempt++)
            {
                await Task.Delay(attempt == 0 ? 300 : 1000);
                try
                {
                    MatchDetails details = await Backend.GetMatch(match);
                    if (details.status == "ABORTED") return;
                    if (details.status != "FINISHED") continue;
                    await RefreshAccount();
                    if (match == matchId) EarnedGold = Array.Find(details.participants, p => p.userId == Profile.userId)?.goldGained ?? 0;
                    return;
                }
                catch (Exception e)
                {
                    Debug.LogWarning(e); // не показуємо: золото вже нараховано, просто баланс оновиться пізніше
                }
            }
        }

        // ------------------------------------------------------------------------------------
        // Лобі
        // ------------------------------------------------------------------------------------

        public void PlaySolo() => Run(async () =>
        {
            Lobby = await Backend.CreateLobby();
            await Backend.SetHero(Lobby.lobbyCode, Heroes.All[Hero].Code);
            await Backend.SetReady(Lobby.lobbyCode, true);
            await Backend.StartMatch(Lobby.lobbyCode);
            Enter(await Backend.GetLobby(Lobby.lobbyCode));
        });

        public void CreateLobby() => Run(async () => Enter(await WithHero(await Backend.CreateLobby())));

        public void JoinLobby(string code) => Run(async () => Enter(await WithHero(await Backend.JoinLobby(code))));

        private Task<LobbyInfo> WithHero(LobbyInfo lobby) => Backend.SetHero(lobby.lobbyCode, Heroes.All[Hero].Code);

        /// <summary>Вибір у меню запам'ятовуємо, а в лобі ще й одразу показуємо іншим.</summary>
        public void ChooseHero(int hero)
        {
            if (Busy || hero == Hero) return;
            Hero = hero;
            PlayerPrefs.SetString("hero", Heroes.All[hero].Code);
            if (Current == Screen.Lobby && Lobby != null) Run(async () => Enter(await WithHero(Lobby)));
        }

        public void SetReady(bool ready) => Run(async () => Enter(await Backend.SetReady(Lobby.lobbyCode, ready)));

        public void StartMatch() => Run(async () =>
        {
            await Backend.StartMatch(Lobby.lobbyCode);
            Enter(await Backend.GetLobby(Lobby.lobbyCode));
        });

        public void LeaveLobby() => Run(async () =>
        {
            string code = Lobby.lobbyCode;
            Lobby = null;
            Current = Screen.Menu;
            await Backend.LeaveLobby(code);
            await RefreshAccount();
        });

        /// <summary>Опитування йде у фоні й не блокує кнопок: інакше частина натискань губилася б.</summary>
        private async Task PollLobby()
        {
            nextLobbyPoll = Time.unscaledTime + LobbyPollInterval; // і після помилки — не частіше
            try
            {
                LobbyInfo lobby = await Backend.GetLobby(Lobby.lobbyCode);
                if (pollFailed) Error = "";
                pollFailed = false;
                if (!Busy) Enter(lobby); // гравець щось натиснув — його дія принесе свіжіший стан
            }
            catch (Exception e)
            {
                pollFailed = true;
                Report(e);
            }
        }

        private void Enter(LobbyInfo lobby)
        {
            Lobby = lobby;
            nextLobbyPoll = Time.unscaledTime + LobbyPollInterval;
            if (!lobby.InMatch)
            {
                if (playedLobby != null && !goldAsked) // вийшли раніше, ніж матч закінчився: частка золота все одно є
                {
                    goldAsked = true;
                    AskForGold(matchId);
                }
                playedLobby = null;
                Current = Screen.Lobby;
                return;
            }
            if (playedLobby == lobby.lobbyCode) return; // вже вийшли з цього матчу; чекаємо, доки лобі знову відкриється
            playedLobby = lobby.lobbyCode;
            menu.CloseScreens();
            hud.ClosePause();
            MatchTicket ticket = lobby.matchTicket;
            matchId = ticket.matchId;
            goldAsked = false;
            EarnedGold = null;
            Match = new MatchClient(new GameConnection(ticket.serverHost, ticket.serverPort,
                Convert.FromBase64String(ticket.connectToken)));
            Current = Screen.Match;
        }

        public void LeaveMatch()
        {
            Match?.Dispose();
            Match = null;
            arena.End();
            cam.transform.position = menuCameraPosition;
            Current = Lobby != null ? Screen.Lobby : Screen.Menu;
            nextLobbyPoll = 0;
        }

        /// <summary>Виконує дію з мережею: одна за раз, помилку показує в меню.</summary>
        private async void Run(Func<Task> action)
        {
            if (Busy) return;
            Busy = true;
            try
            {
                await poll; // щоб запізніла відповідь опитування не перекрила результат дії
                await action();
                Error = "";
            }
            catch (Exception e)
            {
                Report(e);
            }
            finally
            {
                Busy = false;
            }
        }

        private void Report(Exception e)
        {
            Debug.LogWarning(e);
            if (e is SignedOutException) ForgetLogin();
            Error = e is BackendException ? e.Message : "Помилка: " + e.Message;
            Sound.Play("error", 0.6f, 0);
        }
    }
}
