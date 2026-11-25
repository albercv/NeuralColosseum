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
        public const string PinnedHash = "7a4f8a484d0627ef1b6318b79895dc27cfdb84030ea85fa6676f4e63fddf32af";

        [Fact] public async Task EventHash_Seed123_ThreeRandomBots_IsPinned()
        {
            var runner = new MatchRunner(RulesConfig.Default, new InMemoryMatchStore(), null, TimeSpan.FromSeconds(60));
            var res = await runner.RunAsync(1, 123, new IBrain[] { new RandomBot(1), new RandomBot(2), new RandomBot(3) }, CancellationToken.None);
            Assert.Equal(PinnedHash, res.EventHash);
        }
    }
}
