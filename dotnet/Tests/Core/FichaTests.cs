using System;
using System.Linq;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using Xunit;
using Xunit.Abstractions;

namespace ArenaDecision.Tests.Core
{
    public class FichaTests
    {
        private readonly ITestOutputHelper _out;
        public FichaTests(ITestOutputHelper o) { _out = o; }

        private static ArenaMap Open(int n) =>
            ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());
        private static MatchState S() => MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c3"));
        private static string[] LastLines(string f) =>
            f.Substring(f.IndexOf("LAST:", StringComparison.Ordinal)).Split('\n').Skip(1).Where(l => l.Length > 0).ToArray();

        [Fact] public void Ficha_StartsWithFixedPrefix()
        {
            var p = FichaBuilder.RulesPrefix(RulesConfig.Default);
            Assert.StartsWith("RULES", p);
            Assert.True(p.Length <= 1300, p.Length.ToString());
            Assert.Equal(p, FichaBuilder.RulesPrefix(RulesConfig.Default));
            Assert.StartsWith(p, FichaBuilder.Build(S(), 0, RulesConfig.Default));
        }

        [Fact] public void Ficha_HasGoalAndStepsLines()
        {
            var p = FichaBuilder.RulesPrefix(RulesConfig.Default);
            Assert.Contains("GOAL: win the match in as few rounds as possible: eliminate every rival. The match ends after round 15. "
                + "Every AP you leave unused and every move that does not bring you closer to a rival is wasted. "
                + "Points: damage dealt 1 per hp, kill +100, last standing +50.\n", p);
            Assert.Contains("Distances are Manhattan. Steps = shortest walking path around walls.", p);
        }

        [Fact] public void Ficha_HasHeaderAndRivalRow()
        {
            var f = FichaBuilder.Build(S(), 0, RulesConfig.Default);
            Assert.Contains("R1 of 15 · you are A at c1 · hp 100 · AP 10/10 · potions 1", f);
            Assert.Contains("STATUS: fireball ready", f);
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
            Assert.Contains("STATUS: defending, burning (2 turns left), fireball ready in R4", f);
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
    }
}
