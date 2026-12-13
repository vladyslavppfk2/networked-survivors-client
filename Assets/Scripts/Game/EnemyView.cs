using UnityEngine;

namespace Survivors
{
    /// <summary>Один ворог на екрані. Вигляд — у префабах Prefabs/Enemies, варіантах спільного Enemy.</summary>
    public sealed class EnemyView : MonoBehaviour
    {
        [SerializeField] private Sprite[] run;
        [SerializeField] private float framesPerSecond = 8;
        [Tooltip("Радіус зіткнення на сервері, м. Тут — лише для розміру ефекту смерті")]
        [SerializeField] private float radius = 0.45f;
        [SerializeField] private SpriteRenderer body;

        public float Radius => radius;

        public void Show(Vector2 position, float heading, float animationTime, bool flash)
        {
            transform.position = position;
            body.sprite = run[(int)(animationTime * framesPerSecond) % run.Length];
            body.flipX = Mathf.Cos(heading) < 0;
            body.color = flash ? new Color(1f, 0.45f, 0.45f) : Color.white;
            body.sortingOrder = SortByY.Order(body.transform.position.y);
        }
    }
}
