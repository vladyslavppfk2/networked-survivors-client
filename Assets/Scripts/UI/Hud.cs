using Survivors.Protocol;
using UnityEngine;

namespace Survivors
{
    /// <summary>Усе поверх гри: здоров'я, досвід, хвиля, вибір апгрейду, результати, мережева діагностика (F3).</summary>
    public sealed class Hud
    {
        private readonly App app;
        private bool diagnostics;
        private float bytesTimer, kilobytesPerSecond;
        private long lastBytes;
        private readonly Minimap minimap = new Minimap();
        private string notice = "";
        private float noticeUntil, furyUntil;
        private MatchClient listened;

        public Hud(App app) => this.app = app;

        private MatchClient Match => app.Match;

        public bool PointerOverUi => Match.Offer != null || Match.Result != null;

        public void HandleKeys()
        {
            if (listened != Match)
            {
                listened = Match; // новий матч — нові події; старий об'єкт уже ніхто не тримає
                listened.ChestOpened += OnChestOpened;
                noticeUntil = furyUntil = 0;
            }
            if (Input.GetKeyDown(KeyCode.F3)) diagnostics = !diagnostics;
            if (Match.Offer != null)
                for (int i = 0; i < 3; i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Match.ChooseUpgrade(i);

            bytesTimer += Time.unscaledDeltaTime;
            if (bytesTimer < 1) return;
            kilobytesPerSecond = (Match.Connection.BytesReceived - lastBytes) / 1024f / bytesTimer;
            lastBytes = Match.Connection.BytesReceived;
            bytesTimer = 0;
        }

        public void Draw()
        {
            if (diagnostics || app.ShowDiagnostics) DrawDiagnostics();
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
            if (Match.Offer != null) DrawOffer();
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
            const float width = 210, height = 130, gap = 14;
            float x = Ui.Width / 2 - (3 * width + 2 * gap) / 2, y = Ui.Height - height - 20;
            GUI.Label(new Rect(Ui.Width / 2 - 250, y - 32, 500, 28), "Новий рівень! Оберіть апгрейд (клавіші 1–3)", Ui.Center);
            LevelUpOffer offer = Match.Offer;
            for (int i = 0; i < offer.UpgradeIds.Length; i++)
            {
                var r = new Rect(x + i * (width + gap), y, width, height);
                int id = offer.UpgradeIds[i];
                UpgradeInfo info = UpgradeInfo.Get(id);
                int level = Match.UpgradeLevel(Match.MyIndex, id);
                GUI.Box(r, GUIContent.none, Ui.Panel);
                Ui.Icon(new Rect(r.x + 10, r.y + 12, 36, 48), info.Icon);
                GUI.Label(new Rect(r.x + 54, r.y + 10, width - 60, 26), info.Title, Ui.Text);
                GUI.Label(new Rect(r.x + 54, r.y + 34, width - 60, 22), level > 0 ? "рівень " + (level + 1) : "нове", Ui.Small);
                GUI.Label(new Rect(r.x + 12, r.y + 62, width - 20, 40), info.Text, Ui.Small);
                GUI.Label(new Rect(r.x, r.y + height - 28, width, 24), "[" + (i + 1) + "]", Ui.Center);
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
