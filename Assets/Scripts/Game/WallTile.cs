using UnityEngine;
using UnityEngine.Tilemaps;

namespace Survivors
{
    /// <summary>
    /// Стіна, яка сама підбирає вигляд за сусідами: нижній ряд — цегла, решта — верх стіни зі світлою
    /// крайкою там, де вона межує з підлогою. Тому стіни малюють одним пензлем.
    /// </summary>
    [CreateAssetMenu(menuName = "Survivors/Wall tile")]
    public sealed class WallTile : TileBase
    {
        [Tooltip("Цегла; перша трапляється найчастіше")]
        [SerializeField] private Sprite[] faces;
        [Tooltip("Верх стіни: номер = 1 (підлога зверху) + 2 (праворуч) + 4 (ліворуч)")]
        [SerializeField] private Sprite[] tops;

        public override void RefreshTile(Vector3Int position, ITilemap tilemap)
        {
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    tilemap.RefreshTile(position + new Vector3Int(x, y, 0));
        }

        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData data)
        {
            data.color = Color.white;
            data.transform = Matrix4x4.identity;
            data.colliderType = Tile.ColliderType.None;
            if (!IsWall(position, tilemap, 0, -1))
            {
                // Від клітинки, а не випадково: інакше стіна «мерехтіла» б під час кожного редагування.
                int roll = Mathf.Abs(position.x * 7919 + position.y * 104729) % 12;
                data.sprite = faces[roll < faces.Length ? roll : 0];
                return;
            }
            int edges = (IsWall(position, tilemap, 0, 1) ? 0 : 1) + (IsWall(position, tilemap, 1, 0) ? 0 : 2)
                        + (IsWall(position, tilemap, -1, 0) ? 0 : 4);
            data.sprite = tops[edges];
        }

        private static bool IsWall(Vector3Int position, ITilemap tilemap, int x, int y) =>
            tilemap.GetTile(position + new Vector3Int(x, y, 0)) is WallTile;
    }
}
