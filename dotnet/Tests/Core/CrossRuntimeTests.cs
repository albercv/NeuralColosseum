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
        public const string PinnedHash = "821cdc6929d62057450b8c157abaaf187ec1c40e0a549566f37f642c3b482ec6";

        [Fact] public async Task EventHash_Seed123_ThreeRandomBots_IsPinned()
        {
            var runner = new MatchRunner(RulesConfig.Default, new InMemoryMatchStore(), null, TimeSpan.FromSeconds(60));
            var res = await runner.RunAsync(1, 123, new IBrain[] { new RandomBot(1), new RandomBot(2), new RandomBot(3) }, CancellationToken.None);
            Assert.Equal(PinnedHash, res.EventHash);
        }
    }
}
