using System;
using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Core;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class QuestionBuilderTests
    {
        private static ArenaMap Open(int n) =>
            ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());
        private static readonly RulesConfig C = RulesConfig.Default;

        private static Dictionary<string, char> Letters(DecisionQuestion q) => q.Options.ToDictionary(o => o.Text, o => o.Letter);

        [Fact] public void SingleQuestion_WhenUpTo26_LettersShuffledDeterministically()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c4"));
            var legal = Rules.LegalActions(s, 0, C);
            Assert.InRange(legal.Count, 2, 26);
            var plan = QuestionBuilder.ForActions(s, legal, C, new SeededRng(7));
            Assert.False(plan.IsTwoStep);
            Assert.Equal("action", plan.First.Name);
            Assert.Equal("Pick the action that best helps you stay alive and finish with the most points among survivors.", plan.First.Instructions);
            Assert.Equal(legal.Count, plan.First.Options.Count);
            Assert.Equal(Enumerable.Range(0, legal.Count).Select(i => (char)('A' + i)), plan.First.Options.Select(o => o.Letter));
            Assert.All(plan.First.Options, o => { Assert.NotNull(o.Action); Assert.Equal(o.Action!.Describe(s, C), o.Text); });
            Assert.Equal(Letters(plan.First), Letters(QuestionBuilder.ForActions(s, legal, C, new SeededRng(7)).First));

            var orders = new HashSet<string>();
            for (ulong seed = 1; seed <= 20; seed++)
                orders.Add(string.Join("|", QuestionBuilder.ForActions(s, legal, C, new SeededRng(seed)).First.Options.Select(o => o.Text)));
            Assert.True(orders.Count >= 2);
        }

        private static MatchState Crowded()
        {
            // A in the centre (e5); 4 adjacent rivals, 7 more at Manhattan 2 with clear sight.
            string[] cells = { "e5", "e6", "e4", "d5", "f5", "e7", "e3", "c5", "g5", "d6", "f6", "d4" };
            var s = MatchState.ForTest(Open(9), cells.Select((c, i) => ("P" + i, c)).ToArray());
            return s;
        }

        [Fact] public void TwoStep_WhenOver26_ForCrowdedFighters()
        {
            var s = Crowded();
            var legal = Rules.LegalActions(s, 0, C);
            Assert.Equal(33, legal.Count);
            var plan = QuestionBuilder.ForActions(s, legal, C, new SeededRng(3));
            Assert.True(plan.IsTwoStep);
            Assert.Equal("Pick the action that best helps you stay alive and finish with the most points among survivors.", plan.First.Instructions);
            Assert.InRange(plan.First.Options.Count, 2, 11);
            Assert.All(plan.First.Options, o => Assert.NotNull(o.Kind));
            Assert.All(plan.First.Options.Where(o => o.Kind == ActionKind.Strike), o => Assert.Null(o.Action));
            // Defend and EndTurn are single-action kinds: they carry their Action.
            Assert.All(plan.First.Options.Where(o => o.Kind == ActionKind.EndTurn), o => Assert.NotNull(o.Action));
            Assert.Contains(plan.First.Options, o => o.Text == "Strike an adjacent rival - choose which next (4 options)");

            var second = plan.Second(ActionKind.Strike, new SeededRng(3));
            Assert.Equal("target", second.Name);
            Assert.Equal("Pick which one.", second.Instructions);
            Assert.Equal(4, second.Options.Count);
            Assert.All(second.Options, o => { Assert.Equal(ActionKind.Strike, o.Action!.Kind); Assert.Equal(ActionKind.Strike, o.Kind); });
            Assert.True(plan.First.Options.All(o => o.Letter <= 'Z') && second.Options.All(o => o.Letter <= 'Z'));
        }

        [Fact] public void VisibleAttackPoints_UseConfiguredDamageAndKillAwards()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c4"));
            s.Fighters[1].Hp = 10;
            var c = new RulesConfig { KillPoints = 0 };
            var legal = Rules.LegalActions(s, 0, c);
            var strike = legal.Single(a => a.Kind == ActionKind.Strike);
            var fireball = legal.Single(a => a.Kind == ActionKind.Fireball);
            Assert.Contains("ELIMINATES B, +10 points", strike.Describe(s, c));
            Assert.Contains("+10 points", fireball.Describe(s, c));

            c.PointsPerDamage = 0;
            Assert.Contains("ELIMINATES B", strike.Describe(s, c));
            Assert.DoesNotContain("points", strike.Describe(s, c));
            Assert.DoesNotContain("points", fireball.Describe(s, c));
        }

        [Fact] public void HiddenPoints_AreAbsentFromActionAndTargetOptions()
        {
            var c = new RulesConfig { ModelsKnowPoints = false };
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c4"));
            s.Fighters[1].Hp = 10;
            s.Chest = new Chest(new Coord(1, 2), ChestContent.Treasure);
            s.KeyCarrierId = 0;
            s.Prizes.Add(new Prize(new Coord(3, 2), PrizeKind.Crystal));
            var plan = QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, c), c, new SeededRng(3));
            Assert.False(plan.IsTwoStep);
            var options = plan.First.Options;
            Assert.All(options, o => Assert.DoesNotContain("point", o.Text, StringComparison.OrdinalIgnoreCase));
            Assert.Contains(options, o => o.Text == "Open chest (2 AP): treasure");
            Assert.Contains(options, o => o.Kind == ActionKind.Strike && o.Text.Contains("hp 10 -> 0, ELIMINATES B"));
            Assert.Contains(options, o => o.Kind == ActionKind.Fireball && o.Text.Contains("ELIMINATES B") && o.Text.Contains("also hits: you"));
            Assert.Contains(options, o => o.Kind == ActionKind.Move && o.Text.Contains("closer to crystal") && o.Text.Contains("can attack you there"));

            s = Crowded();
            var crowded = QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, c), c, new SeededRng(3));
            Assert.True(crowded.IsTwoStep);
            Assert.All(crowded.First.Options, o => Assert.DoesNotContain("point", o.Text, StringComparison.OrdinalIgnoreCase));
            Assert.All(crowded.Second(ActionKind.Strike, new SeededRng(3)).Options, o =>
                Assert.DoesNotContain("point", o.Text, StringComparison.OrdinalIgnoreCase));
        }

        [Fact] public void Second_Throws_ForSingleActionKind()
        {
            var plan = QuestionBuilder.ForActions(Crowded(), Rules.LegalActions(Crowded(), 0, C), C, new SeededRng(1));
            Assert.Throws<InvalidOperationException>(() => plan.Second(ActionKind.EndTurn, new SeededRng(1)));
        }

        [Fact] public void ForActions_Throws_ForFewerThan2Legal()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c1"), ("B", "c3"));
            s.Fighters[0].Ap = 0;
            Assert.Throws<ArgumentException>(() => QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, C), C, new SeededRng(1)));
        }
    }
}
