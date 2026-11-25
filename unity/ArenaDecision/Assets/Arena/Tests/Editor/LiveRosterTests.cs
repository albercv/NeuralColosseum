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
        public void NewClient_RejectsNonHttpAddresses()
        {
            Assert.Throws<UriFormatException>(() => LiveRoster.NewClient("localhost:11434")); // missing http://
            Assert.Throws<UriFormatException>(() => LiveRoster.NewClient("foo bar"));
            Assert.DoesNotThrow(() => LiveRoster.NewClient("http://localhost:11434"));
        }

        [Test]
        public void Parse_AllowsIdenticalEntries() => Assert.AreEqual(2, LiveRoster.Parse("random,random").Count);

        [Test]
        public void Human_IsNamedTuAndSeated()
        {
            var brains = LiveRoster.Build(LiveRoster.Parse("human,random"), 1, null, _ => { });
            Assert.AreEqual("TÚ", brains[0].Name);
            Assert.AreEqual("RANDOM", brains[1].Name);
            Assert.IsInstanceOf<HumanBrain>(brains[0]);
        }

        [Test]
        public void Parse_RejectsTwoHumans() =>
            StringAssert.Contains("solo puede haber un humano", Assert.Throws<ArgumentException>(() => LiveRoster.Parse("human,human")).Message);
    
        [Test]
        public void Build_HumanWithoutUiCallback_Throws() =>
            Assert.Throws<ArgumentException>(() => LiveRoster.Build(LiveRoster.Parse("human,random"), 1, null));

        [Test]
        public void Build_NoHuman_NeedsNoCallback() => Assert.AreEqual(2, LiveRoster.Build(LiveRoster.Parse("random,simple"), 1, null).Count);
    }
}
