using System.Linq;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Game;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class LegalActionsTests
    {
        private static ArenaMap Open(int n) =>
            ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());

        private static System.Collections.Generic.List<ActionKind> Kinds(MatchState s, int id = 0) =>
            Rules.LegalActions(s, id, RulesConfig.Default).Select(a => a.Kind).ToList();

        private static string[] Descs(MatchState s, int id = 0) =>
            Rules.LegalActions(s, id, RulesConfig.Default).Select(a => a.Describe(s)).ToArray();

        [Fact]
        public void EndTurn_AlwaysLegal()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c3"));
            s.Fighters[0].Ap = 0;
            Assert.Equal(new[] { ActionKind.EndTurn }, Kinds(s));
        }

        [Fact]
        public void Rival_AtDistance2_AllowsArrowAndFireball_NotMelee()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c3"));
            var k = Kinds(s);
            Assert.Contains(ActionKind.Arrow, k); Assert.Contains(ActionKind.Fireball, k);
            Assert.DoesNotContain(ActionKind.Strike, k); Assert.DoesNotContain(ActionKind.Shove, k);
        }

        [Fact]
        public void Arrow_BlockedByWall()
        {
            var m = ArenaMap.FromAscii(".....", ".....", ".....", ".#...", ".....");
            // wall at b2; A at b1, B at b3 -> wall between
            var s = MatchState.ForTest(m, ("A", "b1"), ("B", "b3"));
            var k = Kinds(s);
            Assert.DoesNotContain(ActionKind.Arrow, k);
            Assert.Contains(ActionKind.Fireball, k);
        }

        [Fact]
        public void LowAp_FiltersByCost()
        {
            // C at distance 2 with line of sight: Arrow is in range, so only AP excludes it
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c2"), ("C", "c3"));
            s.Fighters[0].Ap = 2; s.Fighters[0].Hp = 50;
            var k = Kinds(s);
            Assert.Contains(ActionKind.Strike, k); Assert.Contains(ActionKind.Shove, k);
            foreach (var x in new[] { ActionKind.HeavyStrike, ActionKind.Arrow, ActionKind.Fireball, ActionKind.Defend, ActionKind.Heal })
                Assert.DoesNotContain(x, k);
        }

        [Fact]
        public void Fireball_NotReadyUntilRoundPlus3()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c3"));
            s.Fighters[0].FireballReadyRound = 4;
            s.Round = 2; Assert.DoesNotContain(ActionKind.Fireball, Kinds(s));
            s.Round = 3; Assert.DoesNotContain(ActionKind.Fireball, Kinds(s));
            s.Round = 4; Assert.Contains(ActionKind.Fireball, Kinds(s));
        }

        [Fact]
        public void Heal_NeedsPotionAndMissingHp()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "e5"));
            var a = s.Fighters[0];
            a.Potions = 0; a.Hp = 60; Assert.DoesNotContain(ActionKind.Heal, Kinds(s));
            a.Potions = 1; a.Hp = 100; Assert.DoesNotContain(ActionKind.Heal, Kinds(s));
            a.Hp = 60; Assert.Contains(ActionKind.Heal, Kinds(s));
        }

        [Fact]
        public void Move_NotIntoWallOccupiedOrOutside()
        {
            var m = ArenaMap.FromAscii("...", "...", ".#.");
            var s = MatchState.ForTest(m, ("A", "a1"), ("B", "a2"));
            Assert.DoesNotContain(ActionKind.Move, Kinds(s));
        }

        [Fact]
        public void Defend_NotWhileDefending()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "e5"));
            Assert.Contains(ActionKind.Defend, Kinds(s));
            s.Fighters[0].Defending = true;
            Assert.DoesNotContain(ActionKind.Defend, Kinds(s));
        }

        [Fact]
        public void Order_IsDeterministic()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c4"));
            s.Fighters[0].Hp = 50;
            Assert.Equal(new[]
            {
                ActionKind.Move, ActionKind.Move, ActionKind.Move,
                ActionKind.Strike, ActionKind.HeavyStrike, ActionKind.Shove,
                ActionKind.Fireball, ActionKind.Defend, ActionKind.Heal, ActionKind.Detect, ActionKind.EndTurn
            }, Kinds(s));
            Assert.Equal(new[] { Direction.East, Direction.South, Direction.West },
                Rules.LegalActions(s, 0, RulesConfig.Default).Where(a => a.Kind == ActionKind.Move).Select(a => a.Dir!.Value));
        }

        [Fact]
        public void Describe_PinsStrings()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("KEV", "c2"), ("CLEF", "d2"));
            var d = Descs(s);
            Assert.Contains("Move east (to d1) - away from KEV: 1 -> 2 steps; 2 rivals can attack you there", d);
            Assert.Contains("Strike KEV (2 AP: 12 dmg, KEV hp 100 -> 88, +12 points)", d);
            Assert.Contains("Heavy strike KEV (4 AP, ignores defense: 22 dmg, KEV hp 100 -> 78, +22 points)", d);
            Assert.Contains("Shove KEV north (2 AP, lands on c4: 4 dmg, KEV hp 100 -> 96, +4 points)", d);
            Assert.Contains("Defend (3 AP, half damage until your next turn)", d);
            Assert.Contains("End turn (10 AP left unused)", d);
            Assert.Contains("Fireball centered on KEV (5 AP, also hits: you, CLEF: KEV -14 (hp 100 -> 86), you -14 (hp 100 -> 86), CLEF -14 (hp 100 -> 86), +28 points, burns 2 rounds)", d);
            s.Fighters[1].Defending = true;
            Assert.Contains("Strike KEV (2 AP - KEV is defending, half damage: 6 dmg, KEV hp 100 -> 94, +6 points)", Descs(s));
            s.Fighters[0].Hp = 50;
            Assert.Contains("Heal (3 AP, +25 hp, potions left 0)", Descs(s));
        }

        [Fact]
        public void Describe_MoveHint_CloserAndAway()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("KEV", "c5"));
            Assert.Equal("Move north (to c4) - closer to KEV: 2 -> 1 steps; 1 rival can attack you there", Move(s, Direction.North));
            Assert.Equal("Move east (to d3) - away from KEV: 2 -> 3 steps; 1 rival can attack you there", Move(s, Direction.East));
        }

        [Fact]
        public void Describe_MoveHint_UsesPathStepsAroundWall_NotManhattan()
        {
            // Wall column with a gap only on the bottom row: b3 -> d3 is Manhattan 2 but 6 steps by path.
            var s = MatchState.ForTest(ArenaMap.FromAscii("..#..", "..#..", "..#..", "..#..", "....."), ("A", "b3"), ("KEV", "d3"));
            Assert.Equal("Move south (to b2) - closer to KEV: 6 -> 5 steps; 1 rival can attack you there", Move(s, Direction.South));
            Assert.Equal("Move north (to b4) - away from KEV: 6 -> 7 steps; 1 rival can attack you there", Move(s, Direction.North));
        }

        [Fact]
        public void Describe_MoveHint_PicksNearestRivalByPath_AndNoHintWithoutAliveRival()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("FAR", "a5"), ("NEAR", "e3"));
            Assert.Equal("Move east (to d3) - closer to NEAR: 2 -> 1 steps; 2 rivals can attack you there", Move(s, Direction.East));
            s.Fighters[1].Alive = false; s.Fighters[2].Alive = false;
            Assert.Equal("Move north (to c4) - no rival can reach you there", Move(s, Direction.North));
        }

        [Fact]
        public void Describe_MoveHint_TieGoesToLowerId()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("KEV", "c5"), ("CLEF", "c1")); // both 2 steps away
            Assert.Equal("Move north (to c4) - closer to KEV: 2 -> 1 steps; 2 rivals can attack you there", Move(s, Direction.North));
            Assert.Equal("Move south (to c2) - away from KEV: 2 -> 3 steps; 2 rivals can attack you there", Move(s, Direction.South));
        }

        [Fact]
        public void Describe_MoveHint_NearestRivalIsByPathNotManhattan()
        {
            // WALL is Manhattan 2 away but 6 steps by path; OPEN is Manhattan 3 and 3 steps: the hint must name OPEN.
            var s = MatchState.ForTest(ArenaMap.FromAscii("..#..", "..#..", "..#..", "..#..", "....."), ("A", "b3"), ("WALL", "d3"), ("OPEN", "a5"));
            Assert.Equal("Move north (to b4) - closer to OPEN: 3 -> 2 steps; 2 rivals can attack you there", Move(s, Direction.North));
        }

        [Fact]
        public void Describe_EndTurn_ShowsUnusedAp_OnlyWhenAny()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c3"));
            s.Fighters[0].Ap = 6;
            Assert.Contains("End turn (6 AP left unused)", Descs(s));
            s.Fighters[0].Ap = 0;
            Assert.Equal("End turn", Descs(s).Single());
        }

        private static string Move(MatchState s, Direction d) =>
            Rules.LegalActions(s, 0, RulesConfig.Default).Single(a => a.Kind == ActionKind.Move && a.Dir == d).Describe(s);

        [Fact]
        public void Describe_ShoveBlockedAndArrow()
        {
            var s = MatchState.ForTest(Open(5), ("A", "a1"), ("KEV", "b1"), ("PPLX", "e1"));
            s.Fighters[2].Pos = Coord.Parse("c1"); // adjacent behind KEV: the shove cannot move him at all, so he stays on b1
            Assert.Contains("Shove KEV east (2 AP, lands on b1: 4 dmg, KEV hp 100 -> 96, +4 points)", Descs(s));
            s.Fighters[2].Pos = Coord.Parse("d1");
            Assert.Contains("Shove KEV east (2 AP, lands on c1: 4 dmg, KEV hp 100 -> 96, +4 points)", Descs(s));
            Assert.Contains("Arrow at PPLX (3 AP, distance 3: 9 dmg, PPLX hp 100 -> 91, +9 points)", Descs(s));
        }

        [Fact]
        public void Describe_Move_PrizeHint_CloserAwaySame_AndKnownTrapWarning()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("KEV", "c5"));
            s.Prizes.Add(new Prize(Coord.Parse("e3"), PrizeKind.Crystal));
            Assert.Equal("Move east (to d3) - away from KEV: 2 -> 3 steps; closer to crystal at e3: 2 -> 1 steps; 1 rival can attack you there", Move(s, Direction.East));
            Assert.Equal("Move north (to c4) - closer to KEV: 2 -> 1 steps; away from crystal at e3: 2 -> 3 steps; 1 rival can attack you there", Move(s, Direction.North));
            s.Traps.Add(new Trap(0, Coord.Parse("c4"), TrapKind.Spikes, Coord.Parse("b4")));
            Assert.DoesNotContain("TRAP", Move(s, Direction.North)); // hidden
            s.Fighters[0].KnownTraps.Add(0);
            Assert.Equal("Move north (to c4) - closer to KEV: 2 -> 1 steps; away from crystal at e3: 2 -> 3 steps; 1 rival can attack you there - KNOWN TRAP: spikes", Move(s, Direction.North));
        }

        [Fact]
        public void Describe_MoveHint_NearestPrize_TieGoesToLowerXThenY()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("KEV", "c5"));
            s.Prizes.Add(new Prize(Coord.Parse("d3"), PrizeKind.Energy)); // 1 step
            s.Prizes.Add(new Prize(Coord.Parse("b3"), PrizeKind.Potion)); // 1 step, lower x wins
            Assert.Contains("closer to potion at b3: 1 -> 0 steps", Move(s, Direction.West));
            Assert.Contains("away from potion at b3: 1 -> 2 steps", Move(s, Direction.East));
        }

        [Fact]
        public void Describe_Shove_WarnsOnlyForKnownLandingTrap()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("KEV", "c4"));
            s.Traps.Add(new Trap(0, Coord.Parse("c5"), TrapKind.Poison, Coord.Parse("b5")));
            Assert.Contains("Shove KEV north (2 AP, lands on c5: 4 dmg, KEV hp 100 -> 96, +4 points)", Descs(s));
            s.Fighters[0].KnownTraps.Add(0);
            Assert.Contains("Shove KEV north (2 AP, lands on c5 - KNOWN TRAP: poison: 4 dmg, KEV hp 100 -> 96, +4 points, then poisoned (-5 hp per round for 3 rounds))", Descs(s));
        }

        [Fact]
        public void Describe_Shove_NoWarningWhenPushIsBlocked()
        {
            var m = ArenaMap.FromAscii("..#..", ".....", ".....", ".....", ".....");
            var s = MatchState.ForTest(m, ("A", "c3"), ("KEV", "c4")); // wall at c5 blocks the push; KEV stands on the trap
            s.Traps.Add(new Trap(0, Coord.Parse("c4"), TrapKind.Spikes, Coord.Parse("b4")) { Triggered = true });
            var d = Descs(s).Single(x => x.StartsWith("Shove KEV north"));
            Assert.DoesNotContain("KNOWN TRAP", d);
        }

        [Fact]
        public void Describe_MoveHint_PrizeWithNoRival_AndUnreachablePrizeSkipped()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c5"));
            s.Fighters[1].Alive = false;
            s.Prizes.Add(new Prize(Coord.Parse("e3"), PrizeKind.Energy));
            Assert.Equal("Move east (to d3) - closer to energy at e3: 2 -> 1 steps; no rival can reach you there", Move(s, Direction.East));
            var walled = ArenaMap.FromAscii("...#.", "....#", ".....", ".....", ".....");
            var s2 = MatchState.ForTest(walled, ("A", "c3"), ("B", "c1"));
            s2.Prizes.Add(new Prize(Coord.Parse("e5"), PrizeKind.Crystal)); // enclosed
            Assert.DoesNotContain("crystal", Move(s2, Direction.North));
        }
    }
}
