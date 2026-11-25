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
        private const string PinnedHash = "0fdeffc9ec19a3d8c63b89693be7492fd8ffeef1f10e1a9946faed9d15ae078a";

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
