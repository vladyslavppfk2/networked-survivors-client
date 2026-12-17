using System;
using System.Globalization;
using UnityEngine;

namespace Survivors
{
    /// <summary>Історія матчів і загальна статистика гравця (GET /players/{id}/matches і /stats).</summary>
    public sealed class HistoryScreen
    {
        private readonly App app;

        public bool Open { get; private set; }

        public HistoryScreen(App app) => this.app = app;

        public void Close() => Open = false;

        public void Show()
        {
            Open = true;
            app.LoadHistory();
        }

        public void Draw()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Історія матчів", Ui.Title, GUILayout.Height(44), GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Назад", Ui.Button, GUILayout.Width(120))) Open = false;
            GUILayout.EndHorizontal();
            GUILayout.Space(12);

            PlayerStats stats = app.Stats;
            if (stats != null)
            {
                Rect row = GUILayoutUtility.GetRect(100, 70, GUILayout.ExpandWidth(true));
                float width = (row.width - 40) / 5;
                Tile(new Rect(row.x, row.y, width, row.height), "Матчів", stats.matchesPlayed.ToString());
                Tile(new Rect(row.x + (width + 10), row.y, width, row.height), "Перемог", stats.matchesWon.ToString());
                Tile(new Rect(row.x + 2 * (width + 10), row.y, width, row.height), "Вбито ворогів", stats.totalKills.ToString("N0"));
                Tile(new Rect(row.x + 3 * (width + 10), row.y, width, row.height), "Найдовше вижив", Time(stats.bestSurvivalMs));
                Tile(new Rect(row.x + 4 * (width + 10), row.y, width, row.height), "Усього шкоди", stats.totalDamageDealt.ToString("N0"));
                GUILayout.Space(14);
            }

            HistoryPage page = app.History;
            if (page == null)
            {
                GUILayout.Label(app.Busy ? "Завантаження…" : "", Ui.Center);
                return;
            }
            if (page.items.Length == 0)
            {
                GUILayout.Label("Ви ще не зіграли жодного матчу.", Ui.Center);
                return;
            }

            Row(null, "Результат", "Коли", "Тривалість", "Хвиль", "Вбив", "Золото");
            foreach (HistoryEntry e in page.items) Row(e, Outcome(e.outcome), When(e.finishedAt), Time(e.durationMs),
                e.wavesReached.ToString(), e.kills.ToString(), "+" + e.goldGained);
            if (page.totalItems > page.items.Length)
            {
                GUI.color = Ui.Muted;
                GUILayout.Label($"Показано останні {page.items.Length} із {page.totalItems}", Ui.Small);
                GUI.color = Color.white;
            }
        }

        private static void Tile(Rect r, string name, string value)
        {
            Ui.Frame(r, false);
            GUI.color = Ui.Muted;
            GUI.Label(new Rect(r.x, r.y + 8, r.width, 20), name, Ui.SmallCenter);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x, r.y + 30, r.width, 32), value, Ui.Center);
        }

        private static void Row(HistoryEntry e, params string[] cells)
        {
            Rect row = GUILayoutUtility.GetRect(100, 38, GUILayout.ExpandWidth(true));
            if (e != null) Ui.Frame(row, false);
            float x = row.x + 12;
            if (e != null) Ui.Icon(new Rect(x, row.y + 5, 22, 28), Heroes.All[Heroes.IndexOf(e.hero)].Sprite);
            x += 34;
            float[] widths = { 150, 190, 130, 90, 90, 120 };
            for (int i = 0; i < cells.Length; i++)
            {
                GUI.color = e == null ? Ui.Muted : i == 0 ? OutcomeColor(e.outcome) : i == 5 ? Ui.GoldColor : Color.white;
                GUI.Label(new Rect(x, row.y, widths[i], row.height), cells[i], e == null ? Ui.Small : Ui.Text);
                x += widths[i];
            }
            GUI.color = Color.white;
            GUILayout.Space(4);
        }

        private static string Outcome(string outcome) => outcome switch
        {
            "VICTORY" => "Перемога",
            "DEFEAT" => "Поразка",
            _ => "Перервано",
        };

        private static Color OutcomeColor(string outcome) => outcome switch
        {
            "VICTORY" => new Color(0.55f, 0.9f, 0.55f),
            "DEFEAT" => new Color(1f, 0.6f, 0.55f),
            _ => Ui.Muted,
        };

        private static string Time(long millis) => $"{millis / 60000}:{millis / 1000 % 60:00}";

        private static string When(string iso) =>
            DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime at)
                ? at.ToLocalTime().ToString("dd.MM HH:mm", CultureInfo.InvariantCulture)
                : "";
    }
}
