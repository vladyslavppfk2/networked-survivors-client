using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Дерево прокачки героя: три гілки по п'ять вузлів, особливий — останній. Що вузол дає,
    /// знає сервер (Talents.java); числа — з gear-stats.json, назви — тут.
    /// </summary>
    public sealed class TalentsScreen
    {
        private const int PerBranch = 5;

        private readonly App app;
        private int hero;

        public bool Open { get; private set; }

        public TalentsScreen(App app) => this.app = app;

        public void Show()
        {
            Open = true;
            hero = app.Hero;
        }

        public void Close() => Open = false;

        private static readonly string[][] Branches =
        {
            new[] { "Меч", "Захист", "Командир" },
            new[] { "Влучність", "Спритність", "Слідопит" },
            new[] { "Вогонь", "Бар'єр", "Мудрість" },
            new[] { "Сокири", "Міцність", "Ремесло" },
        };

        private static readonly string[][] Specials =
        {
            new[] { "Нищівний удар", "Друге дихання", "Бойовий клич" },
            new[] { "Прицільний постріл", "Остання стріла", "Мисливський клич" },
            new[] { "Перевантаження", "Магічний щит", "Підсилення" },
            new[] { "Удар з плеча", "Гномська впертість", "Бойовий стяг" },
        };

        public void Draw()
        {
            HeroInfo info = Heroes.All[hero];
            HeroProgress progress = app.HeroLevels.For(info.Code);
            GearNumbers.TalentTree tree = GearNumbers.Get.Tree(info.Code);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Прокачка героя", Ui.Title, GUILayout.Height(44), GUILayout.ExpandWidth(false));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Назад", Ui.Button, GUILayout.Width(120))) Close();
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            hero = Ui.HeroCards(hero);
            GUILayout.Space(8);

            // Рівень, досвід і очки.
            Rect bar = GUILayoutUtility.GetRect(100, 30, GUILayout.ExpandWidth(true));
            bool max = progress.nextLevelExperience <= 0;
            float fraction = max ? 1 : (progress.experience - progress.levelExperience)
                                       / (float)Mathf.Max(1, progress.nextLevelExperience - progress.levelExperience);
            GUI.Label(new Rect(bar.x, bar.y, 170, bar.height), $"{info.Title}: рівень {progress.level}", Ui.Heading);
            Ui.Bar(new Rect(bar.x + 200, bar.y + 4, bar.width - 520, bar.height - 8), fraction, new Color(0.3f, 0.55f, 0.95f),
                max ? "найвищий рівень" : $"{progress.experience} / {progress.nextLevelExperience}");
            int free = progress.points - progress.spent;
            GUI.color = free > 0 ? Ui.GoldColor : Ui.Muted;
            GUI.Label(new Rect(bar.xMax - 300, bar.y, 170, bar.height), $"Вільних очок: {free}", Ui.Heading);
            GUI.color = Color.white;
            GUI.enabled = !app.Busy && progress.talents != 0;
            if (GUI.Button(new Rect(bar.xMax - 120, bar.y - 4, 120, 38), "Скинути", Ui.Button)) app.SetTalents(info.Code, 0);
            GUI.enabled = true;
            GUI.color = Ui.Muted;
            GUILayout.Label("Очко дає кожен рівень героя, досвід — за матчі цим героєм. Скидання безкоштовне. " +
                            "Особливий вузол коштує 2 очки; на дві гілки з трьох очок вистачить на найвищому рівні.", Ui.Small);
            GUI.color = Color.white;
            GUILayout.Space(6);

            if (tree == null) return;
            Rect area = GUILayoutUtility.GetRect(100, 424, GUILayout.ExpandWidth(true));
            float width = (area.width - 2 * 16) / 3;
            for (int b = 0; b < 3; b++)
            {
                var column = new Rect(area.x + b * (width + 16), area.y, width, area.height);
                GUI.Label(new Rect(column.x, column.y, column.width, 26), Branches[hero][b], Ui.Heading);
                for (int n = 0; n < PerBranch; n++)
                {
                    int index = b * PerBranch + n;
                    var r = new Rect(column.x, column.y + 32 + n * 78, column.width, 72);
                    DrawNode(r, info, progress, tree.nodes[index], index, Specials[hero][b], free);
                }
            }
        }

        private void DrawNode(Rect r, HeroInfo info, HeroProgress progress, GearNumbers.TalentNode node, int index,
            string specialName, int free)
        {
            bool taken = (progress.talents & (1 << index)) != 0;
            bool first = index % PerBranch == 0;
            bool open = first || (progress.talents & (1 << (index - 1))) != 0;
            bool last = index % PerBranch == PerBranch - 1 || (progress.talents & (1 << (index + 1))) == 0;
            bool canTake = !taken && open && free >= node.cost;

            Ui.Frame(r, taken);
            if (!taken && !canTake) Ui.Fill(r, new Color(0, 0, 0, 0.35f));
            bool special = node.cost > 1;
            string title = special ? specialName : Name(node.effect);
            GUI.color = special ? Ui.GoldColor : Color.white;
            GUI.Label(new Rect(r.x + 12, r.y + 6, r.width - 70, 24), title, Ui.Text);
            GUI.color = Ui.Muted;
            GUI.Label(new Rect(r.xMax - 64, r.y + 6, 56, 24), special ? "2 очки" : "1 очко", Ui.Small);
            GUI.color = Color.white;
            GUI.Label(new Rect(r.x + 12, r.y + 30, r.width - 20, 40), Describe(node), Ui.Small);

            // Узяти можна, коли є очки і попередній вузол; повернути — лише останній узятий у гілці.
            GUI.enabled = !app.Busy && (canTake || taken && last);
            if (GUI.Button(r, GUIContent.none, GUIStyle.none))
                app.SetTalents(info.Code, taken ? progress.talents & ~(1 << index) : progress.talents | (1 << index));
            GUI.enabled = true;
        }

        private static string Name(string effect) => effect switch
        {
            "DAMAGE" => "Сила",
            "ARC" => "Широкий змах",
            "REACH" => "Далекий удар",
            "CRIT" => "Влучне око",
            "PIERCE" => "Пробивання",
            "COOLDOWN" => "Швидкі руки",
            "MAX_HP" => "Витривалість",
            "ARMOR" => "Броня",
            "MOVE_SPEED" => "Легкий крок",
            "PICKUP" => "Збирач",
            "REVIVE" => "Перша допомога",
            "WAVE_HEAL" => "Перепочинок",
            _ => effect,
        };

        public static string Describe(GearNumbers.TalentNode node)
        {
            string percent = Mathf.RoundToInt(node.value * 100) + " %";
            return node.effect switch
            {
                "DAMAGE" => $"+{percent} до шкоди всієї зброї",
                "ARC" => $"Змах ширший на {Mathf.RoundToInt(node.value)}°",
                "REACH" => $"+{percent} до дальності основної зброї",
                "CRIT" => $"+{percent} шансу критичного удару",
                "PIERCE" => $"Основна зброя пробиває ще {Mathf.RoundToInt(node.value)} ворога",
                "COOLDOWN" => $"Зброя перезаряджається на {percent} швидше",
                "MAX_HP" => $"+{percent} до здоров'я",
                "ARMOR" => $"Вороги ранять на {percent} слабше",
                "MOVE_SPEED" => $"+{percent} до швидкості бігу",
                "PICKUP" => $"Кристали притягуються на {GearNumbers.Number(node.value)} м далі",
                "REVIVE" => $"Піднімає товаришів на {percent} швидше",
                "WAVE_HEAL" => $"Щохвилі повертає {percent} здоров'я",
                "HEAVY_BLOW" => $"Кожен {Mathf.RoundToInt(node.value)}-й удар основною зброєю — подвійна шкода",
                "SECOND_WIND" => $"Раз на хвилю смертельний удар лишає {percent} здоров'я",
                "RALLY" => $"Усі поруч (5 м), і ви теж, б'ють на {percent} сильніше",
                _ => "",
            };
        }
    }
}
