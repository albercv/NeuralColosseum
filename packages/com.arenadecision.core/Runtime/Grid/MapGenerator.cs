#nullable enable
using System;
using System.Collections.Generic;

namespace ArenaDecision.Core.Grid
{
    public static class MapGenerator
    {
        public static ArenaMap Generate(int level, int players, SeededRng rng)
        {
            if (level != 1) throw new ArgumentOutOfRangeException(nameof(level), "Only level 1 exists");
            if (players < 2 || players > 8) throw new ArgumentOutOfRangeException(nameof(players));
            int size = 8 + Math.Max(0, players - 4);

            // Perimeter cells, clockwise.
            var ring = new List<Coord>();
            for (int x = 0; x < size; x++) ring.Add(new Coord(x, 0));
            for (int y = 1; y < size; y++) ring.Add(new Coord(size - 1, y));
            for (int x = size - 2; x >= 0; x--) ring.Add(new Coord(x, size - 1));
            for (int y = size - 2; y >= 1; y--) ring.Add(new Coord(0, y));

            int start = rng.NextInt(ring.Count), step = ring.Count / players;
            var spawns = new List<Coord>();
            for (int i = 0; i < players; i++) spawns.Add(ring[(start + i * step) % ring.Count]);
            foreach (var a in spawns)
                foreach (var b in spawns)
                    if (!a.Equals(b) && a.Manhattan(b) < 3) throw new InvalidOperationException("Spawns too close");

            var candidates = new List<Coord>();
            for (int x = 1; x < size - 1; x++)
                for (int y = 1; y < size - 1; y++)
                {
                    var c = new Coord(x, y);
                    if (!spawns.Exists(s => s.Chebyshev(c) <= 1)) candidates.Add(c);
                }

            for (int attempt = 0; attempt < 1000; attempt++)
            {
                rng.Shuffle(candidates);
                var walls = new bool[size, size];
                for (int i = 0; i < size; i++) walls[candidates[i].X, candidates[i].Y] = true;
                var map = new ArenaMap(size, size, walls, spawns);
                if (FloorConnected(map)) return map;
            }
            throw new InvalidOperationException("Could not generate a connected map");
        }

        public static bool FloorConnected(ArenaMap map)
        {
            int floor = 0;
            for (int x = 0; x < map.Size; x++)
                for (int y = 0; y < map.Height; y++)
                    if (!map.IsWall(new Coord(x, y))) floor++;
            var seen = new HashSet<Coord> { map.Spawns[0] };
            var queue = new Queue<Coord>();
            queue.Enqueue(map.Spawns[0]);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (Direction d in new[] { Direction.North, Direction.East, Direction.South, Direction.West })
                {
                    var n = c.Step(d);
                    if (map.InBounds(n) && !map.IsWall(n) && seen.Add(n)) queue.Enqueue(n);
                }
            }
            return seen.Count == floor;
        }
    }
}
