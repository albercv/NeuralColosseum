#nullable enable
using System;

namespace ArenaDecision.Core.Grid
{
    public static class LineOfSight
    {
        /// <summary>Bresenham from -> to; walls strictly between the endpoints block.</summary>
        public static bool Clear(ArenaMap map, Coord from, Coord to)
        {
            int x = from.X, y = from.Y;
            int dx = Math.Abs(to.X - x), dy = Math.Abs(to.Y - y);
            int sx = x < to.X ? 1 : -1, sy = y < to.Y ? 1 : -1;
            int err = dx - dy;
            while (x != to.X || y != to.Y)
            {
                int e2 = 2 * err;
                if (e2 > -dy) { err -= dy; x += sx; }
                if (e2 < dx) { err += dx; y += sy; }
                if ((x != to.X || y != to.Y) && map.IsWall(new Coord(x, y))) return false;
            }
            return true;
        }
    }
}
