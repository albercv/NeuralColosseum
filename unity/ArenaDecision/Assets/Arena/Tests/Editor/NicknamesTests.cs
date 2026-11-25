using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class NicknamesTests
    {
        [TestCase("ollama:pplx-decider-flash:4b-nvfp4", "Flash")]
        [TestCase("ollama:pplx-decider:27b-nvfp4", "Pplex")]
        [TestCase("ollama:tev1:4b-nvfp4", "Tevo")]
        [TestCase("ollama:tev1:0.8b", "Tevito")]
        [TestCase("ollama:nimble-v3:9b-nvfp4", "Nimble")]
        [TestCase("ollama:qwen3.5:4b-q4_K_M", "Qwen3")]
        [TestCase("random", "Azar")]
        [TestCase("simple", "Cazador")]
        [TestCase("human", "TÚ")]
        public void Single(string entry, string nick) => Assert.AreEqual(nick, Nicknames.For(new[] { entry })[0]);

        [Test]
        public void Repeats_GetNumbersInSeatOrder() =>
            CollectionAssert.AreEqual(new[] { "Flash", "Flash 2", "Azar", "Azar 2" },
                Nicknames.For(new[] { "ollama:pplx-decider-flash:4b-nvfp4", "ollama:pplx-decider-flash:4b-nvfp4", "random", "random" }));

        [TestCase("ollama:pplx-decider-flash:4b-nvfp4", "pplx-decider-flash:4b-nvfp4")]
        [TestCase("random", "Bot aleatorio")]
        [TestCase("simple", "Bot cazador")]
        [TestCase("human", "Humano")]
        public void ModelLabel(string entry, string label) => Assert.AreEqual(label, Nicknames.ModelLabel(entry));
    }
}
