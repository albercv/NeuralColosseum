using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class HaloTests
    {
        private static FighterSnap Seat(int points, bool alive = true) => new FighterSnap { Points = points, Alive = alive };

        [Test]
        public void UniqueLeaderKeepsCrownWhileAnotherFighterActs()
        {
            var snap = new[] { Seat(3), Seat(7), Seat(1) };
            int top = FighterHighlight.TopScore(snap);
            Assert.AreEqual(7, top);
            Assert.AreEqual(HighlightKind.ActiveHalo, FighterHighlight.ForSeat(0, 0, snap[0], top));
            Assert.AreEqual(HighlightKind.Crown, FighterHighlight.ForSeat(1, 0, snap[1], top));
            Assert.AreEqual(HighlightKind.None, FighterHighlight.ForSeat(2, 0, snap[2], top));
        }

        [Test]
        public void TiedLeadersShareTheCrownBetweenTurns()
        {
            var snap = new[] { Seat(5), Seat(1), Seat(5) };
            int top = FighterHighlight.TopScore(snap);
            Assert.AreEqual(HighlightKind.Crown, FighterHighlight.ForSeat(0, -1, snap[0], top));
            Assert.AreEqual(HighlightKind.None, FighterHighlight.ForSeat(1, -1, snap[1], top));
            Assert.AreEqual(HighlightKind.Crown, FighterHighlight.ForSeat(2, -1, snap[2], top));
        }

        [TestCase(0)]
        [TestCase(-3)]
        public void NonPositiveScoresHaveNoLeader(int points)
        {
            var snap = new[] { Seat(points), Seat(points) };
            int top = FighterHighlight.TopScore(snap);
            Assert.AreEqual(0, top);
            Assert.AreEqual(HighlightKind.ActiveHalo, FighterHighlight.ForSeat(0, 0, snap[0], top));
            Assert.AreEqual(HighlightKind.None, FighterHighlight.ForSeat(1, 0, snap[1], top));
        }

        [Test]
        public void ActiveLeaderHasGoldHaloAndOtherTiedLeaderKeepsCrown()
        {
            var snap = new[] { Seat(5), Seat(5) };
            int top = FighterHighlight.TopScore(snap);
            Assert.AreEqual(HighlightKind.GoldHalo, FighterHighlight.ForSeat(0, 0, snap[0], top));
            Assert.AreEqual(HighlightKind.Crown, FighterHighlight.ForSeat(1, 0, snap[1], top));
        }

        [Test]
        public void EliminatedFightersAreIgnoredEvenWhenTheyOutscoreOrTieTheLeader()
        {
            var snap = new[] { Seat(9, false), Seat(4, false), Seat(4) };
            int top = FighterHighlight.TopScore(snap);
            Assert.AreEqual(4, top);
            Assert.AreEqual(HighlightKind.None, FighterHighlight.ForSeat(0, 0, snap[0], top));
            Assert.AreEqual(HighlightKind.None, FighterHighlight.ForSeat(1, -1, snap[1], top));
            Assert.AreEqual(HighlightKind.GoldHalo, FighterHighlight.ForSeat(2, 2, snap[2], top));
            Assert.AreEqual(0, FighterHighlight.TopScore(new[] { snap[0], snap[1] }));
        }

        [Test]
        public void ANewSnapshotMovesTheCrownAndReapplyingTheOldOneRestoresIt()
        {
            var before = new[] { Seat(8), Seat(5) };
            var after = new[] { Seat(8), Seat(9) };
            Assert.AreEqual(HighlightKind.Crown, FighterHighlight.ForSeat(0, -1, before[0], FighterHighlight.TopScore(before)));
            int top = FighterHighlight.TopScore(after);
            Assert.AreEqual(HighlightKind.None, FighterHighlight.ForSeat(0, -1, after[0], top));
            Assert.AreEqual(HighlightKind.Crown, FighterHighlight.ForSeat(1, -1, after[1], top));
            Assert.AreEqual(HighlightKind.Crown, FighterHighlight.ForSeat(0, -1, before[0], FighterHighlight.TopScore(before)));
        }
    }
}
