using System;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Running;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class CrossRuntimeTests
    {
        // Same constant is asserted by the Unity EditMode test (Mono); a mismatch means runtime-dependent determinism.
        public const string PinnedHash = "0fdeffc9ec19a3d8c63b89693be7492fd8ffeef1f10e1a9946faed9d15ae078a";

        [Fact] public async Task EventHash_Seed123_ThreeRandomBots_IsPinned()
        {
            var runner = new MatchRunner(RulesConfig.Default, new InMemoryMatchStore(), null, TimeSpan.FromSeconds(60));
            var res = await runner.RunAsync(1, 123, new IBrain[] { new RandomBot(1), new RandomBot(2), new RandomBot(3) }, CancellationToken.None);
            Assert.Equal(PinnedHash, res.EventHash);
        }
    }
}
