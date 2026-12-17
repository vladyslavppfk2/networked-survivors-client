using System.Collections.Generic;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Налаштування: звук, екран, мережа. Відкриваються з меню і з паузи в матчі (Esc).
    /// Усе застосовується одразу, кнопки «Зберегти» немає.
    /// </summary>
    public sealed class SettingsScreen
    {
        public const float Height = 560;
        private const float LabelWidth = 200, Column = 440;

        private readonly App app;
        private List<Vector2Int> resolutions;

        public bool Open { get; private set; }

        public SettingsScreen(App app) => this.app = app;

        public void Show()
        {
            Open = true;
            resolutions = GameSettings.Resolutions();
        }

        public void Close()
        {
            Open = false;
            PlayerPrefs.Save();
        }

        public void Draw()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Налаштування", Ui.Title, GUILayout.Height(44), GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Назад", Ui.Button, GUILayout.Width(120))) Close();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical(GUILayout.Width(Column));
            Ui.Separator("звук");
            GameSettings.Master = Slider("Загальна гучність", GameSettings.Master);
            GameSettings.Music = Slider("Музика", GameSettings.Music);
            GameSettings.Effects = Slider("Ефекти", GameSettings.Effects);
            if (Toggle("Без звуку (клавіша M)", Sound.Muted) != Sound.Muted) Sound.Muted = !Sound.Muted;
            DrawNetwork();
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.BeginVertical(GUILayout.Width(Column));
            DrawScreen();
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
        }

        private void DrawScreen()
        {
            Ui.Separator("екран");
            GUILayout.Label("Режим", Ui.Text, GUILayout.Height(30));
            GUILayout.BeginHorizontal();
            FullScreenMode mode = Screen.fullScreenMode;
            if (Ui.Tab("У вікні", mode == FullScreenMode.Windowed) && mode != FullScreenMode.Windowed) GameSettings.SetMode(FullScreenMode.Windowed);
            GUILayout.Space(6);
            if (Ui.Tab("Без рамки", mode == FullScreenMode.FullScreenWindow) && mode != FullScreenMode.FullScreenWindow) GameSettings.SetMode(FullScreenMode.FullScreenWindow);
            GUILayout.Space(6);
            if (Ui.Tab("Повний екран", mode == FullScreenMode.ExclusiveFullScreen) && mode != FullScreenMode.ExclusiveFullScreen) GameSettings.SetMode(FullScreenMode.ExclusiveFullScreen);
            EndRow();

            Row("Роздільна здатність");
            // У режимі «без рамки» вікно завжди на весь монітор, міняти нічого.
            GUI.enabled = mode != FullScreenMode.FullScreenWindow;
            var current = new Vector2Int(Screen.width, Screen.height);
            int index = Mathf.Max(0, resolutions.IndexOf(current));
            int chosen = Arrows(index, resolutions.Count, $"{current.x} × {current.y}");
            if (chosen != index) GameSettings.SetResolution(resolutions[chosen]);
            GUI.enabled = true;
            EndRow();

            GameSettings.VSync = Toggle("Вертикальна синхронізація", GameSettings.VSync);
            Row("Обмеження кадрів");
            GUI.enabled = !GameSettings.VSync;
            int limit = System.Array.IndexOf(GameSettings.FrameLimits, GameSettings.FrameLimit);
            if (limit < 0) limit = 1;
            int newLimit = Arrows(limit, GameSettings.FrameLimits.Length,
                GameSettings.FrameLimits[limit] == 0 ? "без обмеження" : GameSettings.FrameLimits[limit] + " кадрів/с");
            if (newLimit != limit) GameSettings.FrameLimit = GameSettings.FrameLimits[newLimit];
            GUI.enabled = true;
            EndRow();
        }

        private void DrawNetwork()
        {
            GUILayout.Space(10);
            Ui.Separator("мережа");
            GameSettings.NetworkStats = Toggle("Мережева статистика (F3)", GameSettings.NetworkStats);
            Row("Адреса сервера");
            bool signedIn = app.Backend != null;
            GUI.enabled = !signedIn;
            app.ServerUrl = GUILayout.TextField(app.ServerUrl, 100, Ui.Field);
            GUI.enabled = true;
            EndRow();
            GUI.color = Ui.Muted;
            GUILayout.Label(signedIn
                ? "Щоб змінити сервер, вийдіть з акаунта."
                : "Свій комп'ютер — 127.0.0.1. Для гри по мережі — IP комп'ютера, на якому запущено сервер.", Ui.Small);
            GUI.color = Color.white;
        }

        private static void Row(string label)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(42));
            GUILayout.Label(label, Ui.Text, GUILayout.Width(LabelWidth), GUILayout.Height(42));
        }

        private static void EndRow()
        {
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }

        private static float Slider(string label, float value)
        {
            Row(label);
            Rect r = GUILayoutUtility.GetRect(100, 42, GUILayout.ExpandWidth(true));
            // На проході розмітки прямокутник ще порожній, і повзунок «з'їхав» би в нуль.
            float result = Event.current.type == EventType.Layout ? value
                : GUI.HorizontalSlider(new Rect(r.x, r.y + 16, r.width, 10), value, 0, 1, Ui.Slider, Ui.Thumb);
            GUILayout.Label(Mathf.RoundToInt(result * 100) + " %", Ui.Text, GUILayout.Width(70), GUILayout.Height(42));
            EndRow();
            return Mathf.Round(result * 100) / 100;
        }

        private static GUIStyle noWrap;
        private static GUIStyle NoWrap => noWrap ??= new GUIStyle(Ui.Text) { wordWrap = false };

        private static bool Toggle(string label, bool value)
        {
            GUILayout.BeginHorizontal(GUILayout.Height(42));
            GUILayout.Label(label, NoWrap, GUILayout.Height(42));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button(value ? "Увімкнено" : "Вимкнено", value ? Ui.Primary : Ui.Button, GUILayout.Width(150))) value = !value;
            EndRow();
            return value;
        }

        /// <summary>Вибір зі списку стрілками ‹ ›: так не треба випадного списку, якого в IMGUI немає.</summary>
        private static int Arrows(int index, int count, string text)
        {
            if (GUILayout.Button("‹", Ui.Button, GUILayout.Width(48)) && index > 0) index--;
            GUILayout.Label(text, Ui.Center, GUILayout.Height(42));
            if (GUILayout.Button("›", Ui.Button, GUILayout.Width(48)) && index < count - 1) index++;
            return index;
        }
    }
}
