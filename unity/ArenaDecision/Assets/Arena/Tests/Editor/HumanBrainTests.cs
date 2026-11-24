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
    
        [Test]
        public void Submit_ForStaleRequest_IsIgnoredAndRequestIsClosed()
        {
            var reqs = new List<HumanRequest>();
            var b = new HumanBrain(reqs.Add);
            b.ChooseAsync(Req(), CancellationToken.None);
            Assert.IsTrue(reqs[0].IsOpen);
            Assert.IsTrue(b.Submit('A', reqs[0]));
            Assert.IsFalse(reqs[0].IsOpen);
            b.ChooseAsync(Req(), CancellationToken.None); // second step of a two-step question
            Assert.IsTrue(reqs[1].IsOpen);
            Assert.IsFalse(b.Submit('A', reqs[0]), "a panel of the first request must not answer the second");
            Assert.IsTrue(reqs[1].IsOpen);
            Assert.IsTrue(b.Submit('A', reqs[1]));
        }

        [Test]
        public void Cancel_PendingRequest_ClosesItAndTheBrain()
        {
            HumanRequest got = null;
            var b = new HumanBrain(r => got = r);
            using (var cts = new CancellationTokenSource())
            {
                var t = b.ChooseAsync(Req(), cts.Token);
                Assert.IsTrue(got.IsOpen);
                cts.Cancel();
                Assert.IsTrue(t.IsCanceled);
                Assert.IsFalse(got.IsOpen);
                Assert.IsFalse(b.IsPending);
                Assert.IsFalse(b.Submit('A', got));
                Assert.AreEqual(1, b.CancelCallbackCount);
            }
        }

        [Test]
        public void Submit_DisposesCancellationRegistration()
        {
            HumanRequest got = null;
            var b = new HumanBrain(r => got = r);
            using (var cts = new CancellationTokenSource())
            {
                b.ChooseAsync(Req(), cts.Token);
                Assert.IsTrue(b.Submit('A', got));
                cts.Cancel(); // without the Dispose the callback would still run here
                Assert.AreEqual(0, b.CancelCallbackCount);
                Assert.IsFalse(got.IsOpen);
            }
        }
    }
}
