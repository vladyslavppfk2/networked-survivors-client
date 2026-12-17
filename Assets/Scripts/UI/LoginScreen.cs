using System.Text.RegularExpressions;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Вхід і реєстрація. Пароль живе лише тут, у полі, і стирається одразу після входу.
    /// Адреса сервера — у налаштуваннях: більшості гравців її чіпати не треба.
    /// </summary>
    public sealed class LoginScreen
    {
        private readonly App app;
        private bool registering;
        private string login = "", email = "", password = "", displayName = "";

        public LoginScreen(App app) => this.app = app;

        public bool Registering => registering;

        public void Draw()
        {
            GUI.enabled = !app.Busy;
            GUILayout.BeginHorizontal();
            if (Ui.Tab("Вхід", !registering)) registering = false;
            if (Ui.Tab("Реєстрація", registering)) registering = true;
            GUILayout.EndHorizontal();
            GUILayout.Space(14);

            login = Ui.Input(registering ? "Логін" : "Логін або пошта", login, 254);
            if (registering)
            {
                email = Ui.Input("Пошта", email, 254);
                displayName = Ui.Input("Ім'я у грі", displayName, 16);
            }
            password = Ui.Input("Пароль", password, 72, true);
            GUILayout.Space(8);

            string hint = registering ? WhatIsWrong() : null;
            if (registering) GUILayout.Label(hint ?? "", Ui.Small, GUILayout.Height(24));
            bool ready = registering ? hint == null : login.Length > 0 && password.Length > 0;
            bool enter = Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return;
            GUI.enabled = !app.Busy && ready;
            if (GUILayout.Button(registering ? "Створити акаунт" : "Увійти", Ui.Primary) || enter && GUI.enabled)
            {
                if (registering) app.Register(login.Trim(), email.Trim(), password, displayName.Trim());
                else app.Login(login.Trim(), password);
            }
            GUI.enabled = !app.Busy;
            if (!registering && app.HasSavedLogin)
            {
                GUILayout.Space(6);
                if (GUILayout.Button("Продовжити як " + app.SavedName, Ui.Button)) app.Resume();
            }
            GUI.enabled = true;
            if (app.Busy) GUILayout.Label("Зачекайте…", Ui.Center);
        }

        public void ForgetPassword() => password = "";

        /// <summary>Ті самі правила, що в backend (AuthController), — щоб підказати ще до відправлення.</summary>
        private string WhatIsWrong()
        {
            if (!Regex.IsMatch(login.Trim(), "^[A-Za-z0-9_]{3,32}$")) return "Логін: 3–32 латинські літери, цифри або _";
            if (!Regex.IsMatch(email.Trim(), "^[^@\\s]+@[^@\\s]+$")) return "Вкажіть пошту";
            if (displayName.Trim().Length == 0) return "Вкажіть ім'я, яке бачитимуть інші";
            if (password.Length < 8) return "Пароль: щонайменше 8 символів";
            return null;
        }
    }
}
