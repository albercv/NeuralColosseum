using System;
using System.Threading;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Running;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class CrossRuntimeTests
    {
        // Same constant as dotnet/Tests/Core/CrossRuntimeTests.cs.
        private const string PinnedHash = "10e24f45f9bc73080b0d5b7be5f8e24fd5cb23c2489d3b9164bfa9896ec052ce";

        [Test]
        public void SameEventHash_AsDotnet()
        {
            var runner = new MatchRunner(RulesConfig.Default, new InMemoryMatchStore(), null, TimeSpan.FromSeconds(60));
            var res = runner.RunAsync(1, 123, new IBrain[] { new RandomBot(1), new RandomBot(2), new RandomBot(3) },
                CancellationToken.None).GetAwaiter().GetResult();
            Assert.AreEqual(PinnedHash, res.EventHash);
        }
    }
}
