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
            int size = 12 + Math.Max(0, players - 4);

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
                for (int i = 0; i < size * size / 8; i++) walls[candidates[i].X, candidates[i].Y] = true;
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
            var dist = Distances(map, map.Spawns[0]);
            int reached = 0;
            foreach (int d in dist) if (d >= 0) reached++;
            return reached == floor;
        }

        /// <summary>Shortest walking path in steps (walls block, fighters do not; 4-neighbour); -1 when unreachable.</summary>
        public static int PathSteps(ArenaMap map, Coord from, Coord to) =>
            map.InBounds(to) ? Distances(map, from)[to.X, to.Y] : -1;

        private static readonly Direction[] Dirs = { Direction.North, Direction.East, Direction.South, Direction.West };

        /// <summary>BFS steps from `from` to every cell, indexed [x, y]; -1 for walls and unreachable cells. One BFS serves every target.</summary>
        public static int[,] Distances(ArenaMap map, Coord from)
        {
            var dist = new int[map.Size, map.Height];
            for (int x = 0; x < map.Size; x++)
                for (int y = 0; y < map.Height; y++) dist[x, y] = -1;
            if (!map.InBounds(from) || map.IsWall(from)) return dist;
            dist[from.X, from.Y] = 0;
            var queue = new Queue<Coord>();
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (Direction d in Dirs)
                {
                    var n = c.Step(d);
                    if (map.InBounds(n) && !map.IsWall(n) && dist[n.X, n.Y] < 0) { dist[n.X, n.Y] = dist[c.X, c.Y] + 1; queue.Enqueue(n); }
                }
            }
            return dist;
        }
    }
}
