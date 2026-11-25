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

        /// <summary>Option text; the elixir shows what `actor` really gets (hp to full, potions capped at MaxPotions).</summary>
        public static string Option(ChestContent k, RulesConfig c, Fighter actor)
        {
            if (k == ChestContent.Treasure)
                return !c.ModelsKnowPoints ? "treasure" : c.ChestTreasurePoints == 0 ? "treasure, no points" : "treasure, " + c.ChestTreasurePoints.ToString("+0;-0") + " points";
            if (k == ChestContent.LegendaryWeapon) return "legendary weapon";
            int gain = System.Math.Min(c.MaxPotions, actor.Potions + Rules.ElixirPotions) - actor.Potions;
            var parts = new System.Collections.Generic.List<string>();
            if (actor.Hp < c.MaxHp) parts.Add("hp " + actor.Hp + " -> " + c.MaxHp);
            if (gain > 0) parts.Add("+" + gain + (gain == 1 ? " potion" : " potions"));
            return "elixir (" + (parts.Count == 0 ? "no effect now" : string.Join(", ", parts)) + ")";
        }
    }
}
