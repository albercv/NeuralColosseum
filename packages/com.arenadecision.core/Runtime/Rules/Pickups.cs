#nullable enable
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
{
    public enum PrizeKind { Crystal, Potion, Energy }
    public enum TrapKind { Spikes, Poison, Exhaustion }

    public sealed class Prize
    {
        public Coord Pos { get; }
        public PrizeKind Kind { get; }
        public Prize(Coord pos, PrizeKind kind) { Pos = pos; Kind = kind; }
    }

    public sealed class Trap
    {
        public int Id { get; }
        public Coord Pos { get; }
        public TrapKind Kind { get; }
        /// <summary>Free neighbouring cell carrying the hint for this trap.</summary>
        public Coord HintPos { get; }
        public bool Triggered { get; set; }
        public Trap(int id, Coord pos, TrapKind kind, Coord hintPos) { Id = id; Pos = pos; Kind = kind; HintPos = hintPos; }
    }
}
