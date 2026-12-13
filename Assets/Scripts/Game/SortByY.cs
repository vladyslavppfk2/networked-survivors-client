using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Хто нижче на екрані, той ближче до камери і перекриває інших. Додайте на декорацію в сцені
    /// (колону, ящик) — і персонажі ходитимуть перед нею і за нею. Працює і в редакторі.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class SortByY : MonoBehaviour
    {
        private void OnEnable() => Apply();

        private void Update()
        {
            if (transform.hasChanged) Apply();
        }

        private void Apply()
        {
            var r = GetComponent<SpriteRenderer>();
            r.sortingOrder = Order(r.bounds.min.y); // порівнюємо «ноги», а не центри
            transform.hasChanged = false;
        }

        /// <summary>Крок 4 лишає місце для частин одного персонажа: лук перед тілом або за ним.</summary>
        public static int Order(float feetY) => -Mathf.RoundToInt(feetY * 16) * 4;
    }
}
