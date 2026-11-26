using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Core.Running;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    /// <summary>Fix round 1 of rules m3: chest-aware BFS everywhere, key drops, runner-level opening, ficha flags, text bounds.</summary>
    public class ChestFixTests
    {
        private static readonly RulesConfig C = RulesConfig.Default;
        private static ArenaMap Open(int n) => ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());
        private static ArenaMap Row(int n) => ArenaMap.FromAscii(new string('.', n));
        private static Coord P(string n) => Coord.Parse(n);

        private static MatchState WithChest(MatchState s, string chest, ChestContent k, string? key = null, int carrier = -1)
        {
            s.Chest = new Chest(P(chest), k); s.ChestSpawned = true;
            if (key != null) s.KeyPos = P(key);
            s.KeyCarrierId = carrier;
            return s;
        }

        private static GameAction Find(MatchState s, int id, ActionKind k, int? target = null, Direction? dir = null, RulesConfig? c = null) =>
            Rules.LegalActions(s, id, c ?? C).First(a => a.Kind == k && a.TargetId == target && (dir == null || a.Dir == dir));

        private static IReadOnlyList<GameEvent> Do(MatchState s, int id, ActionKind k, int? target = null, Direction? dir = null) =>
            Rules.Apply(s, id, Find(s, id, k, target, dir), C);

        // ---- chest blocks every BFS ----

        [Fact] public void Danger_TreatsTheChestAsBlocked()
        {
            // one-row corridor: the rival at i1 is 8 steps from a1 (a strike threat); a chest at e1 cuts the only path
            var s = MatchState.ForTest(Row(9), ("A", "a1"), ("B", "i1"));
            Assert.Equal(1, Outcome.Danger(s, s.Fighters[0], P("a1"), C));
            WithChest(s, "e1", ChestContent.Treasure, "a1");
            Assert.Equal(0, Outcome.Danger(s, s.Fighters[0], P("a1"), C));
            Assert.EndsWith("no rival can reach you there", Find(s, 0, ActionKind.Move, dir: Direction.East).Describe(s, C));
        }

        [Fact] public void MoveHints_PrizeAndRivalSteps_TreatTheChestAsBlocked()
        {
            var s = MatchState.ForTest(Row(9), ("A", "a1"), ("B", "i1"));
            s.Prizes.Add(new Prize(P("c1"), PrizeKind.Crystal));
            Assert.Contains("closer to crystal at c1: 2 -> 1 steps", Find(s, 0, ActionKind.Move, dir: Direction.East).Describe(s, C));
            WithChest(s, "b1", ChestContent.Treasure, "i1"); // chest right in front: no Move east, and the prize is unreachable
            Assert.DoesNotContain(Rules.LegalActions(s, 0, C), a => a.Kind == ActionKind.Move);
            Assert.Equal(-1, MapGenerator.Distances(s.Map, P("a1"), P("b1"))[2, 0]);
            var t = MatchState.ForTest(Row(9), ("A", "d1"), ("B", "i1"));
            WithChest(t, "f1", ChestContent.Treasure, "a1");
            var east = Find(t, 0, ActionKind.Move, dir: Direction.East).Describe(t, C);
            Assert.DoesNotContain("closer to B", east); // rival unreachable: no rival hint at all
        }

        [Fact] public void FichaSteps_TreatTheChestAsBlocked()
        {
            var s = MatchState.ForTest(Open(5), ("A", "a3"), ("B", "e1"));
            s.Prizes.Add(new Prize(P("e3"), PrizeKind.Crystal));
            Assert.Contains("crystal e3 (4 steps)", FichaBuilder.Build(s, 0, C));
            WithChest(s, "c3", ChestContent.Treasure, "e5");
            Assert.Contains("crystal e3 (6 steps)", FichaBuilder.Build(s, 0, C));
        }

        // ---- danger rule details (Task F residuals) ----

        [Fact] public void Danger_FightersDoNotBlockAStrikersPath()
        {
            var s = MatchState.ForTest(Row(9), ("A", "a1"), ("C", "e1"), ("B", "i1"));
            // C (4 away: arrow) and B (8 steps behind C: strike) both count; C standing in B's way changes nothing
            Assert.Equal(2, Outcome.Danger(s, s.Fighters[0], P("a1"), C));
        }

        [Fact] public void MoveText_ArrowOnlyThreat()
        {
            var c = new RulesConfig { ActionPoints = 4 }; // strike budget 2: a rival 5 steps away can only shoot
            var s = MatchState.ForTest(Row(8), ("A", "a1"), ("B", "g1"));
            s.Fighters[0].Ap = 4;
            Assert.Equal("Move east (to b1) - 1 rival can attack you there",
                Find(s, 0, ActionKind.Move, dir: Direction.East, c: c).Describe(s, c).Replace(" - " + "closer to B: 6 -> 5 steps; ", " - "));
            var far = MatchState.ForTest(Row(8), ("A", "a1"), ("B", "h1")); // distance 6 from b1: out of arrow range
            far.Fighters[0].Ap = 4;
            Assert.EndsWith("no rival can reach you there", Find(far, 0, ActionKind.Move, dir: Direction.East, c: c).Describe(far, c));
        }

        // ---- key drops ----

        [Fact] public void KeyDrops_OnPoisonTick_BurnTick_AndSpikes()
        {
            // poison tick at the end of a round
            var p = WithChest(MatchState.ForTest(Open(8), ("A", "a1"), ("B", "h8")), "d4", ChestContent.Treasure, carrier: 1);
            var e = new MatchEngine(p, C, new SeededRng(7));
            for (int i = 0; i < 2; i++) { e.BeginNextTurn(); e.EndTurn(); }
            p.Fighters[1].Hp = 3; p.Fighters[1].PoisonRoundsLeft = 2; p.Fighters[1].PoisonSourceId = 0;
            Assert.Null(e.BeginNextTurn());
            Assert.Equal(P("h8"), p.KeyPos); Assert.Equal(-1, p.KeyCarrierId);
            Assert.Single(p.Events, x => x.Kind == GameEventKind.KeyDropped && x.To == P("h8"));
            // burn tick at the start of the carrier's turn
            var b = WithChest(MatchState.ForTest(Open(8), ("A", "a1"), ("B", "h8")), "d4", ChestContent.Treasure, carrier: 1);
            var e2 = new MatchEngine(b, C, new SeededRng(7));
            if (e2.TurnOrder[0] != 1) { e2.BeginNextTurn(); e2.EndTurn(); }
            b.Fighters[1].Hp = 3; b.Fighters[1].BurnTurnsLeft = 2; b.Fighters[1].BurnSourceId = 0;
            e2.BeginNextTurn();
            Assert.Equal(P("h8"), b.KeyPos);
            Assert.Single(b.Events, x => x.Kind == GameEventKind.KeyDropped);
            // spikes on a move: the key lands on the trap cell
            var t = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "h8")), "g1", ChestContent.Treasure, carrier: 0);
            t.Traps.Add(new Trap(0, P("d4"), TrapKind.Spikes, P("d5")));
            t.Fighters[0].Hp = 10;
            var ev = Do(t, 0, ActionKind.Move, dir: Direction.East);
            Assert.Contains(ev, x => x.Kind == GameEventKind.KeyDropped && x.To == P("d4"));
            Assert.Equal(P("d4"), t.KeyPos);
        }

        [Fact] public void ShovedCarrier_KeepsTheKey_AndDropsItWhereItDiesLater()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c4"), ("B", "d4")), "g1", ChestContent.Treasure, carrier: 1);
            Do(s, 0, ActionKind.Shove, 1);
            Assert.Equal(P("f4"), s.Fighters[1].Pos); Assert.Equal(1, s.KeyCarrierId); Assert.Null(s.KeyPos);
            Rules.DealDamage(s, 0, s.Fighters[1], 999, true, C, "x");
            Assert.Equal(P("f4"), s.KeyPos);
        }

        // ---- runner-level ----

        private sealed class OpenerBrain : IBrain
        {
            public string Name => "OPENER";
            public Task<TimeSpan> PrepareAsync(CancellationToken ct) => Task.FromResult(TimeSpan.Zero);
            public Task<BrainChoice> ChooseAsync(DecisionRequest r, CancellationToken ct)
            {
                var o = r.Question.Options.FirstOrDefault(x => x.Action?.Kind == ActionKind.OpenChest)
                    ?? r.Question.Options.First(x => x.Action?.Kind == ActionKind.EndTurn);
                return Task.FromResult(new BrainChoice(o.Letter, r.Question.Options.ToDictionary(x => x.Letter, x => x.Letter == o.Letter ? 1.0 : 0.0), 1));
            }
        }

        private static MatchState Scenario(IReadOnlyList<string> names, SeededRng rng) =>
            WithChest(MatchState.ForTest(Open(8), (names[0], "c4"), (names[1], "h8")), "d4", ChestContent.Treasure, carrier: 0);

        [Fact] public async Task MatchRunner_StoresAChestOpenedByTheCarrier()
        {
            var store = new InMemoryMatchStore();
            var runner = new MatchRunner(C, store, null, TimeSpan.FromSeconds(30)) { StateFactory = Scenario };
            var seats = new IBrain[] { new OpenerBrain(), new OpenerBrain() };
            var res = await runner.RunAsync(1, 9, seats, CancellationToken.None);
            var ev = store.Events.Where(x => x.MatchId == res.MatchId).Select(x => x.Event).ToList();
            var o = Assert.Single(ev, x => x.Kind == GameEventKind.ChestOpened);
            Assert.Equal(0, o.ActorId); Assert.Equal(150, o.Amount);
            Assert.Equal(EventLog.Hash(ev), res.EventHash);
            Assert.True(res.Seats[0].Points >= 150);
            var again = await new MatchRunner(C, new InMemoryMatchStore(), null, TimeSpan.FromSeconds(30)) { StateFactory = Scenario }.RunAsync(1, 9, seats, CancellationToken.None);
            Assert.Equal(res.EventHash, again.EventHash);
        }

        [Fact] public async Task RandomBot_EventuallyOpensTheChest_InASeededScenario()
        {
            int opened = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                var store = new InMemoryMatchStore();
                var runner = new MatchRunner(C, store, null, TimeSpan.FromSeconds(30)) { StateFactory = Scenario };
                await runner.RunAsync(1, seed, new IBrain[] { new RandomBot(seed), new RandomBot(seed + 100) }, CancellationToken.None);
                if (store.Events.Any(x => x.Event.Kind == GameEventKind.ChestOpened)) opened++;
            }
            Assert.True(opened > 0, "RandomBot never opened the chest in 20 seeded matches");
        }

        // ---- ficha flags, texts, bounds ----

        [Fact] public void RivalTable_ShowsKeyCarrierAndLegendaryHolder()
        {
            var s = WithChest(MatchState.ForTest(Open(8), ("A", "c1"), ("Flash", "h8"), ("Azar", "a8")), "d4", ChestContent.Treasure, carrier: 1);
            s.Fighters[1].HasLegendaryWeapon = true; s.Fighters[1].Defending = true;
            var f = FichaBuilder.Build(s, 0, C);
            Assert.Matches(@"Flash\s+h8\s+100\s+\d+\s+0\s+0\s+DEFENDING,KEY,LEGENDARY\n", f);
            Assert.Matches(@"Azar\s+a8\s+100\s+\d+\s+0\s+0\s+-\n", f);
            Assert.Contains("state KEY = carries the chest key, LEGENDARY = double weapon damage", f);
        }

        [Fact] public void Rules_MapHintPhrasesToTrapKinds_AndMarkChestAsNotBlockingArrows()
        {
            var p = FichaBuilder.RulesPrefix(C);
            Assert.Contains("Hints: \"cracked floor\" = spikes, \"smell of sulphur\" = poison, \"heavy air\" = exhaustion.\n", p);
            Assert.Contains("blocks movement like a wall (not arrows)", p);
        }

        [Fact] public void PointsText_RecordsTheRoundLimitAndDisclosureSetting()
        {
            Assert.EndsWith(";chestTreasure=150;pactPerRound=25;alliance=50;allianceFail=100;rounds=15;modelsKnowPoints=1", C.PointsText());
            Assert.EndsWith(";rounds=9;modelsKnowPoints=0", new RulesConfig { MaxRounds = 9, ModelsKnowPoints = false }.PointsText());
        }

        [Fact] public void SurviveEnd_IsStampedWithTheLastPlayedRound()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"));
            var c = new RulesConfig { MaxRounds = 5 };
            var e = new MatchEngine(s, c, new SeededRng(7));
            while (e.BeginNextTurn() != null) e.EndTurn();
            Assert.All(s.Events.Where(x => x.Kind == GameEventKind.SurviveEnd), x => Assert.Equal(5, x.Round));
        }

        [Fact] public void OptionTexts_StayWithinTheBound_EightFightersOn20x20()
        {
            var s = MatchEngine.NewLevel1(Enumerable.Range(0, 8).Select(i => "Fighter" + i).ToList(), new SeededRng(11));
            s.Round = 12;
            Assert.True(PickupPlacer.TrySpawnChest(s, C, new SeededRng(3)));
            foreach (var t in s.Traps) foreach (var f in s.Fighters) f.KnownTraps.Add(t.Id);
            int max = 0;
            foreach (var f in s.Alive)
                foreach (var a in Rules.LegalActions(s, f.Id, C)) max = Math.Max(max, a.Describe(s, C).Length);
            Assert.True(max < QuestionBuilder.MaxOptionChars, "longest option " + max);
        }
    }
}
