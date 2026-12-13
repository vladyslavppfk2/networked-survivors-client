using Survivors.Protocol;
using UnityEngine;

namespace Survivors
{
    /// <summary>Карта в кутку: стіни, гравці й сундуки. На екран влізає лише невелика частина арени.</summary>
    public sealed class Minimap
    {
        private const float Size = 170;

        private GameMap map;
        private Texture2D picture;

        public void Draw(MatchClient match)
        {
            if (!match.Map.HasWalls) return; // на порожній арені орієнтуватися нема за чим
            if (map != match.Map) Paint(match.Map);

            var r = new Rect(16, Ui.Height - Size - 16, Size, Size);
            Ui.Fill(new Rect(r.x - 2, r.y - 2, Size + 4, Size + 4), new Color(0, 0, 0, 0.7f));
            GUI.color = new Color(1, 1, 1, 0.85f);
            GUI.DrawTexture(r, picture);
            GUI.color = Color.white;

            for (int i = 0; i < map.Chests.Length; i++)
                if ((match.ChestMask >> i & 1) != 0)
                    Dot(r, map.Chests[i].X, map.Chests[i].Y, 6, new Color(1f, 0.8f, 0.2f));
            for (int i = 0; i < Looks.PlayerColors.Length; i++)
            {
                bool mine = i == match.MyIndex;
                if (!(MatchClient.FindPlayer(match.Latest, i) is { } p)) continue;
                Vector2 at = mine ? match.MyPosition : new Vector2(p.X, p.Y);
                if (mine) Dot(r, at.x, at.y, 9, Color.white);
                Dot(r, at.x, at.y, 6, p.State == PlayerState.Alive ? Looks.PlayerColors[i] : Color.gray);
            }
        }

        private void Dot(Rect r, float x, float y, float size, Color color)
        {
            float u = (x + map.HalfSize) / map.Size, v = 1 - (y + map.HalfSize) / map.Size;
            Ui.Fill(new Rect(r.x + u * Size - size / 2, r.y + v * Size - size / 2, size, size), color);
        }

        private void Paint(GameMap newMap)
        {
            map = newMap;
            if (picture != null) Object.Destroy(picture);
            picture = new Texture2D(map.Size, map.Size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            var floor = new Color32(58, 47, 47, 255);
            var wall = new Color32(150, 120, 110, 255);
            var pixels = new Color32[map.Size * map.Size];
            for (int row = 0; row < map.Size; row++)
                for (int col = 0; col < map.Size; col++)
                    pixels[row * map.Size + col] = map.IsWall(col, row) ? wall : floor;
            picture.SetPixels32(pixels);
            picture.Apply();
        }
    }
}
