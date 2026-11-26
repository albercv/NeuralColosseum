#nullable enable
using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
{
    public sealed class MatchState
    {
        public ArenaMap Map { get; }
        public IReadOnlyList<Fighter> Fighters { get; }
        public IReadOnlyList<int> TurnOrder { get; internal set; } = System.Array.Empty<int>();
        public int Round { get; set; } = 1;
        public int Level { get; set; } = 1;
        public List<Prize> Prizes { get; } = new List<Prize>();
        public List<Trap> Traps { get; } = new List<Trap>();
        /// <summary>The closed chest, or null before it spawns and after it is opened.</summary>
        public Chest? Chest { get; set; }
        /// <summary>True once the chest spawned (one per match).</summary>
        public bool ChestSpawned { get; set; }
        /// <summary>Key lying on the floor, or null when carried or not spawned.</summary>
        public Coord? KeyPos { get; set; }
        public int KeyCarrierId { get; set; } = -1;
        internal List<Pact> PendingPacts { get; } = new List<Pact>();
        internal List<Pact> ActivePacts { get; } = new List<Pact>();
        public IReadOnlyList<Pact> Proposals => PendingPacts;
        public IReadOnlyList<Pact> Agreements => ActivePacts;
        public List<GameEvent> Events { get; } = new List<GameEvent>();

        public MatchState(ArenaMap map, IReadOnlyList<Fighter> fighters) { Map = map; Fighters = fighters; }

        public Fighter? At(Coord c) => Fighters.FirstOrDefault(f => f.Alive && f.Pos == c);
        public IEnumerable<Fighter> Alive => Fighters.Where(f => f.Alive);

        public static MatchState ForTest(ArenaMap map, params (string name, string cell)[] fighters)
        {
            var c = RulesConfig.Default;
            var list = new List<Fighter>();
            for (int i = 0; i < fighters.Length; i++)
                list.Add(new Fighter(i, fighters[i].name, Coord.Parse(fighters[i].cell), c));
            return new MatchState(map, list);
        }
    }
}
