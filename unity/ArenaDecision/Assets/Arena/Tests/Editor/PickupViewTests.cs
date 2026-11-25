using System.Linq;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class PickupViewTests
    {
        private static TrapSnap T(int id, string pos, string hint, TrapKind k, bool triggered = false, int mask = 0) =>
            new TrapSnap { Id = id, Pos = Coord.Parse(pos), Hint = Coord.Parse(hint), Kind = k, Triggered = triggered, KnownMask = mask };

        private static readonly ArenaMap Open = ArenaMap.FromAscii(Enumerable.Repeat(new string('.', 10), 10).ToArray());

        [Test]
        public void Human_SeesOnlyTrapsItKnows_Triggered_OrDetectedByIt()
        {
            var traps = new[] { T(0, "b2", "b3", TrapKind.Spikes), T(1, "d4", "d5", TrapKind.Poison, mask: 1 << 2), T(2, "f6", "f7", TrapKind.Exhaustion, mask: 1 << 1), T(3, "h8", "h9", TrapKind.Spikes, triggered: true, mask: 1 << 1) };
            var v = PickupView.VisibleTraps(traps, 2);
            CollectionAssert.AreEquivalent(new[] { "d4", "h8" }, v.Select(x => x.Pos.Name).ToArray());
            Assert.AreEqual(1 << 2, v.First(x => x.Pos.Name == "d4").Mask); // only the human's own mark, never another fighter's detection
            Assert.AreEqual(0, v.First(x => x.Pos.Name == "h8").Mask);
            Assert.IsTrue(v.First(x => x.Pos.Name == "h8").Triggered);
        }

        [Test]
        public void NoHuman_AllTrapsAreDrawn_WithTheDetectorsMask()
        {
            var traps = new[] { T(0, "b2", "b3", TrapKind.Spikes), T(1, "d4", "d5", TrapKind.Poison, mask: 5), T(2, "f6", "f7", TrapKind.Exhaustion, triggered: true) };
            var v = PickupView.VisibleTraps(traps, -1);
            Assert.AreEqual(3, v.Count);
            Assert.AreEqual(5, v.First(x => x.Pos.Name == "d4").Mask);
            Assert.AreEqual(0, v.First(x => x.Pos.Name == "b2").Mask);
            Assert.IsTrue(v.First(x => x.Pos.Name == "f6").Triggered);
        }

        [Test]
        public void Human_HintsOnlyWithinHintRangeSteps_AndNotOfKnownTraps()
        {
            var traps = new[]
            {
                T(0, "a1", "a2", TrapKind.Spikes),                     // hint a2: 1 step from the human on a1
                T(1, "d1", "d2", TrapKind.Poison),                     // hint d2: 4 steps: out of range
                T(2, "c1", "c2", TrapKind.Exhaustion, mask: 1 << 0),   // known to the human: no hint
                T(3, "b1", "b3", TrapKind.Spikes, triggered: true),    // triggered: no hint
                T(4, "a4", "a3", TrapKind.Poison),                     // hint a3: 2 steps
                T(5, "a5", "a4", TrapKind.Poison),                     // hint a4: exactly 3 steps
            };
            var dist = MapGenerator.Distances(Open, Coord.Parse("a1"));
            var h = PickupView.VisibleHints(traps, 0, dist, 3);
            CollectionAssert.AreEquivalent(new[] { "a2", "a3", "a4" }, h.Select(x => x.Pos.Name).ToArray());
        }

        [Test]
        public void NoHuman_HintsOfEveryUntriggeredTrap()
        {
            var traps = new[] { T(0, "a1", "a2", TrapKind.Spikes), T(1, "j9", "j8", TrapKind.Poison, mask: 2), T(2, "c1", "c2", TrapKind.Exhaustion, triggered: true) };
            var h = PickupView.VisibleHints(traps, -1, null, 3);
            CollectionAssert.AreEquivalent(new[] { "a2", "j8" }, h.Select(x => x.Pos.Name).ToArray());
        }

        [Test]
        public void Human_UnreachableHint_IsNotShown()
        {
            var walled = ArenaMap.FromAscii("..#..", "..#..", "..#..", "..#..", "..#..");
            var dist = MapGenerator.Distances(walled, Coord.Parse("a1"));
            Assert.IsEmpty(PickupView.VisibleHints(new[] { T(0, "e1", "e2", TrapKind.Spikes) }, 0, dist, 99));
        }
    }
}
