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

        public static GUIStyle Title, Text, Small, SmallCenter, Center, Button, SmallButton, Field, Panel;

        public static void Begin()
        {
            float scale = UnityEngine.Screen.height / Height;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            if (Panel != null && Panel.normal.background != null) return;
            Title = new GUIStyle(GUI.skin.label) { fontSize = 38, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            Text = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            Small = new GUIStyle(Text) { fontSize = 14 };
            Center = new GUIStyle(Text) { alignment = TextAnchor.MiddleCenter };
            SmallCenter = new GUIStyle(Small) { alignment = TextAnchor.UpperCenter };
            Button = new GUIStyle(GUI.skin.button) { fontSize = 18, fixedHeight = 42 };
            SmallButton = new GUIStyle(GUI.skin.button) { fontSize = 15 };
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

        /// <summary>Картка вибору: обрана — у золотій рамці.</summary>
        public static void Frame(Rect r, bool chosen)
        {
            Fill(r, chosen ? new Color(0.95f, 0.75f, 0.3f) : new Color(0.3f, 0.27f, 0.32f));
            Fill(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), chosen ? new Color(0.28f, 0.22f, 0.2f) : new Color(0.16f, 0.14f, 0.18f));
        }

        /// <summary>Чотири картки героїв. Повертає номер обраного — старий або щойно натиснутий.</summary>
        public static int HeroCards(int chosen)
        {
            const float gap = 8, height = 92;
            Rect row = GUILayoutUtility.GetRect(100, height, GUILayout.ExpandWidth(true));
            float width = (row.width - 3 * gap) / 4;
            int result = chosen;
            for (int i = 0; i < Heroes.All.Length; i++)
            {
                var r = new Rect(row.x + i * (width + gap), row.y, width, height);
                Frame(r, i == chosen);
                Icon(new Rect(r.x, r.y + 6, r.width, 56), Heroes.All[i].Sprite);
                GUI.Label(new Rect(r.x, r.y + 64, r.width, 24), Heroes.All[i].Title, Center);
                if (GUI.Button(r, GUIContent.none, GUIStyle.none)) result = i;
            }
            return result;
        }

        public static void Gold(long amount)
        {
            Icon(GUILayoutUtility.GetRect(22, 42, GUILayout.Width(22)), "coin_anim_f0");
            GUILayout.Label(amount.ToString("N0"), Text, GUILayout.Height(42), GUILayout.ExpandWidth(false));
        }

        public static string Input(string label, string value, int maxLength, bool secret = false)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, Text, GUILayout.Width(150), GUILayout.Height(34));
            value = secret ? GUILayout.PasswordField(value, '•', maxLength, Field) : GUILayout.TextField(value, maxLength, Field);
            GUILayout.EndHorizontal();
            GUILayout.Space(4);
            return value;
        }

        public static bool Tab(string text, bool active)
        {
            Color old = GUI.backgroundColor;
            if (active) GUI.backgroundColor = new Color(1f, 0.8f, 0.35f);
            bool clicked = GUILayout.Button(text, Button);
            GUI.backgroundColor = old;
            return clicked;
        }
    }

    /// <summary>Усе поза матчем: головне меню і лобі; вхід та магазин — в окремих класах.</summary>
    public sealed class Menu
    {
        private readonly App app;
        private string code = "";

        public readonly LoginScreen Login;
        public readonly ShopScreen Shop;

        public Menu(App app)
        {
            this.app = app;
            Login = new LoginScreen(app);
            Shop = new ShopScreen(app);
        }

        public void Draw()
        {
            bool inLobby = app.Current == App.Screen.Lobby && app.Lobby != null;
            if (Shop.Open)
            {
                GUILayout.BeginArea(Ui.Centered(940, 620), Ui.Panel);
                Shop.Draw();
            }
            else
            {
                bool login = app.Current == App.Screen.Login;
                GUILayout.BeginArea(Ui.Centered(520, login ? 500 : inLobby ? 700 : 620), Ui.Panel);
                if (!inLobby) // чотирьом гравцям у лобі потрібне все місце
                {
                    GUILayout.Label("Networked Survivors", Ui.Title);
                    GUILayout.Space(14);
                }
                if (login) Login.Draw();
                else if (inLobby) DrawLobby();
                else DrawMain();
            }
            GUILayout.FlexibleSpace();
            GUI.color = new Color(1f, 0.55f, 0.5f);
            GUILayout.Label(app.Error, Ui.Text);
            GUI.color = Color.white;
            GUILayout.EndArea();
        }

        private void DrawMain()
        {
            GUI.enabled = !app.Busy;
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{app.Profile.displayName}, рівень {app.Profile.level}", Ui.Text, GUILayout.Height(42));
            GUILayout.FlexibleSpace();
            Ui.Gold(app.Shop.gold);
            GUILayout.Space(14);
            if (GUILayout.Button("Вийти", Ui.Button, GUILayout.Width(90))) app.Logout();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            DrawHeroes();
            GUILayout.Space(6);

            if (GUILayout.Button("Магазин і спорядження", Ui.Button)) Shop.Show();
            GUILayout.Space(14);
            if (GUILayout.Button("Грати самому", Ui.Button)) app.PlaySolo();
            GUILayout.Space(6);
            if (GUILayout.Button("Створити лобі", Ui.Button)) app.CreateLobby();
            GUILayout.Space(18);
            code = Ui.Input("Код лобі", code, 6).ToUpperInvariant();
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
                if (m.userId == app.Profile.userId) me = m;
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
                if (GUILayout.Button("Магазин і спорядження", Ui.Button)) Shop.Show();
                GUILayout.Space(6);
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

        private void DrawHeroes()
        {
            app.ChooseHero(Ui.HeroCards(app.Hero));
            GUILayout.Label(Heroes.All[app.Hero].Text + " " + Worn(Heroes.All[app.Hero]), Ui.Small, GUILayout.Height(56));
        }

        private string Worn(HeroInfo hero)
        {
            HeroLoadout worn = app.Shop.For(hero.Code);
            string weapon = System.Array.Find(Gears.All, g => g.Code == worn.weapon)?.Title ?? hero.WeaponTitle;
            string amulet = System.Array.Find(Gears.All, g => g.Code == worn.amulet)?.Title;
            return "Зброя: " + weapon.ToLower() + (amulet == null ? "." : ", амулет: " + amulet.ToLower() + ".");
        }
    }
}
