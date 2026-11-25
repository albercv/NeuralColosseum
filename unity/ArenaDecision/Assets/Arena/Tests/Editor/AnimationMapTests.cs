using System.Linq;
using ArenaDecision.Core.Game;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class AnimationMapTests
    {
        private static readonly string[] Attacks = { "strike", "heavy", "shove", "arrow", "fireball" };

        [Test]
        public void EveryAttack_HasClipsInTheControllerAndFitsTheBudget()
        {
            foreach (var d in Attacks)
                foreach (var sk in new[] { false, true })
                {
                    var p = AnimationMap.ForDetail(d, sk);
                    Assert.IsNotNull(p, d);
                    Assert.LessOrEqual(p.Total, AnimationMap.AttackBudget + 1e-4f, d);
                    Assert.Less(p.HitAt, p.Total, d);
                    foreach (var s in p.Steps) CollectionAssert.Contains(AnimationMap.Clips, s.Clip);
                }
        }

        [Test]
        public void Attacks_UseTheSpecifiedClipsAndProps()
        {
            Assert.AreEqual("Melee_1H_Attack_Chop", AnimationMap.ForDetail("strike", false).Steps[0].Clip);
            Assert.AreEqual("Melee_2H_Attack_Chop", AnimationMap.ForDetail("heavy", false).Steps[0].Clip);
            Assert.AreEqual("sword_2handed", AnimationMap.ForDetail("heavy", false).Right);
            Assert.AreEqual("Melee_Unarmed_Attack_Kick", AnimationMap.ForDetail("shove", false).Steps[0].Clip);
            Assert.AreEqual("shield_round", AnimationMap.ForDetail("shove", false).Left);
            var arrow = AnimationMap.ForDetail("arrow", false);
            CollectionAssert.AreEqual(new[] { "Ranged_Bow_Draw", "Ranged_Bow_Release" }, arrow.Steps.Select(s => s.Clip));
            Assert.AreEqual("bow_withString", arrow.Right);
            Assert.IsTrue(arrow.Projectile);
            Assert.AreEqual("Ranged_Magic_Spellcasting", AnimationMap.ForDetail("fireball", false).Steps[0].Clip);
            Assert.AreEqual("staff", AnimationMap.ForDetail("fireball", false).Right);
            Assert.IsNull(AnimationMap.ForDetail("strike", false).Right); // class weapon stays
        }

        [Test]
        public void DefendLoopsUntilTheNextTurn_HealUsesItem()
        {
            var d = AnimationMap.ForEvent(GameEventKind.Defended, false);
            CollectionAssert.AreEqual(new[] { "Melee_Block", "Melee_Blocking" }, d.Steps.Select(s => s.Clip));
            Assert.IsTrue(d.Hold);
            Assert.AreEqual("shield_round", d.Left);
            Assert.AreEqual("Use_Item", AnimationMap.ForEvent(GameEventKind.Healed, false).Steps[0].Clip);
            Assert.LessOrEqual(AnimationMap.ForEvent(GameEventKind.Healed, false).Total, AnimationMap.AttackBudget);
            Assert.IsNull(AnimationMap.ForEvent(GameEventKind.Moved, false));
        }

        [Test]
        public void BurnAndUnknownDetails_HaveNoAttackerPlan()
        {
            Assert.IsNull(AnimationMap.ForDetail("burn", false));
            Assert.IsNull(AnimationMap.ForDetail("", false));
        }

        [Test]
        public void SkeletonsUseTheirOwnClipsAndProps()
        {
            Assert.AreEqual("Skeletons_Idle", AnimationMap.Idle(true));
            Assert.AreEqual("Skeletons_Walking", AnimationMap.Walk(true));
            Assert.AreEqual("Skeletons_Death", AnimationMap.Death(true));
            Assert.AreEqual("Death_A", AnimationMap.Death(false));
            Assert.AreEqual("Skeleton_Crossbow", AnimationMap.ForDetail("arrow", true).Right);
            Assert.AreEqual("Skeleton_Staff", AnimationMap.ForDetail("fireball", true).Right);
            Assert.AreEqual("Skeleton_Shield_Small_A", AnimationMap.ForDetail("shove", true).Left);
            Assert.AreEqual("Skeleton_Arrow", AnimationMap.ProjectileProp(true));
            foreach (var c in new[] { AnimationMap.Idle(true), AnimationMap.Walk(true), AnimationMap.Death(true), AnimationMap.Hit, AnimationMap.Pushed, AnimationMap.Pickup })
                CollectionAssert.Contains(AnimationMap.Clips, c);
        }

        [Test]
        public void MissingClip_FallsBackToIdle()
        {
            Assert.AreEqual("Idle_A", AnimationMap.Resolve("Nope", c => c == "Idle_A", false));
            Assert.AreEqual("Skeletons_Idle", AnimationMap.Resolve("Nope", c => false, true));
            Assert.AreEqual("Hit_A", AnimationMap.Resolve("Hit_A", c => true, false));
        }

        [Test]
        public void MoveBudget() => Assert.AreEqual(0.25f, AnimationMap.MovePerCell);

        [Test]
        public void FireballHits_PlayTogether_OthersDoNot()
        {
            GameEvent D(int t, string d) => new GameEvent(GameEventKind.Damaged, 1, 0, t, amount: 5, detail: d);
            var fire = new[] { D(1, "fireball"), new GameEvent(GameEventKind.Burned, 1, 0, 1, amount: 2), D(2, "fireball"), new GameEvent(GameEventKind.Eliminated, 1, 0, 2, amount: 3, detail: "fireball"), D(3, "fireball") };
            CollectionAssert.AreEqual(new[] { true, true, true, true, false }, AnimationMap.Concurrent(fire)); // only the last hit carries the wait
            var strike = new[] { D(1, "strike"), D(2, "strike") };
            CollectionAssert.AreEqual(new[] { false, false }, AnimationMap.Concurrent(strike));
        }
    }
}
