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
        private const string PinnedHash = "7a4f8a484d0627ef1b6318b79895dc27cfdb84030ea85fa6676f4e63fddf32af";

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
