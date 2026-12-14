using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Магазин і спорядження разом: куплене вдягається тут само. Ціни, баланс і те, що вже куплено,
    /// каже backend; тут лише назви й описи (Gears).
    /// </summary>
    public sealed class ShopScreen
    {
        private const float Gap = 10, CardHeight = 172;

        private readonly App app;
        private int hero;
        private string confirming; // продати предмет не можна, тож перед купівлею перепитуємо

        public bool Open { get; private set; }

        public ShopScreen(App app) => this.app = app;

        public void Show()
        {
            Open = true;
            hero = app.Hero;
            confirming = null;
        }

        public void Close() => Open = false;

        public void Draw()
        {
            ShopInfo shop = app.Shop;
            HeroInfo info = Heroes.All[hero];
            HeroLoadout worn = shop.For(info.Code);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Магазин", Ui.Title, GUILayout.Width(230), GUILayout.Height(44));
            GUILayout.FlexibleSpace();
            Ui.Gold(shop.gold);
            GUILayout.Space(20);
            if (GUILayout.Button("Назад", Ui.Button, GUILayout.Width(120))) Close();
            GUILayout.EndHorizontal();
            GUILayout.Space(10);

            int chosen = Ui.HeroCards(hero);
            if (chosen != hero) confirming = null;
            hero = chosen;

            GUILayout.Label("Зброя — лише для цього героя", Ui.Small);
            Rect row = GUILayoutUtility.GetRect(100, CardHeight, GUILayout.ExpandWidth(true));
            bool basic = string.IsNullOrEmpty(worn.weapon);
            if (Card(row, 0, info.WeaponIcon, info.WeaponTitle, info.WeaponText, basic, basic ? "Вдягнено" : "Вдягнути", !basic))
                app.Equip(info.Code, "", worn.amulet);
            int column = 1;
            foreach (GearInfo gear in Gears.All)
                if (gear.Hero == hero && GearCard(row, column++, shop, gear, worn.weapon == gear.Code))
                    app.Equip(info.Code, worn.weapon == gear.Code ? "" : gear.Code, worn.amulet);

            GUILayout.Label("Амулет — один на героя, куплений підходить усім", Ui.Small);
            row = GUILayoutUtility.GetRect(100, CardHeight, GUILayout.ExpandWidth(true));
            column = 0;
            foreach (GearInfo gear in Gears.All)
                if (gear.Hero < 0 && GearCard(row, column++, shop, gear, worn.amulet == gear.Code))
                    app.Equip(info.Code, worn.weapon, worn.amulet == gear.Code ? "" : gear.Code);
        }

        /// <returns>чи натиснули «Вдягнути» або «Зняти»; купівлю картка робить сама</returns>
        private bool GearCard(Rect row, int column, ShopInfo shop, GearInfo gear, bool worn)
        {
            ShopItem item = shop.Item(gear.Code);
            if (item == null) return false; // старіший сервер такого ще не продає
            if (item.owned) return Card(row, column, gear.Icon, gear.Title, gear.Text, worn, worn ? "Зняти" : "Вдягнути", true);

            bool asking = confirming == gear.Code;
            if (!Card(row, column, gear.Icon, gear.Title, gear.Text, false,
                    asking ? "Точно купити?" : item.price + " золота", shop.gold >= item.price)) return false;
            if (asking) app.Buy(gear.Code);
            confirming = asking ? null : gear.Code;
            return false;
        }

        private bool Card(Rect row, int column, string icon, string title, string text, bool worn, string action, bool enabled)
        {
            float width = (row.width - 4 * Gap) / 5;
            var r = new Rect(row.x + column * (width + Gap), row.y, width, row.height);
            Ui.Frame(r, worn);
            Ui.Icon(new Rect(r.x, r.y + 8, r.width, 46), icon);
            GUI.Label(new Rect(r.x, r.y + 56, r.width, 24), title, Ui.Center);
            GUI.Label(new Rect(r.x + 8, r.y + 80, r.width - 16, 50), text, Ui.SmallCenter);
            GUI.enabled = enabled && !app.Busy;
            bool clicked = GUI.Button(new Rect(r.x + 8, r.yMax - 38, r.width - 16, 30), action, Ui.SmallButton);
            GUI.enabled = true;
            return clicked;
        }
    }
}
