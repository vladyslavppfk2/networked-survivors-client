using System;
using System.Collections.Generic;
using Survivors.Protocol;
using UnityEngine;

namespace Survivors
{
    /// <summary>
    /// Один матч очима клієнта. Нічого не малює — лише тримає стан, який потім показують ArenaView і Hud.
    ///
    /// <para>Власний гравець живе «в майбутньому»: рухаємо його одразу, не чекаючи сервера (prediction),
    /// а коли приходить снапшот — звіряємось і перераховуємо ще не підтверджені команди (reconciliation).
    /// Усі інші показуються трохи «в минулому», плавно між двома снапшотами (interpolation).</para>
    /// Теорія — NETWORK_SYNCHRONIZATION.md у репозиторії сервера.
    /// </summary>
    public sealed class MatchClient : IDisposable
    {
        private const int HistorySize = 128;
        private const float SnapDistance = 3f; // більшу похибку не згладжуємо, а одразу переставляємо гравця

        /// <summary>Подія стала «видимою»: час відображення дійшов до її снапшота.</summary>
        public event Action<GameEvent> EventHappened;
        public event Action<ChestOpened> ChestOpened;

        public readonly GameConnection Connection;

        // ---- що знаємо про матч ----
        public MatchPhase Phase { get; private set; }
        public int PhaseStartTick { get; private set; }
        public int Wave { get; private set; }
        public int Kills { get; private set; }
        public MatchEnd Result { get; private set; }
        public LevelUpOffer Offer => offers.Count > 0 ? offers.Peek() : null;
        public readonly string[] Names = { "Гравець 1", "Гравець 2", "Гравець 3", "Гравець 4" };
        /// <summary>Герой кожного гравця (номер у Heroes.All) або −1, доки сервер не сказав.</summary>
        public readonly int[] Heroes = { -1, -1, -1, -1 };
        public readonly PlayerJoined[] Joined = new PlayerJoined[4];
        public int MyIndex => Connection.Accept?.ClientIndex ?? -1;
        public float TickDt => 1f / (Connection.Accept?.TickRate ?? 30);
        /// <summary>Стіни матчу; null, доки сервер не сказав, яка це карта.</summary>
        public GameMap Map { get; private set; }
        /// <summary>Чому матч неможливий, якщо справа не в мережі.</summary>
        public string Problem { get; private set; }
        /// <summary>Де стоять сундуки: біт i — місце Map.Chests[i].</summary>
        public int ChestMask { get; private set; }
        /// <summary>Золото із сундуків, спільне на команду.</summary>
        public int Gold { get; private set; }

        // ---- снапшоти для інтерполяції: показуємо стан між From і To ----
        public Snapshot From { get; private set; }
        public Snapshot To { get; private set; }
        public float Blend { get; private set; }
        public float RenderTick { get; private set; }
        public Snapshot Latest { get; private set; }
        public int SnapshotsReceived { get; private set; }

        // ---- власний гравець ----
        public Vector2 MyPosition { get; private set; }
        public bool MyMoving { get; private set; }
        /// <summary>Чи тисне гравець вогонь і чи може зараз бити.</summary>
        public bool MyFiring { get; private set; }
        /// <summary>Наскільки останній прогноз розійшовся з сервером, м. Для оверлею F3.</summary>
        public float LastCorrection { get; private set; }
        /// <summary>Скільки разів похибка прогнозу була помітною (понад 5 см).</summary>
        public int Corrections { get; private set; }

        private readonly List<Snapshot> buffer = new List<Snapshot>();
        private readonly Queue<(int tick, GameEvent e)> pendingEvents = new Queue<(int, GameEvent)>();
        private readonly Queue<LevelUpOffer> offers = new Queue<LevelUpOffer>();
        private readonly Dictionary<int, int>[] upgrades =
            { new Dictionary<int, int>(), new Dictionary<int, int>(), new Dictionary<int, int>(), new Dictionary<int, int>() };
        private readonly InputCommand[] history = new InputCommand[HistorySize];
        private readonly List<InputCommand> toSend = new List<InputCommand>();

        private int nextCommandSeq = 1, firstUnacked = 1;
        private int nextEventSeq;
        private bool clockStarted;
        private double serverTimeOffset; // годинник сервера мінус наш
        private float accumulator;
        private Vector2 predicted, previousPredicted, smoothing;
        private bool positionKnown;
        private float myHeroSpeed = PlayerMovement.BaseSpeed;

        public MatchClient(GameConnection connection)
        {
            Connection = connection;
            connection.SnapshotReceived += OnSnapshot;
            connection.MessageReceived += OnMessage;
        }

        public void Dispose() => Connection.Dispose();

        public int UpgradeLevel(int player, int upgradeId) =>
            player >= 0 && upgrades[player].TryGetValue(upgradeId, out int level) ? level : 0;

        public PlayerState? Me => FindPlayer(Latest, MyIndex);

        public static PlayerState? FindPlayer(Snapshot s, int index)
        {
            if (s != null)
                foreach (PlayerState p in s.Players)
                    if (p.ClientIndex == index) return p;
            return null;
        }

        public void ChooseUpgrade(int choice)
        {
            if (offers.Count == 0) return;
            LevelUpOffer offer = offers.Dequeue();
            Connection.Send(ReliableType.UpgradeChoice, new[] { (byte)offer.OfferId, (byte)(offer.OfferId >> 8), (byte)choice });
        }

        /// <param name="sampleInput">Викликається рівно раз на тік — частота команд не залежить від FPS.</param>
        public void Update(float deltaTime, Func<InputCommand> sampleInput)
        {
            Connection.Poll();
            if (Connection.State != ConnectionState.Connected) return;
            if (Map == null && !LoadMap()) return;

            accumulator += Mathf.Min(deltaTime, 0.25f); // після довгої паузи не доганяємо, а продовжуємо
            while (accumulator >= TickDt)
            {
                accumulator -= TickDt;
                Tick(sampleInput());
            }
            smoothing *= Mathf.Exp(-12f * deltaTime);
            MyPosition = Vector2.Lerp(previousPredicted, predicted, accumulator / TickDt) + smoothing;
            AdvanceInterpolation();
        }

        private bool LoadMap()
        {
            ConnectAccept accept = Connection.Accept;
            if (accept.MapName == "")
            {
                Map = GameMap.Open(accept.ArenaHalfSize);
                return true;
            }
            var file = Resources.Load<TextAsset>("Maps/" + accept.MapName);
            GameMap map = file != null ? GameMap.Parse(file.text) : null;
            if (map != null && map.Hash == accept.MapHash)
            {
                Map = map;
                return true;
            }
            // Інша версія карти — це невидимі стіни. Краще не грати зовсім, ніж грати так.
            Problem = $"На сервері інша версія карти «{accept.MapName}». Оновіть гру.";
            Connection.Dispose();
            return false;
        }

        private bool CanMove => Map != null && Phase == MatchPhase.Running && Me is { State: PlayerState.Alive };
        private float MySpeed => PlayerMovement.SpeedFor(myHeroSpeed, UpgradeLevel(MyIndex, UpgradeInfo.MoveSpeed));

        // ------------------------------------------------------------------------------------
        // Prediction і reconciliation
        // ------------------------------------------------------------------------------------

        private void Tick(InputCommand command)
        {
            command.ViewTick = RenderTick > 0 ? (int)RenderTick : Latest?.Tick ?? 0;
            // Поки рухатись не можна, кажемо про це і серверу. Інакше на старті він виконав би рух,
            // натиснутий ще під час відліку, а ми про нього не знали б — і гравця смикнуло б.
            if (!CanMove) command.MoveX = command.MoveY = 0;
            history[nextCommandSeq % HistorySize] = command;
            nextCommandSeq++;

            previousPredicted = predicted;
            if (CanMove) Apply(command);
            MyFiring = CanMove && (command.Buttons & InputCommand.Fire) != 0;
            MyMoving = CanMove && (command.MoveX != 0 || command.MoveY != 0);

            // Разом із новою командою повторюємо кілька непідтверджених: один загублений пакет нічого не зіпсує.
            int newest = nextCommandSeq - 1;
            int first = Math.Min(newest, Math.Max(firstUnacked, newest - InputMessage.MaxCommands + 1));
            toSend.Clear();
            for (int seq = first; seq <= newest; seq++) toSend.Add(history[seq % HistorySize]);
            Connection.SendInput(Latest?.Tick ?? 0, command.ViewTick, first, toSend);
        }

        private void Apply(in InputCommand c)
        {
            float x = predicted.x, y = predicted.y;
            PlayerMovement.Step(ref x, ref y, c.MoveX, c.MoveY, MySpeed, TickDt, Map);
            predicted = new Vector2(x, y);
        }

        private void Reconcile(Snapshot s)
        {
            firstUnacked = Math.Max(firstUnacked, s.LastProcessedInput + 1);
            if (!(FindPlayer(s, MyIndex) is { } me)) return;

            Vector2 before = predicted;
            predicted = new Vector2(me.X, me.Y);
            if (CanMove)
                for (int seq = Math.Max(firstUnacked, nextCommandSeq - HistorySize); seq < nextCommandSeq; seq++)
                    Apply(history[seq % HistorySize]);

            Vector2 error = before - predicted;
            LastCorrection = positionKnown ? error.magnitude : 0;
            if (LastCorrection > 0.05f) Corrections++;
            if (!positionKnown || error.magnitude > SnapDistance)
            {
                previousPredicted = predicted;
                smoothing = Vector2.zero;
                positionKnown = true;
                return;
            }
            // Логічна позиція виправляється одразу, а видима — плавно, за кілька кадрів.
            previousPredicted -= error;
            smoothing += error;
        }

        // ------------------------------------------------------------------------------------
        // Інтерполяція
        // ------------------------------------------------------------------------------------

        private void OnSnapshot(Snapshot s)
        {
            if (Latest != null && s.Tick <= Latest.Tick) return; // прийшов із запізненням — уже є новіший
            Latest = s;
            SnapshotsReceived++;
            buffer.Add(s);
            if (buffer.Count > 32) buffer.RemoveAt(0);

            double sample = s.Tick * (double)TickDt - Time.unscaledTimeAsDouble;
            if (!clockStarted || Math.Abs(sample - serverTimeOffset) > 0.25) serverTimeOffset = sample;
            else serverTimeOffset += (sample - serverTimeOffset) * 0.1;
            clockStarted = true;

            // Ті самі події їдуть у кількох снапшотах поспіль, доки ми їх не підтвердимо.
            for (int i = 0; i < s.Events.Length; i++)
            {
                int seq = (s.EventFrom + i) & 0xFFFF;
                if (seq != nextEventSeq && !Sequence.IsNewer(seq, nextEventSeq)) continue;
                nextEventSeq = Sequence.Next(seq);
                pendingEvents.Enqueue((s.Tick, s.Events[i]));
                if (s.Events[i].Type == GameEventType.EnemyKilled && s.Events[i].PlayerIndex == MyIndex) Kills++;
            }
            Reconcile(s);
        }

        private void AdvanceInterpolation()
        {
            if (!clockStarted) return;
            // Відстаємо на два снапшоти: якщо один загубиться, рух інших гравців не зупиниться.
            float delay = 2 * Connection.Accept.SnapshotInterval;
            float target = (float)((Time.unscaledTimeAsDouble + serverTimeOffset) / TickDt) - delay;
            RenderTick = Mathf.Max(RenderTick, target); // час на екрані не йде назад

            while (buffer.Count > 2 && buffer[1].Tick <= RenderTick) buffer.RemoveAt(0);
            From = buffer[0];
            To = buffer.Count > 1 ? buffer[1] : From;
            Blend = To == From ? 0 : Mathf.Clamp01((RenderTick - From.Tick) / (To.Tick - From.Tick));

            while (pendingEvents.Count > 0 && pendingEvents.Peek().tick <= RenderTick)
                EventHappened?.Invoke(pendingEvents.Dequeue().e);
        }

        // ------------------------------------------------------------------------------------

        private void OnMessage(int type, ByteReader r)
        {
            switch (type)
            {
                case ReliableType.MatchState:
                    Phase = (MatchPhase)r.U8();
                    PhaseStartTick = r.I32();
                    break;
                case ReliableType.PlayerJoined:
                    var joined = new PlayerJoined(r);
                    Names[joined.ClientIndex] = joined.Name;
                    Heroes[joined.ClientIndex] = joined.Hero;
                    Joined[joined.ClientIndex] = joined;
                    if (joined.ClientIndex == MyIndex) myHeroSpeed = joined.MoveSpeed;
                    break;
                case ReliableType.WaveStarted:
                    Wave = r.U16();
                    Sound.Play("wave", 0.6f, 0);
                    break;
                case ReliableType.LevelUpOffer:
                    offers.Enqueue(new LevelUpOffer(r));
                    Sound.Play("levelup", 0.6f, 0);
                    break;
                case ReliableType.UpgradeApplied:
                    int player = r.U8(), upgrade = r.U16(), level = r.U8();
                    if (player < upgrades.Length) upgrades[player][upgrade] = level;
                    break;
                case ReliableType.Chests:
                    ChestMask = r.I32();
                    break;
                case ReliableType.ChestOpened:
                    var opened = new ChestOpened(r);
                    ChestMask &= ~(1 << opened.Spot);
                    Gold += opened.Gold;
                    Sound.Play("chest", 0.8f, 0);
                    if (opened.Gold > 0) Sound.Play("coins", 0.7f, 0);
                    ChestOpened?.Invoke(opened);
                    break;
                case ReliableType.MatchEnd:
                    Result = new MatchEnd(r);
                    offers.Clear();
                    Sound.Play(Result.Outcome == MatchOutcome.Victory ? "victory" : "defeat", 0.8f, 0);
                    break;
            }
        }
    }
}
