using System.Linq;
using ArenaDecision.Core;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class OutcomeTests
    {
        private static ArenaMap Open(int n) => ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());
        private static string Desc(MatchState s, ActionKind k, Direction? dir = null) =>
            Rules.LegalActions(s, 0, RulesConfig.Default).Single(a => a.Kind == k && (dir == null || a.Dir == dir)).Describe(s);

        [Fact] public void Strike_Defending_HalvesDamage()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("KEV", "c2"));
            s.Fighters[1].Hp = 30; s.Fighters[1].Defending = true;
            Assert.Equal("Strike KEV (2 AP - KEV is defending, half damage: 6 dmg, KEV hp 30 -> 24, +6 points)", Desc(s, ActionKind.Strike));
        }

        [Fact] public void HeavyStrike_IgnoresDefense()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("KEV", "c2"));
            s.Fighters[1].Defending = true;
            Assert.Equal("Heavy strike KEV (4 AP, ignores defense: 22 dmg, KEV hp 100 -> 78, +22 points)", Desc(s, ActionKind.HeavyStrike));
        }

        [Fact] public void Strike_Kill_CapsDamageAndAddsKillPoints()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("KEV", "c2"));
            s.Fighters[1].Hp = 5;
            Assert.Equal("Strike KEV (2 AP: 5 dmg, KEV hp 5 -> 0, ELIMINATES KEV, +55 points)", Desc(s, ActionKind.Strike));
        }

        [Fact] public void Arrow_AndShove_Outcomes()
        {
            var s = MatchState.ForTest(Open(5), ("A", "a1"), ("KEV", "d1"), ("PPLX", "a2"));
            Assert.Equal("Arrow at KEV (3 AP, distance 3: 9 dmg, KEV hp 100 -> 91, +9 points)", Desc(s, ActionKind.Arrow));
            Assert.Equal("Shove PPLX north (2 AP, lands on a4: 4 dmg, PPLX hp 100 -> 96, +4 points)", Desc(s, ActionKind.Shove));
        }

        [Fact] public void Fireball_HitsSelf_PointsOnlyForRivals_AndEliminates()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("KEV", "c2"), ("CLEF", "d2"));
            s.Fighters[1].Hp = 30; s.Fighters[0].Hp = 61; s.Fighters[2].Hp = 10;
            Assert.Equal("Fireball centered on KEV (5 AP, also hits: you, CLEF: KEV -14 (hp 30 -> 16), you -14 (hp 61 -> 47), CLEF -10 (hp 10 -> 0, ELIMINATES CLEF), +74 points, burns 2 rounds)",
                Rules.LegalActions(s, 0, RulesConfig.Default).Single(a => a.Kind == ActionKind.Fireball && a.TargetId == 1).Describe(s));
        }

        [Fact] public void Move_Danger_ZeroOrOne()
        {
            var s = MatchState.ForTest(Open(20), ("A", "a1"), ("KEV", "t20"));
            Assert.EndsWith("; no rival can reach you there", Desc(s, ActionKind.Move, Direction.North));
            s.Fighters[1].Pos = Coord.Parse("a9"); // 6 steps to a3, beside the destination a2: a strike next turn
            Assert.EndsWith("; 1 rival can attack you there", Desc(s, ActionKind.Move, Direction.North));
        }

        [Fact] public void Danger_ArrowOnlyThreat()
        {
            var c = new RulesConfig { ActionPoints = 4 }; // strike budget 2 steps
            var s = MatchState.ForTest(Open(20), ("A", "a1"), ("KEV", "a6"));
            Assert.Equal(1, Outcome.Danger(s, s.Fighters[0], Coord.Parse("a2"), c)); // 4 apart: 3 steps to a3 > 2, but in arrow range with a clear line
            s.Fighters[1].Pos = Coord.Parse("a7");
            Assert.Equal(0, Outcome.Danger(s, s.Fighters[0], Coord.Parse("a1"), c)); // 6 apart: out of arrow range and 5 steps from a neighbour
        }

        [Fact] public void Danger_WallBlocksStrikeAndArrow()
        {
            var rows = Enumerable.Repeat("...#.....", 9).ToArray(); // solid wall column d: no path, no line of sight
            var s = MatchState.ForTest(ArenaMap.FromAscii(rows), ("A", "a1"), ("KEV", "e1"));
            Assert.Equal(0, Outcome.Danger(s, s.Fighters[0], Coord.Parse("c1"), RulesConfig.Default));
        }

        [Fact] public void Heal_ReportsRealGain()
        {
            var s = MatchState.ForTest(Open(5), ("A", "a1"), ("KEV", "e5"));
            s.Fighters[0].Hp = 90;
            Assert.Equal("Heal (3 AP, +10 hp, potions left 0)", Desc(s, ActionKind.Heal));
        }

        [Fact] public void Status_LowHpThreshold_AndReach()
        {
            var s = MatchState.ForTest(Open(20), ("A", "a1"), ("KEV", "t20"));
            s.Fighters[0].Hp = 30;
            Assert.DoesNotContain("LOW HP", FichaBuilder.Build(s, 0, RulesConfig.Default));
            s.Fighters[0].Hp = 29;
            Assert.Contains("STATUS: LOW HP, fireball ready\n", FichaBuilder.Build(s, 0, RulesConfig.Default));
            s.Fighters[1].Pos = Coord.Parse("a3");
            Assert.Contains("STATUS: LOW HP, in reach of 1 rival, fireball ready\n", FichaBuilder.Build(s, 0, RulesConfig.Default));
        }

        private static MatchState ShoveState(int kevHp, bool known, TrapKind kind = TrapKind.Spikes)
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("KEV", "c4"));
            s.Fighters[1].Hp = kevHp;
            s.Traps.Add(new Trap(0, Coord.Parse("c5"), kind, Coord.Parse("b5")));
            if (known) s.Fighters[0].KnownTraps.Add(0);
            return s;
        }

        [Fact] public void Shove_KnownSpikes_CountsSpikeDamage()
        {
            Assert.Equal("Shove KEV north (2 AP, lands on c5 - KNOWN TRAP: spikes: 19 dmg (4 shove + 15 spikes), KEV hp 100 -> 81, +19 points)",
                Desc(ShoveState(100, true), ActionKind.Shove));
        }

        [Fact] public void Shove_KnownSpikes_Kill()
        {
            Assert.Equal("Shove KEV north (2 AP, lands on c5 - KNOWN TRAP: spikes: 15 dmg (4 shove + 11 spikes), KEV hp 15 -> 0, ELIMINATES KEV, +65 points)",
                Desc(ShoveState(15, true), ActionKind.Shove));
        }

        [Fact] public void Shove_UnknownTrap_StaysInvisible()
        {
            var d = Desc(ShoveState(15, false), ActionKind.Shove);
            Assert.Equal("Shove KEV north (2 AP, lands on c5: 4 dmg, KEV hp 15 -> 11, +4 points)", d);
            Assert.DoesNotContain("TRAP", d);
            Assert.DoesNotContain("spikes", d);
            // the engine really does more: the unknown trap is real
            var s = ShoveState(15, false);
            Rules.Apply(s, 0, Rules.LegalActions(s, 0, RulesConfig.Default).Single(a => a.Kind == ActionKind.Shove), RulesConfig.Default);
            Assert.False(s.Fighters[1].Alive);
        }

        [Fact] public void Shove_KnownSpikes_MatchesEngine()
        {
            var s = ShoveState(100, true);
            var a = Rules.LegalActions(s, 0, RulesConfig.Default).Single(x => x.Kind == ActionKind.Shove);
            Rules.Apply(s, 0, a, RulesConfig.Default);
            Assert.Equal(81, s.Fighters[1].Hp);
            Assert.Equal(19, s.Fighters[0].Points);
        }

        [Fact] public void Shove_KnownPoison_NotesPoison()
        {
            Assert.Equal("Shove KEV north (2 AP, lands on c5 - KNOWN TRAP: poison: 4 dmg, KEV hp 100 -> 96, +4 points, then poisoned (-5 hp per round for 3 rounds))",
                Desc(ShoveState(100, true, TrapKind.Poison), ActionKind.Shove));
        }

        [Fact] public void Shove_Kill_DoesNotLand_AndPrizeIsNamed()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("KEV", "c4"));
            s.Fighters[1].Hp = 3;
            Assert.Equal("Shove KEV north (2 AP: 3 dmg, KEV hp 3 -> 0, ELIMINATES KEV, +53 points)", Desc(s, ActionKind.Shove));
            s.Fighters[1].Hp = 100;
            s.Prizes.Add(new Prize(Coord.Parse("c5"), PrizeKind.Crystal));
            Assert.Equal("Shove KEV north (2 AP, lands on c5 - KEV takes the crystal: 4 dmg, KEV hp 100 -> 96, +4 points)", Desc(s, ActionKind.Shove));
        }

        [Fact] public void Shove_OntoTheKey_SaysTheTargetTakesIt()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("KEV", "c4"));
            s.KeyPos = Coord.Parse("c5");
            Assert.Equal("Shove KEV north (2 AP, lands on c5 - KEV takes the key: 4 dmg, KEV hp 100 -> 96, +4 points)", Desc(s, ActionKind.Shove));
        }

        [Fact] public void Fireball_DefendingTarget_AndSelfKill_AndAllKillNoBurn()
        {
            var s = MatchState.ForTest(Open(5), ("A", "a1"), ("KEV", "c2"));
            s.Fighters[1].Defending = true;
            Assert.Equal("Fireball centered on KEV (5 AP: KEV -7 (hp 100 -> 93), +7 points, burns 2 rounds)", Desc(s, ActionKind.Fireball));
            var t = MatchState.ForTest(Open(5), ("A", "c2"), ("KEV", "c3"));
            t.Fighters[0].Hp = 10; t.Fighters[1].Hp = 10;
            Assert.Equal("Fireball centered on KEV (5 AP, also hits: you: KEV -10 (hp 10 -> 0, ELIMINATES KEV), you -10 (hp 10 -> 0, you die), +60 points)", Desc(t, ActionKind.Fireball));
        }

        [Fact] public void Danger_Plural_Boundary_AndWiring()
        {
            var s = MatchState.ForTest(Open(20), ("A", "a1"), ("K1", "a10"), ("K2", "a11"));
            Assert.Equal(1, Outcome.Danger(s, s.Fighters[0], Coord.Parse("a1"), RulesConfig.Default)); // a10: 8 steps to a2 (counts); a11: 9 (does not)
            s.Fighters[2].Pos = Coord.Parse("b9");
            Assert.Equal(2, Outcome.Danger(s, s.Fighters[0], Coord.Parse("a1"), RulesConfig.Default));
            Assert.Contains("STATUS: in reach of 2 rivals, fireball ready\n", FichaBuilder.Build(s, 0, RulesConfig.Default));
            var w = MatchState.ForTest(ArenaMap.FromAscii(Enumerable.Repeat("...#.....", 9).ToArray()), ("A", "a1"), ("KEV", "e1"));
            Assert.Equal("Move east (to b1) - no rival can reach you there", Desc(w, ActionKind.Move, Direction.East));
        }
    }
}
