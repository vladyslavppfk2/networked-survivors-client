using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Магазин і спорядження разом: куплене вдягається тут само. Ціни, баланс і те, що вже куплено,
    /// каже backend; тут лише назви й описи (Gears).
    /// </summary>
    public sealed class ShopScreen
    {
        private const float Gap = 10, WeaponHeight = 206, AmuletHeight = 172;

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
            GearNumbers numbers = GearNumbers.Get;

            GUILayout.BeginHorizontal();
            GUILayout.Label("Магазин", Ui.Title, GUILayout.Width(230), GUILayout.Height(44));
            GUILayout.FlexibleSpace();
            Ui.Gold(shop.gold);
            GUILayout.Space(20);
            if (GUILayout.Button("Назад", Ui.Button, GUILayout.Width(120))) Close();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);

            int chosen = Ui.HeroCards(hero);
            if (chosen != hero) confirming = null;
            hero = chosen;

            GUILayout.Space(4);
            GUILayout.Label("Зброя — лише для цього героя. Зелене — краще за звичайну зброю, червоне — гірше.", Ui.Small);
            Rect row = GUILayoutUtility.GetRect(100, WeaponHeight, GUILayout.ExpandWidth(true));
            bool basic = string.IsNullOrEmpty(worn.weapon);
            var card = new Item(info.WeaponIcon, info.WeaponTitle, info.WeaponText, numbers.Describe(info.Code, null, null));
            if (WeaponCard(Cell(row, 0, 3), card, basic, basic ? "Вдягнено" : "Вдягнути", !basic))
                app.Equip(info.Code, "", worn.amulet);
            int column = 1;
            foreach (GearInfo gear in Gears.All)
            {
                if (gear.Hero != hero) continue;
                card = new Item(gear.Icon, gear.Title, gear.Text, numbers.Describe(gear.Code, info.Code, info.WeaponTitle));
                if (Offer(Cell(row, column++, 3), shop, gear, card, worn.weapon == gear.Code, WeaponCard))
                    app.Equip(info.Code, worn.weapon == gear.Code ? "" : gear.Code, worn.amulet);
            }

            GUILayout.Space(4);
            GUILayout.Label("Амулет — один на героя; куплений амулет можна вдягнути будь-якому герою", Ui.Small);
            row = GUILayoutUtility.GetRect(100, AmuletHeight, GUILayout.ExpandWidth(true));
            column = 0;
            foreach (GearInfo gear in Gears.All)
            {
                if (gear.Hero >= 0) continue;
                card = new Item(gear.Icon, gear.Title, numbers.DescribeAmulet(gear.Code), null);
                if (Offer(Cell(row, column++, 5), shop, gear, card, worn.amulet == gear.Code, AmuletCard))
                    app.Equip(info.Code, worn.weapon, worn.amulet == gear.Code ? "" : gear.Code);
            }
        }

        private readonly struct Item
        {
            public readonly string Icon, Title, Text, Stats;

            public Item(string icon, string title, string text, string stats)
            {
                Icon = icon;
                Title = title;
                Text = text;
                Stats = stats;
            }
        }

        private delegate bool CardDrawer(Rect r, Item item, bool worn, string action, bool enabled);

        /// <returns>чи натиснули «Вдягнути» або «Зняти»; купівлю картка робить сама</returns>
        private bool Offer(Rect r, ShopInfo shop, GearInfo gear, Item item, bool worn, CardDrawer draw)
        {
            ShopItem forSale = shop.Item(gear.Code);
            if (forSale == null) return false; // старіший сервер такого ще не продає
            if (forSale.owned) return draw(r, item, worn, worn ? "Зняти" : "Вдягнути", true);

            bool asking = confirming == gear.Code;
            if (!draw(r, item, false, asking ? "Точно купити?" : forSale.price + " золота", shop.gold >= forSale.price)) return false;
            if (asking) app.Buy(gear.Code);
            confirming = asking ? null : gear.Code;
            return false;
        }

        private static Rect Cell(Rect row, int column, int columns)
        {
            float width = (row.width - (columns - 1) * Gap) / columns;
            return new Rect(row.x + column * (width + Gap), row.y, width, row.height);
        }

        private bool WeaponCard(Rect r, Item item, bool worn, string action, bool enabled)
        {
            Ui.Frame(r, worn);
            Ui.Icon(new Rect(r.x + 10, r.y + 10, 48, 52), item.Icon);
            GUI.Label(new Rect(r.x + 66, r.y + 8, r.width - 76, 26), item.Title, Ui.Heading);
            GUI.Label(new Rect(r.x + 66, r.y + 34, r.width - 76, 40), item.Text, Ui.Small);
            GUI.Label(new Rect(r.x + 14, r.y + 78, r.width - 24, 84), item.Stats, Ui.Stats);
            return Action(r, action, enabled);
        }

        private bool AmuletCard(Rect r, Item item, bool worn, string action, bool enabled)
        {
            Ui.Frame(r, worn);
            Ui.Icon(new Rect(r.x, r.y + 8, r.width, 40), item.Icon);
            GUI.Label(new Rect(r.x, r.y + 50, r.width, 24), item.Title, Ui.Center);
            GUI.Label(new Rect(r.x + 8, r.y + 76, r.width - 16, 56), item.Text, Ui.SmallCenter);
            return Action(r, action, enabled);
        }

        private bool Action(Rect r, string action, bool enabled)
        {
            GUI.enabled = enabled && !app.Busy;
            bool clicked = GUI.Button(new Rect(r.x + 8, r.yMax - 38, r.width - 16, 30), action, Ui.SmallButton);
            GUI.enabled = true;
            return clicked;
        }
    }
}
