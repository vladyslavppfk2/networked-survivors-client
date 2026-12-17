using System.Collections;
using System.IO;
using Survivors.Protocol;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Параметри командного рядка — щоб запускати кілька клієнтів і перевіряти гру без людини:
    /// <code>
    /// -server http://127.0.0.1:8080   -name Оля
    /// -auto solo | wall | again | host:файл | join:файл
    ///                                      wall — йти до кута арени, again — вийти й зіграти вдруге; бот грає сам; код лобі передається через файл
    ///                                      login — показати екран входу, shop — магазин, history — історія матчів, talents — прокачка,
    ///                                      settings — налаштування, heroes — герої,
    ///                                      menu, resume, logout — вхід новим гостем, за збереженим токеном, вихід
    /// -hero knight                         knight, archer, mage або dwarf
    /// -gear SPEAR,WIND_AMULET              дочекатися золота (його дає хтось ззовні), купити це і вдягнути
    /// -profile 2                           окремий збережений вхід: два акаунти на одному комп'ютері
    /// -players 2                           скільки гравців чекає господар лобі
    /// -shots папка   -quit-after 30        скриншот кожні 5 секунд і вихід через стільки секунд
    /// -clean                               матч без інтерфейсу — для запису фону меню
    /// -record папка   -record-from 200     кадри матчу (30 на секунду, JPG) — з них ffmpeg складає відео;
    ///                                      писати лише з 200-ї секунди, коли ворогів уже багато
    /// </code>
    /// </summary>
    public sealed class LaunchOptions
    {
        public string Server, Name, Mode, Shots, Hero, Record, Profile = "";
        public bool Clean;
        public string[] Gear = System.Array.Empty<string>();
        public int Players = 2;
        public float QuitAfter, RecordFrom;

        public bool Auto => Mode != null;

        public static LaunchOptions Parse(string[] args)
        {
            var o = new LaunchOptions();
            for (int i = 0; i + 1 < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-server": o.Server = args[i + 1]; break;
                    case "-name": o.Name = args[i + 1]; break;
                    case "-auto": o.Mode = args[i + 1]; break;
                    case "-hero": o.Hero = args[i + 1].ToUpperInvariant(); break;
                    case "-gear": o.Gear = args[i + 1].Split(','); break;
                    case "-profile": o.Profile = args[i + 1]; break;
                    case "-shots": o.Shots = args[i + 1]; break;
                    case "-record": o.Record = args[i + 1]; break;
                    case "-record-from": float.TryParse(args[i + 1], out o.RecordFrom); break;
                    case "-players": int.TryParse(args[i + 1], out o.Players); break;
                    case "-quit-after": float.TryParse(args[i + 1], out o.QuitAfter); break;
                }
                if (args[i] == "-clean" || args[i + 1] == "-clean") o.Clean = true;
            }
            return o;
        }
    }

    /// <summary>Бот: проходить меню, бігає, стріляє в найближчого ворога, бере апгрейди.</summary>
    public sealed class AutoPilot : MonoBehaviour
    {
        public static int LastAim { get; private set; }

        private static bool walkToCorner;

        private App app;
        private float offerSince;
        private LaunchOptions options;

        public void Begin(App owner, LaunchOptions launch)
        {
            app = owner;
            options = launch;
            StartCoroutine(Drive());
            if (options.Shots != null) StartCoroutine(TakeShots());
            if (options.Record != null) StartCoroutine(RecordFrames());
        }

        private IEnumerator Drive()
        {
            yield return new WaitForSecondsRealtime(1);
            walkToCorner = options.Mode == "wall";
            if (options.Mode != "login")
            {
                if (options.Mode == "resume" || options.Mode == "logout") app.Resume();
                else app.PlayAsGuest(options.Name ?? "Гравець");
                yield return new WaitUntil(() => !app.Busy);
                Debug.Log($"AUTOPILOT signed in: screen={app.Current} name={app.Profile?.displayName} saved={app.HasSavedLogin} error={app.Error}");
                if (options.Mode == "logout") app.Logout();
                yield return new WaitUntil(() => !app.Busy);
                yield return BuyGear();
            }
            if (options.Mode == "solo" || walkToCorner)
            {
                app.PlaySolo();
            }
            else if (options.Mode == "again")
            {
                app.PlaySolo();
                yield return new WaitUntil(() => app.Match is { SnapshotsReceived: > 100 });
                app.LeaveMatch();
                yield return new WaitUntil(() => !app.Busy);
                app.LeaveLobby();
                yield return new WaitUntil(() => !app.Busy);
                Debug.Log("AUTOPILOT left " + Report());
                app.PlaySolo();
            }
            else if (options.Mode.StartsWith("host:"))
            {
                app.CreateLobby();
                yield return new WaitUntil(() => app.Lobby != null);
                File.WriteAllText(options.Mode.Substring(5), app.Lobby.lobbyCode);
                yield return Ready();
                yield return new WaitUntil(() => !app.Busy && app.Lobby != null && app.Lobby.members.Length >= options.Players
                                                 && System.Array.TrueForAll(app.Lobby.members, m => m.ready));
                app.StartMatch();
            }
            else if (options.Mode.StartsWith("join:"))
            {
                string file = options.Mode.Substring(5);
                yield return new WaitUntil(() => File.Exists(file) && new FileInfo(file).Length > 0);
                app.JoinLobby(File.ReadAllText(file));
                yield return new WaitUntil(() => app.Lobby != null);
                yield return Ready();
            }

            float quitAt = Time.realtimeSinceStartup + options.QuitAfter;
            float nextReport = 0;
            while (options.QuitAfter <= 0 || Time.realtimeSinceStartup < quitAt)
            {
                MatchClient m = app.Match;
                if (m?.Offer == null) offerSince = Time.realtimeSinceStartup;
                else if (Time.realtimeSinceStartup - offerSince > 5) m.ChooseUpgrade(m.Offer.OfferId % 3); // встигнути на скриншот
                if (Time.realtimeSinceStartup >= nextReport)
                {
                    nextReport = Time.realtimeSinceStartup + 5;
                    Debug.Log("AUTOPILOT " + Report());
                }
                yield return null;
            }
            Debug.Log("AUTOPILOT final " + Report());
            Application.Quit();
        }

        private IEnumerator BuyGear()
        {
            string weapon = "", amulet = "";
            foreach (string code in options.Gear)
            {
                if (System.Array.Find(Gears.All, g => g.Code == code).Hero < 0) amulet = code;
                else weapon = code;
                while (!app.Shop.Item(code).owned)
                {
                    app.Buy(code);
                    yield return new WaitForSecondsRealtime(1);
                    yield return new WaitUntil(() => !app.Busy);
                }
            }
            if (options.Gear.Length > 0) app.Equip(Heroes.All[app.Hero].Code, weapon, amulet);
            yield return new WaitUntil(() => !app.Busy);
            if (options.Mode == "shop") app.OpenShop();
            if (options.Mode == "history") app.OpenHistory();
            if (options.Mode == "talents") app.OpenTalents();
            if (options.Mode == "settings") app.Screens.Show();
            if (options.Mode == "heroes") app.OpenHeroes();
        }

        private IEnumerator Ready()
        {
            yield return new WaitUntil(() => !app.Busy);
            app.SetReady(true);
            yield return new WaitUntil(() => !app.Busy);
        }

        private string Report()
        {
            MatchClient m = app.Match;
            if (m == null) return $"screen={app.Current} lobby={app.Lobby?.state} saved={app.HasSavedLogin} error={app.Error}";
            worstCorrection = Mathf.Max(worstCorrection, m.LastCorrection);
            return $"hero={m.Heroes[Mathf.Max(0, m.MyIndex)]} state={m.Connection.State} phase={m.Phase} wave={m.Wave} kills={m.Kills} snapshots={m.SnapshotsReceived} "
                   + $"gold={m.Gold} weapon={m.Joined[Mathf.Max(0, m.MyIndex)].Weapon} earned={app.EarnedGold} chests={System.Convert.ToString(m.ChestMask, 2)} enemies={app.Arena.VisibleEnemies} pos={m.MyPosition} rtt={m.Connection.RttMillis:0.0} "
                   + $"worstCorrection={worstCorrection * 100:0.00}cm corrections={m.Corrections} noBaseline={m.Connection.MissingBaseline} "
                   + $"fps={1 / Time.smoothDeltaTime:0} result={m.Result?.Outcome}";
        }

        private float worstCorrection;

        private void LateUpdate()
        {
            if (app?.Match != null) worstCorrection = Mathf.Max(worstCorrection, app.Match.LastCorrection);
        }

        private IEnumerator TakeShots()
        {
            Directory.CreateDirectory(options.Shots);
            for (int i = 0; ; i++)
            {
                ScreenCapture.CaptureScreenshot(Path.Combine(options.Shots, $"shot{i:00}.png"));
                yield return new WaitForSecondsRealtime(i == 0 ? 2 : 5);
            }
        }

        /// <summary>
        /// Кожен кадр матчу — у файл. Гра при цьому йде рівно 30 кадрів на секунду, тож відео з
        /// цих кадрів (ffmpeg -framerate 30) іде з тією ж швидкістю, що й гра.
        /// </summary>
        private IEnumerator RecordFrames()
        {
            Directory.CreateDirectory(options.Record);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
            var endOfFrame = new WaitForEndOfFrame();
            for (int i = 0; ; )
            {
                yield return endOfFrame;
                if (app.Current != App.Screen.Match || !app.Arena.Playing || app.Match.Result != null
                    || Time.realtimeSinceStartup < options.RecordFrom) continue;
                Texture2D frame = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(options.Record, $"frame{i++:00000}.jpg"), frame.EncodeToJPG(92));
                Destroy(frame);
            }
        }

        private static Vector2 lastPosition;
        private static float stuckUntil, nextCheck;

        /// <summary>Йде до найближчого сундука. Шляху не шукає: вперся в стіну — трохи бігає колом і пробує знову.</summary>
        private static void WalkToChest(MatchClient match, ref InputCommand command)
        {
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 0.5f;
                if ((match.MyPosition - lastPosition).magnitude < 0.5f) stuckUntil = Time.time + Random.Range(1f, 3f);
                lastPosition = match.MyPosition;
            }
            Vector2 nearest = default;
            float best = float.MaxValue;
            for (int i = 0; match.Map != null && i < match.Map.Chests.Length; i++)
            {
                Vector2 to = new Vector2(match.Map.Chests[i].X, match.Map.Chests[i].Y) - match.MyPosition;
                if ((match.ChestMask >> i & 1) == 0 || to.sqrMagnitude >= best) continue;
                best = to.sqrMagnitude;
                nearest = to;
            }
            if (best == float.MaxValue || best > 1 && Time.time < stuckUntil) return;
            nearest = best < 1 ? Vector2.zero : nearest.normalized * 127;
            command.MoveX = Mathf.RoundToInt(nearest.x);
            command.MoveY = Mathf.RoundToInt(nearest.y);
        }

        public static InputCommand Decide(MatchClient match)
        {
            float angle = walkToCorner ? 0.8f : Time.time * 0.6f;
            var command = new InputCommand
            {
                MoveX = Mathf.RoundToInt(Mathf.Cos(angle) * 127), MoveY = Mathf.RoundToInt(Mathf.Sin(angle) * 127), Aim = LastAim,
            };
            Snapshot s = match.Latest;
            float best = 14 * 14;
            for (int i = 0; s != null && i < s.Enemies.Count; i++)
            {
                Vector2 to = new Vector2(s.Enemies.PosX(i, s.Format), s.Enemies.PosY(i, s.Format)) - match.MyPosition;
                if (to.sqrMagnitude >= best) continue;
                best = to.sqrMagnitude;
                command.Aim = LastAim = InputCommand.AimFromRadians(Mathf.Atan2(to.y, to.x));
                command.Buttons = InputCommand.Fire;
            }
            if (!walkToCorner) WalkToChest(match, ref command);
            // Лицарю стріляти нічим: щоб показати удар, він сам іде на ворогів.
            if (best < 5 * 5 && !walkToCorner && match.Heroes[Mathf.Max(0, match.MyIndex)] == Heroes.Knight)
            {
                float toEnemy = InputCommand.AimToRadians(command.Aim);
                float direction = best > 2.2f * 2.2f ? 1 : -1;
                command.MoveX = Mathf.RoundToInt(Mathf.Cos(toEnemy) * 127 * direction);
                command.MoveY = Mathf.RoundToInt(Mathf.Sin(toEnemy) * 127 * direction);
            }
            return command;
        }
    }
}
