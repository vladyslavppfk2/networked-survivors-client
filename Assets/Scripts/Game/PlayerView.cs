using Survivors.Protocol;
using UnityEngine;
using UnityEngine.Serialization;

namespace Survivors
{
    /// <summary>
    /// Один гравець на екрані: персонаж, зброя, тінь, аура, ім'я і смужка здоров'я (для товаришів).
    /// Вигляд — у префабах Prefabs/Players: спільне в Player, а Knight, Elf, Wizard і Dwarf — його варіанти.
    /// </summary>
    public sealed class PlayerView : MonoBehaviour
    {
        [Header("Спрайти")]
        [SerializeField] private Sprite[] idle;
        [SerializeField] private Sprite[] run;
        [SerializeField] private Sprite downed;
        [SerializeField] private Sprite dead;
        [SerializeField] private float framesPerSecond = 8;
        [FormerlySerializedAs("bowDistance")]
        [SerializeField] private float weaponDistance = 0.6f;
        [Tooltip("Кут, під яким зброю намальовано у файлі: 90 — вістрям угору, 0 — праворуч")]
        [SerializeField] private float weaponAngle;

        [Header("Частини префаба")]
        [SerializeField] private SpriteRenderer body;
        [FormerlySerializedAs("bow")]
        [SerializeField] private SpriteRenderer weapon;
        [SerializeField] private SpriteRenderer ring;
        [SerializeField] private Transform aura;
        [SerializeField] private GameObject teammateInfo;
        [SerializeField] private Transform health;
        [SerializeField] private TextMesh label;

        private Vector3 bodyPosition, healthPosition, healthScale;
        private const float SwingSeconds = 0.18f;
        /// <summary>Вужчу дугу показуємо як випад уперед (спис), ширшу — як змах.</summary>
        private const float ThrustBelow = 0.6f;

        private float flashUntil;
        private float swingStart = -1;
        private int swingSide = 1;
        private float swingHalfArc;

        private void Awake()
        {
            bodyPosition = body.transform.localPosition;
            healthPosition = health.localPosition;
            healthScale = health.localScale;
        }

        /// <summary>Колір — за номером гравця в матчі, бо герої можуть повторюватися.</summary>
        public void SetColor(Color color)
        {
            label.color = color;
            health.GetComponent<SpriteRenderer>().color = color;
            ring.color = new Color(color.r, color.g, color.b, ring.color.a);
        }

        /// <summary>Куплена зброя замість звичайної. Намальована під тим самим кутом, що й зброя з префаба.</summary>
        public void SetWeapon(Sprite sprite) => weapon.sprite = sprite;

        /// <summary>Змах зброєю: щоразу в інший бік, щоб удари не зливалися.</summary>
        /// <param name="halfArc">половина дуги, в якій б'є сервер, рад</param>
        public void Swing(float halfArc)
        {
            swingHalfArc = halfArc;
            swingStart = Time.time;
            swingSide = -swingSide;
        }

        public void Flash() => flashUntil = Time.time + 0.12f;

        /// <param name="teammateName">null — це ми: своє здоров'я видно на HUD, тож підпису й смужки не треба.</param>
        public void Show(in PlayerState s, Vector2 position, bool moving, float aim, int auraLevel, string teammateName)
        {
            gameObject.SetActive(true);
            transform.position = position;
            bool alive = s.State == PlayerState.Alive, lying = s.State == PlayerState.Downed;

            // Анімації падіння в наборі немає: лежачий — кадр удару, повернутий на бік, загиблий — череп.
            Sprite[] frames = moving ? run : idle;
            body.sprite = alive ? frames[(int)(Time.time * framesPerSecond) % frames.Length] : lying ? downed : dead;
            body.transform.localPosition = bodyPosition + new Vector3(lying ? 0.6f : 0, 0);
            body.transform.localRotation = Quaternion.Euler(0, 0, lying ? 90 : 0);
            body.flipX = alive && Mathf.Cos(aim) < 0;
            body.color = Time.time < flashUntil ? new Color(1f, 0.4f, 0.4f) : alive ? Color.white : new Color(0.7f, 0.7f, 0.7f);
            body.sortingOrder = SortByY.Order(position.y + bodyPosition.y);

            float swing = (Time.time - swingStart) / SwingSeconds;
            float weaponAim = aim, distance = weaponDistance;
            if (swingStart >= 0 && swing < 1)
            {
                if (swingHalfArc < ThrustBelow) distance += 1.6f * Mathf.Sin(swing * Mathf.PI);
                else weaponAim += Mathf.Lerp(-swingHalfArc, swingHalfArc, Mathf.SmoothStep(0, 1, swing)) * swingSide;
            }
            weapon.enabled = alive;
            weapon.transform.localPosition = ArenaView.Direction(weaponAim) * distance;
            weapon.transform.localRotation = Quaternion.Euler(0, 0, weaponAim * Mathf.Rad2Deg - weaponAngle);
            weapon.sortingOrder = body.sortingOrder + (Mathf.Sin(aim) > 0 ? -1 : 1);

            aura.gameObject.SetActive(alive && auraLevel > 0);
            float diameter = 2 * (2f + 0.3f * (auraLevel - 1)); // Weapon.auraRadius на сервері
            aura.localScale = new Vector3(diameter, diameter, 1);

            bool teammate = teammateName != null;
            teammateInfo.SetActive(teammate);
            if (!teammate) return;
            label.text = alive ? teammateName : lying ? teammateName + " — підніміть!" : teammateName + " (загинув)";
            // Смужка коротшає праворуч, лівий край стоїть на місці.
            float fraction = alive ? Mathf.Clamp01(s.Hp / (float)Mathf.Max(1, s.MaxHp)) : 0;
            health.localScale = new Vector3(healthScale.x * fraction, healthScale.y, 1);
            health.localPosition = healthPosition + new Vector3(healthScale.x * (fraction - 1) / 2, 0);
        }
    }
}
