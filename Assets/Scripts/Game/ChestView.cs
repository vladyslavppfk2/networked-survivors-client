using UnityEngine;

namespace Survivors
{
    /// <summary>Сундук: закритий, зі смужкою відкривання, а після відкриття ще трохи стоїть порожнім.</summary>
    public sealed class ChestView : MonoBehaviour
    {
        // Ці числа лише для смужки. Коли сундук справді відкрито, вирішує сервер (Chests.java).
        private const float OpenRadius = 1.5f, OpenSeconds = 2, EmptySeconds = 1.5f;

        [SerializeField] private Sprite closed;
        [SerializeField] private Sprite opened;
        [SerializeField] private SpriteRenderer body;
        [SerializeField] private GameObject bar;
        [SerializeField] private Transform fill;

        private float progress, fillWidth;
        private float hideAt = -1;

        private void Awake() => fillWidth = fill.localScale.x;

        public bool Near(Vector2 player) =>
            ((Vector2)transform.position - player).sqrMagnitude <= OpenRadius * OpenRadius;

        public void ShowClosed(bool someoneNear)
        {
            gameObject.SetActive(true);
            hideAt = -1;
            body.sprite = closed;
            progress = Mathf.Clamp01(progress + (someoneNear ? 1 : -1) * Time.deltaTime / OpenSeconds);
            bar.SetActive(progress > 0);
            fill.localScale = new Vector3(fillWidth * progress, fill.localScale.y, 1);
            fill.localPosition = new Vector3(fillWidth * (progress - 1) / 2, 0);
        }

        public void Open()
        {
            body.sprite = opened;
            bar.SetActive(false);
            progress = 0;
            hideAt = Time.time + EmptySeconds;
        }

        /// <summary>Сундука тут уже (або ще) немає.</summary>
        public void ShowAbsent()
        {
            progress = 0;
            if (Time.time >= hideAt) gameObject.SetActive(false);
        }
    }
}
