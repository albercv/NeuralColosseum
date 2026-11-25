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
        public void DetectedTrap_IsKnown_ForTheHuman_AndForAnyDetectorWithoutHuman()
        {
            var traps = new[] { T(0, "b2", "b3", TrapKind.Spikes, mask: 1 << 1), T(1, "d4", "d5", TrapKind.Poison, mask: 1 << 3), T(2, "f6", "f7", TrapKind.Exhaustion) };
            var human = PickupView.VisibleTraps(traps, 1);
            Assert.AreEqual(1, human.Count);
            Assert.IsTrue(human[0].Known);
            Assert.IsFalse(human[0].Triggered);
            var spec = PickupView.VisibleTraps(traps, -1);
            Assert.IsTrue(spec.First(x => x.Pos.Name == "d4").Known);
            Assert.IsFalse(spec.First(x => x.Pos.Name == "f6").Known); // nobody detected it: faint
        }

        [Test]
        public void Human_StillSeesHint_OfATrapAnotherSeatDetected()
        {
            var traps = new[] { T(0, "a3", "a2", TrapKind.Spikes, mask: 1 << 1) }; // seat 1 detected it, the human (0) did not
            var dist = MapGenerator.Distances(Open, Coord.Parse("a1"));
            Assert.AreEqual(1, PickupView.VisibleHints(traps, 0, dist, 3).Count);
            Assert.IsEmpty(PickupView.VisibleTraps(traps, 0));
        }

        private static GameEvent E(GameEventKind k, int actor, string to) => new GameEvent(k, 1, actor, null, null, to == null ? (Coord?)null : Coord.Parse(to), null, "");

        [Test]
        public void Reveal_TrapTurnsRedOnlyWhenItsEventPlays()
        {
            var before = new[] { T(0, "b2", "b3", TrapKind.Spikes), T(1, "d4", "d5", TrapKind.Poison) };
            var batch = new[] { T(0, "b2", "b3", TrapKind.Spikes, triggered: true), T(1, "d4", "d5", TrapKind.Poison) };
            var s1 = PickupView.Reveal(batch, before, E(GameEventKind.Moved, 0, "b2")); // the slide plays first
            Assert.IsFalse(s1[0].Triggered);
            var s2 = PickupView.Reveal(batch, s1, E(GameEventKind.TrapTriggered, 0, "b2"));
            Assert.IsTrue(s2[0].Triggered);
            Assert.IsFalse(s2[1].Triggered);
            Assert.AreSame(before, PickupView.Reveal(null, before, null));
        }

        [Test]
        public void Reveal_DetectionAppearsWithItsEvent_OnlyForTheDetector()
        {
            var before = new[] { T(0, "b2", "b3", TrapKind.Spikes) };
            var batch = new[] { T(0, "b2", "b3", TrapKind.Spikes, mask: 0b110) };
            Assert.AreEqual(0, PickupView.Reveal(batch, before, E(GameEventKind.Moved, 1, "b2"))[0].KnownMask);
            Assert.AreEqual(0b010, PickupView.Reveal(batch, before, E(GameEventKind.TrapsDetected, 1, null))[0].KnownMask);
        }

        [Test]
        public void Viewer_IsMinusOneWithoutHuman_AndTheHumansPositionWithOne()
        {
            var snap = new[] { new FighterSnap { Pos = Coord.Parse("a1") }, new FighterSnap { Pos = Coord.Parse("c3") } };
            Assert.AreEqual(-1, PickupView.Viewer(false, 1, snap).Key);
            var v = PickupView.Viewer(true, 1, snap);
            Assert.AreEqual(1, v.Key);
            Assert.AreEqual(Coord.Parse("c3"), v.Value);
            Assert.AreEqual(-1, PickupView.Viewer(true, -1, snap).Key);
        }

        [Test]
        public void RunnerSideMask_HasOneBitPerDetectingFighter()
        {
            var s = MatchState.ForTest(Open, ("A", "a1"), ("B", "j10"), ("C", "j1"));
            s.Traps.Add(new Trap(7, Coord.Parse("c3"), TrapKind.Poison, Coord.Parse("c4")));
            s.Traps.Add(new Trap(8, Coord.Parse("e5"), TrapKind.Spikes, Coord.Parse("e6")));
            s.Fighters[0].KnownTraps.Add(7);
            s.Fighters[2].KnownTraps.Add(7);
            s.Traps[1].Triggered = true;
            var snaps = MatchFeed.TrapSnaps(s);
            Assert.AreEqual(0b101, snaps[0].KnownMask);
            Assert.AreEqual(0, snaps[1].KnownMask);
            Assert.IsTrue(snaps[1].Triggered);
            Assert.AreEqual(Coord.Parse("c4"), snaps[0].Hint);
            Assert.IsNull(MatchFeed.TrapSnaps(null));
        }

        [Test]
        public void SurviveEndNotice_OneLineForAllSurvivors()
        {
            var names = new[] { "A", "B" };
            var c = RulesConfig.Default;
            bool shown = false;
            GameEvent Surv(int actor, int amount) => new GameEvent(GameEventKind.SurviveEnd, 15, actor, null, null, null, amount, "");
            Assert.AreEqual("+50 por seguir vivo", EventPlayer.NoticeFor(Surv(0, 50), names, c, ref shown));
            Assert.IsNull(EventPlayer.NoticeFor(Surv(1, 50), names, c, ref shown));
            shown = false;
            Assert.IsNull(EventPlayer.NoticeFor(Surv(0, 0), names, c, ref shown)); // 0 points: no line
            Assert.IsNull(EventPlayer.NoticeFor(new GameEvent(GameEventKind.RoundAlive, 1, 0, null, null, null, 10, ""), names, c, ref shown)); // never emitted any more: no path left
        }

        [Test]
        public void MarkReducedTurns_KeepsTheFlagOnTheLastReducedTurn()
        {
            var started = new[] { new GameEvent(GameEventKind.TurnStarted, 1, 1, null, null, null, null, "") };
            var left = new int[3]; var now = new bool[3];
            left[1] = 2; // trap fired: counter 2 as of the last snapshot
            MatchFeed.MarkReducedTurns(started, left, now); Assert.IsTrue(now[1]);   // first reduced turn
            left[1] = 1; // the previous batch's snapshot saw the decrement
            MatchFeed.MarkReducedTurns(started, left, now); Assert.IsTrue(now[1]);   // second (last) reduced turn
            left[1] = 0;
            MatchFeed.MarkReducedTurns(started, left, now); Assert.IsFalse(now[1]);  // normal turn
            Assert.IsFalse(now[0] || now[2]);
        }

        [Test]
        public void ShowExhausted_OnTheTriggerTurnAndOnEveryReducedTurn()
        {
            Assert.IsTrue(MatchFeed.ShowExhausted(false, 2));  // trap just triggered, turn not yet reduced
            Assert.IsTrue(MatchFeed.ShowExhausted(true, 0));   // last reduced turn (counter already 0)
            Assert.IsFalse(MatchFeed.ShowExhausted(false, 0)); // normal turn
        }

        [Test]
        public void ArtMap_CoversEveryPrizeAndTrapKind_WithDistinctArt()
        {
            var prizes = System.Enum.GetValues(typeof(PrizeKind)).Cast<PrizeKind>().Select(PickupView.PrizeModel).ToArray();
            CollectionAssert.AreEquivalent(new[] { "gem", "bottle_A_green", "bottle_B_green" }, prizes);
            var kinds = System.Enum.GetValues(typeof(TrapKind)).Cast<TrapKind>().ToArray();
            CollectionAssert.AreEquivalent(new[] { "crack", "puff", "swirl" }, kinds.Select(PickupView.HintIcon).ToArray());
            CollectionAssert.AreEquivalent(new[] { "spikes", "puff", "swirl" }, kinds.Select(PickupView.TrapIcon).ToArray());
        }

        [Test]
        public void HintLegend_NamesEveryHintIcon()
        {
            foreach (var w in new[] { "grieta", "humo verde", "remolino", "pinchos", "veneno", "agotamiento" }) StringAssert.Contains(w, SpanishText.HintLegend);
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
