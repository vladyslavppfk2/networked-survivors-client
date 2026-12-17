using System.Collections.Generic;
using Survivors.Protocol;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Малює матч: гравців, ворогів, снаряди, кристали й ефекти. Лише читає MatchClient — жодних ігрових
    /// рішень тут немає. Висить на об'єкті Arena у сцені; підлога, стіни й місця сундуків — його дочірні
    /// Tilemap-и, їх редагують пензлем (після змін у стінах — меню Survivors → Export map). Вигляд персонажів — у префабах, призначених нижче в інспекторі.
    /// </summary>
    public sealed class ArenaView : MonoBehaviour
    {
        private const int LayerEffects = 30000;
        /// <summary>Дальність і половина дуги, з якими намальовано slash_arc; для іншої зброї він розтягується.</summary>
        private const float SlashReach = 2.8f, SlashHalfArc = 65 * Mathf.Deg2Rad;

        [Header("Порядок важливий: це коди із сервера")]
        [Tooltip("KNIGHT, ARCHER, MAGE, DWARF")]
        [SerializeField] private PlayerView[] playerPrefabs;
        [Tooltip("GRUNT, RUNNER, BRUTE, SWARMER")]
        [SerializeField] private EnemyView[] enemyPrefabs;
        [Tooltip("BOLT, NOVA, AXE")]
        [SerializeField] private ProjectileView[] projectilePrefabs;
        [Tooltip("Малий і великий кристал досвіду")]
        [SerializeField] private SpriteRenderer[] pickupPrefabs;
        [SerializeField] private ChestView chestPrefab;

        [Header("Карта")]
        [Tooltip("Стіни й ящики всередині арени. Сервер може грати і без них")]
        [SerializeField] private GameObject obstacles;
        [Tooltip("Позначки місць для сундуків — видно лише в редакторі")]
        [SerializeField] private GameObject chestMarks;

        [Tooltip("Від центра до стіни, м. Має збігатися з сервером: межу руху визначає він")]
        [SerializeField] private float halfSize = 50;

        private MatchClient match;
        private Camera cam;
        private float nextOwnSwing;
        private Transform spawned; // усе, що з'явилося під час матчу; після нього видаляється разом
        private Pool<EnemyView> enemies;
        private Pool<ProjectileView> projectiles;
        private Pool<SpriteRenderer> pickups;
        private ChestView[] chests = System.Array.Empty<ChestView>();
        private readonly PlayerView[] players = new PlayerView[4];
        private readonly Dictionary<int, GameEvent> flyingProjectiles = new Dictionary<int, GameEvent>();
        private readonly Dictionary<int, float> flashUntil = new Dictionary<int, float>();
        private readonly List<Effect> effects = new List<Effect>();
        private readonly Stack<SpriteRenderer> freeEffects = new Stack<SpriteRenderer>();
        private readonly Stack<TextMesh> freeTexts = new Stack<TextMesh>();

        public int VisibleEnemies { get; private set; }
        public bool Playing => match != null;

        private void Awake() => chestMarks.SetActive(false);

        public void Begin(MatchClient newMatch, Camera matchCamera)
        {
            match = newMatch;
            cam = matchCamera;
            spawned = new GameObject("Spawned").transform;
            spawned.SetParent(transform, false);
            enemies = new Pool<EnemyView>(spawned, enemyPrefabs);
            projectiles = new Pool<ProjectileView>(spawned, projectilePrefabs);
            pickups = new Pool<SpriteRenderer>(spawned, pickupPrefabs);
            match.EventHappened += OnEvent;
            match.ChestOpened += OnChestOpened;
            obstacles.SetActive(match.Map.HasWalls);
            chests = new ChestView[match.Map.Chests.Length];
            for (int i = 0; i < chests.Length; i++)
            {
                (float x, float y) = match.Map.Chests[i];
                chests[i] = Instantiate(chestPrefab, new Vector3(x, y), Quaternion.identity, spawned);
                chests[i].gameObject.SetActive(false);
            }
            if (!Mathf.Approximately(match.Map.HalfSize, halfSize))
                Debug.LogWarning($"Арена в сцені ±{halfSize} м, а на сервері ±{match.Map.HalfSize} м: стіни не на межі руху");
        }

        public void End()
        {
            if (!Playing) return;
            match.EventHappened -= OnEvent;
            match.ChestOpened -= OnChestOpened;
            obstacles.SetActive(true);
            chests = System.Array.Empty<ChestView>();
            match = null;
            Destroy(spawned.gameObject);
            System.Array.Clear(players, 0, players.Length);
            flyingProjectiles.Clear();
            flashUntil.Clear();
            effects.Clear();
            freeEffects.Clear();
            freeTexts.Clear();
            VisibleEnemies = 0;
            nextOwnSwing = 0;
        }

        /// <summary>Викликає App після оновлення матчу, щоб кадр завжди показував щойно пораховане.</summary>
        public void Render()
        {
            if (match.From == null) return;
            DrawEnemies();
            DrawProjectiles();
            DrawPickups();
            DrawPlayers();
            DrawChests();
            DrawEffects();
            MoveCamera();
        }

        // ------------------------------------------------------------------------------------
        // Сутності
        // ------------------------------------------------------------------------------------

        private void DrawEnemies()
        {
            EntityTable from = match.From.Enemies, to = match.To.Enemies;
            SnapshotFormat f = match.From.Format;
            VisibleEnemies = from.Count;
            enemies.Begin();
            for (int i = 0, j = 0; i < from.Count; i++)
            {
                int slot = from.Slot(i);
                Vector2 position = Interpolate(from, to, i, ref j, f);
                bool flash = flashUntil.TryGetValue(slot, out float until) && Time.time < until;
                // Зсув за номером слота, щоб натовп не крокував «в ногу».
                enemies.Take(from.Tag(i), slot).Show(position, from.HeadingRadians(i, f), Time.time + slot * 0.37f, flash);
            }
            enemies.End();
        }

        private void DrawProjectiles()
        {
            projectiles.Begin();
            SnapshotFormat f = match.From.Format;
            if (f.ProjectileEvents)
            {
                // Сервер повідомив лише про постріл. Снаряд летить по прямій, тож далі ведемо його самі.
                foreach (GameEvent p in flyingProjectiles.Values)
                {
                    float angle = InputCommand.AimToRadians(p.Aim);
                    float flightTime = Mathf.Max(0, match.RenderTick - p.SpawnTick) * match.TickDt;
                    ProjectileView view = projectiles.Take(p.Archetype, p.Slot);
                    view.Show(new Vector2(p.X, p.Y) + Direction(angle) * (view.ServerSpeed * flightTime), angle);
                }
            }
            else
            {
                EntityTable from = match.From.Projectiles, to = match.To.Projectiles;
                for (int i = 0, j = 0; i < from.Count; i++)
                    projectiles.Take(from.Tag(i), from.Slot(i)).Show(Interpolate(from, to, i, ref j, f), from.HeadingRadians(i, f));
            }
            projectiles.End();
        }

        private void DrawPickups()
        {
            EntityTable table = match.From.Pickups;
            SnapshotFormat f = match.From.Format;
            pickups.Begin();
            for (int i = 0; i < table.Count; i++)
            {
                float bob = Mathf.Sin(Time.time * 4 + table.Slot(i)) * 0.06f;
                pickups.Take(table.Tag(i) >= 5 ? 1 : 0, table.Slot(i)).transform.position =
                    new Vector3(table.PosX(i, f), table.PosY(i, f) + bob);
            }
            pickups.End();
        }

        private void DrawPlayers()
        {
            for (int index = 0; index < players.Length; index++)
            {
                PlayerState? a = MatchClient.FindPlayer(match.From, index), b = MatchClient.FindPlayer(match.To, index);
                bool mine = index == match.MyIndex;
                if (mine) a = match.Me; // про себе — найсвіжіше, а не те, що було 100 мс тому
                int hero = match.Heroes[index];
                PlayerJoined joined = match.Joined[index];
                if (!(a is { } state) || hero < 0)
                {
                    if (players[index] != null) players[index].gameObject.SetActive(false);
                    continue;
                }
                Vector2 position = new Vector2(state.X, state.Y);
                if (mine) position = match.MyPosition;
                else if (b is { } next) position = Vector2.Lerp(position, new Vector2(next.X, next.Y), match.Blend);
                bool moving = mine ? match.MyMoving : state.VelX * state.VelX + state.VelY * state.VelY > 0.01f;
                float aim = mine ? App.AimAngle : InputCommand.AimToRadians(state.Aim);

                if (players[index] == null)
                {
                    players[index] = Instantiate(playerPrefabs[Mathf.Min(hero, playerPrefabs.Length - 1)], spawned);
                    players[index].SetColor(Looks.PlayerColors[index]);
                    if (Gears.ById(joined.Weapon) is { } bought) players[index].SetWeapon(Sprites.Get(bought.Icon));
                }
                if (mine && joined.WeaponHalfArc > 0 && match.MyFiring && Time.time >= nextOwnSwing)
                {
                    nextOwnSwing = Time.time + joined.WeaponCooldown * (1 - 0.08f * match.UpgradeLevel(index, UpgradeInfo.Haste));
                    Swing(index, position, aim);
                }
                players[index].Show(state, position, moving, aim, match.UpgradeLevel(index, UpgradeInfo.Aura),
                    mine ? null : match.Names[index]);
            }
        }

        private void DrawChests()
        {
            for (int i = 0; i < chests.Length; i++)
            {
                if ((match.ChestMask >> i & 1) == 0)
                {
                    chests[i].ShowAbsent();
                    continue;
                }
                bool near = false;
                for (int p = 0; p < players.Length && !near; p++)
                    near = MatchClient.FindPlayer(match.From, p) is { State: PlayerState.Alive }
                           && PlayerPosition(p, out Vector2 at) && chests[i].Near(at);
                chests[i].ShowClosed(near);
            }
        }

        private void OnChestOpened(ChestOpened e)
        {
            if (e.Spot >= chests.Length) return;
            chests[e.Spot].Open();
            Vector2 position = chests[e.Spot].transform.position;
            AddText("+" + e.Gold, position, new Color(1f, 0.8f, 0.2f), 1.6f);
            AddEffect("shape_ring", position, Vector3.one, new Color(1f, 0.85f, 0.4f), 0.5f, 3f);
        }

        /// <summary>
        /// Позиція сутності між двома снапшотами. Обидві таблиці впорядковані за слотом, тому
        /// покажчик j лише рухається вперед. Якщо сутності в наступному снапшоті немає — стоїть на місці.
        /// </summary>
        private Vector2 Interpolate(EntityTable from, EntityTable to, int i, ref int j, SnapshotFormat f)
        {
            var a = new Vector2(from.PosX(i, f), from.PosY(i, f));
            while (j < to.Count && to.Slot(j) < from.Slot(i)) j++;
            if (j >= to.Count || to.Slot(j) != from.Slot(i) || to.Generation(j) != from.Generation(i)) return a;
            return Vector2.Lerp(a, new Vector2(to.PosX(j, f), to.PosY(j, f)), match.Blend);
        }

        // ------------------------------------------------------------------------------------
        // Ефекти
        // ------------------------------------------------------------------------------------

        private struct Effect
        {
            public SpriteRenderer Sprite;
            public TextMesh Text;
            public Vector2 Position;
            public Vector3 Scale;
            public Color Color;
            public float Start, Duration, Grow, Rise;
        }

        private void OnEvent(GameEvent e)
        {
            switch (e.Type)
            {
                case GameEventType.ProjectileSpawn:
                    flyingProjectiles[e.Slot] = e;
                    Sound.Play(e.Archetype switch { 0 => "arrow", 2 => "axe", _ => "knives" }, Loudness(e.PlayerIndex) * 0.6f);
                    break;
                case GameEventType.ProjectileDespawn:
                    flyingProjectiles.Remove(e.Slot);
                    break;
                case GameEventType.Hit:
                    if (e.TargetIsPlayer)
                    {
                        if (e.Slot < players.Length && players[e.Slot] != null) players[e.Slot].Flash();
                        if (e.Slot == match.MyIndex) Sound.Play("hurt", 0.8f);
                    }
                    else if (FindEnemy(e.Slot, out Vector2 hit, out _))
                    {
                        Sound.Play("hit", 0.3f, 0.15f);
                        flashUntil[e.Slot] = Time.time + 0.1f;
                        AddText(e.Damage.ToString(), hit, e.Crit ? new Color(1f, 0.8f, 0.2f) : Color.white, e.Crit ? 1.4f : 1f);
                    }
                    break;
                case GameEventType.EnemyKilled:
                    Sound.Play("enemy_die", Loudness(e.PlayerIndex) * 0.5f, 0.15f);
                    if (FindEnemy(e.Slot, out Vector2 died, out float radius))
                        AddEffect("shape_circle", died, Vector3.one * radius * 2, new Color(0.85f, 0.8f, 0.75f, 0.8f), 0.25f, 1f);
                    break;
                case GameEventType.PlayerDowned:
                    Sound.Play("downed", 0.8f);
                    break;
                case GameEventType.PlayerRevived:
                    Sound.Play("revive", 0.7f);
                    if (PlayerPosition(e.PlayerIndex, out Vector2 revived))
                        AddEffect("shape_ring", revived, Vector3.one, new Color(0.5f, 1f, 0.6f), 0.5f, 3f);
                    break;
                case GameEventType.Hitscan:
                    Sound.Play("beam", Loudness(e.PlayerIndex) * 0.35f);
                    if (PlayerPosition(e.PlayerIndex, out Vector2 origin)) AddLaser(origin, e);
                    break;
                case GameEventType.MeleeSwing:
                    // Свій змах уже показано в мить натискання: чекати на сервер — і меч здавався б ватяним.
                    if (e.PlayerIndex != match.MyIndex && PlayerPosition(e.PlayerIndex, out Vector2 attacker))
                        Swing(e.PlayerIndex, attacker, InputCommand.AimToRadians(e.Aim));
                    break;
            }
        }

        private void Swing(int index, Vector2 position, float aim)
        {
            float reach = match.Joined[index].WeaponReach, halfArc = match.Joined[index].WeaponHalfArc;
            players[index].Swing(halfArc);
            Sound.Play("swing", Loudness(index) * 0.7f);
            float length = reach / SlashReach;
            float breadth = length * Mathf.Sin(Mathf.Min(halfArc, Mathf.PI / 2)) / Mathf.Sin(SlashHalfArc);
            AddEffect("slash_arc", position, new Vector3(length, breadth, 1), new Color(1f, 1f, 1f, 0.55f), 0.18f, 0)
                .transform.rotation = Quaternion.Euler(0, 0, aim * Mathf.Rad2Deg);
        }

        /// <summary>Свої удари гучніші за чужі: інакше вчотирьох не розібрати, де твій.</summary>
        private float Loudness(int playerIndex) => playerIndex == match.MyIndex ? 1f : 0.45f;

        private void AddLaser(Vector2 origin, GameEvent e)
        {
            Color beam = Gears.ById(match.Joined[e.PlayerIndex].Weapon)?.Beam ?? Gears.RedBeam;
            beam.a = 0.6f;
            float angle = InputCommand.AimToRadians(e.Aim);
            Vector2 middle = origin + Direction(angle) * (e.Length / 2);
            Quaternion rotation = Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg);
            AddEffect("shape_square", middle, new Vector3(e.Length, 0.25f, 1), beam, 0.15f, 0)
                .transform.rotation = rotation;
            AddEffect("shape_square", middle, new Vector3(e.Length, 0.08f, 1), new Color(1f, 0.95f, 0.85f), 0.15f, 0)
                .transform.rotation = rotation;
        }

        private SpriteRenderer AddEffect(string sprite, Vector2 position, Vector3 scale, Color color, float duration, float grow)
        {
            SpriteRenderer r = freeEffects.Count > 0 ? freeEffects.Pop() : new GameObject("Effect").AddComponent<SpriteRenderer>();
            r.transform.SetParent(spawned);
            r.gameObject.SetActive(true);
            r.sprite = Sprites.Get(sprite);
            r.sortingOrder = LayerEffects;
            r.transform.rotation = Quaternion.identity;
            effects.Add(new Effect
            {
                Sprite = r, Position = position, Scale = scale, Color = color, Start = Time.time, Duration = duration, Grow = grow,
            });
            return r;
        }

        private void AddText(string text, Vector2 position, Color color, float size)
        {
            TextMesh mesh = freeTexts.Count > 0 ? freeTexts.Pop() : NewText(spawned);
            mesh.gameObject.SetActive(true);
            mesh.text = text;
            effects.Add(new Effect
            {
                Text = mesh, Position = position + new Vector2(Random.Range(-0.2f, 0.2f), 0.5f), Scale = Vector3.one * size,
                Color = color, Start = Time.time, Duration = 0.5f, Rise = 1f,
            });
        }

        private void DrawEffects()
        {
            for (int i = effects.Count - 1; i >= 0; i--)
            {
                Effect e = effects[i];
                float t = (Time.time - e.Start) / e.Duration;
                Transform target = e.Sprite != null ? e.Sprite.transform : e.Text.transform;
                if (t >= 1)
                {
                    target.gameObject.SetActive(false);
                    if (e.Sprite != null) freeEffects.Push(e.Sprite);
                    else freeTexts.Push(e.Text);
                    effects[i] = effects[effects.Count - 1];
                    effects.RemoveAt(effects.Count - 1);
                    continue;
                }
                target.position = e.Position + Vector2.up * (e.Rise * t);
                target.localScale = e.Scale * (1 + e.Grow * t);
                Color color = e.Color;
                color.a *= 1 - t;
                if (e.Sprite != null) e.Sprite.color = color;
                else e.Text.color = color;
            }
        }

        private bool FindEnemy(int slot, out Vector2 position, out float radius)
        {
            // Вбитого ворога в новому снапшоті вже немає — шукаємо в обох.
            foreach (Snapshot s in new[] { match.From, match.To })
            {
                EntityTable t = s.Enemies;
                for (int i = 0; i < t.Count; i++)
                {
                    if (t.Slot(i) != slot) continue;
                    position = new Vector2(t.PosX(i, s.Format), t.PosY(i, s.Format));
                    radius = enemyPrefabs[Mathf.Min(t.Tag(i), enemyPrefabs.Length - 1)].Radius;
                    return true;
                }
            }
            position = default;
            radius = 0;
            return false;
        }

        private bool PlayerPosition(int index, out Vector2 position)
        {
            bool exists = index < players.Length && players[index] != null;
            position = exists ? (Vector2)players[index].transform.position : default;
            return exists;
        }

        // ------------------------------------------------------------------------------------
        // Камера
        // ------------------------------------------------------------------------------------

        private void MoveCamera()
        {
            // Масштаб — ціле число екранних пікселів на піксель спрайта, інакше пікселі «пливуть».
            int scale = Mathf.Max(1, Mathf.RoundToInt(Screen.height / (17f * 16f)));
            cam.orthographicSize = Screen.height / (2f * 16f * scale);
            cam.transform.position = new Vector3(match.MyPosition.x, match.MyPosition.y, -10);
        }

        // ------------------------------------------------------------------------------------

        public static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        private static TextMesh NewText(Transform parent)
        {
            var mesh = new GameObject("Damage").AddComponent<TextMesh>();
            mesh.transform.SetParent(parent);
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.fontSize = 48;
            mesh.characterSize = 0.1f;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.fontStyle = FontStyle.Bold;
            var renderer = mesh.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mesh.font.material;
            renderer.sortingOrder = LayerEffects + 1;
            return mesh;
        }

        /// <summary>
        /// Екземпляри префабів за типом і слотом сутності: той самий ворог завжди малюється тим самим
        /// об'єктом, а зниклі ховаються і чекають на наступного, замість створюватися щоразу заново.
        /// </summary>
        private sealed class Pool<T> where T : Component
        {
            private sealed class Item
            {
                public T View;
                public int Frame;
            }

            private readonly Transform parent;
            private readonly T[] prefabs;
            private readonly Dictionary<(int type, int slot), Item> items = new Dictionary<(int, int), Item>();
            private int frame;

            public Pool(Transform parent, T[] prefabs)
            {
                this.parent = parent;
                this.prefabs = prefabs;
            }

            public void Begin() => frame++;

            public T Take(int type, int slot)
            {
                type = Mathf.Min(type, prefabs.Length - 1);
                if (!items.TryGetValue((type, slot), out Item item))
                    items[(type, slot)] = item = new Item { View = Instantiate(prefabs[type], parent) };
                else if (item.Frame != frame - 1)
                    item.View.gameObject.SetActive(true);
                item.Frame = frame;
                return item.View;
            }

            /// <summary>Ховає все, чого в цьому кадрі вже немає.</summary>
            public void End()
            {
                foreach (Item item in items.Values)
                    if (item.Frame == frame - 1) item.View.gameObject.SetActive(false);
            }
        }
    }
}
