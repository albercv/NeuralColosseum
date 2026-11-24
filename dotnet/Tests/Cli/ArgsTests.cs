using System;
using ArenaDecision.Cli;
using Xunit;

namespace ArenaDecision.Tests.Cli
{
    public class ArgsTests
    {
        [Theory]
        [InlineData("abc")] [InlineData("0")] [InlineData("-3")] [InlineData("99999999999")]
        public void PosInt_Rejects(string v) => Assert.Throws<ArgumentException>(() => Args.PosInt(v, "matches"));

        [Fact] public void PosInt_Accepts() => Assert.Equal(20, Args.PosInt("20", "matches"));

        [Theory]
        [InlineData("-1")] [InlineData("x")]
        public void Seed_Rejects(string v) => Assert.Throws<ArgumentException>(() => Args.Seed(v));

        [Fact] public void Seed_AcceptsZero() => Assert.Equal(0UL, Args.Seed("0"));
    }
}
