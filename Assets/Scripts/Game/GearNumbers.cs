using System;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Числа зброї й амулетів для магазину — копія shared-protocol/test-vectors/gear-stats.json
    /// із сервера (Resources/gear-stats.json). Гравець бачить «удар 30 замість 18», а не лише слова.
    /// </summary>
    [Serializable]
    public sealed class GearNumbers
    {
        [Serializable]
        public sealed class WeaponNumbers
        {
            public string code, kind;
            public float damage, cooldown, reach, knockback;
            public int pierce, shots, arcDegrees;

            /// <summary>Шкода за секунду по одному ворогу: так зброю найпростіше порівняти.</summary>
            public float PerSecond => damage * shots / cooldown;
        }

        /// <summary>Промінь, що пробиває стільки, б'є всіх на шляху (EVERYONE у WeaponStats.java).</summary>
        private const int Everyone = 100;

        [Serializable]
        public sealed class HeroNumbers
        {
            public string code;
            public int maxHp;
            public float moveSpeed;
        }

        [Serializable]
        public sealed class TalentNode
        {
            public string effect;
            public float value;
            public int cost;
        }

        [Serializable]
        public sealed class TalentTree
        {
            public string hero;
            public TalentNode[] nodes;
        }

        public HeroNumbers[] heroes;
        public TalentTree[] talents;
        public int talentMaxLevel, talentExperienceStep;
        public WeaponNumbers[] weapons;
        public float guardianHpBonus, windSpeedBonus, magnetRadiusBonus, basePickupRadius, dragonHeartHeal, reviveSeconds;
        public int medicReviveSpeed;

        private static GearNumbers loaded;

        public static GearNumbers Get => loaded ??= JsonUtility.FromJson<GearNumbers>(Resources.Load<TextAsset>("gear-stats").text);

        /// <returns>null для героя новішого сервера</returns>
        public HeroNumbers Hero(string code) => Array.Find(heroes, h => h.code == code);

        /// <returns>null для героя новішого сервера</returns>
        public TalentTree Tree(string hero) => Array.Find(talents, t => t.hero == hero);

        /// <returns>null для зброї новішого сервера</returns>
        public WeaponNumbers Weapon(string code) => Array.Find(weapons, w => w.code == code);

        /// <summary>
        /// Характеристики зброї рядками. Якщо передано звичайну зброю героя, кожне число
        /// порівнюється з нею: зелене — краще, червоне — гірше.
        /// </summary>
        public string Describe(string code, string baseCode, string baseTitle)
        {
            WeaponNumbers w = Weapon(code);
            if (w == null) return "";
            WeaponNumbers b = baseCode == null ? null : Weapon(baseCode);
            string than = baseTitle?.ToLower();
            var text = new StringBuilder();

            string hit = w.shots > 1 ? $"{w.shots} × {Number(w.damage)}" : Number(w.damage);
            Line(text, "Удар", hit, w.damage * w.shots, b?.damage * b?.shots, b == null ? null : Number(b.damage * b.shots), than, true);
            Line(text, "Перезарядка", Number(w.cooldown) + " с", w.cooldown, b?.cooldown, b == null ? null : Number(b.cooldown) + " с", than, false);
            Line(text, "Дальність", Number(w.reach) + " м", w.reach, b?.reach, b == null ? null : Number(b.reach) + " м", than, true);
            if (w.kind == "melee")
                Line(text, "Кут удару", w.arcDegrees + "°", w.arcDegrees, b?.arcDegrees, b == null ? null : b.arcDegrees + "°", than, true);
            else if (w.pierce >= Everyone)
                text.Append("Пробиває: <color=#8fe08f>усіх на шляху</color>\n");
            else if (w.pierce > 1 || (b != null && b.pierce > 1))
                Line(text, "Пробиває", Enemies(w.pierce), w.pierce, b?.pierce, b == null ? null : b.pierce.ToString(), than, true);
            return text.ToString().TrimEnd('\n');
        }

        public string DescribeAmulet(string code) => code switch
        {
            "MAGNET_AMULET" => $"Кристали досвіду притягуються з {Number(basePickupRadius + magnetRadiusBonus)} м, а не з {Number(basePickupRadius)} м",
            "MEDIC_AMULET" => $"Ви піднімаєте товаришів за {Number(reviveSeconds / medicReviveSpeed)} с замість {Number(reviveSeconds)} с",
            "DRAGON_HEART" => $"На початку кожної хвилі повертає {Percent(dragonHeartHeal)} здоров'я",
            "GUARDIAN_AMULET" => $"+{Percent(guardianHpBonus)} до максимального здоров'я",
            "WIND_AMULET" => $"+{Percent(windSpeedBonus)} до швидкості бігу",
            _ => "",
        };

        private static void Line(StringBuilder text, string name, string value, float mine, float? other, string otherText,
            string than, bool moreIsBetter)
        {
            text.Append(name).Append(": ");
            if (other == null || Mathf.Approximately(mine, other.Value))
            {
                text.Append(value).Append('\n');
                return;
            }
            bool better = moreIsBetter ? mine > other.Value : mine < other.Value;
            text.Append(better ? "<color=#8fe08f>" : "<color=#f08f80>").Append(value).Append("</color>")
                .Append(" <color=#a8a0a8>(").Append(than).Append(": ").Append(otherText).Append(")</color>\n");
        }

        private static string Enemies(int n) => n + (n % 10 == 1 && n != 11 ? " ворога" : " ворогів");

        public static string Number(float value) => value.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ',');

        private static string Percent(float fraction) => Mathf.RoundToInt(fraction * 100) + " %";
    }
}
