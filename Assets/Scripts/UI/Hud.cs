using Survivors.Protocol;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Усе поверх гри: здоров'я, досвід, хвиля, вибір апгрейду, результати, мережева діагностика (F3)
    /// і пауза (Esc). Пауза гри не зупиняє — світ спільний на всіх, — лише відкриває меню.
    /// </summary>
    public sealed class Hud
    {
        private readonly App app;
        private bool paused;
        private float bytesTimer, kilobytesPerSecond;
        private long lastBytes;
        private readonly Minimap minimap = new Minimap();
        private string notice = "";
        private float noticeUntil, furyUntil;
        private MatchClient listened;
        private int lastXp = -1;

        public Hud(App app) => this.app = app;

        private MatchClient Match => app.Match;

        private const float OfferWidth = 210, OfferHeight = 104, OfferGap = 14;

        /// <summary>
        /// Чи курсор над кнопками інтерфейсу: тоді клік — це вибір, а не постріл. Поки відкрито вибір
        /// апгрейду, стріляти можна всюди, крім самих карток.
        /// </summary>
        public bool PointerOverUi
        {
            get
            {
                if (Match.Result != null || paused) return true;
                if (Match.Offer == null) return false;
                float scale = Screen.height / Ui.Height;
                var mouse = new Vector2(Input.mousePosition.x / scale, (Screen.height - Input.mousePosition.y) / scale);
                return OfferArea.Contains(mouse);
            }
        }

        private static Rect OfferArea
        {
            get
            {
                float width = 3 * OfferWidth + 2 * OfferGap;
                return new Rect(Ui.Width / 2 - width / 2, Ui.Height - OfferHeight - 16, width, OfferHeight);
            }
        }

        public void HandleKeys()
        {
            if (listened != Match)
            {
                listened = Match; // новий матч — нові події; старий об'єкт уже ніхто не тримає
                listened.ChestOpened += OnChestOpened;
                noticeUntil = furyUntil = 0;
                lastXp = -1;
            }
            if (Input.GetKeyDown(KeyCode.F3)) GameSettings.NetworkStats = !GameSettings.NetworkStats;
            if (Input.GetKeyDown(KeyCode.Escape) && Match.Result == null)
            {
                if (app.Screens.Open) app.Screens.Close();
                else paused = !paused;
            }
            if (Input.GetKeyDown(KeyCode.M)) Sound.Muted = !Sound.Muted;
            if (Match.Me is { } me)
            {
                // Кристал підібрано — досвід зріс (подій підбору сервер не шле, тож дивимось на снапшот).
                int xp = me.Level * 100000 + me.Xp;
                if (lastXp >= 0 && xp > lastXp) Sound.Play("gem", 0.3f, 0.2f);
                lastXp = xp;
            }
            if (Match.Offer != null && !paused)
                for (int i = 0; i < 3; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Match.ChooseUpgrade(i);

            bytesTimer += Time.unscaledDeltaTime;
            if (bytesTimer < 1) return;
            kilobytesPerSecond = (Match.Connection.BytesReceived - lastBytes) / 1024f / bytesTimer;
            lastBytes = Match.Connection.BytesReceived;
            bytesTimer = 0;
        }

        public void ClosePause()
        {
            paused = false;
            app.Screens.Close();
        }

        public void Draw()
        {
            if (app.CleanView) return;
            if (GameSettings.NetworkStats || app.ShowDiagnostics) DrawDiagnostics();
            if (Match.Result != null)
            {
                DrawResult();
                return;
            }
            if (Match.Connection.State != ConnectionState.Connected)
            {
                DrawConnectionState();
                return;
            }
            DrawStatus();
            DrawPhase();
            if (Match.Offer != null && !paused) DrawOffer();
            if (paused) DrawPause();
        }

        private void DrawPause()
        {
            Ui.Fill(new Rect(0, 0, Ui.Width, Ui.Height), new Color(0, 0, 0, 0.55f));
            if (app.Screens.Open)
            {
                GUILayout.BeginArea(Ui.Centered(1000, SettingsScreen.Height), Ui.Panel);
                app.Screens.Draw();
                GUILayout.EndArea();
                return;
            }
            GUILayout.BeginArea(Ui.Centered(420, 330), Ui.Panel);
            GUILayout.Label("Пауза", Ui.Title, GUILayout.Height(48));
            GUI.color = Ui.Muted;
            GUILayout.Label("Гра триває: інші гравці й вороги не чекають.", Ui.SmallCenter);
            GUI.color = Color.white;
            GUILayout.Space(14);
            if (GUILayout.Button("Продовжити", Ui.Primary)) paused = false;
            GUILayout.Space(8);
            if (GUILayout.Button("Налаштування", Ui.Button)) app.Screens.Show();
            GUILayout.Space(8);
            if (GUILayout.Button("Покинути матч", Ui.Button))
            {
                paused = false;
                app.LeaveMatch();
            }
            GUILayout.EndArea();
        }

        private void OnChestOpened(ChestOpened e)
        {
            if (e.Bonus == ChestBonus.Fury) furyUntil = Time.time + 15; // FURY_SECONDS на сервері
            string who = e.ClientIndex == Match.MyIndex ? "Ви відкрили сундук" : Match.Names[e.ClientIndex] + " відкриває сундук";
            string bonus = e.Bonus switch
            {
                ChestBonus.Heal => "лікування всій команді",
                ChestBonus.Experience => "досвід усім",
                _ => "лють: +50 % шкоди",
            };
            notice = $"{who}: +{e.Gold} золота, {bonus}";
            noticeUntil = Time.time + 4;
        }

        private void DrawStatus()
        {
            if (!(Match.Me is { } me)) return;
            Ui.Bar(new Rect(16, 16, 260, 26), me.Hp / (float)Mathf.Max(1, me.MaxHp), new Color(0.8f, 0.2f, 0.2f), $"{me.Hp} / {me.MaxHp}");
            Ui.Bar(new Rect(16, 46, 260, 20), me.Xp / (float)Mathf.Max(1, me.XpToNext), new Color(0.2f, 0.45f, 0.9f), "");
            GUI.Label(new Rect(22, 44, 250, 24), "Рівень " + me.Level, Ui.Small);
            GUI.Label(new Rect(16, 68, 120, 24), "Вбито: " + Match.Kills, Ui.Small);
            if (Match.Map.Chests.Length > 0)
            {
                Ui.Icon(new Rect(140, 72, 16, 16), "coin_anim_f0");
                GUI.Label(new Rect(162, 68, 100, 24), Match.Gold.ToString(), Ui.Small);
            }
            if (Time.time < furyUntil)
            {
                GUI.color = new Color(1f, 0.6f, 0.3f);
                GUI.Label(new Rect(16, 90, 260, 24), $"Лють: {furyUntil - Time.time:0} с", Ui.Small);
                GUI.color = Color.white;
            }
            if (Time.time < noticeUntil)
                GUI.Label(new Rect(Ui.Width / 2 - 350, 40, 700, 28), notice, Ui.Center);
            minimap.Draw(Match);

            if (me.State == PlayerState.Downed)
                Message("Вас повалено! Товариш поруч може підняти.", new Color(1f, 0.6f, 0.4f));
            else if (me.State == PlayerState.Dead)
                Message("Ви загинули. Повернетеся з наступною хвилею.", new Color(0.8f, 0.8f, 0.8f));
        }

        private void DrawPhase()
        {
            float seconds = (Match.RenderTick - Match.PhaseStartTick) * Match.TickDt;
            switch (Match.Phase)
            {
                case MatchPhase.WaitingForPlayers:
                    Message("Очікуємо інших гравців…", Color.white);
                    break;
                case MatchPhase.Countdown:
                    Message("Приготуйтесь: " + Mathf.Max(1, Mathf.CeilToInt(3 - seconds)), Color.white);
                    break;
                case MatchPhase.Running:
                    int s = Mathf.Max(0, (int)seconds);
                    GUI.Label(new Rect(Ui.Width / 2 - 150, 10, 300, 30), $"Хвиля {Match.Wave}   {s / 60:00}:{s % 60:00}", Ui.Center);
                    break;
            }
        }

        private static void Message(string text, Color color)
        {
            var r = new Rect(Ui.Width / 2 - 280, 120, 560, 44);
            Ui.Fill(r, new Color(0, 0, 0, 0.55f));
            GUI.color = color;
            GUI.Label(r, text, Ui.Center);
            GUI.color = Color.white;
        }

        /// <summary>Гра тим часом не зупиняється: світ спільний на всіх.</summary>
        private void DrawOffer()
        {
            const float width = OfferWidth, height = OfferHeight, gap = OfferGap;
            Rect area = OfferArea;
            float x = area.x, y = area.y;
            GUI.Label(new Rect(Ui.Width / 2 - 300, y - 30, 600, 26), "Новий рівень! Оберіть апгрейд: клавіші 1–3 або клік. Стріляти можна далі.", Ui.Center);
            LevelUpOffer offer = Match.Offer;
            for (int i = 0; i < offer.UpgradeIds.Length; i++)
            {
                var r = new Rect(x + i * (width + gap), y, width, height);
                int id = offer.UpgradeIds[i];
                UpgradeInfo info = UpgradeInfo.Get(id);
                int level = Match.UpgradeLevel(Match.MyIndex, id);
                GUI.Box(r, GUIContent.none, Ui.Panel);
                Ui.Icon(new Rect(r.x + 10, r.y + 10, 32, 40), info.Icon);
                GUI.Label(new Rect(r.x + 50, r.y + 6, width - 56, 24), info.Title, Ui.Text);
                GUI.Label(new Rect(r.x + 50, r.y + 28, width - 90, 20), level > 0 ? "рівень " + (level + 1) : "нове", Ui.Small);
                GUI.Label(new Rect(r.xMax - 38, r.y + 6, 30, 24), "[" + (i + 1) + "]", Ui.Center);
                GUI.Label(new Rect(r.x + 12, r.y + 54, width - 20, 44), info.Text, Ui.Small);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                {
                    Match.ChooseUpgrade(i);
                    return;
                }
            }
        }

        private void DrawConnectionState()
        {
            GUILayout.BeginArea(Ui.Centered(460, 200), Ui.Panel);
            ConnectionState state = Match.Connection.State;
            string text = Match.Problem ?? state switch
            {
                ConnectionState.Connecting => "Підключення до ігрового сервера…",
                ConnectionState.TimedOut => "Ігровий сервер не відповідає",
                ConnectionState.Denied => "Сервер відмовив: " + Match.Connection.Reason,
                _ => "З'єднання розірвано: " + Match.Connection.Reason,
            };
            GUILayout.Label(text, Ui.Center);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(state == ConnectionState.Connecting ? "Скасувати" : "Назад", Ui.Button)) app.LeaveMatch();
            GUILayout.EndArea();
        }

        private void DrawResult()
        {
            MatchEnd result = Match.Result;
            GUILayout.BeginArea(Ui.Centered(620, 400), Ui.Panel);
            GUILayout.Label(result.Outcome switch
            {
                MatchOutcome.Victory => "Перемога!",
                MatchOutcome.Defeat => "Поразка",
                _ => "Матч перервано",
            }, Ui.Title);
            long seconds = result.DurationMillis / 1000;
            GUILayout.Label($"Час {seconds / 60:00}:{seconds % 60:00}    хвиль: {result.Waves}    вбито ворогів: {result.TotalKilled}", Ui.Center);
            GUILayout.Space(12);
            Row("Гравець", "Рівень", "Вбив", "Шкода");
            foreach (MatchEnd.PlayerResult p in result.Players)
            {
                GUI.color = Looks.PlayerColors[p.ClientIndex % Looks.PlayerColors.Length];
                Row(Match.Names[p.ClientIndex % Match.Names.Length], p.Level.ToString(), p.Kills.ToString(), p.DamageDealt.ToString());
            }
            GUI.color = Color.white;
            GUILayout.Space(14);
            if (result.Outcome != MatchOutcome.Aborted) GUILayout.Label(GoldLine(), Ui.Center);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Далі", Ui.Button)) app.LeaveMatch();
            GUILayout.EndArea();
        }

        private string GoldLine()
        {
            if (!(app.EarnedGold is { } gold)) return "Рахуємо золото…";
            return gold > 0 ? $"+{gold} золота, усього {app.Shop.gold:N0}" : "Золото дають за матчі, довші за хвилину";
        }

        private static void Row(string name, string level, string kills, string damage)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name, Ui.Text, GUILayout.Width(240));
            GUILayout.Label(level, Ui.Text, GUILayout.Width(90));
            GUILayout.Label(kills, Ui.Text, GUILayout.Width(90));
            GUILayout.Label(damage, Ui.Text, GUILayout.Width(110));
            GUILayout.EndHorizontal();
        }

        private void DrawDiagnostics()
        {
            GameConnection c = Match.Connection;
            int flags = c.Accept?.Flags ?? 0;
            string mode = ((flags & 2) != 0 ? "delta" : "full") + ((flags & 1) != 0 ? " + quant" : "")
                + ((flags & 4) != 0 ? " + interest" : "") + ((flags & 32) != 0 ? " + priority" : "")
                + ((flags & 8) != 0 ? " + events" : "") + ((flags & 16) != 0 ? " + lagcomp" : "");
            string text = $"FPS {1 / Mathf.Max(0.001f, Time.smoothDeltaTime):0}   RTT {c.RttMillis:0} мс\n"
                + $"отримуємо {kilobytesPerSecond:0.0} КБ/с   снапшотів {Match.SnapshotsReceived}\n"
                + $"режим: {mode}\n"
                + $"корекція {Match.LastCorrection * 100:0.0} см (помітних {Match.Corrections})   без baseline {c.MissingBaseline}\n"
                + $"ворогів {app.Arena.VisibleEnemies}";
            var r = new Rect(Ui.Width - 336, 12, 324, 112);
            Ui.Fill(r, new Color(0, 0, 0, 0.6f));
            GUI.Label(new Rect(r.x + 10, r.y + 4, r.width - 16, r.height - 8), text, Ui.Small);
        }
    }
}
