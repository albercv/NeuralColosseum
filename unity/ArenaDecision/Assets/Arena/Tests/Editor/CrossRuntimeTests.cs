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
        private const string PinnedHash = "bed579ebc83e18f707b835132feba7e345ef0cb27d0e7307beb45974b3bb5a60";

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
