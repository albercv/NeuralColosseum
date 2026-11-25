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
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    /// <summary>HumanBrain inside a real MatchRunner; a scripted "UI" answers through Submit(letter, request), like EventPlayer does.</summary>
    public class HumanMatchTests
    {
        private sealed class MemStore : IMatchStore
        {
            public readonly List<(int Fighter, int Step, char? Letter, string Error)> Decisions = new List<(int, int, char?, string)>();
            private readonly Dictionary<long, int> _turnFighter = new Dictionary<long, int>();
            public bool Ended;
            public long BeginBatch(string label) => 1;
            public long BeginMatch(long batchId, ulong seed, string rulesVersion, IReadOnlyList<string> seatNames, string pointsText) => 1;
            public long RecordTurn(long matchId, int round, int fighterId, TimeSpan load) { long id = _turnFighter.Count + 1; _turnFighter[id] = fighterId; return id; }
            public void RecordDecision(long turnId, int step, DecisionQuestion q, BrainChoice c, TimeSpan think, string error) => Decisions.Add((_turnFighter[turnId], step, c?.Letter, error));
            public void FinishTurn(long turnId, TimeSpan think, bool failed, string error) { }
            public void RecordEvents(long matchId, IReadOnlyList<GameEvent> events) { }
            public void EndMatch(long matchId, MatchResult r) => Ended = true;
        }

        private static ArenaMap Open(int n) => ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());

        /// <summary>The "UI" answers from another task after a short delay, like the real one (a click arrives on the main thread, not inside the runner's callback).</summary>
        private static void AnswerLater(HumanBrain human, HumanRequest r, char letter, List<Task<bool>> accepted)
        {
            var t = Task.Run(async () => { await Task.Delay(30); return human.Submit(letter, r); });
            lock (accepted) accepted.Add(t);
        }

        /// <summary>The runner can finish before the last answer task returns from Submit: wait for them before asserting.</summary>
        private static bool AllAccepted(List<Task<bool>> accepted, int expected)
        {
            Task<bool>[] all; lock (accepted) all = accepted.ToArray();
            Task.WaitAll(all, 10000);
            return all.Length == expected && all.All(t => t.IsCompleted && t.Result);
        }

        private static char EndTurnLetter(DecisionQuestion q) => q.Options.First(o => o.Action != null && o.Action.Kind == ActionKind.EndTurn).Letter;

        [Test]
        public void NormalTurn_CompletesAndTheDecisionIsRecorded()
        {
            var store = new MemStore();
            var asked = new List<(HumanRequest Req, char Letter)>();
            var accepted = new List<Task<bool>>();
            HumanBrain human = null;
            human = new HumanBrain(r =>
            {
                char l = EndTurnLetter(r.Question);
                asked.Add((r, l));
                AnswerLater(human, r, l, accepted);
            });
            var runner = new MatchRunner(RulesConfig.Default, store, null, TimeSpan.FromMinutes(1))
            {
                StateFactory = (names, rng) => MatchState.ForTest(Open(5), (names[0], "c3"), (names[1], "c4")),
            };
            var result = runner.RunAsync(1, 1, new IBrain[] { human, new SimpleBot() }, CancellationToken.None).GetAwaiter().GetResult();
            Assert.IsNotNull(result);
            Assert.IsTrue(store.Ended);
            Assert.GreaterOrEqual(asked.Count, 1);
            Assert.IsTrue(AllAccepted(accepted, asked.Count));
            // Fighter 0 is the human: its recorded decisions are exactly the answers given (the bot's decisions belong to fighter 1).
            Assert.AreEqual(asked.Count, store.Decisions.Count(d => d.Fighter == 0 && d.Error == null && d.Step == 1 && asked.Any(a => a.Letter == d.Letter)));
            Assert.AreEqual(asked.Count, store.Decisions.Count(d => d.Fighter == 0));
            Assert.AreEqual(0, store.Decisions.Count(d => d.Error != null));
            Assert.IsFalse(asked[0].Req.IsOpen);
        }

        [Test]
        public void TwoStepQuestion_ShowsTwoRequestsAndBothAreAnswered()
        {
            const int n = 12;
            // 12 fighters crowded around e5 (same layout as the core QuestionBuilder test); fighter `first` gets the centre.
            string[] cells = { "e5", "e6", "e4", "d5", "f5", "e7", "e3", "c5", "g5", "d6", "f6", "d4" };
            Func<MatchState> crowded = () => MatchState.ForTest(Open(9), cells.Select((c, i) => ("P" + i, c)).ToArray());
            ulong seed = 1; int first = -1;
            for (; first != 0; seed++) // the engine shuffles the turn order from the seed: find a seed where fighter 0 (the human, at e5) goes first
            {
                var r = new SeededRng(seed); r.Fork(1);
                first = new MatchEngine(crowded(), RulesConfig.Default, r).BeginNextTurn().Value;
            }
            seed--;

            var store = new MemStore();
            var reqs = new List<HumanRequest>();
            var letters = new List<char>();
            var accepted = new List<Task<bool>>();
            using (var cts = new CancellationTokenSource())
            {
                HumanBrain human = null;
                human = new HumanBrain(r =>
                {
                    reqs.Add(r);
                    if (reqs.Count == 1)
                    {
                        var kind = r.Question.Options.First(o => o.Action == null); // «Golpear a un vecino — elige a cuál»
                        letters.Add(kind.Letter);
                        AnswerLater(human, r, kind.Letter, accepted);
                    }
                    else if (reqs.Count == 2)
                    {
                        Assert.AreEqual("target", r.Question.Name);
                        Assert.IsTrue(r.Question.Options.All(o => o.Action != null));
                        letters.Add(r.Question.Options[0].Letter);
                        AnswerLater(human, r, r.Question.Options[0].Letter, accepted);
                    }
                    else cts.Cancel(); // the third question (next action): stop the match
                });
                var brains = new List<IBrain> { human };
                for (int i = 1; i < n; i++) brains.Add(new SimpleBot());
                var runner = new MatchRunner(RulesConfig.Default, store, null, TimeSpan.FromMinutes(1)) { StateFactory = (names, rng) => crowded() };
                Assert.Catch<OperationCanceledException>(() => runner.RunAsync(1, seed, brains, cts.Token).GetAwaiter().GetResult());
            }
            Assert.IsTrue(AllAccepted(accepted, 2));
            Assert.AreEqual(3, reqs.Count);
            Assert.AreEqual(2, letters.Count);
            Assert.IsTrue(reqs[0].Question.Options.Any(o => o.Action == null), "first request is the kind question");
            CollectionAssert.AreEqual(new[] { (1, (char?)letters[0]), (2, (char?)letters[1]) }, store.Decisions.Where(d => d.Fighter == 0 && d.Error == null).Select(d => (d.Step, d.Letter)).ToArray());
        }

        [Test]
        public void TwoStepMove_AnsweredThroughThePad_SubmitsTheKindThenTheDirection()
        {
            Func<MatchState> crowded = () => MatchState.ForTest(Open(9), ActionPadTests.FreeNorthSouth.Select((c, i) => ("P" + i, c)).ToArray());
            ulong seed = 1; int first = -1;
            for (; first != 0; seed++) // a seed where fighter 0 (the human, at e5) goes first
            {
                var r = new SeededRng(seed); r.Fork(1);
                first = new MatchEngine(crowded(), RulesConfig.Default, r).BeginNextTurn().Value;
            }
            seed--;

            var store = new MemStore();
            var reqs = new List<HumanRequest>();
            var letters = new List<char>();
            var accepted = new List<Task<bool>>();
            using (var cts = new CancellationTokenSource())
            {
                HumanBrain human = null;
                human = new HumanBrain(r =>
                {
                    reqs.Add(r);
                    var pad = ActionPad.From(r.Question);
                    if (reqs.Count <= 2) // «arriba» pressed twice: the first answers the kind-level «Moverse…», the second the real move
                    {
                        char l = pad.Direct(PadSlot.Up).Value;
                        letters.Add(l);
                        AnswerLater(human, r, l, accepted);
                    }
                    else cts.Cancel();
                });
                var brains = new List<IBrain> { human };
                for (int i = 1; i < ActionPadTests.FreeNorthSouth.Length; i++) brains.Add(new SimpleBot());
                var runner = new MatchRunner(RulesConfig.Default, store, null, TimeSpan.FromMinutes(1)) { StateFactory = (names, rng) => crowded() };
                Assert.Catch<OperationCanceledException>(() => runner.RunAsync(1, seed, brains, cts.Token).GetAwaiter().GetResult());
            }
            Assert.IsTrue(AllAccepted(accepted, 2));
            Assert.IsNull(reqs[0].Question.Options.First(o => o.Letter == letters[0]).Action, "first answer is the kind-level option");
            Assert.AreEqual(Direction.North, reqs[1].Question.Options.First(o => o.Letter == letters[1]).Action.Dir);
        }

        [Test]
        public void CancellingWhileARequestIsPending_ThrowsAndNoFurtherRequestArrives()
        {
            var store = new MemStore();
            var reqs = new List<HumanRequest>();
            using (var cts = new CancellationTokenSource())
            {
                var human = new HumanBrain(r => { lock (reqs) reqs.Add(r); }); // the "UI" never answers
                var runner = new MatchRunner(RulesConfig.Default, store, null, TimeSpan.FromMinutes(1))
                {
                    StateFactory = (names, rng) => MatchState.ForTest(Open(5), (names[0], "c3"), (names[1], "c4")),
                };
                var run = Task.Run(() => runner.RunAsync(1, 1, new IBrain[] { human, new SimpleBot() }, cts.Token));
                Assert.IsTrue(SpinWait.SpinUntil(() => { lock (reqs) return reqs.Count == 1; }, 10000), "the human is asked");
                Assert.IsTrue(reqs[0].IsOpen);
                cts.Cancel();
                Assert.Catch<OperationCanceledException>(() => run.GetAwaiter().GetResult());
                Thread.Sleep(100);
                lock (reqs) Assert.AreEqual(1, reqs.Count);
                Assert.IsFalse(reqs[0].IsOpen);
                Assert.IsFalse(human.IsPending);
                Assert.IsFalse(store.Ended);
            }
        }
    }
}
