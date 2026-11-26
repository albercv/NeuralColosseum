using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class PrizeTrapTests
    {
        private static readonly RulesConfig C = RulesConfig.Default;

        private static ArenaMap Open(int n) =>
            ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());

        private static GameAction Find(MatchState s, int id, ActionKind k, int? target = null, Direction? dir = null, RulesConfig? c = null) =>
            Rules.LegalActions(s, id, c ?? C).First(a => a.Kind == k && a.TargetId == target && (dir == null || a.Dir == dir));

        private static IReadOnlyList<GameEvent> Do(MatchState s, int id, ActionKind k, int? target = null, Direction? dir = null, RulesConfig? c = null) =>
            Rules.Apply(s, id, Find(s, id, k, target, dir, c), c ?? C);

        private static void Run(MatchEngine e) { while (e.BeginNextTurn() != null) e.EndTurn(); }

        // ---- config ----

        [Fact] public void Defaults_AndPointsText()
        {
            Assert.Equal("surviveEnd=50;crystal=50;damage=1;kill=50;lastStanding=50;chestTreasure=150;pactPerRound=25;alliance=50;allianceFail=100;rounds=15;modelsKnowPoints=1", C.PointsText());
            var c = new RulesConfig { SurviveEndPoints = 7, CrystalPoints = 3, PointsPerDamage = 2, KillPoints = 0, LastStandingPoints = 9, ChestTreasurePoints = 4 };
            Assert.Equal("surviveEnd=7;crystal=3;damage=2;kill=0;lastStanding=9;chestTreasure=4;pactPerRound=25;alliance=50;allianceFail=100;rounds=15;modelsKnowPoints=1", c.PointsText());
            Assert.Equal(2, C.OpenChestCost); Assert.Equal(6, C.ChestKeyMinSteps);
            Assert.Equal("m3.3-2026-11-26", ArenaDecision.Core.Running.MatchRunner.RulesVersion);
        }

        // ---- prizes ----

        [Fact] public void Crystal_GivesConfiguredPoints_AndDisappears()
        {
            var c = new RulesConfig { CrystalPoints = 7 };
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "e5"));
            s.Prizes.Add(new Prize(Coord.Parse("c3"), PrizeKind.Crystal));
            var ev = Do(s, 0, ActionKind.Move, dir: Direction.North, c: c);
            Assert.Equal(7, s.Fighters[0].Points);
            Assert.Empty(s.Prizes);
            Assert.Contains(ev, e => e.Kind == GameEventKind.PrizeTaken && e.ActorId == 0 && e.To == Coord.Parse("c3") && e.Amount == 7);
        }

        [Fact] public void Potion_CapsAtMaxPotions()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "e5"));
            s.Prizes.Add(new Prize(Coord.Parse("c3"), PrizeKind.Potion));
            s.Prizes.Add(new Prize(Coord.Parse("c4"), PrizeKind.Potion));
            Do(s, 0, ActionKind.Move, dir: Direction.North);
            Assert.Equal(2, s.Fighters[0].Potions);
            Do(s, 0, ActionKind.Move, dir: Direction.North);
            Assert.Equal(2, s.Fighters[0].Potions);
            Assert.Empty(s.Prizes);
        }

        [Fact] public void Energy_AddsApNextTurnOnly()
        {
            var s = MatchState.ForTest(Open(6), ("A", "c2"), ("B", "e5"));
            s.Prizes.Add(new Prize(Coord.Parse("c3"), PrizeKind.Energy));
            Do(s, 0, ActionKind.Move, dir: Direction.North);
            Assert.Equal(3, s.Fighters[0].BonusApNextTurn);
            var e = new MatchEngine(s, C, new SeededRng(7));
            var aps = new List<int>();
            for (int i = 0; i < 4; i++) { int id = e.BeginNextTurn()!.Value; if (id == 0) aps.Add(s.Fighters[0].Ap); e.EndTurn(); }
            Assert.Equal(new[] { 13, 10 }, aps);
            Assert.Equal(0, s.Fighters[0].BonusApNextTurn);
        }

        [Fact] public void ShovedFighter_TakesThePrizeOnLanding()
        {
            var s = MatchState.ForTest(Open(6), ("A", "b2"), ("B", "c2"));
            s.Prizes.Add(new Prize(Coord.Parse("e2"), PrizeKind.Crystal));
            Do(s, 0, ActionKind.Shove, 1);
            Assert.Equal(50, s.Fighters[1].Points);
            Assert.Empty(s.Prizes);
        }

        [Fact] public void SpawnPrize_WithNoFreeCell_DoesNothing()
        {
            var s = MatchState.ForTest(ArenaMap.FromAscii("#0#", "#1#"), ("A", "b2"), ("B", "b1"));
            Assert.False(PickupPlacer.TrySpawnPrize(s, new SeededRng(1)));
            Assert.Empty(s.Prizes);
            Assert.Empty(s.Events);
        }

        [Fact] public void SpawnPrize_AvoidsFightersPrizesTrapsWalls()
        {
            // The only floor cell without a fighter is c2.
            var s = MatchState.ForTest(ArenaMap.FromAscii("##.", "#01"), ("A", "b1"), ("B", "c1"));
            s.Traps.Add(new Trap(0, Coord.Parse("c2"), TrapKind.Spikes, Coord.Parse("c1")));
            Assert.False(PickupPlacer.TrySpawnPrize(s, new SeededRng(1)));
            s.Traps.Clear();
            Assert.True(PickupPlacer.TrySpawnPrize(s, new SeededRng(1)));
            Assert.Equal(Coord.Parse("c2"), s.Prizes.Single().Pos);
            Assert.False(PickupPlacer.TrySpawnPrize(s, new SeededRng(1))); // now taken by the prize
            Assert.Single(s.Events, x => x.Kind == GameEventKind.PrizeSpawned);
        }

        [Fact] public void Engine_SpawnsAtRoundsThreeSixNineTwelve_UpToCap()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"));
            var e = new MatchEngine(s, C, new SeededRng(7));
            Run(e);
            var spawns = s.Events.Where(x => x.Kind == GameEventKind.PrizeSpawned).ToList();
            Assert.Equal(new[] { 3, 6, 9, 12 }, spawns.Select(x => x.Round).ToArray()); // round 15 is capped (players + 2 = 4)
            Assert.Equal(4, s.Prizes.Count);
            int i3 = s.Events.FindIndex(x => x.Kind == GameEventKind.PrizeSpawned && x.Round == 3);
            Assert.Equal(GameEventKind.RoundStarted, s.Events[i3 - 1].Kind);
        }

        // ---- traps ----

        private static MatchState WithTrap(TrapKind k, string cell = "c3")
        {
            var s = MatchState.ForTest(Open(6), ("A", "c2"), ("B", "f6"));
            s.Traps.Add(new Trap(0, Coord.Parse(cell), k, Coord.Parse("c4")));
            return s;
        }

        [Fact] public void Spikes_HurtEveryEntry_BecomeKnownToAll()
        {
            var s = WithTrap(TrapKind.Spikes);
            var t = s.Traps[0];
            Assert.False(s.Fighters[1].Knows(t));
            var ev = Do(s, 0, ActionKind.Move, dir: Direction.North);
            Assert.Equal(85, s.Fighters[0].Hp);
            Assert.Equal(0, s.Fighters[0].Points); // own trap: no damage points
            Assert.True(t.Triggered);
            Assert.True(s.Fighters[1].Knows(t));
            Assert.Contains(ev, e => e.Kind == GameEventKind.TrapTriggered && e.TargetId == 0 && e.Amount == 15);
            Do(s, 0, ActionKind.Move, dir: Direction.South);
            Do(s, 0, ActionKind.Move, dir: Direction.North);
            Assert.Equal(70, s.Fighters[0].Hp);
            Assert.Equal(2, s.Events.Count(x => x.Kind == GameEventKind.TrapTriggered));
        }

        [Fact] public void Spikes_CanKillTheWalker_WithoutKillPoints()
        {
            var s = WithTrap(TrapKind.Spikes);
            s.Fighters[0].Hp = 10;
            Do(s, 0, ActionKind.Move, dir: Direction.North);
            Assert.False(s.Fighters[0].Alive);
            Assert.Equal(0, s.Fighters[0].Points);
            Assert.Contains(s.Events, e => e.Kind == GameEventKind.TrapTriggered && e.Amount == 10); // clamped to hp
            Assert.Contains(s.Events, e => e.Kind == GameEventKind.Eliminated && e.TargetId == 0 && e.Amount == 0);
        }

        [Fact] public void Poison_TicksAfterRoundEnd_ThreeTimes_ThenStops()
        {
            var s = WithTrap(TrapKind.Poison);
            Do(s, 0, ActionKind.Move, dir: Direction.North);
            Assert.Equal(3, s.Fighters[0].PoisonRoundsLeft);
            var e = new MatchEngine(s, C, new SeededRng(7));
            for (int i = 0; i < 10 && e.BeginNextTurn() != null; i++) e.EndTurn(); // 5 rounds of 2
            Assert.Equal(85, s.Fighters[0].Hp);
            Assert.Equal(0, s.Fighters[0].PoisonRoundsLeft);
            Assert.Equal(3, s.Events.Count(x => x.Kind == GameEventKind.PoisonTick));
        }

        [Fact] public void Exhaustion_CutsApForTwoTurns()
        {
            var s = WithTrap(TrapKind.Exhaustion);
            Do(s, 0, ActionKind.Move, dir: Direction.North);
            var e = new MatchEngine(s, C, new SeededRng(7));
            var aps = new List<int>();
            for (int i = 0; i < 8; i++) { int id = e.BeginNextTurn()!.Value; if (id == 0) aps.Add(s.Fighters[0].Ap); e.EndTurn(); }
            Assert.Equal(new[] { 5, 5, 10, 10 }, aps);
        }

        [Fact] public void Shove_OntoTrap_TriggersOnce_CreditsShover()
        {
            var s = MatchState.ForTest(Open(6), ("A", "b2"), ("B", "c2"));
            s.Traps.Add(new Trap(0, Coord.Parse("e2"), TrapKind.Spikes, Coord.Parse("e3")));
            Do(s, 0, ActionKind.Shove, 1);
            Assert.Equal(100 - 4 - 15, s.Fighters[1].Hp);
            Assert.Equal(4 + 15, s.Fighters[0].Points);
            Assert.Equal(1, s.Events.Count(x => x.Kind == GameEventKind.TrapTriggered));
            Assert.True(s.Traps[0].Triggered);
        }

        [Fact] public void Shove_OverTrap_OnlyLandingCellTriggers()
        {
            var s = MatchState.ForTest(Open(6), ("A", "b2"), ("B", "c2"));
            s.Traps.Add(new Trap(0, Coord.Parse("d2"), TrapKind.Spikes, Coord.Parse("d3")));
            Do(s, 0, ActionKind.Shove, 1);
            Assert.Equal(Coord.Parse("e2"), s.Fighters[1].Pos);
            Assert.False(s.Traps[0].Triggered);
            Assert.Equal(96, s.Fighters[1].Hp);
        }

        [Fact] public void Shove_OntoPoison_LaterPoisonKill_CreditsShover()
        {
            var s = MatchState.ForTest(Open(6), ("A", "b2"), ("B", "c2"));
            s.Traps.Add(new Trap(0, Coord.Parse("e2"), TrapKind.Poison, Coord.Parse("e3")));
            s.Fighters[1].Hp = 8;
            Do(s, 0, ActionKind.Shove, 1);
            Assert.Equal(0, s.Fighters[0].PoisonRoundsLeft);
            Assert.Equal(3, s.Fighters[1].PoisonRoundsLeft);
            Assert.Equal(0, s.Fighters[1].PoisonSourceId);
            Run(new MatchEngine(s, C, new SeededRng(7)));
            Assert.False(s.Fighters[1].Alive);
            var kill = Assert.Single(s.Events, x => x.Kind == GameEventKind.Eliminated);
            Assert.Equal(0, kill.ActorId);
            Assert.Equal(50, kill.Amount);
            // shove 4 + poison 4 + kill 50 + survive end 50 + last standing 50
            Assert.Equal(4 + 4 + 50 + 50 + 50, s.Fighters[0].Points);
            Assert.Equal(0, s.Fighters[1].Points);
            Assert.DoesNotContain(s.Events, x => x.Kind == GameEventKind.SurviveEnd && x.ActorId == 1);
        }

        [Fact] public void Heal_RemovesPoison()
        {
            var s = MatchState.ForTest(Open(6), ("A", "c2"), ("B", "f6"));
            s.Fighters[0].Hp = 50; s.Fighters[0].PoisonRoundsLeft = 2;
            Do(s, 0, ActionKind.Heal);
            Assert.Equal(0, s.Fighters[0].PoisonRoundsLeft);
        }

        [Fact] public void BurnThenPoison_BothApplyInTheSameRound_InOrder()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"));
            var b = s.Fighters[1];
            b.BurnTurnsLeft = 1; b.BurnSourceId = 0; b.PoisonRoundsLeft = 2; b.PoisonSourceId = 0;
            var e = new MatchEngine(s, C, new SeededRng(7));
            for (int i = 0; i < 2; i++) { e.BeginNextTurn(); e.EndTurn(); }
            e.BeginNextTurn(); // opens round 2 and closes round 1
            Assert.Equal(90, b.Hp);
            int burn = s.Events.FindIndex(x => x.Kind == GameEventKind.BurnTick);
            int poison = s.Events.FindIndex(x => x.Kind == GameEventKind.PoisonTick);
            Assert.True(burn >= 0 && burn < poison);
            Assert.DoesNotContain(s.Events, x => x.Kind == GameEventKind.RoundAlive || x.Kind == GameEventKind.SurviveEnd);
        }

        // ---- detect ----

        [Fact] public void Detect_RevealsTrapsWithinRange_OnlyToTheDetector()
        {
            var s = MatchState.ForTest(Open(8), ("A", "c3"), ("B", "h8"));
            s.Traps.Add(new Trap(0, Coord.Parse("c5"), TrapKind.Spikes, Coord.Parse("c4")));     // distance 2
            s.Traps.Add(new Trap(1, Coord.Parse("c6"), TrapKind.Poison, Coord.Parse("c7")));     // distance 3
            s.Traps.Add(new Trap(2, Coord.Parse("d4"), TrapKind.Exhaustion, Coord.Parse("d5"))); // distance 2
            var ev = Do(s, 0, ActionKind.Detect);
            Assert.Equal(7, s.Fighters[0].Ap);
            Assert.True(s.Fighters[0].Knows(s.Traps[0]));
            Assert.False(s.Fighters[0].Knows(s.Traps[1]));
            Assert.True(s.Fighters[0].Knows(s.Traps[2]));
            Assert.All(s.Traps, t => Assert.False(s.Fighters[1].Knows(t)));
            Assert.All(s.Traps, t => Assert.False(t.Triggered));
            var e = Assert.Single(ev);
            Assert.Equal(GameEventKind.TrapsDetected, e.Kind);
            Assert.Equal(2, e.Amount);
            Assert.Null(e.To); Assert.Null(e.From); Assert.Equal("", e.Detail);
        }

        [Fact] public void Detect_NeedsThreeAp_AndIsLegalEvenWithNothingNear()
        {
            var s = MatchState.ForTest(Open(6), ("A", "c2"), ("B", "f6"));
            Assert.Contains(Rules.LegalActions(s, 0, C), a => a.Kind == ActionKind.Detect);
            s.Fighters[0].Ap = 2;
            Assert.DoesNotContain(Rules.LegalActions(s, 0, C), a => a.Kind == ActionKind.Detect);
            s.Fighters[0].Ap = 3;
            Assert.Equal(0, Assert.Single(Do(s, 0, ActionKind.Detect)).Amount);
        }

        [Fact] public void Detect_Describe()
        {
            var s = MatchState.ForTest(Open(6), ("A", "c2"), ("B", "f6"));
            Assert.Equal("Detect traps (3 AP, reveals traps within 2 cells)", Find(s, 0, ActionKind.Detect).Describe(s, C));
        }

        // ---- points ----

        [Fact] public void NoPerRoundPoints_SurviveEndPaidOnceAtTheEnd_WithConfiguredValue()
        {
            var c = new RulesConfig { SurviveEndPoints = 7, MaxRounds = 3 };
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"));
            Run(new MatchEngine(s, c, new SeededRng(7)));
            Assert.All(s.Fighters, f => Assert.Equal(7, f.Points));
            Assert.DoesNotContain(s.Events, x => x.Kind == GameEventKind.RoundAlive);
            var paid = s.Events.Where(x => x.Kind == GameEventKind.SurviveEnd).ToList();
            Assert.Equal(2, paid.Count);
            Assert.All(paid, x => Assert.Equal(7, x.Amount));
            Assert.Equal(GameEventKind.LevelEnded, s.Events.Last().Kind);
            Assert.True(s.Events.IndexOf(paid.Last()) < s.Events.Count - 1);
        }

        [Fact] public void KillPointsZero_StillPaysDamage()
        {
            var c = new RulesConfig { KillPoints = 0 };
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"));
            s.Fighters[1].Hp = 10;
            Do(s, 0, ActionKind.Strike, 1, c: c);
            Assert.Equal(10, s.Fighters[0].Points);
            Assert.Contains(s.Events, e => e.Kind == GameEventKind.Eliminated && e.Amount == 0);
        }

        // ---- fix round 1 ----

        [Fact] public void LastTurnKill_PaysSurviveEndThenLastStandingToSurvivor()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"));
            var e = new MatchEngine(s, C, new SeededRng(7));
            int first = e.BeginNextTurn()!.Value; e.EndTurn();
            int second = e.BeginNextTurn()!.Value;
            s.Fighters[first].Hp = 10;
            Do(s, second, ActionKind.Strike, first);
            e.EndTurn();
            Assert.True(e.LevelOver);
            Assert.Equal(10 + 50 + 50 + 50, s.Fighters[second].Points);
            Assert.Single(s.Events, x => x.Kind == GameEventKind.SurviveEnd);
            Assert.Equal(0, s.Fighters[first].Points);
        }

        [Fact] public void PoisonTick_IgnoresDefend()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"), ("C", "a6"));
            var e = new MatchEngine(s, C, new SeededRng(7));
            for (int i = 0; i < 3; i++) { e.BeginNextTurn(); e.EndTurn(); }
            s.Fighters[0].PoisonRoundsLeft = 2; s.Fighters[0].PoisonSourceId = 1; s.Fighters[0].Defending = true;
            e.BeginNextTurn(); // closes round 1: poison tick
            Assert.Equal(100 - C.PoisonDamage, s.Fighters[0].Hp);
        }

        [Fact] public void LastStandingFinish_RunsNoPoisonTick()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"));
            var e = new MatchEngine(s, C, new SeededRng(7));
            int first = e.BeginNextTurn()!.Value; e.EndTurn();
            int second = e.BeginNextTurn()!.Value;
            s.Fighters[first].Hp = 10;
            s.Fighters[second].PoisonRoundsLeft = 2; s.Fighters[second].PoisonSourceId = first;
            Do(s, second, ActionKind.Strike, first);
            e.EndTurn();
            Assert.True(e.LevelOver);
            Assert.DoesNotContain(s.Events, x => x.Kind == GameEventKind.PoisonTick);
            Assert.Equal(100, s.Fighters[second].Hp);
            Assert.Equal(2, s.Fighters[second].PoisonRoundsLeft);
        }

        [Fact] public void Heal_Describe_MentionsPoisonCure()
        {
            var s = MatchState.ForTest(Open(6), ("A", "c2"), ("B", "f6"));
            s.Fighters[0].Hp = 50;
            Assert.Equal("Heal (3 AP, +25 hp, potions left 0)", Find(s, 0, ActionKind.Heal).Describe(s, C));
            s.Fighters[0].PoisonRoundsLeft = 2;
            Assert.Equal("Heal (3 AP, +25 hp, cures poison, potions left 0)", Find(s, 0, ActionKind.Heal).Describe(s, C));
            s.Fighters[0].Hp = 100;
            Assert.Equal("Heal (3 AP, cures poison, potions left 0)", Find(s, 0, ActionKind.Heal).Describe(s, C));
        }

        [Fact] public void NoPrizeSpawn_AtMaxRound_EvenWithRoom()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"));
            foreach (var c in new[] { "c3", "d3", "e3" }) s.Prizes.Add(new Prize(Coord.Parse(c), PrizeKind.Crystal));
            var e = new MatchEngine(s, C, new SeededRng(7));
            while (e.BeginNextTurn() != null)
            {
                if (s.Round == 14 && s.Prizes.Count > 3) s.Prizes.RemoveAt(0); // a prize taken before the last round
                e.EndTurn();
            }
            Assert.DoesNotContain(s.Events, x => x.Kind == GameEventKind.PrizeSpawned && x.Round == 15);
            Assert.Contains(s.Events, x => x.Kind == GameEventKind.PrizeSpawned && x.Round == 3);
            Assert.Equal(3, s.Prizes.Count);
        }

        [Fact] public void Detect_UsesManhattan_AndCountsOnlyNewlyRevealed()
        {
            var s = MatchState.ForTest(Open(8), ("A", "c3"), ("B", "h8"));
            s.Traps.Add(new Trap(0, Coord.Parse("d5"), TrapKind.Spikes, Coord.Parse("d6"))); // Manhattan 3, Chebyshev 2
            s.Traps.Add(new Trap(1, Coord.Parse("c5"), TrapKind.Poison, Coord.Parse("c6")));
            s.Traps.Add(new Trap(2, Coord.Parse("d4"), TrapKind.Poison, Coord.Parse("d3")));
            s.Traps[2].Triggered = true; // already known to everyone
            Assert.Equal(1, Do(s, 0, ActionKind.Detect).Single().Amount);
            Assert.False(s.Fighters[0].Knows(s.Traps[0]));
            Assert.Equal(0, Do(s, 0, ActionKind.Detect).Single().Amount);
        }

        [Fact] public void EnergyPlusExhaustion_GivesEightAp()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"));
            s.Fighters[0].BonusApNextTurn = 3; s.Fighters[0].ExhaustedTurnsLeft = 2;
            var e = new MatchEngine(s, C, new SeededRng(7));
            for (int i = 0; i < 2; i++) { int id = e.BeginNextTurn()!.Value; if (id == 0) Assert.Equal(8, s.Fighters[0].Ap); e.EndTurn(); }
        }

        [Fact] public void Spikes_IgnoreDefend()
        {
            var s = MatchState.ForTest(Open(6), ("A", "b2"), ("B", "c2"));
            s.Traps.Add(new Trap(0, Coord.Parse("e2"), TrapKind.Spikes, Coord.Parse("e3")));
            s.Fighters[1].Defending = true;
            Do(s, 0, ActionKind.Shove, 1);
            Assert.Equal(100 - 2 - 15, s.Fighters[1].Hp); // shove halved, spikes not
        }

        [Fact] public void NonDefaultDamageAndLastStandingPoints_Apply()
        {
            var c = new RulesConfig { PointsPerDamage = 2, LastStandingPoints = 9 };
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"));
            Do(s, 0, ActionKind.Strike, 1, c: c);
            Assert.Equal(24, s.Fighters[0].Points);
            var s2 = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "c1"));
            var e = new MatchEngine(s2, c, new SeededRng(7));
            var b = s2.Fighters[e.TurnOrder[0]]; var a = s2.Fighters[e.TurnOrder[1]];
            b.Hp = 5; b.BurnTurnsLeft = 2; b.BurnSourceId = a.Id;
            Assert.Null(e.BeginNextTurn());
            Assert.Equal(5 * 2 + 50 + 50 + 9, a.Points); // damage + kill + survive end + last standing
        }

        [Fact] public void SpawnCap_CountsPlayers_NotSurvivors()
        {
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"), ("C", "a6"));
            s.Fighters[2].Alive = false;
            foreach (var c in new[] { "c3", "d3", "e3", "e4" }) s.Prizes.Add(new Prize(Coord.Parse(c), PrizeKind.Crystal));
            Run(new MatchEngine(s, C, new SeededRng(7)));
            Assert.Single(s.Events, x => x.Kind == GameEventKind.PrizeSpawned && x.Round == 3);
        }

        [Fact] public void Prizes_NeverOnHintCells()
        {
            var s = MatchState.ForTest(ArenaMap.FromAscii("##.", "#01"), ("A", "b1"), ("B", "c1"));
            s.Traps.Add(new Trap(0, Coord.Parse("a1"), TrapKind.Spikes, Coord.Parse("c2")));
            Assert.False(PickupPlacer.TrySpawnPrize(s, new SeededRng(1)));
            for (int players = 2; players <= 8; players++)
                for (ulong seed = 1; seed <= 50; seed++)
                {
                    var st = MatchEngine.NewLevel1(Enumerable.Range(0, players).Select(i => "P" + i).ToList(), new SeededRng(seed));
                    Assert.DoesNotContain(st.Prizes, p => st.Traps.Any(t => t.HintPos == p.Pos));
                }
        }

        [Fact] public void Heal_LegalWhilePoisoned_EvenAtFullHp()
        {
            var s = MatchState.ForTest(Open(6), ("A", "c2"), ("B", "f6"));
            Assert.DoesNotContain(Rules.LegalActions(s, 0, C), a => a.Kind == ActionKind.Heal);
            s.Fighters[0].PoisonRoundsLeft = 2;
            Do(s, 0, ActionKind.Heal);
            Assert.Equal(0, s.Fighters[0].PoisonRoundsLeft);
            Assert.Equal(100, s.Fighters[0].Hp);
        }

        [Fact] public void InitialPrizes_AreLoggedAtRoundOne()
        {
            var s = MatchEngine.NewLevel1(new[] { "A", "B", "C" }, new SeededRng(9));
            var e = new MatchEngine(s, C, new SeededRng(9));
            e.BeginNextTurn();
            var logged = s.Events.Where(x => x.Kind == GameEventKind.PrizeSpawned).ToList();
            Assert.Equal(5, logged.Count);
            Assert.All(logged, x => Assert.Equal(1, x.Round));
            Assert.Equal(s.Prizes.Select(p => p.Pos), logged.Select(x => x.To!.Value));
            Assert.Equal(GameEventKind.RoundStarted, s.Events[0].Kind);
        }

        [Fact] public void SurviveEndZero_EmitsNoEvent()
        {
            var c = new RulesConfig { SurviveEndPoints = 0, MaxRounds = 2 };
            var s = MatchState.ForTest(Open(6), ("A", "a1"), ("B", "f6"));
            Run(new MatchEngine(s, c, new SeededRng(7)));
            Assert.DoesNotContain(s.Events, x => x.Kind == GameEventKind.SurviveEnd);
        }

        // ---- placement ----

        [Fact] public void Placement_Rules_ForTwoToEightPlayers_Over200Seeds()
        {
            for (int players = 2; players <= 8; players++)
                for (ulong seed = 1; seed <= 200; seed++)
                {
                    var s = MatchEngine.NewLevel1(Enumerable.Range(0, players).Select(i => "P" + i).ToList(), new SeededRng(seed));
                    var m = s.Map;
                    string why = players + "/" + seed;
                    Assert.True(MapGenerator.FloorConnected(m), why);
                    Assert.Equal(m.Size * m.Size / 25, s.Traps.Count);
                    Assert.Equal(players + 2, s.Prizes.Count);
                    var cells = s.Traps.Select(t => t.Pos).Concat(s.Prizes.Select(p => p.Pos)).ToList();
                    Assert.Equal(cells.Count, cells.Distinct().Count());
                    foreach (var c in cells)
                    {
                        Assert.True(m.InBounds(c) && !m.IsWall(c), why);
                        Assert.All(m.Spawns, sp => Assert.True(sp.Chebyshev(c) > 1, why));
                    }
                    foreach (var t in s.Traps)
                    {
                        Assert.Equal(1, t.Pos.Manhattan(t.HintPos));
                        Assert.True(m.InBounds(t.HintPos) && !m.IsWall(t.HintPos), why);
                        Assert.DoesNotContain(s.Traps, o => o.Pos == t.HintPos);
                        Assert.False(t.Triggered);
                    }
                    Assert.Equal(s.Traps.Count, s.Traps.Select(t => t.HintPos).Distinct().Count());
                    Assert.Equal(Enumerable.Range(0, s.Traps.Count), s.Traps.Select(t => t.Id));
                    var kinds = s.Traps.GroupBy(t => t.Kind).Select(g => g.Count()).ToList();
                    Assert.Equal(3, kinds.Count);
                    Assert.True(kinds.Max() - kinds.Min() <= 1, why);
                }
        }

        [Fact] public void Placement_IsDeterministic_AndMixesPrizeKinds()
        {
            var names = new[] { "A", "B", "C" };
            var a = MatchEngine.NewLevel1(names, new SeededRng(5));
            var b = MatchEngine.NewLevel1(names, new SeededRng(5));
            Assert.Equal(a.Traps.Select(t => (t.Pos, t.Kind, t.HintPos)), b.Traps.Select(t => (t.Pos, t.Kind, t.HintPos)));
            Assert.Equal(a.Prizes.Select(p => (p.Pos, p.Kind)), b.Prizes.Select(p => (p.Pos, p.Kind)));
            var kinds = new HashSet<PrizeKind>();
            for (ulong seed = 1; seed <= 50; seed++)
                foreach (var p in MatchEngine.NewLevel1(names, new SeededRng(seed)).Prizes) kinds.Add(p.Kind);
            Assert.Equal(3, kinds.Count);
        }
    }
}
