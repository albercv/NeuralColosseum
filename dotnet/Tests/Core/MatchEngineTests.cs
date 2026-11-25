using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Game;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class MatchEngineTests
    {
        private static readonly RulesConfig C = RulesConfig.Default;

        private static ArenaMap Open(int n) =>
            ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());

        private static MatchEngine Engine(MatchState s) => new MatchEngine(s, C, new SeededRng(7));

        [Theory]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        [InlineData(6)]
        [InlineData(7)]
        [InlineData(8)]
        public void Order_StaysFixedForEveryRound(int count)
        {
            for (ulong seed = 0; seed < 32; seed++)
            {
                var s = OrderedScenario(count);
                var e = new MatchEngine(s, C, new SeededRng(seed));
                var order = e.TurnOrder.ToArray();
                Assert.Equal(Enumerable.Range(0, count), order.OrderBy(id => id));
                for (int round = 1; round <= C.MaxRounds; round++)
                {
                    foreach (int id in order)
                    {
                        Assert.Equal(id, e.BeginNextTurn());
                        Assert.Equal(round, s.Round);
                        e.EndTurn();
                    }
                }
                Assert.Null(e.BeginNextTurn());
            }
        }

        [Fact]
        public void Order_SkipsEliminatedFightersWithoutConsecutiveTurns()
        {
            for (ulong seed = 0; seed < 32; seed++)
            {
                var s = OrderedScenario(8);
                var e = new MatchEngine(s, C, new SeededRng(seed));
                var order = e.TurnOrder;
                int previous = -1;
                for (int round = 1; round <= C.MaxRounds; round++)
                {
                    foreach (int id in order)
                    {
                        if (!s.Fighters[id].Alive) continue;
                        Assert.Equal(id, e.BeginNextTurn());
                        Assert.Equal(round, s.Round);
                        Assert.NotEqual(previous, id);
                        previous = id;
                        // Eliminate a rival on the first turn of each of the first six rounds.
                        if (round <= 6 && id == order.First(fid => s.Fighters[fid].Alive))
                        {
                            var rivals = order.Where(fid => fid != id && s.Fighters[fid].Alive).ToArray();
                            var victim = s.Fighters[rivals[(int)seed % rivals.Length]];
                            Rules.DealDamage(s, id, victim, victim.Hp, true, C, "test");
                        }
                        e.EndTurn();
                    }
                }
                Assert.Equal(2, s.Alive.Count());
                Assert.Null(e.BeginNextTurn());
            }
        }

        private static MatchState OrderedScenario(int count) =>
            MatchState.ForTest(Open(8), Enumerable.Range(1, count).Select(i => ("P" + i, "a" + i)).ToArray());

        [Fact]
        public void TurnStart_ResetsApAndDefending()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "c1"));
            var e = Engine(s);
            foreach (var f in s.Fighters) { f.Ap = 1; f.Defending = true; }
            int id = e.BeginNextTurn()!.Value;
            Assert.Equal(10, s.Fighters[id].Ap);
            Assert.False(s.Fighters[id].Defending);
            Assert.Equal(id, e.CurrentFighterId);
            e.EndTurn();
            Assert.Equal(0, s.Fighters[id].Ap);
        }

        [Fact]
        public void Burn_TicksTwice_CreditsSource()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "c1"));
            var b = s.Fighters[1];
            b.BurnTurnsLeft = 2; b.BurnSourceId = 0;
            var e = Engine(s);
            for (int i = 0; i < 6; i++) { if (e.BeginNextTurn() == null) break; e.EndTurn(); }
            Assert.Equal(90, b.Hp);
            Assert.Equal(0, b.BurnTurnsLeft);
            Assert.Equal(10, s.Fighters[0].Points); // 10 burn damage; no per-round points
            Assert.Equal(2, s.Events.Count(x => x.Kind == GameEventKind.BurnTick));
        }

        [Fact]
        public void BurnKill_EndsLevel_WhenLastStanding_NoMoreTurns()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "c1"));
            var e = Engine(s);
            // The burned fighter goes first in round 1, so the rival is alive when the burn hits.
            var b = s.Fighters[e.TurnOrder[0]]; var a = s.Fighters[e.TurnOrder[1]];
            b.Hp = 5; b.BurnTurnsLeft = 2; b.BurnSourceId = a.Id;
            Assert.Null(e.BeginNextTurn());
            Assert.False(b.Alive);
            Assert.True(e.LevelOver);
            Assert.Null(e.BeginNextTurn());
            Assert.Equal(5 + 50 + 50 + 50, a.Points); // burn 5 + kill 50 + survive end 50 + last standing 50
            Assert.Single(s.Events, x => x.Kind == GameEventKind.LevelEnded);
            int elim = s.Events.FindIndex(x => x.Kind == GameEventKind.Eliminated);
            Assert.Equal(1, s.Events.Count(x => x.Kind == GameEventKind.Eliminated));
            Assert.DoesNotContain(s.Events.Skip(elim), x => x.Kind == GameEventKind.TurnStarted);
            Assert.DoesNotContain(s.Events, x => x.Kind == GameEventKind.TurnStarted && x.ActorId == a.Id);
        }

        [Fact]
        public void BurnKill_WithThreeFighters_LevelContinues_DeadSkippedLater()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "c1"), ("C", "e1"));
            var e = Engine(s);
            var o = e.TurnOrder;
            var dead = s.Fighters[o[0]];
            dead.Hp = 5; dead.BurnTurnsLeft = 2; dead.BurnSourceId = o[1];
            Assert.Equal(o[1], e.BeginNextTurn());
            Assert.False(dead.Alive);
            Assert.False(e.LevelOver);
            e.EndTurn();
            Assert.Equal(o[2], e.BeginNextTurn()); e.EndTurn();
            // Later rounds never hand the dead fighter a turn.
            var later = new List<int>();
            for (int i = 0; i < 6; i++) { later.Add(e.BeginNextTurn()!.Value); e.EndTurn(); }
            Assert.DoesNotContain(dead.Id, later);
            Assert.Equal(6, later.Count);
            Assert.Equal(1, s.Events.Count(x => x.Kind == GameEventKind.Eliminated));
            Assert.Equal(1, s.Events.Count(x => x.Kind == GameEventKind.TurnStarted && x.ActorId == dead.Id));
        }

        [Fact]
        public void LevelEnds_AfterRound15()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "c1"));
            var e = Engine(s);
            int turns = 0;
            while (e.BeginNextTurn() != null) { e.EndTurn(); turns++; }
            Assert.Equal(30, turns);
            Assert.True(e.LevelOver);
            Assert.All(s.Fighters, f => Assert.Equal(50, f.Points)); // survive end only, once
            var end = Assert.Single(s.Events, x => x.Kind == GameEventKind.LevelEnded);
            Assert.Equal(-1, end.ActorId);
            Assert.Equal(15, s.Events.Count(x => x.Kind == GameEventKind.RoundStarted));
        }

        [Fact]
        public void TryFinishLevel_IsIdempotent()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "c1"));
            var e = Engine(s);
            s.Fighters[1].Alive = false; s.Fighters[1].Hp = 0;
            Assert.True(e.TryFinishLevel());
            Assert.True(e.TryFinishLevel());
            Assert.Equal(100, s.Fighters[0].Points); // survive end 50 + last standing 50
            Assert.Single(s.Events, x => x.Kind == GameEventKind.SurviveEnd);
            Assert.Single(s.Events, x => x.Kind == GameEventKind.LevelEnded);
        }

        [Fact]
        public void NewLevel1_SameSeed_SamePositionsAndOrder()
        {
            var names = new[] { "A", "B", "C", "D" };
            (string, List<int>) Run()
            {
                var rng = new SeededRng(99);
                var s = MatchEngine.NewLevel1(names, rng);
                var e = new MatchEngine(s, C, rng);
                return (string.Join(",", s.Fighters.Select(f => f.Pos.Name)), e.TurnOrder.ToList());
            }
            var (p1, o1) = Run(); var (p2, o2) = Run();
            Assert.Equal(p1, p2); Assert.Equal(o1, o2);
            var st = MatchEngine.NewLevel1(names, new SeededRng(99));
            Assert.Equal(st.Map.Spawns[2], st.Fighters[2].Pos);
            Assert.Equal("C", st.Fighters[2].Name);
        }
    }
}
