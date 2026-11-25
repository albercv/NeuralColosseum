#nullable enable
using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core.Grid;

namespace ArenaDecision.Core.Game
{
    /// <summary>Seeded placement of traps, hints and prizes.</summary>
    public static class PickupPlacer
    {
        private static readonly Direction[] Dirs = { Direction.North, Direction.East, Direction.South, Direction.West };

        /// <summary>Traps (size*size/25) then players + 2 prizes; neither on a wall, spawn or next to a spawn, never sharing a cell.</summary>
        public static void PlaceInitial(MatchState s, SeededRng rng)
        {
            var map = s.Map;
            var cells = new List<Coord>();
            for (int x = 0; x < map.Size; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    var c = new Coord(x, y);
                    if (!map.IsWall(c) && !map.Spawns.Any(sp => sp.Chebyshev(c) <= 1)) cells.Add(c);
                }
            rng.Shuffle(cells);

            int trapCount = map.Size * map.Height / 25, kindStart = rng.NextInt(3);
            var hints = new HashSet<Coord>();
            foreach (var c in cells)
            {
                if (s.Traps.Count >= trapCount) break;
                var free = new List<Coord>();
                foreach (var d in Dirs)
                {
                    var n = c.Step(d);
                    if (map.InBounds(n) && !map.IsWall(n) && !hints.Contains(n) && s.Traps.All(t => t.Pos != n)) free.Add(n);
                }
                if (free.Count == 0 || s.Traps.Any(t => t.HintPos == c)) continue; // a trap never sits on another's hint
                var hint = free[rng.NextInt(free.Count)];
                hints.Add(hint);
                s.Traps.Add(new Trap(s.Traps.Count, c, (TrapKind)((kindStart + s.Traps.Count) % 3), hint));
            }

            int prizeCount = s.Fighters.Count + 2;
            foreach (var c in cells)
            {
                if (s.Prizes.Count >= prizeCount) break;
                if (s.Traps.All(t => t.Pos != c) && !hints.Contains(c)) s.Prizes.Add(new Prize(c, RandomKind(rng)));
            }
        }

        /// <summary>Puts one prize on a random free floor cell and emits PrizeSpawned; returns false (nothing happens) when no cell is free.</summary>
        public static bool TrySpawnPrize(MatchState s, SeededRng rng)
        {
            var free = new List<Coord>();
            for (int x = 0; x < s.Map.Size; x++)
                for (int y = 0; y < s.Map.Height; y++)
                {
                    var c = new Coord(x, y);
                    if (!s.Map.IsWall(c) && s.At(c) == null && s.Prizes.All(p => p.Pos != c) && s.Traps.All(t => t.Pos != c && t.HintPos != c)) free.Add(c);
                }
            if (free.Count == 0) return false;
            var prize = new Prize(free[rng.NextInt(free.Count)], RandomKind(rng));
            s.Prizes.Add(prize);
            s.Events.Add(new GameEvent(GameEventKind.PrizeSpawned, s.Round, -1, null, null, prize.Pos, null, prize.Kind.ToString()));
            return true;
        }

        private static PrizeKind RandomKind(SeededRng rng)
        {
            int n = rng.NextInt(4); // crystal 1/2, potion 1/4, energy 1/4
            return n < 2 ? PrizeKind.Crystal : n == 2 ? PrizeKind.Potion : PrizeKind.Energy;
        }
    }
}
