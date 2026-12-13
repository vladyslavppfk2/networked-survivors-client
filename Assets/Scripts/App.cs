using System;
using System.Threading.Tasks;
using Survivors.Protocol;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Головний компонент: меню → лобі → матч → результати. Арена лежить у сцені, а гравців,
    /// ворогів і снаряди вона створює з префабів, коли починається матч.
    /// </summary>
    public sealed class App : MonoBehaviour
    {
        public enum Screen { Menu, Lobby, Match }

        private const float LobbyPollInterval = 1f;

        /// <summary>Куди цілиться власний гравець, радіани. Тут, бо потрібне щокадру, а не раз на тік.</summary>
        public static float AimAngle { get; private set; }

        public Screen Current { get; private set; } = Screen.Menu;
        public bool Busy { get; private set; }
        public string Error { get; private set; } = "";
        public LobbyInfo Lobby { get; private set; }
        public MatchClient Match { get; private set; }
        public ArenaView Arena => arena;
        public BackendApi Backend { get; private set; }

        public bool ShowDiagnostics => options.Auto;

        public string PlayerName;
        public string ServerUrl;
        /// <summary>Обраний герой, номер у Heroes.All. Пам'ятаємо між запусками.</summary>
        public int Hero { get; private set; }

        [SerializeField] private ArenaView arena;

        private Camera cam;
        private Vector3 menuCameraPosition;
        private Menu menu;
        private Hud hud;
        private LaunchOptions options;
        private float nextLobbyPoll;
        private string playedLobby; // лобі, з якого вже зайшли в поточний матч

        private void Awake()
        {
            cam = Camera.main;
            menuCameraPosition = cam.transform.position;
            options = LaunchOptions.Parse(Environment.GetCommandLineArgs());
            PlayerName = options.Name ?? PlayerPrefs.GetString("name", "Гравець");
            ServerUrl = options.Server ?? PlayerPrefs.GetString("server", "http://127.0.0.1:8080");
            Hero = Heroes.IndexOf(options.Hero ?? PlayerPrefs.GetString("hero", "ARCHER"));
            menu = new Menu(this);
            hud = new Hud(this);
            Application.targetFrameRate = 120;
            if (options.Auto) gameObject.AddComponent<AutoPilot>().Begin(this, options);
        }

        private void Update()
        {
            if (Current == Screen.Lobby && !Busy && Time.unscaledTime >= nextLobbyPoll) PollLobby();
            if (Current != Screen.Match) return;

            Match.Update(Time.unscaledDeltaTime, SampleInput);
            if (Match.Map != null && !arena.Playing) arena.Begin(Match, cam);
            if (arena.Playing)
            {
                UpdateAim();
                arena.Render();
            }
            hud.HandleKeys();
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
                // Поки відкрито вибір апгрейду, клік — це вибір, а не постріл.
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
        // Лобі
        // ------------------------------------------------------------------------------------

        public void PlaySolo() => Run(async () =>
        {
            await SignIn();
            Lobby = await Backend.CreateLobby();
            await Backend.SetHero(Lobby.lobbyCode, Heroes.All[Hero].Code);
            await Backend.SetReady(Lobby.lobbyCode, true);
            await Backend.StartMatch(Lobby.lobbyCode);
            Enter(await Backend.GetLobby(Lobby.lobbyCode));
        });

        public void CreateLobby() => Run(async () =>
        {
            await SignIn();
            Enter(await WithHero(await Backend.CreateLobby()));
        });

        public void JoinLobby(string code) => Run(async () =>
        {
            await SignIn();
            Enter(await WithHero(await Backend.JoinLobby(code)));
        });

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
        });

        private void PollLobby()
        {
            nextLobbyPoll = Time.unscaledTime + LobbyPollInterval; // і після помилки — не частіше
            Run(async () => Enter(await Backend.GetLobby(Lobby.lobbyCode)));
        }

        private async Task SignIn()
        {
            PlayerPrefs.SetString("name", PlayerName);
            PlayerPrefs.SetString("server", ServerUrl);
            if (Backend != null) return;
            var api = new BackendApi(ServerUrl);
            await api.SignInAsGuest(PlayerName.Trim());
            Backend = api;
        }

        /// <summary>Інше ім'я чи адреса сервера — потрібен новий гість.</summary>
        public void ForgetAccount() => Backend = null;

        private void Enter(LobbyInfo lobby)
        {
            Lobby = lobby;
            nextLobbyPoll = Time.unscaledTime + LobbyPollInterval;
            if (!lobby.InMatch)
            {
                playedLobby = null;
                Current = Screen.Lobby;
                return;
            }
            if (playedLobby == lobby.lobbyCode) return; // вже вийшли з цього матчу; чекаємо, доки лобі знову відкриється
            playedLobby = lobby.lobbyCode;
            MatchTicket ticket = lobby.matchTicket;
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
                await action();
                Error = "";
            }
            catch (Exception e)
            {
                Error = e is BackendException ? e.Message : "Помилка: " + e.Message;
                Debug.LogWarning(e);
            }
            finally
            {
                Busy = false;
            }
        }
    }
}
