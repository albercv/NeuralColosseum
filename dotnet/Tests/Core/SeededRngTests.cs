using ArenaDecision.Core;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class SeededRngTests
    {
        [Fact]
        public void SameSeed_SameSequence()
        {
            var a = new SeededRng(42); var b = new SeededRng(42);
            for (int i = 0; i < 100; i++) Assert.Equal(a.NextInt(1000), b.NextInt(1000));
        }

        [Fact]
        public void Fork_DoesNotDependOnParentConsumption()
        {
            var p1 = new SeededRng(7); var f1 = p1.Fork(3);
            var p2 = new SeededRng(7); p2.NextInt(10); var f2 = p2.Fork(3);
            Assert.Equal(f1.NextInt(1_000_000), f2.NextInt(1_000_000));
        }

        [Fact]
        public void NextInt_StaysInRange()
        {
            var r = new SeededRng(1);
            for (int i = 0; i < 10_000; i++) Assert.InRange(r.NextInt(7), 0, 6);
        }

        [Fact]
        public void Shuffle_KeepsElements()
        {
            var list = new System.Collections.Generic.List<int> { 1, 2, 3, 4, 5, 6 };
            new SeededRng(5).Shuffle(list);
            list.Sort();
            Assert.Equal(new[] { 1, 2, 3, 4, 5, 6 }, list);
        }
    }
}
