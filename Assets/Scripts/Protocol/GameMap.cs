using System;
using System.Collections.Generic;

namespace Survivors.Protocol
{
    /// <summary>
    /// Карта матчу: де стіни і де можуть стояти сундуки. Файл малюють у сцені й записують через меню
    /// Survivors → Export map; такий самий лежить на сервері. «#» — стіна, «.» — підлога, «C» — місце для
    /// сундука, перший рядок — північ.
    ///
    /// <para>Move мусить збігатися з Java GameMap до останнього біта — на ньому тримається prediction.
    /// Звідси явні (float), як і в PlayerMovement.</para>
    /// </summary>
    public sealed class GameMap
    {
        public const int MaxChestSpots = 32;
        private const int StartClearance = 4; // стільки клітинок навколо центру мають бути вільні
        private const float MaxStep = 0.25f;
        private const int MaxPushes = 4;
        private const float Skin = 1e-4f;

        public readonly int Size;
        public readonly float HalfSize;
        /// <summary>CRC32 рядків. Порівнюємо із серверним: інакше можна було б грати з невидимими стінами.</summary>
        public readonly int Hash;
        public readonly bool HasWalls;
        /// <summary>Центри клітинок, де може стояти сундук. Номер у масиві — номер місця в повідомленнях сервера.</summary>
        public readonly (float X, float Y)[] Chests;

        private readonly bool[] walls;

        private GameMap(int size, float halfSize, bool[] walls, (float, float)[] chests, int hash)
        {
            Size = size;
            HalfSize = halfSize;
            this.walls = walls;
            Chests = chests;
            Hash = hash;
            HasWalls = Array.IndexOf(walls, true) >= 0;
        }

        /// <summary>Порожня арена: сервер грає без карти.</summary>
        public static GameMap Open(float halfSize)
        {
            int size = 2 * (int)Math.Ceiling(halfSize);
            return new GameMap(size, halfSize, new bool[size * size], Array.Empty<(float, float)>(), 0);
        }

        public static GameMap Parse(string text) => Parse(text.Replace("\r", "").TrimEnd('\n').Split('\n'));

        public static GameMap Parse(IReadOnlyList<string> rows)
        {
            int size = rows.Count;
            if (size == 0 || size % 2 != 0) throw new FormatException("Карта: потрібна парна кількість рядків, а їх " + size);
            var walls = new bool[size * size];
            var chests = new List<(float, float)>();
            uint crc = 0xFFFFFFFF;
            for (int line = 0; line < size; line++)
            {
                string text = rows[line];
                if (text.Length != size) throw new FormatException($"Карта: у рядку {line + 1} не {size} клітинок, а {text.Length}");
                int row = size - 1 - line; // у файлі північ зверху, а вісь y росте вгору
                for (int col = 0; col < size; col++)
                {
                    char c = text[col];
                    if (c == '#') walls[row * size + col] = true;
                    else if (c == 'C') chests.Add((col + 0.5f - size / 2f, row + 0.5f - size / 2f));
                    else if (c != '.') throw new FormatException($"Карта: невідома клітинка «{c}» у рядку {line + 1}");
                    crc = Packet.CrcStep(crc, c);
                }
                crc = Packet.CrcStep(crc, '\n');
            }
            return new GameMap(size, size / 2f, walls, chests.ToArray(), (int)~crc);
        }

        public bool IsWall(int col, int row) =>
            col >= 0 && row >= 0 && col < Size && row < Size && walls[row * Size + col];

        // ------------------------------------------------------------------------------------
        // Зіткнення
        // ------------------------------------------------------------------------------------

        /// <summary>
        /// Рухає коло до (x1, y1) і не пускає його у стіни: де зайшло, виштовхує назад по нормалі.
        /// Тому вздовж стіни тіло ковзає, а за ріг не чіпляється.
        /// </summary>
        public void Move(ref float x, ref float y, float x1, float y1, float radius)
        {
            if (!HasWalls || !WallInBox((float)(Math.Min(x, x1) - radius), (float)(Math.Min(y, y1) - radius),
                    (float)(Math.Max(x, x1) + radius), (float)(Math.Max(y, y1) + radius)))
            {
                x = Clamp(x1);
                y = Clamp(y1);
                return;
            }
            float dx = (float)(x1 - x);
            float dy = (float)(y1 - y);
            int steps = (int)(float)(Math.Max(Math.Abs(dx), Math.Abs(dy)) / MaxStep) + 1;
            dx = (float)(dx / steps);
            dy = (float)(dy / steps);
            for (int i = 0; i < steps; i++)
            {
                float nextX = Clamp((float)(x + dx));
                float nextY = Clamp((float)(y + dy));
                if (!PushOut(ref nextX, ref nextY, radius)) return; // місця немає — лишаємось, де стояли
                x = nextX;
                y = nextY;
            }
        }

        private bool PushOut(ref float x, ref float y, float radius)
        {
            for (int push = 0; ; push++)
            {
                float nearest = (float)((float)(radius * radius) - Skin);
                float fromX = 0, fromY = 0;
                bool touches = false;
                int minCol = Cell((float)(x - radius)), maxCol = Cell((float)(x + radius));
                int minRow = Cell((float)(y - radius)), maxRow = Cell((float)(y + radius));
                for (int row = minRow; row <= maxRow; row++)
                {
                    for (int col = minCol; col <= maxCol; col++)
                    {
                        if (!walls[row * Size + col]) continue;
                        // Найближча до центру точка клітинки.
                        float left = (float)(col - HalfSize);
                        float bottom = (float)(row - HalfSize);
                        float px = Math.Max(left, Math.Min((float)(left + 1), x));
                        float py = Math.Max(bottom, Math.Min((float)(bottom + 1), y));
                        float dx = (float)(x - px);
                        float dy = (float)(y - py);
                        float d2 = (float)((float)(dx * dx) + (float)(dy * dy));
                        if (d2 >= nearest) continue;
                        nearest = d2;
                        fromX = px;
                        fromY = py;
                        touches = true;
                    }
                }
                if (!touches) return true;
                if (nearest <= 0 || push == MaxPushes) return false;
                float distance = (float)Math.Sqrt(nearest);
                x = (float)(fromX + (float)((float)((float)(x - fromX) / distance) * radius));
                y = (float)(fromY + (float)((float)((float)(y - fromY) / distance) * radius));
            }
        }

        private bool WallInBox(float minX, float minY, float maxX, float maxY)
        {
            int maxCol = Cell(maxX), maxRow = Cell(maxY);
            for (int row = Cell(minY); row <= maxRow; row++)
                for (int col = Cell(minX); col <= maxCol; col++)
                    if (walls[row * Size + col]) return true;
            return false;
        }

        private int Cell(float coordinate) => Math.Max(0, Math.Min(Size - 1, (int)(float)(coordinate + HalfSize)));

        private float Clamp(float v) => Math.Max(-HalfSize, Math.Min(HalfSize, v));

        // ------------------------------------------------------------------------------------
        // Перевірка під час експорту
        // ------------------------------------------------------------------------------------

        /// <summary>
        /// Що заважає грати на цій карті: ті самі правила, що перевіряє сервер (Java GameMap.validate).
        /// Клітинки — у координатах сцени, щоб їх легко було знайти.
        /// </summary>
        public List<(string Problem, int X, int Y)> FindProblems()
        {
            var problems = new List<(string, int, int)>();
            void Add(string text, int col, int row) => problems.Add((text, col - Size / 2, row - Size / 2));

            if (Chests.Length > MaxChestSpots)
                Add($"місць для сундуків {Chests.Length}, а можна щонайбільше {MaxChestSpots}", Size / 2, Size / 2);
            bool[] reached = ReachableVertices();
            for (int row = 0; row < Size; row++)
            {
                for (int col = 0; col < Size; col++)
                {
                    if (IsWall(col, row))
                    {
                        if (Math.Abs(col + 0.5f - HalfSize) < StartClearance && Math.Abs(row + 0.5f - HalfSize) < StartClearance)
                            Add("стіна там, де з'являються гравці", col, row);
                        continue;
                    }
                    bool open = false, reachable = false;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        int vx = col + (corner & 1), vy = row + (corner >> 1);
                        open |= IsOpenVertex(vx, vy);
                        reachable |= reached[vy * (Size + 1) + vx];
                    }
                    if (!open) Add("прохід вужчий за 2 клітинки", col, row);
                    else if (!reachable) Add("сюди не можна дійти від центру", col, row);
                }
            }
            return problems;
        }

        /// <summary>Чи вільні всі чотири клітинки навколо вершини: там пройде й найбільший ворог.</summary>
        private bool IsOpenVertex(int vx, int vy) =>
            vx > 0 && vy > 0 && vx < Size && vy < Size
            && !IsWall(vx - 1, vy - 1) && !IsWall(vx, vy - 1) && !IsWall(vx - 1, vy) && !IsWall(vx, vy);

        private bool[] ReachableVertices()
        {
            int width = Size + 1;
            var seen = new bool[width * width];
            var queue = new Queue<int>();
            void Visit(int x, int y)
            {
                if (!IsOpenVertex(x, y) || seen[y * width + x]) return;
                seen[y * width + x] = true;
                queue.Enqueue(y * width + x);
            }
            Visit(Size / 2, Size / 2);
            while (queue.Count > 0)
            {
                int v = queue.Dequeue(), x = v % width, y = v / width;
                Visit(x + 1, y);
                Visit(x - 1, y);
                Visit(x, y + 1);
                Visit(x, y - 1);
            }
            return seen;
        }
    }
}
