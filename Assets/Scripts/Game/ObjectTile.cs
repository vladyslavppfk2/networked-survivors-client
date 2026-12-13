using UnityEngine;
using UnityEngine.Tilemaps;

namespace Survivors
{
    /// <summary>
    /// Перешкода на одну клітинку, вища за неї (ящик). У редакторі це звичайний тайл, а в грі на його місці
    /// стоїть префаб: лише окремий об'єкт може бути то перед персонажем, то за ним (SortByY).
    /// </summary>
    [CreateAssetMenu(menuName = "Survivors/Object tile")]
    public sealed class ObjectTile : TileBase
    {
        [SerializeField] private Sprite sprite;
        [SerializeField] private GameObject prefab;

        private Vector3 Offset => new Vector3(0, (sprite.bounds.size.y - 1) / 2); // стоїть на нижньому краї клітинки

        public override void GetTileData(Vector3Int position, ITilemap tilemap, ref TileData data)
        {
            data.sprite = Application.isPlaying ? null : sprite;
            data.gameObject = prefab;
            data.color = Color.white;
            data.transform = Matrix4x4.Translate(Offset);
            data.flags = TileFlags.LockAll | TileFlags.InstantiateGameObjectRuntimeOnly;
            data.colliderType = Tile.ColliderType.None;
        }

        public override bool StartUp(Vector3Int position, ITilemap tilemap, GameObject go)
        {
            if (go != null)
                go.transform.SetPositionAndRotation(
                    new Vector3(position.x + 0.5f, position.y + 0.5f) + Offset, Quaternion.identity);
            return true;
        }
    }
}
