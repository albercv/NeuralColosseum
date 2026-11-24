using ArenaDecision.Core.Grid;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class LineOfSightTests
    {
        [Fact]
        public void Wall_BlocksSight()
        {
            var m = ArenaMap.FromAscii(".....", "..#..", ".....");
            Assert.False(LineOfSight.Clear(m, Coord.Parse("a2"), Coord.Parse("e2")));
            Assert.True(LineOfSight.Clear(m, Coord.Parse("a1"), Coord.Parse("e1")));
        }
    }
}
