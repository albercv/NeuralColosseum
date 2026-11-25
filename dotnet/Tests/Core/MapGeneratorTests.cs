using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core;
using ArenaDecision.Core.Grid;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class MapGeneratorTests
    {
        private static List<Coord> AllCells(ArenaMap m)
        {
            var l = new List<Coord>();
            for (int x = 0; x < m.Size; x++) for (int y = 0; y < m.Size; y++) l.Add(new Coord(x, y));
            return l;
        }

        [Theory] [InlineData(2, 12)] [InlineData(4, 12)] [InlineData(6, 14)] [InlineData(8, 16)]
        public void Size_GrowsWithPlayers(int players, int size) =>
            Assert.Equal(size, MapGenerator.Generate(1, players, new SeededRng(1)).Size);

        [Fact]
        public void Level1_HasSizeWalls_AndSpacedSpawns()
        {
            var m = MapGenerator.Generate(1, 4, new SeededRng(5));
            Assert.Equal(m.Size * m.Size / 8, AllCells(m).Count(m.IsWall));
            Assert.Equal(4, m.Spawns.Distinct().Count());
            Assert.All(m.Spawns, s => Assert.False(m.IsWall(s)));
            foreach (var a in m.Spawns) foreach (var b in m.Spawns) if (!a.Equals(b)) Assert.True(a.Manhattan(b) >= 3);
        }

        [Fact]
        public void AllFloorIsConnected()
        {
            for (ulong seed = 1; seed <= 50; seed++)
            {
                var m = MapGenerator.Generate(1, 2 + (int)(seed % 7), new SeededRng(seed));
                var seen = new HashSet<Coord> { m.Spawns[0] };
                var q = new Queue<Coord>(); q.Enqueue(m.Spawns[0]);
                while (q.Count > 0)
                {
                    var c = q.Dequeue();
                    foreach (Direction d in new[] { Direction.North, Direction.East, Direction.South, Direction.West })
                    {
                        var n = c.Step(d);
                        if (m.InBounds(n) && !m.IsWall(n) && seen.Add(n)) q.Enqueue(n);
                    }
                }
                Assert.Equal(AllCells(m).Count(c => !m.IsWall(c)), seen.Count);
            }
        }

        [Fact]
        public void WallCount_AndConnectivity_Players2To8()
        {
            for (int players = 2; players <= 8; players++)
                for (ulong seed = 1; seed <= 5; seed++)
                {
                    var m = MapGenerator.Generate(1, players, new SeededRng(seed));
                    Assert.Equal(12 + System.Math.Max(0, players - 4), m.Size);
                    Assert.Equal(m.Size * m.Size / 8, AllCells(m).Count(m.IsWall));
                    Assert.True(MapGenerator.FloorConnected(m));
                }
        }

        [Fact]
        public void PathSteps_GoesAroundWalls_AndIsMinusOneWhenUnreachable()
        {
            var m = ArenaMap.FromAscii("..#..", "..#..", ".....");
            Assert.Equal(0, MapGenerator.PathSteps(m, Coord.Parse("a1"), Coord.Parse("a1")));
            Assert.Equal(6, MapGenerator.PathSteps(m, Coord.Parse("b3"), Coord.Parse("d3"))); // Manhattan 2, wall between
            var closed = ArenaMap.FromAscii(".#.");
            Assert.Equal(-1, MapGenerator.PathSteps(closed, Coord.Parse("a1"), Coord.Parse("c1")));
        }

        [Fact]
        public void SameSeed_SameMap()
        {
            var a = MapGenerator.Generate(1, 5, new SeededRng(9));
            var b = MapGenerator.Generate(1, 5, new SeededRng(9));
            Assert.Equal(a.Spawns, b.Spawns);
            Assert.Equal(AllCells(a).Where(a.IsWall), AllCells(b).Where(b.IsWall));
        }
    }
}
