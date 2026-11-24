using System;
using System.Collections.Generic;
using System.Threading;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class HumanBrainTests
    {
        private static DecisionRequest Req() => new DecisionRequest(null, 2, "", new DecisionQuestion("q", "i", new List<DecisionOption>
        {
            new DecisionOption('A', "a", null, null), new DecisionOption('B', "b", null, null),
        }), null);

        [Test]
        public void Submit_CompletesChooseAsyncWithLetterAndProbabilityOne()
        {
            HumanRequest got = null;
            var b = new HumanBrain(r => got = r);
            var t = b.ChooseAsync(Req(), CancellationToken.None);
            Assert.AreEqual(2, got.FighterId);
            Assert.IsTrue(b.IsPending);
            Assert.IsTrue(b.Submit('B'));
            var c = t.Result;
            Assert.AreEqual('B', c.Letter);
            Assert.AreEqual(1.0, c.ChosenProbability);
            Assert.IsFalse(b.IsPending);
        }

        [Test]
        public void Submit_InvalidLetterOrNothingPending_ReturnsFalseAndStaysPending()
        {
            var b = new HumanBrain(_ => { });
            Assert.IsFalse(b.Submit('A'));
            var t = b.ChooseAsync(Req(), CancellationToken.None);
            Assert.IsFalse(b.Submit('Z'));
            Assert.IsFalse(t.IsCompleted);
            Assert.IsTrue(b.IsPending);
        }

        [Test]
        public void Cancel_CancelsTask()
        {
            var b = new HumanBrain(_ => { });
            using (var cts = new CancellationTokenSource())
            {
                var t = b.ChooseAsync(Req(), cts.Token);
                cts.Cancel();
                Assert.IsTrue(t.IsCanceled);
                Assert.IsFalse(b.IsPending);
                Assert.IsFalse(b.Submit('A'));
            }
        }

        [Test]
        public void Submit_Twice_SecondReturnsFalse()
        {
            var b = new HumanBrain(_ => { });
            b.ChooseAsync(Req(), CancellationToken.None);
            Assert.IsTrue(b.Submit('A'));
            Assert.IsFalse(b.Submit('A'));
        }
    }
}
