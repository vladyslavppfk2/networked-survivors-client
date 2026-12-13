using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Спільне для всього інтерфейсу: масштаб і стилі. Прототип малює UI через IMGUI — воно все в коді
    /// і не потребує префабів. Для фінальної версії його варто замінити на UI Toolkit.
    /// </summary>
    public static class Ui
    {
        public const float Height = 720;
        public static float Width => Height * UnityEngine.Screen.width / UnityEngine.Screen.height;

        public static GUIStyle Title, Text, Small, Center, Button, Field, Panel;

        public static void Begin()
        {
            float scale = UnityEngine.Screen.height / Height;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            if (Panel != null && Panel.normal.background != null) return;
            Title = new GUIStyle(GUI.skin.label) { fontSize = 38, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            Text = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            Small = new GUIStyle(Text) { fontSize = 14 };
            Center = new GUIStyle(Text) { alignment = TextAnchor.MiddleCenter };
            Button = new GUIStyle(GUI.skin.button) { fontSize = 18, fixedHeight = 42 };
            Field = new GUIStyle(GUI.skin.textField) { fontSize = 18, fixedHeight = 34, alignment = TextAnchor.MiddleLeft };
            var background = new Texture2D(1, 1);
            background.SetPixel(0, 0, new Color(0.1f, 0.08f, 0.11f, 0.92f));
            background.Apply();
            Panel = new GUIStyle(GUI.skin.box) { normal = { background = background }, padding = new RectOffset(24, 24, 20, 20) };
        }

        public static Rect Centered(float width, float height) =>
            new Rect((Width - width) / 2, (Height - height) / 2, width, height);

        public static void Fill(Rect r, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void Bar(Rect r, float fraction, Color color, string text)
        {
            Fill(r, new Color(0, 0, 0, 0.6f));
            Fill(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(fraction), r.height - 4), color);
            GUI.Label(r, text, Center);
        }

        public static void Icon(Rect r, string sprite)
        {
            Sprite s = Sprites.Get(sprite);
            if (s != null) GUI.DrawTexture(r, s.texture, ScaleMode.ScaleToFit);
        }
    }

    /// <summary>Головне меню і лобі.</summary>
    public sealed class Menu
    {
        private readonly App app;
        private string code = "";

        public Menu(App app) => this.app = app;

        public void Draw()
        {
            bool inLobby = app.Current == App.Screen.Lobby && app.Lobby != null;
            GUILayout.BeginArea(Ui.Centered(520, inLobby ? 700 : 620), Ui.Panel);
            GUILayout.Label("Networked Survivors", Ui.Title);
            GUILayout.Space(14);
            if (inLobby) DrawLobby();
            else DrawMain();
            GUILayout.FlexibleSpace();
            GUI.color = new Color(1f, 0.55f, 0.5f);
            GUILayout.Label(app.Error, Ui.Text);
            GUI.color = Color.white;
            GUILayout.EndArea();
        }

        private void DrawMain()
        {
            GUI.enabled = !app.Busy;
            string name = Field("Ім'я", app.PlayerName, 16);
            string server = Field("Сервер", app.ServerUrl, 100);
            if (name != app.PlayerName || server != app.ServerUrl) app.ForgetAccount();
            app.PlayerName = name;
            app.ServerUrl = server;
            GUILayout.Space(8);
            DrawHeroes();
            GUILayout.Space(10);

            GUI.enabled = !app.Busy && name.Trim().Length > 0;
            if (GUILayout.Button("Грати самому", Ui.Button)) app.PlaySolo();
            GUILayout.Space(6);
            if (GUILayout.Button("Створити лобі", Ui.Button)) app.CreateLobby();
            GUILayout.Space(18);
            code = Field("Код лобі", code, 6).ToUpperInvariant();
            GUILayout.Space(6);
            GUI.enabled &= code.Length == 6;
            if (GUILayout.Button("Приєднатися", Ui.Button)) app.JoinLobby(code);
            GUI.enabled = true;
            if (app.Busy) GUILayout.Label("Зачекайте…", Ui.Center);
        }

        private void DrawLobby()
        {
            LobbyInfo lobby = app.Lobby;
            GUILayout.BeginHorizontal();
            GUILayout.Label("Код лобі: " + lobby.lobbyCode, Ui.Text, GUILayout.Height(42));
            if (GUILayout.Button("Скопіювати код", Ui.Button, GUILayout.Width(190))) GUIUtility.systemCopyBuffer = lobby.lobbyCode;
            GUILayout.EndHorizontal();
            GUILayout.Space(14);

            LobbyMember me = null;
            bool allReady = true;
            for (int i = 0; i < lobby.members.Length; i++)
            {
                LobbyMember m = lobby.members[i];
                if (m.userId == app.Backend.UserId) me = m;
                allReady &= m.ready;
                GUILayout.BeginHorizontal();
                Ui.Icon(GUILayoutUtility.GetRect(36, 44, GUILayout.Width(36)), Heroes.All[Heroes.IndexOf(m.hero)].Sprite);
                GUILayout.Label(m.displayName + " — " + Heroes.All[Heroes.IndexOf(m.hero)].Title.ToLower() + (m.host ? "  (господар)" : ""), Ui.Text, GUILayout.Height(44));
                GUILayout.Label(m.ready ? "готовий" : "очікує", Ui.Small, GUILayout.Width(70), GUILayout.Height(44));
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(14);
            if (lobby.state != "OPEN")
            {
                GUILayout.Label("Матч ще триває. Лобі відкриється, коли він закінчиться.", Ui.Center);
            }
            else if (me != null)
            {
                DrawHeroes();
                GUILayout.Space(8);
                if (GUILayout.Button(me.ready ? "Не готовий" : "Готовий", Ui.Button)) app.SetReady(!me.ready);
                GUILayout.Space(6);
                if (me.host)
                {
                    GUI.enabled = allReady;
                    if (GUILayout.Button("Почати матч", Ui.Button)) app.StartMatch();
                    GUI.enabled = true;
                }
            }
            GUILayout.Space(6);
            if (GUILayout.Button("Вийти з лобі", Ui.Button)) app.LeaveLobby();
        }

        /// <summary>Чотири картки героїв; під ними — опис обраного.</summary>
        private void DrawHeroes()
        {
            const float gap = 8, height = 92;
            Rect row = GUILayoutUtility.GetRect(100, height, GUILayout.ExpandWidth(true));
            float width = (row.width - 3 * gap) / 4;
            for (int i = 0; i < Heroes.All.Length; i++)
            {
                HeroInfo hero = Heroes.All[i];
                var r = new Rect(row.x + i * (width + gap), row.y, width, height);
                bool chosen = i == app.Hero;
                Ui.Fill(r, chosen ? new Color(0.95f, 0.75f, 0.3f) : new Color(0.3f, 0.27f, 0.32f));
                Ui.Fill(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), chosen ? new Color(0.28f, 0.22f, 0.2f) : new Color(0.16f, 0.14f, 0.18f));
                Ui.Icon(new Rect(r.x, r.y + 6, r.width, 56), hero.Sprite);
                GUI.Label(new Rect(r.x, r.y + 64, r.width, 24), hero.Title, Ui.Center);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) app.ChooseHero(i);
            }
            GUILayout.Label(Heroes.All[app.Hero].Text, Ui.Small, GUILayout.Height(40));
        }

        private static string Field(string label, string value, int maxLength)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, Ui.Text, GUILayout.Width(90), GUILayout.Height(34));
            value = GUILayout.TextField(value, maxLength, Ui.Field);
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
            return value;
        }
    }
}
