using ArenaDecision.Core.Grid;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class CoordTests
    {
        [Fact]
        public void Coord_NameParseAndDistances()
        {
            Assert.Equal("c4", new Coord(2, 3).Name);
            Assert.Equal(new Coord(2, 3), Coord.Parse("c4"));
            Assert.Equal(3, new Coord(0, 0).Manhattan(new Coord(1, 2)));
            Assert.Equal(2, new Coord(0, 0).Chebyshev(new Coord(1, 2)));
            Assert.Equal(new Coord(2, 5), new Coord(2, 3).Step(Direction.North, 2));
        }
    }
}
