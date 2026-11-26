#nullable enable
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
{
    public enum GameEventKind
    {
        RoundStarted, TurnStarted, Moved, Damaged, Pushed, Defended, Healed, Burned, BurnTick, Eliminated, TurnEnded, LevelEnded,
        PrizeSpawned, PrizeTaken, TrapTriggered, TrapsDetected, PoisonTick, RoundAlive,
        // m3: RoundAlive is no longer emitted (kept so old stored matches still deserialize).
        SurviveEnd, ChestSpawned, KeyTaken, KeyDropped, ChestOpened,
        PactProposed, PactAccepted, PactRejected, PactLapsed, PactEnded, Betrayal, WrathStarted, WrathEnded, AllianceSettled
    }

    public sealed class GameEvent
    {
        public GameEventKind Kind { get; }
        public int Round { get; }
        public int ActorId { get; }
        public int? TargetId { get; }
        public Coord? From { get; }
        public Coord? To { get; }
        public int? Amount { get; }
        public string Detail { get; }

        public GameEvent(GameEventKind kind, int round, int actorId, int? targetId = null,
            Coord? from = null, Coord? to = null, int? amount = null, string detail = "")
        {
            Kind = kind; Round = round; ActorId = actorId; TargetId = targetId;
            From = from; To = to; Amount = amount; Detail = detail;
        }
    }
}
