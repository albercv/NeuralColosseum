#nullable enable
using System;

namespace ArenaDecision.Core.Grid
{
    public readonly struct Coord : IEquatable<Coord>
    {
        public int X { get; }
        public int Y { get; }

        public Coord(int x, int y) { X = x; Y = y; }

        /// <summary>Column letter ('a'+X) and row number (Y+1), e.g. (2,3) is "c4".</summary>
        public string Name => ((char)('a' + X)).ToString() + (Y + 1);

        public static Coord Parse(string name)
        {
            if (name == null || name.Length < 2 || name[0] < 'a' || name[0] > 'z'
                || !int.TryParse(name.Substring(1), out int row) || row < 1)
                throw new FormatException("Invalid coordinate: " + name);
            return new Coord(name[0] - 'a', row - 1);
        }

        public int Manhattan(Coord o) => Math.Abs(X - o.X) + Math.Abs(Y - o.Y);

        public int Chebyshev(Coord o) => Math.Max(Math.Abs(X - o.X), Math.Abs(Y - o.Y));

        public Coord Step(Direction d, int n = 1)
        {
            switch (d)
            {
                case Direction.North: return new Coord(X, Y + n);
                case Direction.East: return new Coord(X + n, Y);
                case Direction.South: return new Coord(X, Y - n);
                default: return new Coord(X - n, Y);
            }
        }

        public bool Equals(Coord o) => X == o.X && Y == o.Y;
        public override bool Equals(object? obj) => obj is Coord c && Equals(c);
        public override int GetHashCode() => X * 397 ^ Y;
        public override string ToString() => Name;
        public static bool operator ==(Coord a, Coord b) => a.Equals(b);
        public static bool operator !=(Coord a, Coord b) => !a.Equals(b);
    }
}
