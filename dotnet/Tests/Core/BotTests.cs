using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class BotTests
    {
        private static readonly RulesConfig C = RulesConfig.Default;
        private static ArenaMap Open(int n) => ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());

        private static (DecisionRequest req, ActionQuestionPlan plan) Ask(MatchState s)
        {
            var legal = Rules.LegalActions(s, 0, C);
            var plan = QuestionBuilder.ForActions(s, legal, C, new SeededRng(5));
            return (new DecisionRequest(s, 0, "", plan.First, C), plan);
        }

        private static DecisionOption Picked(DecisionRequest r, BrainChoice b) => r.Question.Options.Single(o => o.Letter == b.Letter);
        private static BrainChoice Choose(DecisionRequest r) => new SimpleBot().ChooseAsync(r, CancellationToken.None).GetAwaiter().GetResult();

        [Fact] public void SimpleBot_StrikesAdjacentWeakest()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c4"), ("C", "d3"));
            s.Fighters[1].Hp = 80; s.Fighters[2].Hp = 30; s.Fighters[0].Ap = 3;
            var (r, _) = Ask(s);
            var b = Choose(r);
            var a = Picked(r, b).Action!;
            Assert.Equal(ActionKind.Strike, a.Kind);
            Assert.Equal(2, a.TargetId);
            Assert.Equal(1.0, b.ChosenProbability);
            Assert.Equal(1.0, b.Confidence);
            Assert.Equal(0.0, b.Probabilities.Where(p => p.Key != b.Letter).Sum(p => p.Value));
        }

        [Fact] public void SimpleBot_HeavyWhenAp4()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c4"));
            s.Fighters[0].Ap = 4;
            var (r, _) = Ask(s);
            Assert.Equal(ActionKind.HeavyStrike, Picked(r, Choose(r)).Action!.Kind);
            s.Fighters[0].Ap = 3;
            (r, _) = Ask(s);
            Assert.Equal(ActionKind.Strike, Picked(r, Choose(r)).Action!.Kind);
        }

        [Fact] public void SimpleBot_MovesCloser()
        {
            var s = MatchState.ForTest(Open(7), ("A", "a1"), ("B", "e1"));
            var (r, _) = Ask(s);
            var a = Picked(r, Choose(r)).Action!;
            Assert.Equal(ActionKind.Move, a.Kind);
            Assert.Equal(Direction.East, a.Dir);
        }

        [Fact] public void SimpleBot_PicksKindOnTwoStepFirst()
        {
            string[] cells = { "e5", "e6", "e4", "d5", "f5", "e7", "e3", "c5", "g5", "d6", "f6", "d4" };
            var s = MatchState.ForTest(Open(9), cells.Select((c, i) => ("P" + i, c)).ToArray());
            var (r, plan) = Ask(s);
            Assert.True(plan.IsTwoStep);
            var o = Picked(r, Choose(r));
            Assert.Equal(ActionKind.HeavyStrike, o.Kind);
        }

        [Fact] public async Task RandomBot_SameSeedSameLetters()
        {
            var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c4"));
            var (r, _) = Ask(s);
            async Task<string> Run(ulong seed)
            {
                var bot = new RandomBot(seed);
                var letters = new List<char>();
                for (int i = 0; i < 20; i++) letters.Add((await bot.ChooseAsync(r, CancellationToken.None)).Letter);
                return new string(letters.ToArray());
            }
            Assert.Equal(await Run(9), await Run(9));
            Assert.NotEqual(await Run(9), await Run(10));
            var b = await new RandomBot(1).ChooseAsync(r, CancellationToken.None);
            Assert.Equal(r.Question.Options.Count, b.Probabilities.Count);
            Assert.All(b.Probabilities.Values, p => Assert.Equal(1.0 / r.Question.Options.Count, p, 9));
        }
    }
}
