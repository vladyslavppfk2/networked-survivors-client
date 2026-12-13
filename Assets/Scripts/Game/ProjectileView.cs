using UnityEngine;

namespace Survivors
{
    /// <summary>Снаряд: стріла летить вістрям уперед, сокира обертається.</summary>
    public sealed class ProjectileView : MonoBehaviour
    {
        [Tooltip("Швидкість на сервері, м/с. Потрібна в режимі projectiles: events, де клієнт веде снаряд сам")]
        [SerializeField] private float serverSpeed = 18;
        [Tooltip("Кут, під яким спрайт намальовано у файлі: 90 — вістрям угору")]
        [SerializeField] private float spriteAngle = 90;
        [Tooltip("Обертання, градусів за секунду. 0 — дивиться, куди летить")]
        [SerializeField] private float spin;
        [SerializeField] private SpriteRenderer body;

        public float ServerSpeed => serverSpeed;

        public void Show(Vector2 position, float angle)
        {
            float degrees = spin != 0 ? Time.time * spin : angle * Mathf.Rad2Deg - spriteAngle;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, 0, degrees));
            body.sortingOrder = SortByY.Order(position.y - 1);
        }
    }
}
