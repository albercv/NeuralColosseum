using System;
using System.Linq;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Game;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class ApplyTests
    {
        private static readonly RulesConfig C = RulesConfig.Default;

        private static ArenaMap Open(int n) =>
            ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());

        private static GameAction Find(MatchState s, int id, ActionKind k, int? target = null) =>
            Rules.LegalActions(s, id, C).First(a => a.Kind == k && a.TargetId == target);

        private static System.Collections.Generic.IReadOnlyList<GameEvent> Do(MatchState s, int id, ActionKind k, int? target = null) =>
            Rules.Apply(s, id, Find(s, id, k, target), C);

        [Fact]
        public void Strike_12_AndPointsToAttacker()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"));
            var ev = Do(s, 0, ActionKind.Strike, 1);
            Assert.Equal(88, s.Fighters[1].Hp);
            Assert.Equal(12, s.Fighters[0].Points);
            Assert.Equal(8, s.Fighters[0].Ap);
            Assert.Contains(ev, e => e.Kind == GameEventKind.Damaged && e.Amount == 12);
            Assert.Equal(ev.Count, s.Events.Count);
        }

        [Fact]
        public void Strike_VsDefending_Halved_Heavy_Ignores()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"));
            s.Fighters[1].Defending = true;
            Do(s, 0, ActionKind.Strike, 1);
            Assert.Equal(94, s.Fighters[1].Hp);
            Do(s, 0, ActionKind.HeavyStrike, 1);
            Assert.Equal(72, s.Fighters[1].Hp);
        }

        [Fact]
        public void Shove_Pushes2_StopsAtWallEdgeOrFighter()
        {
            // 5x5 maps; A b2, B c2, pushed east.
            var open = ArenaMap.FromAscii(".....", ".....", ".....", ".....", ".....");
            var s = MatchState.ForTest(open, ("A", "b2"), ("B", "c2"));
            Do(s, 0, ActionKind.Shove, 1);
            Assert.Equal("e2", s.Fighters[1].Pos.Name); Assert.Equal(96, s.Fighters[1].Hp);

            var walled = ArenaMap.FromAscii(".....", ".....", ".....", "....#", ".....");
            s = MatchState.ForTest(walled, ("A", "b2"), ("B", "c2"));
            Do(s, 0, ActionKind.Shove, 1);
            Assert.Equal("d2", s.Fighters[1].Pos.Name); Assert.Equal(96, s.Fighters[1].Hp);

            var edge = ArenaMap.FromAscii("....", "....", "....", "....");
            s = MatchState.ForTest(edge, ("A", "b2"), ("B", "c2"));
            Do(s, 0, ActionKind.Shove, 1);
            Assert.Equal("d2", s.Fighters[1].Pos.Name); Assert.Equal(96, s.Fighters[1].Hp);

            s = MatchState.ForTest(open, ("A", "b2"), ("B", "c2"), ("C", "d2"));
            var ev = Do(s, 0, ActionKind.Shove, 1);
            Assert.Equal("c2", s.Fighters[1].Pos.Name); Assert.Equal(96, s.Fighters[1].Hp);
            Assert.DoesNotContain(ev, e => e.Kind == GameEventKind.Pushed);
        }

        [Fact]
        public void Fireball_HitsAreaIncludingSelf_NoSelfPoints_SetsBurnAndCooldown()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"), ("C", "d4"));
            Do(s, 0, ActionKind.Fireball, 1);
            foreach (var f in s.Fighters) Assert.Equal(86, f.Hp);
            Assert.Equal(28, s.Fighters[0].Points);
            Assert.Equal(2, s.Fighters[1].BurnTurnsLeft);
            Assert.Equal(2, s.Fighters[0].BurnTurnsLeft);
            Assert.Equal(2, s.Fighters[2].BurnTurnsLeft);
            Assert.Equal(0, s.Fighters[0].BurnSourceId);
            Assert.Equal(s.Round + 3, s.Fighters[0].FireballReadyRound);
        }

        [Fact]
        public void Kill_GivesDamageDoneOnlyPlus100()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"));
            s.Fighters[1].Hp = 10;
            var ev = Do(s, 0, ActionKind.Strike, 1);
            Assert.Equal(0, s.Fighters[1].Hp); Assert.False(s.Fighters[1].Alive);
            Assert.Equal(110, s.Fighters[0].Points);
            Assert.Contains(ev, e => e.Kind == GameEventKind.Eliminated && e.TargetId == 1 && e.Amount == 100);
        }

        [Fact]
        public void SelfKill_ByFireball_NoPoints()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c2"), ("B", "c3"));
            s.Fighters[0].Hp = 10;
            Do(s, 0, ActionKind.Fireball, 1);
            Assert.False(s.Fighters[0].Alive);
            Assert.Equal(14, s.Fighters[0].Points);
            Assert.Equal(86, s.Fighters[1].Hp);
            Assert.Contains(s.Events, e => e.Kind == GameEventKind.Eliminated && e.TargetId == 0 && e.Amount == 0);
        }

        [Fact]
        public void Heal_Plus25_CappedAt100_UsesPotion()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "e5"));
            s.Fighters[0].Hp = 60;
            Do(s, 0, ActionKind.Heal);
            Assert.Equal(85, s.Fighters[0].Hp); Assert.Equal(0, s.Fighters[0].Potions);
            s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "e5"));
            s.Fighters[0].Hp = 90;
            Do(s, 0, ActionKind.Heal);
            Assert.Equal(100, s.Fighters[0].Hp);
        }

        [Fact]
        public void IllegalAction_Throws()
        {
            var s = MatchState.ForTest(Open(5), ("A", "a1"), ("B", "e5"));
            var bogus = new GameAction(ActionKind.Strike, 0, null, 1, C.StrikeCost);
            Assert.Throws<InvalidOperationException>(() => Rules.Apply(s, 0, bogus, C));
        }
    }
}
