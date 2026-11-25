using System.Linq;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class MatchConfigTests
    {
        private static readonly string[] Models = { "a:1b", "tev1:4b-nvfp4", "z:9b" };

        [Test]
        public void Default_WithModels_HumanPreferredModelSimple()
        {
            var c = MatchConfig.Default(Models);
            Assert.AreEqual("human,ollama:tev1:4b-nvfp4,simple", c.ToRoster());
        }

        [Test]
        public void Default_WithoutPreferredModel_UsesFirst() =>
            Assert.AreEqual("human,ollama:a:1b,simple", MatchConfig.Default(new[] { "a:1b", "z:9b" }).ToRoster());

        [Test]
        public void Default_WithoutModels_SeatTwoIsSimple() =>
            Assert.AreEqual("human,simple,simple", MatchConfig.Default(new string[0]).ToRoster());

        [Test]
        public void SetKind_Human_TurnsOtherHumanIntoSimple()
        {
            var c = MatchConfig.Default(Models);
            c.SetKind(2, SeatKind.Human);
            Assert.AreEqual("simple,ollama:tev1:4b-nvfp4,human", c.ToRoster());
            Assert.AreEqual(1, c.Seats.Count(s => s.Kind == SeatKind.Human));
        }

        [Test]
        public void SetKind_Model_GetsDefaultModelFromList()
        {
            var c = MatchConfig.Default(new string[0]);
            c.SetKind(1, SeatKind.Model, Models);
            Assert.AreEqual("human,ollama:tev1:4b-nvfp4,simple", c.ToRoster());
        }

        [Test]
        public void SetPlayers_ClampsTo2And8_NewSeatsAreSimple()
        {
            var c = MatchConfig.Default(Models);
            c.SetPlayers(99);
            Assert.AreEqual(8, c.Seats.Count);
            Assert.IsTrue(c.Seats.Skip(3).All(s => s.Kind == SeatKind.Simple));
            c.SetPlayers(-5);
            Assert.AreEqual(2, c.Seats.Count);
            Assert.AreEqual("human,ollama:tev1:4b-nvfp4", c.ToRoster());
        }

        [Test]
        public void ToRoster_AllKinds()
        {
            var c = MatchConfig.Default(Models);
            c.SetPlayers(4);
            c.SetKind(2, SeatKind.Random); c.SetKind(3, SeatKind.Simple);
            Assert.AreEqual("human,ollama:tev1:4b-nvfp4,random,simple", c.ToRoster());
            Assert.DoesNotThrow(() => LiveRoster.Parse(c.ToRoster()));
        }

        [Test]
        public void ToRoster_ModelSeatWithoutModel_Throws()
        {
            var c = MatchConfig.Default(new string[0]);
            c.SetKind(1, SeatKind.Model); // no model list given
            Assert.Throws<System.InvalidOperationException>(() => c.ToRoster());
        }

        [Test]
        public void Normalize_StaleOrMissingModel_BecomesPreferredThenFirst()
        {
            var c = MatchConfig.Default(Models);
            c.SetPlayers(4);
            c.SetKind(2, SeatKind.Model, Models); c.Seats[2].Model = "gone:1b"; // not installed any more
            c.SetKind(3, SeatKind.Model); c.Seats[3].Model = null;
            c.Normalize(Models);
            Assert.AreEqual("human,ollama:tev1:4b-nvfp4,ollama:tev1:4b-nvfp4,ollama:tev1:4b-nvfp4", c.ToRoster());
            c.Seats[1].Model = "z:9b"; // still installed: untouched
            c.Seats[2].Model = "q:1b";
            c.Normalize(new[] { "a:1b", "z:9b" });
            Assert.AreEqual("human,ollama:z:9b,ollama:a:1b,ollama:a:1b", c.ToRoster());
        }

        [Test]
        public void SetKind_Model_ReplacesStaleModelButKeepsInstalledOne()
        {
            var c = MatchConfig.Default(Models);
            c.Seats[1].Model = "gone:1b"; // uninstalled since it was picked
            c.SetKind(1, SeatKind.Model, Models);
            Assert.AreEqual("tev1:4b-nvfp4", c.Seats[1].Model);
            c.Seats[1].Model = "z:9b";
            c.SetKind(1, SeatKind.Model, Models);
            Assert.AreEqual("z:9b", c.Seats[1].Model);
        }

        [Test]
        public void Normalize_ListingFailed_KeepsTheUsersModel()
        {
            var c = MatchConfig.Default(Models);
            c.Seats[1].Model = "z:9b";
            c.SetPlayers(4); c.SetKind(3, SeatKind.Model); // model-less seat: nothing to keep
            c.Normalize(new string[0], listFailed: true);
            Assert.AreEqual("human,ollama:z:9b,simple,simple", c.ToRoster());
        }

        [Test]
        public void Normalize_NoModels_ModelSeatsBecomeSimple()
        {
            var c = MatchConfig.Default(Models);
            c.Normalize(new string[0]);
            Assert.AreEqual("human,simple,simple", c.ToRoster());
        }

        [Test]
        public void TrySetSeed_StoresValidAndKeepsOldOnInvalid()
        {
            var c = MatchConfig.Default(Models);
            Assert.IsTrue(c.TrySetSeed(" 42 "));
            Assert.AreEqual(42UL, c.Seed);
            Assert.IsFalse(c.TrySetSeed("abc"));
            Assert.IsFalse(c.TrySetSeed("-3"));
            Assert.IsFalse(c.TrySetSeed(""));
            Assert.AreEqual(42UL, c.Seed);
        }
    }
}
