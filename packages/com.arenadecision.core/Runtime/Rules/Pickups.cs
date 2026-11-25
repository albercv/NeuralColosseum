#nullable enable
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
{
    public enum PrizeKind { Crystal, Potion, Energy }
    public enum TrapKind { Spikes, Poison, Exhaustion }

    public enum ChestContent { Treasure, LegendaryWeapon, Elixir }

    /// <summary>The single public chest of a match: blocks movement like a wall until opened.</summary>
    public sealed class Chest
    {
        public Coord Pos { get; }
        public ChestContent Contents { get; }
        public Chest(Coord pos, ChestContent contents) { Pos = pos; Contents = contents; }
    }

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

    /// <summary>English names of the chest contents shared by the ficha and the option text.</summary>
    public static class ChestText
    {
        public static string Name(ChestContent k) =>
            k == ChestContent.Treasure ? "treasure" : k == ChestContent.LegendaryWeapon ? "legendary weapon" : "elixir";

        public static string Option(ChestContent k, RulesConfig c) =>
            k == ChestContent.Treasure ? "treasure, +" + c.ChestTreasurePoints + " points"
            : k == ChestContent.LegendaryWeapon ? "legendary weapon"
            : "elixir (full hp, +" + Rules.ElixirPotions + " potions)";
    }
}
