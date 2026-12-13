using System.Collections.Generic;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Герой для меню. Як він виглядає в грі — у префабі, що вміє — вирішує сервер (HeroStats.java).
    /// </summary>
    public sealed class HeroInfo
    {
        public string Code, Title, Text, Sprite;
    }

    public static class Heroes
    {
        public const int Knight = 0;

        /// <summary>Порядок — це коди із сервера (Hero.java).</summary>
        public static readonly HeroInfo[] All =
        {
            new HeroInfo { Code = "KNIGHT", Title = "Лицар", Sprite = "knight_m_idle_anim_f0",
                Text = "Ближній бій. Меч б'є всіх перед собою і відкидає. Найбільше здоров'я." },
            new HeroInfo { Code = "ARCHER", Title = "Лучниця", Sprite = "elf_f_idle_anim_f0",
                Text = "Дальній бій. Швидкі стріли летять через пів арени." },
            new HeroInfo { Code = "MAGE", Title = "Маг", Sprite = "wizzard_m_idle_anim_f0",
                Text = "Промінь влучає миттєво і сильно. Найменше здоров'я." },
            new HeroInfo { Code = "DWARF", Title = "Гном", Sprite = "dwarf_m_idle_anim_f0",
                Text = "Середня дистанція. Важка сокира пролітає крізь кількох ворогів." },
        };

        /// <summary>Номер героя за кодом; невідомий (новіший сервер) показуємо як лучницю.</summary>
        public static int IndexOf(string code)
        {
            int i = System.Array.FindIndex(All, h => h.Code == code);
            return i >= 0 ? i : 1;
        }
    }

    public static class Looks
    {
        /// <summary>Кольори гравців за номером у матчі: двоє можуть обрати одного героя.</summary>
        public static readonly Color[] PlayerColors =
        {
            new Color32(111, 214, 214, 255), new Color32(250, 203, 62, 255),
            new Color32(90, 140, 230, 255), new Color32(240, 110, 60, 255),
        };
    }

    /// <summary>Апгрейди лише для показу: що вони роблять насправді, вирішує сервер (Upgrade.java).</summary>
    public readonly struct UpgradeInfo
    {
        public const int Aura = 4, MoveSpeed = 17, Haste = 19;

        public readonly string Title, Text, Icon;

        private UpgradeInfo(string title, string text, string icon)
        {
            Title = title;
            Text = text;
            Icon = icon;
        }

        private static readonly Dictionary<int, UpgradeInfo> All = new Dictionary<int, UpgradeInfo>
        {
            [1] = new UpgradeInfo("Лук", "Стріли б'ють сильніше", "weapon_bow"),
            [2] = new UpgradeInfo("Промінь", "Миттєво б'є ворога на прицілі", "weapon_red_magic_staff"),
            [3] = new UpgradeInfo("Кинджали", "Розлітаються колом самі", "weapon_knife"),
            [Aura] = new UpgradeInfo("Аура", "Шкодить усім поруч", "weapon_green_magic_staff"),
            [5] = new UpgradeInfo("Меч", "Удари сильніші", "weapon_knight_sword"),
            [6] = new UpgradeInfo("Сокира", "Сильніша і б'є ще одного ворога", "weapon_throwing_axe"),
            [16] = new UpgradeInfo("Здоров'я", "+20 до максимуму", "ui_heart_full"),
            [MoveSpeed] = new UpgradeInfo("Швидкість", "+8 % до бігу", "flask_yellow"),
            [18] = new UpgradeInfo("Сила", "+10 % до шкоди", "flask_red"),
            [Haste] = new UpgradeInfo("Поспіх", "Зброя перезаряджається швидше", "flask_green"),
            [20] = new UpgradeInfo("Магніт", "Більший радіус підбору", "coin_anim_f0"),
            [32] = new UpgradeInfo("Лікування", "Відновлює здоров'я", "flask_big_red"),
        };

        public static UpgradeInfo Get(int id) =>
            All.TryGetValue(id, out UpgradeInfo info) ? info : new UpgradeInfo("Апгрейд " + id, "", "skull");
    }

    /// <summary>Спрайти за іменем файла — для меню, HUD та ефектів, які створює код.</summary>
    public static class Sprites
    {
        private static readonly Dictionary<string, Sprite> Loaded = new Dictionary<string, Sprite>();

        public static Sprite Get(string name)
        {
            if (Loaded.TryGetValue(name, out Sprite sprite) && sprite != null) return sprite;
            sprite = Resources.Load<Sprite>("Sprites/" + name);
            if (sprite == null) Debug.LogError("No sprite " + name);
            return Loaded[name] = sprite;
        }
    }
}
