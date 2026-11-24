#nullable enable
using System;
using System.Collections.Generic;

namespace ArenaDecision.Core.Grid
{
    public sealed class ArenaMap
    {
        private readonly bool[,] _walls; // [x, y]
        public int Size { get; }
        public int Height { get; }
        public IReadOnlyList<Coord> Spawns { get; }

        public ArenaMap(int width, int height, bool[,] walls, IReadOnlyList<Coord> spawns)
        {
            Size = width; Height = height; _walls = walls; Spawns = spawns;
        }

        public bool InBounds(Coord c) => c.X >= 0 && c.Y >= 0 && c.X < Size && c.Y < Height;
        public bool IsWall(Coord c) => InBounds(c) && _walls[c.X, c.Y];

        /// <summary>Row 0 of the text is the highest Y. '#' wall, '.' floor, digit = spawn (ordered by digit).</summary>
        public static ArenaMap FromAscii(params string[] rows)
        {
            if (rows == null || rows.Length == 0) throw new ArgumentException("No rows");
            int w = rows[0].Length, h = rows.Length;
            var walls = new bool[w, h];
            var spawns = new SortedList<int, Coord>();
            for (int r = 0; r < h; r++)
            {
                if (rows[r].Length != w) throw new ArgumentException("Rows must have equal length");
                for (int x = 0; x < w; x++)
                {
                    char ch = rows[r][x];
                    var c = new Coord(x, h - 1 - r);
                    if (ch == '#') walls[x, c.Y] = true;
                    else if (ch >= '0' && ch <= '9') spawns.Add(ch - '0', c);
                    else if (ch != '.') throw new ArgumentException("Bad map character: " + ch);
                }
            }
            return new ArenaMap(w, h, walls, new List<Coord>(spawns.Values));
        }
    }
}
