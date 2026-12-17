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
        /// <summary>Звичайна зброя — та, що є без покупок.</summary>
        public string WeaponTitle, WeaponText, WeaponIcon;
    }

    public static class Heroes
    {
        public const int Knight = 0;

        /// <summary>Порядок — це коди із сервера (Hero.java).</summary>
        public static readonly HeroInfo[] All =
        {
            new HeroInfo { Code = "KNIGHT", Title = "Лицар", Sprite = "knight_m_idle_anim_f0",
                Text = "Ближній бій. Меч б'є всіх перед собою і відкидає. Найбільше здоров'я.",
                WeaponTitle = "Меч", WeaponText = "Широкий змах перед собою, відкидає ворогів", WeaponIcon = "weapon_knight_sword" },
            new HeroInfo { Code = "ARCHER", Title = "Лучниця", Sprite = "elf_f_idle_anim_f0",
                Text = "Дальній бій. Швидкі стріли летять через пів арени.",
                WeaponTitle = "Лук", WeaponText = "Часті стріли в одного ворога", WeaponIcon = "weapon_bow" },
            new HeroInfo { Code = "MAGE", Title = "Маг", Sprite = "wizzard_m_idle_anim_f0",
                Text = "Промінь влучає миттєво і сильно. Найменше здоров'я.",
                WeaponTitle = "Посох", WeaponText = "Миттєвий сильний промінь в одного ворога", WeaponIcon = "weapon_red_magic_staff" },
            new HeroInfo { Code = "DWARF", Title = "Гном", Sprite = "dwarf_m_idle_anim_f0",
                Text = "Середня дистанція. Важка сокира пролітає крізь кількох ворогів.",
                WeaponTitle = "Сокира", WeaponText = "Кидок, що пролітає крізь кількох ворогів", WeaponIcon = "weapon_throwing_axe" },
        };

        /// <summary>Номер героя за кодом; невідомий (новіший сервер) показуємо як лучницю.</summary>
        public static int IndexOf(string code)
        {
            int i = System.Array.FindIndex(All, h => h.Code == code);
            return i >= 0 ? i : 1;
        }
    }

    /// <summary>Предмет магазину: назва й вигляд. Ціну і дію знає сервер (Gear.java, WeaponStats.java).</summary>
    public sealed class GearInfo
    {
        /// <summary>Номер героя у Heroes.All; −1 — амулет.</summary>
        public int Id, Hero = -1;
        public string Code, Title, Text, Icon;
        /// <summary>Колір променя — для зброї мага.</summary>
        public Color Beam = Gears.RedBeam;
    }

    public static class Gears
    {
        public static readonly Color RedBeam = new Color(1f, 0.25f, 0.25f);

        public static readonly GearInfo[] All =
        {
            new GearInfo { Id = 1, Hero = 0, Code = "SPEAR", Title = "Спис", Icon = "weapon_spear",
                Text = "Колить далеко вперед, але вузько" },
            new GearInfo { Id = 2, Hero = 0, Code = "HAMMER", Title = "Молот", Icon = "weapon_hammer",
                Text = "Повільний удар майже навколо себе, розкидає натовп" },
            new GearInfo { Id = 3, Hero = 1, Code = "LONGBOW", Title = "Довгий лук", Icon = "weapon_longbow",
                Text = "Рідкі, але сильні стріли, що пробивають ворогів" },
            new GearInfo { Id = 4, Hero = 1, Code = "TRIPLE_BOW", Title = "Потрійний лук", Icon = "weapon_triple_bow",
                Text = "Три стріли віялом за один постріл" },
            new GearInfo { Id = 5, Hero = 2, Code = "STORM_STAFF", Title = "Посох бурі", Icon = "weapon_storm_staff",
                Text = "Промінь проходить крізь усіх ворогів на шляху", Beam = new Color(0.3f, 0.55f, 1f) },
            new GearInfo { Id = 6, Hero = 2, Code = "SPARK_WAND", Title = "Жезл іскор", Icon = "weapon_spark_wand",
                Text = "Дуже часті, але слабкі постріли", Beam = new Color(1f, 0.75f, 0.2f) },
            new GearInfo { Id = 7, Hero = 3, Code = "GIANT_AXE", Title = "Велика сокира", Icon = "weapon_giant_axe",
                Text = "Важка сокира: кидає рідко, зате пробиває натовп" },
            new GearInfo { Id = 8, Hero = 3, Code = "HATCHETS", Title = "Легкі сокири", Icon = "weapon_hatchet",
                Text = "Легкі сокири: кидає часто, але б'є слабше" },
            new GearInfo { Id = 32, Code = "MAGNET_AMULET", Title = "Магніт", Icon = "amulet_magnet",
                Text = "Збирає кристали здалеку" },
            new GearInfo { Id = 33, Code = "MEDIC_AMULET", Title = "Хрест медика", Icon = "amulet_medic",
                Text = "Піднімає товаришів удвічі швидше" },
            new GearInfo { Id = 34, Code = "DRAGON_HEART", Title = "Серце дракона", Icon = "amulet_dragon",
                Text = "Лікує на початку кожної хвилі" },
            new GearInfo { Id = 35, Code = "GUARDIAN_AMULET", Title = "Щит вартового", Icon = "amulet_guardian",
                Text = "Трохи більше здоров'я" },
            new GearInfo { Id = 36, Code = "WIND_AMULET", Title = "Вітер", Icon = "amulet_wind",
                Text = "Трохи швидший біг" },
        };

        /// <returns>null для 0 і для предметів новішого сервера</returns>
        public static GearInfo ById(int id) => System.Array.Find(All, g => g.Id == id);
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
