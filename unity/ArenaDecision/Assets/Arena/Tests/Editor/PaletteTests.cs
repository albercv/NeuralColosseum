using System.Linq;
using ArenaDecision.Live;
using NUnit.Framework;
using UnityEngine;

namespace ArenaDecision.EditorTests
{
    public class PaletteTests
    {
        private static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c).ToLowerInvariant();

        [Test]
        public void Palette_SeatOrder()
        {
            Assert.AreEqual("#3987e5", Hex(Palette.ForSeat(0)));
            Assert.AreEqual("#d95926", Hex(Palette.ForSeat(1)));
            Assert.AreEqual("#199e70", Hex(Palette.ForSeat(2)));
            Assert.AreEqual("#e8c547", Hex(Palette.ForSeat(3)));
            Assert.AreEqual("#d55181", Hex(Palette.ForSeat(4)));
            Assert.AreEqual("#9085e9", Hex(Palette.ForSeat(5)));
            Assert.AreEqual("#a0703c", Hex(Palette.ForSeat(6)));
            Assert.AreEqual("#8a94a3", Hex(Palette.ForSeat(7)));
            Assert.AreEqual(8, System.Linq.Enumerable.Range(0, 8).Select(i => Hex(Palette.ForSeat(i))).Distinct().Count());
        }

        [Test]
        public void HpBar_WhiteAt30_RedAt29()
        {
            Assert.AreEqual("#ffffff", Hex(Palette.HpBar(30, 100)));
            Assert.AreEqual("#e5484d", Hex(Palette.HpBar(29, 100)));
        }

        [Test]
        public void HpWarning_Below30()
        {
            Assert.IsFalse(Palette.HpWarning(30, 100));
            Assert.IsTrue(Palette.HpWarning(29, 100));
            Assert.IsTrue(Palette.HpWarning(0, 100));
        }

        [Test]
        public void LiveRoster_MirrorsCliRules()
        {
            var seats = LiveRoster.Parse(" ollama:tev1:4b-nvfp4 , random,simple");
            var brains = LiveRoster.Build(seats, 1, null);
            Assert.AreEqual(new[] { "TEV1-4B", "RANDOM", "SIMPLE" }, new[] { brains[0].Name, brains[1].Name, brains[2].Name });
            Assert.Throws<System.ArgumentException>(() => LiveRoster.Parse("random"));
            Assert.Throws<System.ArgumentException>(() => LiveRoster.Parse("random,bogus"));
        }
    }
}
