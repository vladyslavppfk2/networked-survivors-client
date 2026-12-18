using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Спільне для всього інтерфейсу: масштаб, кольори й стилі. Інтерфейс малюється через IMGUI —
    /// він увесь у коді й не потребує префабів. Рамки кнопок і панелей — маленькі піксельні текстури,
    /// які створюються тут само, щоб інтерфейс пасував до піксельної графіки гри.
    /// </summary>
    public static class Ui
    {
        public const float Height = 720;
        public static float Width => Height * UnityEngine.Screen.width / UnityEngine.Screen.height;

        public static readonly Color GoldColor = new Color32(240, 196, 100, 255);
        public static readonly Color Muted = new Color32(176, 166, 180, 255);
        public static readonly Color TextColor = new Color32(236, 228, 220, 255);

        public static GUIStyle Title, Logo, Heading, Text, Small, SmallCenter, Stats, Center,
            Button, Primary, SmallButton, MenuButton, MenuPrimary, Field, Panel, Card, CardChosen, Slider, Thumb;

        public static void Begin()
        {
            float scale = UnityEngine.Screen.height / Height;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            // Кнопка натиснута: на відпусканні миші вона ще «гаряча». Так звук є в усіх кнопок одразу.
            if (Event.current.type == EventType.MouseUp && GUIUtility.hotControl != 0) Sound.Play("click", 0.5f, 0);
            if (Panel != null && Panel.normal.background != null) return;

            Text = new GUIStyle(GUI.skin.label) { fontSize = 18, alignment = TextAnchor.MiddleLeft, wordWrap = true, normal = { textColor = TextColor } };
            Title = new GUIStyle(Text) { fontSize = 38, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
            Logo = new GUIStyle(Title) { fontSize = 56, alignment = TextAnchor.UpperLeft };
            Heading = new GUIStyle(Text) { fontSize = 21, fontStyle = FontStyle.Bold, wordWrap = false };
            Small = new GUIStyle(Text) { fontSize = 14 };
            Center = new GUIStyle(Text) { alignment = TextAnchor.MiddleCenter };
            SmallCenter = new GUIStyle(Small) { alignment = TextAnchor.UpperCenter };
            Stats = new GUIStyle(Small) { alignment = TextAnchor.UpperLeft, richText = true };

            Button = ButtonStyle(new Color32(58, 49, 64, 255), new Color32(92, 80, 100, 255), new Color32(32, 26, 36, 255));
            Primary = ButtonStyle(new Color32(156, 102, 40, 255), new Color32(222, 170, 88, 255), new Color32(96, 60, 22, 255));
            Primary.fontStyle = FontStyle.Bold;
            SmallButton = new GUIStyle(Button) { fontSize = 15, fixedHeight = 0 };
            // Кнопки головного меню — більші, текст ліворуч, як у списку.
            MenuButton = new GUIStyle(Button) { fontSize = 22, fixedHeight = 52, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(24, 10, 4, 6) };
            MenuPrimary = new GUIStyle(Primary) { fontSize = 22, fixedHeight = 52, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(24, 10, 4, 6) };

            Slider = new GUIStyle(GUI.skin.horizontalSlider)
            {
                fixedHeight = 10, border = new RectOffset(4, 4, 4, 4), padding = new RectOffset(0, 0, 0, 0),
                normal = { background = Frame(new Color32(14, 11, 17, 255), new Color32(8, 6, 10, 255), new Color32(8, 6, 10, 255), new Color32(76, 66, 84, 255)) },
            };
            Thumb = new GUIStyle(GUI.skin.horizontalSliderThumb)
            {
                fixedWidth = 16, fixedHeight = 24, border = new RectOffset(4, 4, 4, 4), overflow = new RectOffset(0, 0, 7, 7),
                normal = { background = Frame(new Color32(156, 102, 40, 255), new Color32(222, 170, 88, 255), new Color32(96, 60, 22, 255), new Color32(10, 7, 12, 255)) },
            };
            Thumb.hover = Thumb.active = Thumb.focused = Thumb.normal;

            Field = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 18, fixedHeight = 36, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(10, 10, 4, 4),
                border = new RectOffset(4, 4, 4, 4),
                normal = { background = Frame(new Color32(14, 11, 17, 255), new Color32(8, 6, 10, 255), new Color32(8, 6, 10, 255), new Color32(76, 66, 84, 255)), textColor = TextColor },
                focused = { background = Frame(new Color32(18, 14, 22, 255), new Color32(8, 6, 10, 255), new Color32(8, 6, 10, 255), new Color32(222, 170, 88, 255)), textColor = Color.white },
            };
            Field.hover = Field.normal;

            Panel = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(4, 4, 4, 4), padding = new RectOffset(24, 24, 20, 20),
                normal = { background = Frame(new Color(0.09f, 0.07f, 0.11f, 0.95f), new Color32(78, 66, 86, 255), new Color32(30, 24, 34, 255), new Color32(6, 4, 8, 255)) },
            };
            Card = new GUIStyle(Panel) { normal = { background = Frame(new Color32(34, 29, 40, 255), new Color32(70, 60, 78, 255), new Color32(22, 18, 26, 255), new Color32(8, 6, 10, 255)) } };
            CardChosen = new GUIStyle(Panel) { normal = { background = Frame(new Color32(70, 52, 38, 255), new Color32(240, 196, 100, 255), new Color32(150, 104, 50, 255), new Color32(8, 6, 10, 255)) } };
        }

        private static GUIStyle ButtonStyle(Color fill, Color light, Color dark)
        {
            Color edge = new Color32(10, 7, 12, 255);
            Color hover = Color.Lerp(fill, Color.white, 0.12f);
            var style = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18, fixedHeight = 42, border = new RectOffset(4, 4, 4, 4),
                padding = new RectOffset(10, 10, 4, 6), alignment = TextAnchor.MiddleCenter,
                normal = { background = Frame(fill, light, dark, edge), textColor = TextColor },
                hover = { background = Frame(hover, Color.Lerp(light, Color.white, 0.2f), dark, edge), textColor = Color.white },
                active = { background = Frame(Color.Lerp(fill, Color.black, 0.25f), dark, light, edge), textColor = Color.white },
            };
            style.focused = style.normal;
            return style;
        }

        /// <summary>Піксельна рамка 16×16: зовнішній контур, світлий верх і тінь знизу, як у грі.</summary>
        private static Texture2D Frame(Color fill, Color light, Color dark, Color edge)
        {
            const int size = 16;
            var t = new Texture2D(size, size) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // y = 0 у текстурі — це низ.
                bool outer = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                bool top = y >= size - 3, left = x <= 2, bottom = y <= 2, right = x >= size - 3;
                t.SetPixel(x, y, outer ? edge : top || left ? light : bottom || right ? dark : fill);
            }
            t.Apply();
            return t;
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

        /// <summary>Текст із тінню — для заголовків поверх картинки.</summary>
        public static void Shadowed(Rect r, string text, GUIStyle style, Color color)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, 0.7f);
            GUI.Label(new Rect(r.x + 3, r.y + 3, r.width, r.height), text, style);
            style.normal.textColor = color;
            GUI.Label(r, text, style);
            style.normal.textColor = old;
        }

        /// <summary>
        /// Напис поверх гри: завжди один рядок по центру, з тінню. Перенесений рядок не вліз би
        /// по висоті й обрізався.
        /// </summary>
        public static void Line(Rect r, string text)
        {
            Center.wordWrap = false;
            Shadowed(r, text, Center, TextColor);
            Center.wordWrap = true;
        }

        /// <summary>Анімований спрайт героя: кадри idle_anim_f0…f3 по черзі.</summary>
        public static void Hero(Rect r, HeroInfo hero, float offset = 0)
        {
            int frame = (int)((Time.unscaledTime + offset) * 6) % 4;
            Icon(r, hero.Sprite.Replace("_f0", "_f" + frame));
        }

        /// <summary>Картка вибору: обрана — у золотій рамці.</summary>
        public static void Frame(Rect r, bool chosen) => GUI.Box(r, GUIContent.none, chosen ? CardChosen : Card);

        /// <summary>Чотири картки героїв. Повертає номер обраного — старий або щойно натиснутий.</summary>
        public static int HeroCards(int chosen)
        {
            const float gap = 10, height = 96;
            Rect row = GUILayoutUtility.GetRect(100, height, GUILayout.ExpandWidth(true));
            float width = (row.width - 3 * gap) / 4;
            int result = chosen;
            for (int i = 0; i < Heroes.All.Length; i++)
            {
                var r = new Rect(row.x + i * (width + gap), row.y, width, height);
                bool hover = r.Contains(Event.current.mousePosition) && GUI.enabled;
                Frame(r, i == chosen || hover);
                if (i == chosen) Hero(new Rect(r.x, r.y + 8, r.width, 56), Heroes.All[i], i * 0.3f);
                else Icon(new Rect(r.x, r.y + 8, r.width, 56), Heroes.All[i].Sprite);
                GUI.Label(new Rect(r.x, r.y + 66, r.width, 24), Heroes.All[i].Title, Center);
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
            GUILayout.Label(label, Text, GUILayout.Width(150), GUILayout.Height(36));
            value = secret ? GUILayout.PasswordField(value, '•', maxLength, Field) : GUILayout.TextField(value, maxLength, Field);
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
            return value;
        }

        public static bool Tab(string text, bool active) => GUILayout.Button(text, active ? Primary : Button);

        /// <summary>Тонка лінія з підписом посередині — розділяє групи кнопок.</summary>
        public static void Separator(string text)
        {
            GUILayout.Space(6);
            Rect r = GUILayoutUtility.GetRect(100, 22, GUILayout.ExpandWidth(true));
            var style = new GUIStyle(Small) { wordWrap = false };
            Vector2 size = style.CalcSize(new GUIContent(text));
            float side = (r.width - size.x - 16) / 2;
            Fill(new Rect(r.x, r.center.y, side, 1), new Color(1, 1, 1, 0.15f));
            Fill(new Rect(r.xMax - side, r.center.y, side, 1), new Color(1, 1, 1, 0.15f));
            Color old = GUI.color;
            GUI.color = Muted;
            GUI.Label(new Rect(r.x + side + 8, r.y, size.x, r.height), text, style);
            GUI.color = old;
            GUILayout.Space(4);
        }
    }

    /// <summary>
    /// Усе поза матчем. Фон — нарізка з реальних матчів. Вхід — назва гри й невелика панель посередині.
    /// Головне меню — колонка кнопок ліворуч і обраний герой праворуч. Герої, прокачка, магазин,
    /// історія й налаштування відкриваються поверх в одній великій панелі; Esc її закриває.
    /// </summary>
    public sealed class Menu
    {
        private const float Margin = 56, Top = 62, ColumnWidth = 380, ButtonGap = 8;

        private readonly App app;
        private readonly MenuBackground background;
        private string code = "";
        private bool choosingGame; // «Грати» розгорнуто: самому, лобі, код друга
        private bool heroesOpen;

        public readonly LoginScreen Login;
        public readonly ShopScreen Shop;
        public readonly HistoryScreen History;
        public readonly TalentsScreen Talents;
        public readonly SettingsScreen Settings;

        public Menu(App app, MenuBackground background, SettingsScreen settings)
        {
            this.app = app;
            this.background = background;
            Settings = settings;
            Login = new LoginScreen(app);
            Shop = new ShopScreen(app);
            History = new HistoryScreen(app);
            Talents = new TalentsScreen(app);
        }

        /// <summary>Закриває все, що відкрито поверх меню: починається матч або гравець вийшов з акаунта.</summary>
        public void CloseScreens()
        {
            Shop.Close();
            History.Close();
            Talents.Close();
            Settings.Close();
            heroesOpen = choosingGame = false;
        }

        public void ShowHeroes() => heroesOpen = true;

        private bool OverlayOpen => Settings.Open || Shop.Open || History.Open || Talents.Open || heroesOpen;

        public void Draw()
        {
            var screen = new Rect(0, 0, Ui.Width, Ui.Height);
            // Без відео (нема файлу) видно арену позаду — її притемнюємо сильніше.
            Ui.Fill(screen, background.Draw() ? new Color(0.02f, 0.01f, 0.03f, 0.45f) : new Color(0.03f, 0.02f, 0.05f, 0.6f));
            HandleEscape();

            if (OverlayOpen)
            {
                Ui.Fill(screen, new Color(0, 0, 0, 0.5f));
                GUILayout.BeginArea(Ui.Centered(1000, Settings.Open ? SettingsScreen.Height : 680), Ui.Panel);
                if (Settings.Open) Settings.Draw();
                else if (Shop.Open) Shop.Draw();
                else if (Talents.Open) Talents.Draw();
                else if (History.Open) History.Draw();
                else DrawHeroes();
                DrawError();
                GUILayout.EndArea();
                return;
            }

            if (app.Current == App.Screen.Login)
            {
                DrawLogin();
                return;
            }
            DrawTopBar();
            if (app.Current == App.Screen.Lobby && app.Lobby != null) DrawLobby();
            else DrawMain();
        }

        /// <summary>Esc закриває верхнє вікно, а в меню «Грати» — повертає назад.</summary>
        private void HandleEscape()
        {
            if (Event.current.type != EventType.KeyDown || Event.current.keyCode != KeyCode.Escape) return;
            if (Settings.Open) Settings.Close();
            else if (Shop.Open) Shop.Close();
            else if (Talents.Open) Talents.Close();
            else if (History.Open) History.Close();
            else if (heroesOpen) heroesOpen = false;
            else choosingGame = false;
            Event.current.Use();
        }

        private void DrawError()
        {
            GUILayout.FlexibleSpace();
            GUI.color = new Color(1f, 0.55f, 0.5f);
            GUILayout.Label(app.Error, Ui.Text);
            GUI.color = Color.white;
        }

        /// <summary>Назва гри. В одну лінію — над входом, у дві — над колонкою меню.</summary>
        private static void DrawLogo(Rect r, bool twoLines)
        {
            Ui.Logo.alignment = twoLines ? TextAnchor.UpperLeft : TextAnchor.UpperCenter;
            if (twoLines)
            {
                Ui.Logo.fontSize = 60;
                Ui.Shadowed(new Rect(r.x, r.y, r.width, 70), "NETWORKED", Ui.Logo, Ui.GoldColor);
                Ui.Shadowed(new Rect(r.x, r.y + 62, r.width, 70), "SURVIVORS", Ui.Logo, Ui.GoldColor);
                return;
            }
            var logo = new GUIContent("NETWORKED SURVIVORS");
            Ui.Logo.fontSize = 64;
            while (Ui.Logo.fontSize > 30 && Ui.Logo.CalcSize(logo).x > r.width) Ui.Logo.fontSize -= 2;
            Ui.Shadowed(r, logo.text, Ui.Logo, Ui.GoldColor);
        }

        private void DrawLogin()
        {
            DrawLogo(new Rect(Margin, 56, Ui.Width - 2 * Margin, 80), false);
            float height = Login.Registering ? 460 : 350;
            var panel = new Rect((Ui.Width - 480) / 2, Login.Registering ? 160 : 190, 480, height);
            GUILayout.BeginArea(panel, Ui.Panel);
            Login.Draw();
            DrawError();
            GUILayout.EndArea();

            float width = (panel.width - 10) / 2, y = panel.yMax + 14;
            GUI.enabled = !app.Busy;
            if (GUI.Button(new Rect(panel.x, y, width, 42), "Налаштування", Ui.Button)) Settings.Show();
            if (GUI.Button(new Rect(panel.x + width + 10, y, width, 42), "Вийти з гри", Ui.Button)) Application.Quit();
            GUI.enabled = true;
        }

        private void DrawTopBar()
        {
            Ui.Fill(new Rect(0, 0, Ui.Width, 60), new Color(0.05f, 0.04f, 0.06f, 0.9f));
            Ui.Fill(new Rect(0, 60, Ui.Width, 2), new Color(1, 1, 1, 0.08f));
            GUILayout.BeginArea(new Rect(Margin, 9, Ui.Width - 2 * Margin, 44));
            GUILayout.BeginHorizontal();
            Ui.Hero(GUILayoutUtility.GetRect(28, 42, GUILayout.Width(28)), Heroes.All[app.Hero]);
            GUILayout.Space(8);
            GUILayout.Label($"{app.Profile.displayName}", Ui.Heading, GUILayout.Height(42), GUILayout.ExpandWidth(false));
            GUILayout.Space(10);
            GUI.color = Ui.Muted;
            GUILayout.Label($"рівень акаунта {app.Profile.level}", Ui.Text, GUILayout.Height(42), GUILayout.Width(220));
            GUI.color = Color.white;
            GUILayout.FlexibleSpace();
            Ui.Gold(app.Shop.gold);
            GUILayout.Space(18);
            GUI.enabled = !app.Busy && app.Current == App.Screen.Menu;
            if (GUILayout.Button("Вийти з акаунта", Ui.Button, GUILayout.Width(190))) app.Logout();
            GUI.enabled = true;
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        /// <summary>Ліва смуга трохи темніша — щоб кнопки читались на будь-якому кадрі відео.</summary>
        private static void Shade() =>
            Ui.Fill(new Rect(0, Top, ColumnWidth + 2 * Margin, Ui.Height - Top), new Color(0.02f, 0.01f, 0.03f, 0.55f));

        private void DrawMain()
        {
            Shade();
            DrawLogo(new Rect(Margin, Top + 34, ColumnWidth + Margin, 140), true);
            GUILayout.BeginArea(new Rect(Margin, Top + 186, ColumnWidth, Ui.Height - Top - 186 - 16));
            GUI.enabled = !app.Busy;
            if (choosingGame) DrawPlayChoice();
            else
            {
                if (Item("Грати", true)) choosingGame = true;
                if (Item("Герої", false)) heroesOpen = true;
                HeroProgress progress = app.HeroLevels.For(Heroes.All[app.Hero].Code);
                int free = progress.points - progress.spent;
                if (Item(free > 0 ? $"Прокачка героя  (+{free})" : "Прокачка героя", false)) Talents.Show();
                if (Item("Магазин", false)) Shop.Show();
                if (Item("Історія матчів", false)) History.Show();
                if (Item("Налаштування", false)) Settings.Show();
                if (Item("Вийти з гри", false)) Application.Quit();
            }
            GUI.enabled = true;
            DrawError();
            GUILayout.EndArea();
            DrawShowcase(true);
        }

        private static bool Item(string text, bool primary)
        {
            bool pressed = GUILayout.Button(text, primary ? Ui.MenuPrimary : Ui.MenuButton);
            GUILayout.Space(ButtonGap);
            return pressed;
        }

        private void DrawPlayChoice()
        {
            if (Item("Грати самому", true)) app.PlaySolo();
            if (Item("Створити лобі для друзів", false)) app.CreateLobby();
            Ui.Separator("або код лобі друга");
            GUILayout.BeginHorizontal();
            code = GUILayout.TextField(code, 6, Ui.Field, GUILayout.Width(170)).ToUpperInvariant();
            GUILayout.Space(8);
            GUI.enabled = !app.Busy && code.Length == 6;
            if (GUILayout.Button("Приєднатися", Ui.Button)) app.JoinLobby(code);
            GUI.enabled = !app.Busy;
            GUILayout.EndHorizontal();
            GUILayout.Space(18);
            if (Item("‹  Назад", false)) choosingGame = false;
            if (app.Busy) GUILayout.Label("Зачекайте…", Ui.Center);
        }

        /// <summary>
        /// Обраний герой великим планом праворуч. Стрілки ‹ › перемикають героя — окремого списку не треба.
        /// </summary>
        private void DrawShowcase(bool canChoose)
        {
            float left = ColumnWidth + 2 * Margin;
            var area = new Rect(left, Top, Ui.Width - left - Margin, Ui.Height - Top);
            HeroInfo hero = Heroes.All[app.Hero];
            HeroProgress progress = app.HeroLevels.For(hero.Code);

            var portrait = new Rect(area.center.x - 120, area.y + 120, 240, 320);
            // Темна підкладка: за героєм — живе відео, на ньому він губився б.
            Ui.Fill(new Rect(area.center.x - 260, area.y + 90, 520, 520), new Color(0.02f, 0.01f, 0.03f, 0.45f));
            Ui.Fill(new Rect(portrait.x + 50, portrait.yMax - 12, portrait.width - 100, 12), new Color(0, 0, 0, 0.45f));
            Ui.Hero(portrait, hero);

            GUI.enabled = canChoose && !app.Busy;
            int count = Heroes.All.Length;
            if (GUI.Button(new Rect(portrait.center.x - 230, portrait.center.y - 30, 56, 60), "‹", Ui.Button)) app.ChooseHero((app.Hero + count - 1) % count);
            if (GUI.Button(new Rect(portrait.center.x + 174, portrait.center.y - 30, 56, 60), "›", Ui.Button)) app.ChooseHero((app.Hero + 1) % count);
            GUI.enabled = true;

            float y = portrait.yMax + 14;
            Ui.Shadowed(new Rect(area.x, y, area.width, 48), hero.Title, Ui.Title, Ui.TextColor);
            int free = progress.points - progress.spent;
            Ui.Shadowed(new Rect(area.x, y + 46, area.width, 26),
                $"рівень {progress.level}" + (free > 0 ? $" · вільних очок: {free}" : ""), Ui.Center, free > 0 ? Ui.GoldColor : Ui.Muted);

            HeroLoadout worn = app.Shop.For(hero.Code);
            GearInfo weapon = System.Array.Find(Gears.All, g => g.Code == worn.weapon);
            GearInfo amulet = System.Array.Find(Gears.All, g => g.Code == worn.amulet);
            string gear = (weapon?.Title ?? hero.WeaponTitle) + (amulet != null ? " · " + amulet.Title : "");
            Ui.Shadowed(new Rect(area.x, y + 74, area.width, 26), gear, Ui.Center, Ui.TextColor);
        }

        /// <summary>Вибір героя і все про нього: здоров'я, швидкість, зброя, амулет.</summary>
        private void DrawHeroes()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("Герої", Ui.Title, GUILayout.Height(44), GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            GUI.enabled = !app.Busy;
            if (GUILayout.Button("Прокачка героя", Ui.Button, GUILayout.Width(200))) Talents.Show();
            GUILayout.Space(8);
            if (GUILayout.Button("Магазин", Ui.Button, GUILayout.Width(140))) Shop.Show();
            GUI.enabled = true;
            GUILayout.Space(8);
            if (GUILayout.Button("Назад", Ui.Button, GUILayout.Width(120))) heroesOpen = false;
            GUILayout.EndHorizontal();
            DrawHero(new Rect(24, 78, 952, 580), app.Current != App.Screen.Lobby || app.Lobby?.state == "OPEN");
        }

        private void DrawHero(Rect r, bool canChoose)
        {
            GUILayout.BeginArea(r);
            GUI.enabled = canChoose && !app.Busy;
            app.ChooseHero(Ui.HeroCards(app.Hero));
            GUI.enabled = true;
            GUILayout.EndArea();

            HeroInfo hero = Heroes.All[app.Hero];
            var card = new Rect(r.x, r.y + 110, r.width, r.height - 110);
            Ui.Frame(card, false);
            var portrait = new Rect(card.x + 30, card.y + 40, 170, 260);
            Ui.Fill(new Rect(portrait.x + 40, portrait.yMax - 10, portrait.width - 80, 8), new Color(0, 0, 0, 0.35f));
            Ui.Hero(portrait, hero);

            float x = portrait.xMax + 40, width = card.xMax - x - 24, y = card.y + 20;
            HeroProgress progress = app.HeroLevels.For(hero.Code);
            GUI.Label(new Rect(x, y, width, 30), hero.Title, Ui.Heading);
            int free = progress.points - progress.spent;
            GUI.color = free > 0 ? Ui.GoldColor : Ui.Muted;
            GUI.Label(new Rect(x + 150, y + 4, width - 150, 26),
                $"рівень {progress.level}" + (free > 0 ? $" · вільних очок: {free}" : ""), Ui.Small);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, y + 30, width, 44), hero.Text, Ui.Small);
            y += 84;

            GearNumbers numbers = GearNumbers.Get;
            GearNumbers.HeroNumbers stats = numbers.Hero(hero.Code);
            if (stats != null)
            {
                Stat(new Rect(x, y, width, 22), "Здоров'я", stats.maxHp / 180f, stats.maxHp.ToString(), new Color(0.8f, 0.25f, 0.25f));
                Stat(new Rect(x, y + 26, width, 22), "Швидкість", (stats.moveSpeed - 4.5f) / 1.6f, GearNumbers.Number(stats.moveSpeed) + " м/с", new Color(0.3f, 0.7f, 0.9f));
                y += 66;
            }

            HeroLoadout worn = app.Shop.For(hero.Code);
            GearInfo weapon = System.Array.Find(Gears.All, g => g.Code == worn.weapon);
            GearInfo amulet = System.Array.Find(Gears.All, g => g.Code == worn.amulet);
            Ui.Icon(new Rect(x, y, 28, 34), weapon?.Icon ?? hero.WeaponIcon);
            GUI.Label(new Rect(x + 36, y, width - 36, 22), "Зброя: " + (weapon?.Title ?? hero.WeaponTitle), Ui.Text);
            GUI.Label(new Rect(x + 36, y + 22, width - 36, 40), weapon?.Text ?? hero.WeaponText, Ui.Small);
            GUI.Label(new Rect(x, y + 62, width, 72), numbers.Describe(weapon?.Code ?? hero.Code, null, null), Ui.Stats);
            y += 140;
            if (amulet != null) Ui.Icon(new Rect(x, y, 28, 30), amulet.Icon);
            GUI.Label(new Rect(x + 36, y, width - 36, 22), "Амулет: " + (amulet?.Title ?? "немає"), Ui.Text);
            GUI.color = Ui.Muted;
            GUI.Label(new Rect(x + 36, y + 22, width - 36, 40),
                amulet != null ? numbers.DescribeAmulet(amulet.Code) : "Амулети продаються в магазині", Ui.Small);
            GUI.color = Color.white;
        }

        private static void Stat(Rect r, string name, float fraction, string value, Color color)
        {
            GUI.Label(new Rect(r.x, r.y, 100, r.height), name, Ui.Small);
            Ui.Bar(new Rect(r.x + 100, r.y + 3, r.width - 190, r.height - 6), Mathf.Clamp(fraction, 0.08f, 1), color, "");
            GUI.Label(new Rect(r.xMax - 80, r.y, 80, r.height), value, Ui.Small);
        }

        /// <summary>Лобі ліворуч, герой праворуч: поки лобі відкрите, героя можна змінити.</summary>
        private void DrawLobby()
        {
            Shade();
            LobbyInfo lobby = app.Lobby;
            GUILayout.BeginArea(new Rect(Margin, Top + 24, ColumnWidth, Ui.Height - Top - 40), Ui.Panel);
            GUILayout.Label("Лобі", Ui.Heading);
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Код: ", Ui.Text, GUILayout.Height(42), GUILayout.ExpandWidth(false));
            Ui.Shadowed(GUILayoutUtility.GetRect(110, 42, GUILayout.Width(110)), lobby.lobbyCode, Ui.Heading, Ui.GoldColor);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Скопіювати", Ui.Button, GUILayout.Width(130))) GUIUtility.systemCopyBuffer = lobby.lobbyCode;
            GUILayout.EndHorizontal();
            GUI.color = Ui.Muted;
            GUILayout.Label("Передайте код друзям: вони вводять його в меню «Грати».", Ui.Small);
            GUI.color = Color.white;
            GUILayout.Space(10);

            LobbyMember me = null;
            bool allReady = true;
            foreach (LobbyMember m in lobby.members)
            {
                if (m.userId == app.Profile.userId) me = m;
                allReady &= m.ready;
                HeroInfo hero = Heroes.All[Heroes.IndexOf(m.hero)];
                Rect row = GUILayoutUtility.GetRect(100, 46, GUILayout.ExpandWidth(true));
                Ui.Frame(row, m.userId == app.Profile.userId);
                Ui.Hero(new Rect(row.x + 6, row.y + 4, 26, 38), hero);
                GUI.Label(new Rect(row.x + 40, row.y + 2, row.width - 140, 24), m.displayName + (m.host ? " (господар)" : ""), Ui.Text);
                GUI.color = Ui.Muted;
                GUI.Label(new Rect(row.x + 40, row.y + 24, row.width - 140, 20), hero.Title, Ui.Small);
                GUI.color = m.ready ? new Color(0.55f, 0.9f, 0.55f) : Ui.Muted;
                GUI.Label(new Rect(row.xMax - 90, row.y, 84, row.height), m.ready ? "готовий" : "чекає", Ui.Text);
                GUI.color = Color.white;
                GUILayout.Space(6);
            }
            GUILayout.Space(8);
            GUI.enabled = !app.Busy;
            if (lobby.state != "OPEN")
            {
                GUILayout.Label("Матч ще триває. Лобі відкриється, коли він закінчиться.", Ui.Center);
            }
            else if (me != null)
            {
                if (me.host)
                {
                    GUI.enabled = !app.Busy && allReady;
                    if (GUILayout.Button(allReady ? "Почати матч" : "Чекаємо на готовність усіх", Ui.Primary)) app.StartMatch();
                    GUI.enabled = !app.Busy;
                    GUILayout.Space(8);
                }
                if (GUILayout.Button(me.ready ? "Я ще не готовий" : "Я готовий", me.host ? Ui.Button : Ui.Primary)) app.SetReady(!me.ready);
                GUILayout.Space(8);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Магазин", Ui.Button)) Shop.Show();
                GUILayout.Space(8);
                if (GUILayout.Button("Налаштування", Ui.Button)) Settings.Show();
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8);
            if (GUILayout.Button("Вийти з лобі", Ui.Button)) app.LeaveLobby();
            GUI.enabled = true;
            DrawError();
            GUILayout.EndArea();
            DrawShowcase(lobby.state == "OPEN");
        }
    }
}
