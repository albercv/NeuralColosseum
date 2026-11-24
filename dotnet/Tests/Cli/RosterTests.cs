using ArenaDecision.Cli;
using Xunit;

namespace ArenaDecision.Tests.Cli
{
    public class RosterTests
    {
        [Theory]
        [InlineData("tev1:0.8b", "TEV1-0.8B")]
        [InlineData("pplx-decider-flash:4b-nvfp4", "PPLX-DECIDER-FLASH-4B")]
        [InlineData("tev1", "TEV1")]
        public void DisplayName_Cases(string tag, string expected) => Assert.Equal(expected, Roster.DisplayName(tag));
    }
}
