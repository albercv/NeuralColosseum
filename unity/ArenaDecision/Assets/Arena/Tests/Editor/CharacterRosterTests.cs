using System.Linq;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class CharacterRosterTests
    {
        private static string[] Names(int seats, int human) => CharacterRoster.Assign(seats, human).Select(c => c.Name).ToArray();

        [Test]
        public void EightBots_FollowTheFixedOrder() =>
            CollectionAssert.AreEqual(new[] { "Knight", "Barbarian", "Mage", "Rogue", "Rogue_Hooded", "Skeleton_Warrior", "Skeleton_Mage", "Skeleton_Rogue" }, Names(8, -1));

        [Test]
        public void SeatedHuman_AlwaysKnight_OthersShiftDownWithoutDuplicates()
        {
            for (int h = 0; h < 8; h++)
            {
                var n = Names(8, h);
                Assert.AreEqual("Knight", n[h]);
                Assert.AreEqual(8, n.Distinct().Count(), "human at seat " + h);
            }
            CollectionAssert.AreEqual(new[] { "Barbarian", "Knight", "Mage", "Rogue" }, Names(4, 1));
        }

        [Test]
        public void ClassWeapons()
        {
            var o = CharacterRoster.Order;
            Assert.AreEqual(("sword_1handed", "shield_round"), (o[0].Right, o[0].Left));
            Assert.AreEqual("axe_1handed", o[1].Right);
            Assert.AreEqual("staff", o[2].Right);
            Assert.AreEqual("dagger", o[3].Right);
            Assert.AreEqual("dagger", o[4].Right);
            Assert.IsTrue(o.Skip(5).All(c => c.Skeleton && c.Right.StartsWith("Skeleton_")));
        }

        [Test]
        public void AllProps_CoverEverythingACharacterOrActionShows() =>
            CollectionAssert.IsSubsetOf(new[] { "bow_withString", "arrow_bow", "staff", "sword_2handed", "shield_round", "dagger", "Skeleton_Blade" }, CharacterRoster.AllProps().ToList());
    }
}
