using System;
using System.Linq;
using ArenaDecision.Core;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using Xunit;
using Xunit.Abstractions;

namespace ArenaDecision.Tests.Core
{
    public class FichaTests
    {
        private const string Goal = "GOAL: finish the match with the most points. Only fighters alive at the end can win: staying alive is the entry ticket, points decide the winner. "
            + "If you are eliminated, you cannot win, whatever your score. Tied leaders share the win.";

        private readonly ITestOutputHelper _out;
        public FichaTests(ITestOutputHelper o) { _out = o; }

        private static ArenaMap Open(int n) =>
            ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());
        private static MatchState S() => MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c3"));
        private static string[] LastLines(string f) =>
            f.Substring(f.IndexOf("LAST:", StringComparison.Ordinal)).Split('\n').Skip(1).Where(l => l.Length > 0).ToArray();

        [Fact] public void Ficha_Score_ShowsStandingOnlyWhenModelsKnowPoints()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c3"), ("C", "a1"));
            s.Round = 4; s.Fighters[0].Points = 10; s.Fighters[1].Points = 60; s.Fighters[2].Points = 90; s.Fighters[2].Alive = false;
            var line = FichaBuilder.Build(s, 0, RulesConfig.Default).Split('\n').Single(l => l.StartsWith("SCORE:"));
            Assert.Equal("SCORE: B 60, you 10 · you are 2nd of 2 alive · rounds left after this one: " + (RulesConfig.Default.MaxRounds - 4), line);
            Assert.DoesNotContain("SCORE:", FichaBuilder.Build(s, 0, new RulesConfig { ModelsKnowPoints = false }));
        }

        [Fact] public void Ficha_StartsWithFixedPrefix()
        {
            var p = FichaBuilder.RulesPrefix(RulesConfig.Default);
            Assert.StartsWith("RULES", p);
            Assert.True(p.Length <= 3250, p.Length.ToString());
            Assert.Equal(p, FichaBuilder.RulesPrefix(RulesConfig.Default));
            Assert.StartsWith(p, FichaBuilder.Build(S(), 0, RulesConfig.Default));
        }

        [Fact] public void Ficha_RulesLine_ShowsCanonicalNamesInFixedOrder()
        {
            var s = MatchState.ForTest(Open(5), ("Flash", "c1"), ("Flash-2", "c3"), ("Kev", "a1"));
            var engine = new MatchEngine(s, RulesConfig.Default, new SeededRng(7));
            var names = engine.TurnOrder.Select(id => s.Fighters[id].Name);
            var expected = "Turn order is fixed for the whole match: " + string.Join(", ", names) + ".";
            s.Round = 2;
            s.Fighters[engine.TurnOrder[0]].Alive = false;
            var ficha = FichaBuilder.Build(s, engine.TurnOrder[1], RulesConfig.Default);
            var prefix = ficha.Split("\nR2 of", StringSplitOptions.None)[0];
            Assert.Contains(expected, prefix.Split('\n'));
        }

        [Fact] public void Ficha_HasGoalAndStepsLines()
        {
            var p = FichaBuilder.RulesPrefix(RulesConfig.Default);
            Assert.Contains(Goal, p.Split('\n'));
            Assert.Contains("The match ends after round 15 or when at most one fighter is alive.", p);
            Assert.Contains("Points: +50 for surviving to the end, +50 per crystal, +1 per hp of damage to a rival, +50 per rival eliminated, "
                + "+50 for being last alive, +150 for opening a treasure chest.", p.Split('\n'));
            Assert.Contains("Distances are Manhattan. Steps = shortest walking path around walls.", p);
        }

        [Fact] public void Ficha_StatesThatZeroValueSourcesGiveNoPoints()
        {
            var c = new RulesConfig { SurviveEndPoints = 0, CrystalPoints = 0, PointsPerDamage = 0, KillPoints = 0, LastStandingPoints = 0, ChestTreasurePoints = 0 };
            var p = FichaBuilder.RulesPrefix(c);
            Assert.Contains("Points: no points for surviving to the end, no points per crystal, no points per hp of damage to a rival, no points per rival eliminated, "
                + "no points for being last alive, no points for opening a treasure chest.", p.Split('\n'));
            Assert.Contains("crystal (no points)", p);
            Assert.Contains("treasure (no points)", p);
            Assert.DoesNotContain("+0", p);
        }

        [Fact] public void Ficha_HiddenPoints_KeepsGoalAndContentsButOmitsScoringRulesAndAwards()
        {
            var c = new RulesConfig { ModelsKnowPoints = false, SurviveEndPoints = 731, CrystalPoints = 732, PointsPerDamage = 733,
                KillPoints = 734, LastStandingPoints = 735, ChestTreasurePoints = 736 };
            var s = S();
            s.Prizes.Add(new Prize(new Coord(0, 0), PrizeKind.Crystal));
            s.Chest = new Chest(new Coord(0, 2), ChestContent.Treasure);
            s.KeyCarrierId = 0;
            s.Events.Add(new GameEvent(GameEventKind.PrizeTaken, 1, 0, amount: c.CrystalPoints, detail: "Crystal"));
            var f = FichaBuilder.Build(s, 0, c);
            Assert.Contains(Goal, f.Split('\n'));
            Assert.DoesNotContain("point", string.Join("\n", f.Split('\n').Where(line => line != Goal && !line.StartsWith("Diplomacy:"))), StringComparison.OrdinalIgnoreCase);
            for (int award = 731; award <= 736; award++) Assert.DoesNotContain(award.ToString(), f);
            Assert.Contains("PRIZES: crystal a1", f);
            Assert.Contains("CHEST at a3 (contains: treasure) · KEY: carried by you", f);
            Assert.Equal(new[] { "R1 you picked up a crystal" }, LastLines(f));
        }

        [Fact] public void Ficha_HasHeaderAndRivalRow()
        {
            var f = FichaBuilder.Build(S(), 0, RulesConfig.Default);
            Assert.Contains("R1 of 15 · you are A at c1 · hp 100 · AP 10/10 · potions 1", f);
            Assert.Contains("STATUS: in reach of 1 rival, fireball ready", f);
            Assert.Matches(@"B\s+c3\s+100\s+2\s+0\s+0", f);
            Assert.EndsWith("LAST: none", f);
            _out.WriteLine(f);
        }

        [Fact] public void Ficha_ShowsDefendingAndBurning()
        {
            var s = S();
            s.Fighters[0].Defending = true; s.Fighters[0].BurnTurnsLeft = 2; s.Fighters[0].FireballReadyRound = 4;
            s.Fighters[1].Defending = true; s.Fighters[1].BurnTurnsLeft = 1;
            s.Fighters[1].DamageDealtTo[0] = 12; s.Fighters[0].DamageTakenFrom[1] = 12; s.Fighters[0].DamageDealtTo[1] = 9;
            var f = FichaBuilder.Build(s, 0, RulesConfig.Default);
            Assert.Contains("STATUS: in reach of 1 rival, defending, burning (2 turns left), fireball ready in R4", f);
            Assert.Contains("B  c3  100  2  12  9  DEFENDING,BURNING", f);
        }

        [Fact] public void Ficha_EliminatedRival()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c3"), ("C", "a1"));
            s.Fighters[2].Alive = false; s.Fighters[2].Hp = 0;
            Assert.Contains("\nC  eliminated\n", FichaBuilder.Build(s, 0, RulesConfig.Default));
        }

        [Fact] public void Ficha_Last_OnlyOwnEvents_OldestFirst_Max6()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c3"), ("C", "a1"));
            s.Events.Add(new GameEvent(GameEventKind.TurnStarted, 1, 0));
            s.Events.Add(new GameEvent(GameEventKind.Moved, 1, 2, from: new Coord(0, 0), to: new Coord(0, 1))); // C only: excluded
            for (int i = 0; i < 4; i++) s.Events.Add(new GameEvent(GameEventKind.Moved, 1, 0, from: new Coord(2, 0), to: new Coord(2, 1)));
            s.Events.Add(new GameEvent(GameEventKind.Damaged, 1, 1, 0, amount: 12, detail: "strike"));
            s.Events.Add(new GameEvent(GameEventKind.Pushed, 1, 0, 1, new Coord(2, 2), new Coord(2, 4)));
            s.Events.Add(new GameEvent(GameEventKind.Eliminated, 2, 0, 1, amount: 100));
            var last = LastLines(FichaBuilder.Build(s, 0, RulesConfig.Default));
            Assert.Equal(6, last.Length);
            Assert.Equal("R1 you c1->c2", last[0]);
            Assert.Equal("R1 B strike->you -12", last[3]);
            Assert.Equal("R1 you shoved B c3->c5", last[4]);
            Assert.Equal("R2 B eliminated by you", last[5]);
        }

        [Fact] public void Ficha_TrimsLast_ToBudget()
        {
            var s = S();
            for (int i = 0; i < 40; i++)
                s.Events.Add(new GameEvent(GameEventKind.Damaged, 1, 1, 0, amount: 1, detail: new string('x', 900)));
            var f = FichaBuilder.Build(s, 0, RulesConfig.Default);
            Assert.True(f.Length <= 4800, f.Length.ToString());
            var n = LastLines(f).Length;
            Assert.InRange(n, 1, 5);
        }

        [Fact] public void Ficha_Last_ChestEvents_OnlyForTheirActor()
        {
            var s = S();
            s.Events.Add(new GameEvent(GameEventKind.KeyTaken, 5, 0));
            s.Events.Add(new GameEvent(GameEventKind.KeyDropped, 5, 0));
            s.Events.Add(new GameEvent(GameEventKind.KeyTaken, 5, 1));
            s.Events.Add(new GameEvent(GameEventKind.ChestOpened, 6, 0, detail: "LegendaryWeapon"));
            Assert.Equal(new[] { "R5 you took the key", "R5 you dropped the key", "R6 you opened the chest: legendary weapon" },
                LastLines(FichaBuilder.Build(s, 0, RulesConfig.Default)));
            Assert.Equal(new[] { "R5 you took the key" }, LastLines(FichaBuilder.Build(s, 1, RulesConfig.Default)));
        }

        private static MatchState Prizey()
        {
            var s = S(); // A c1, B c3 on 5x5
            s.Prizes.Add(new Prize(Coord.Parse("e5"), PrizeKind.Crystal));
            s.Prizes.Add(new Prize(Coord.Parse("a1"), PrizeKind.Potion));
            return s;
        }

        [Fact] public void Ficha_PrizesLine_NearestFirst_OrNone()
        {
            Assert.Contains("PRIZES: none\n", FichaBuilder.Build(S(), 0, RulesConfig.Default));
            Assert.Contains("PRIZES: potion a1 (2 steps), crystal e5 (6 steps)\n", FichaBuilder.Build(Prizey(), 0, RulesConfig.Default));
        }

        [Fact] public void Ficha_Traps_OnlyKnown_HintsOnlyNear_NeverUnknownTrap()
        {
            var s = S();
            s.Traps.Add(new Trap(0, Coord.Parse("c2"), TrapKind.Spikes, Coord.Parse("d2")));   // hidden
            s.Traps.Add(new Trap(1, Coord.Parse("e5"), TrapKind.Poison, Coord.Parse("e4")));   // hidden, hint too far from A (5 steps)
            var f = FichaBuilder.Build(s, 0, RulesConfig.Default);
            Assert.DoesNotContain("KNOWN TRAPS", f);
            Assert.Contains("HINTS: cracked floor at d2\n", f);
            Assert.DoesNotContain("c2", f.Substring(f.IndexOf("PRIZES", StringComparison.Ordinal)));
            Assert.DoesNotContain("e5", f.Substring(f.IndexOf("PRIZES", StringComparison.Ordinal)));
            Assert.DoesNotContain("sulphur at", f);
            s.Fighters[0].KnownTraps.Add(0);
            s.Traps[1].Triggered = true; // triggered traps are known to all
            f = FichaBuilder.Build(s, 0, RulesConfig.Default);
            Assert.Contains("KNOWN TRAPS: spikes c2 (1 step), poison e5 (6 steps)\n", f);
            Assert.DoesNotContain("HINTS", f);
            var fb = FichaBuilder.Build(s, 1, RulesConfig.Default); // B knows only the triggered trap
            Assert.Contains("KNOWN TRAPS: poison e5 (4 steps)\n", fb);
            Assert.Contains("HINTS: cracked floor at d2\n", fb);
        }

        [Fact] public void Ficha_StatusShowsEffects()
        {
            var s = S();
            s.Fighters[0].PoisonRoundsLeft = 2; s.Fighters[0].ExhaustedTurnsLeft = 1; s.Fighters[0].BonusApNextTurn = 3;
            Assert.Contains("STATUS: in reach of 1 rival, fireball ready, poisoned (2 rounds), exhausted (1 more turn), +3 AP next turn\n", FichaBuilder.Build(s, 0, RulesConfig.Default));
        }

        [Fact] public void Ficha_RulesLine_ExplainsPrizesTrapsDetect()
        {
            Assert.Contains("Prizes are taken by stepping on them: crystal +50 points, potion +1 potion (max 2), energy +3 AP next turn. "
                + "Hidden traps trigger every time you step on them: spikes -15 hp, poison -5 hp per round for 3 rounds (Heal cures it), "
                + "exhaustion 5 AP per turn for 2 turns. A hint marks a hidden trap on a cell next to it (up, down, left or right). "
                + "Detect traps 3 AP: reveals traps within 2 cells, only to you.\n", FichaBuilder.RulesPrefix(RulesConfig.Default));
        }

        [Fact] public void Ficha_HintRange_Boundary3Vs4Steps()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "e1"));
            s.Traps.Add(new Trap(0, Coord.Parse("b4"), TrapKind.Spikes, Coord.Parse("c4")));  // 3 steps from c1
            s.Traps.Add(new Trap(1, Coord.Parse("b5"), TrapKind.Poison, Coord.Parse("c5")));  // 4 steps
            var f = FichaBuilder.Build(s, 0, RulesConfig.Default);
            Assert.Contains("HINTS: cracked floor at c4\n", f);
            Assert.DoesNotContain("sulphur at", f);
        }

        [Fact] public void Ficha_Last_DetectWithOnlyKnownTraps_SaysNoNew()
        {
            var s = S();
            s.Traps.Add(new Trap(0, Coord.Parse("c2"), TrapKind.Spikes, Coord.Parse("d2")));
            s.Traps.Add(new Trap(1, Coord.Parse("b1"), TrapKind.Poison, Coord.Parse("b2")));
            s.Fighters[0].KnownTraps.Add(0); s.Fighters[0].KnownTraps.Add(1);
            s.Events.Add(new GameEvent(GameEventKind.TrapsDetected, 5, 0, amount: 0));
            Assert.Equal(new[] { "R5 you detected no new traps (2 known nearby)" }, LastLines(FichaBuilder.Build(s, 0, RulesConfig.Default)));
        }

        [Fact] public void Ficha_RulesLine_NonDefaultValues_EveryFieldWired()
        {
            var c = new RulesConfig { CrystalPoints = 61, MaxPotions = 4, EnergyBonusAp = 6, SpikesDamage = 17, PoisonDamage = 8, PoisonRounds = 5,
                ExhaustedAp = 7, ExhaustedTurns = 4, DetectCost = 9, DetectRange = 6 };
            Assert.Contains("Prizes are taken by stepping on them: crystal +61 points, potion +1 potion (max 4), energy +6 AP next turn. "
                + "Hidden traps trigger every time you step on them: spikes -17 hp, poison -8 hp per round for 5 rounds (Heal cures it), "
                + "exhaustion 7 AP per turn for 4 turns. A hint marks a hidden trap on a cell next to it (up, down, left or right). "
                + "Detect traps 9 AP: reveals traps within 6 cells, only to you.\n", FichaBuilder.RulesPrefix(c));
        }

        [Fact] public void Ficha_Last_OwnDetectAndPrize_NoTrapPositions_NoOthers()
        {
            var s = S();
            s.Traps.Add(new Trap(0, Coord.Parse("c2"), TrapKind.Spikes, Coord.Parse("d2")));
            s.Events.Add(new GameEvent(GameEventKind.TrapsDetected, 5, 0, amount: 2));
            s.Events.Add(new GameEvent(GameEventKind.TrapsDetected, 5, 0, amount: 0));
            s.Events.Add(new GameEvent(GameEventKind.TrapsDetected, 5, 1, amount: 3));
            s.Events.Add(new GameEvent(GameEventKind.PrizeTaken, 5, 0, null, null, Coord.Parse("e5"), 50, "Crystal"));
            s.Events.Add(new GameEvent(GameEventKind.PrizeTaken, 5, 1, null, null, Coord.Parse("e4"), 0, "Potion"));
            var last = LastLines(FichaBuilder.Build(s, 0, RulesConfig.Default));
            Assert.Equal(new[] { "R5 you detected 2 traps", "R5 you detected no traps", "R5 you picked up a crystal (+50)" }, last);
        }

        [Fact] public void Ficha_Budget_20x20_8Players_CapsAndLastHold()
        {
            var names = Enumerable.Range(0, 8).Select(i => "P" + i).ToList();
            var rng = new SeededRng(7);
            var s = MatchEngine.NewLevel1(names, rng);
            _ = new MatchEngine(s, RulesConfig.Default, rng);
            Assert.Equal(20, s.Map.Size);
            Assert.Equal(16, s.Traps.Count);
            for (int i = 0; i < 5; i++) s.Fighters[0].KnownTraps.Add(s.Traps[i].Id);
            s.Fighters[0].Pos = s.Traps[5].HintPos; // standing on a hint cell: at least one HINTS entry
            for (int i = 0; i < 40; i++) s.Events.Add(new GameEvent(GameEventKind.Moved, 1, 0, null, Coord.Parse("a1"), Coord.Parse("a2")));
            var f = FichaBuilder.Build(s, 0, RulesConfig.Default);
            Line(f, "PRIZES: ", 5); Line(f, "KNOWN TRAPS: ", 5);
            Assert.Contains("HINTS: ", f);
            Assert.Equal(FichaBuilder.MaxLast, LastLines(f).Length);
            Assert.True(f.Length <= FichaBuilder.MaxChars, f.Length.ToString());
            Assert.Equal(s.Fighters.Count + 2, s.Prizes.Count);
        }

        private static void Line(string f, string key, int count)
        {
            var line = f.Split('\n').Single(l => l.StartsWith(key));
            Assert.Equal(count, line.Substring(key.Length).Split("), ").Length);
        }
    }
}
