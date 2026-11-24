using System;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class LiveRosterTests
    {
        [Test]
        public void Parse_RejectsDifferentEntriesWithSameDisplayName() =>
            Assert.Throws<ArgumentException>(() => LiveRoster.Parse("ollama:tev1:4b-nvfp4,ollama:tev1:4b-q4_K_M"));

        [Test]
        public void Parse_AllowsIdenticalEntries() => Assert.AreEqual(2, LiveRoster.Parse("random,random").Count);
    }
}
