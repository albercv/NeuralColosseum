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
                    Assert.LessOrEqual(p.Wait, AnimationMap.AttackBudget + 1e-4f, d);
                    Assert.Less(p.HitAt, p.Wait + 1e-4f, d);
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
            Assert.LessOrEqual(AnimationMap.ForEvent(GameEventKind.Healed, false).Wait, AnimationMap.AttackBudget);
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
            var withMove = new[] { new GameEvent(GameEventKind.Moved, 1, 0), D(1, "fireball"), D(2, "fireball") };
            CollectionAssert.AreEqual(new[] { false, true, false }, AnimationMap.Concurrent(withMove)); // a move before the cast keeps its own wait
            var strike = new[] { D(1, "strike"), D(2, "strike") };
            CollectionAssert.AreEqual(new[] { false, false }, AnimationMap.Concurrent(strike));
        }

        // ---- guard is a flag of its own (I1) ----
        [Test]
        public void Defend_ThenAttack_StillStartsThePlan_AndReturnsToGuard()
        {
            var p = new Pose { Guard = true };
            Assert.IsTrue(p.Starts(1f));                                   // the attack after a Defend plays
            Assert.IsFalse(p.Starts(1f));                                  // a fireball's later hits in the same frame do not restart it
            Assert.AreEqual("Melee_Blocking", p.Rest(2f, false));          // back to the guard pose afterwards
            Assert.AreEqual("shield_round", p.LeftAtRest(null, false));
            Assert.AreEqual("Skeleton_Shield_Small_A", p.LeftAtRest(null, true));
        }

        [Test]
        public void Defend_ThenHeal_KeepsTheGuard()
        {
            var p = new Pose { Guard = true };
            Assert.IsTrue(p.Starts(1f)); // Use_Item plays; nothing clears the flag
            Assert.IsTrue(p.Guard);
            Assert.AreEqual("Melee_Blocking", p.Rest(3f, false));
        }

        [Test]
        public void Defend_ThenMove_WalksThenReturnsToGuard()
        {
            var p = new Pose { Guard = true };
            p.Moved(1f, AnimationMap.MovePerCell);
            Assert.AreEqual("Walking_A", p.Rest(1.1f, false));
            p.Moved(1.55f, AnimationMap.MovePerCell);                      // the next cell after the 0.3 s decision pause: still walking
            Assert.AreEqual("Walking_A", p.Rest(1.7f, false));
            Assert.AreEqual("Walking_A", p.Rest(1.8f + Pose.WalkGrace - 0.01f, false));
            Assert.AreEqual("Melee_Blocking", p.Rest(1.8f + Pose.WalkGrace + 0.01f, false)); // idle/guard only after the last one
        }

        [Test]
        public void TurnStart_EndsTheGuard_BeforeABurnTick()
        {
            var p = new Pose { Guard = true };
            p.TurnStarted();                                               // the TurnStarted event precedes BurnTick in the batch
            Assert.IsFalse(p.Guard);
            Assert.AreEqual("Idle_A", p.Rest(5f, false));
            Assert.AreEqual("Skeletons_Idle", p.Rest(5f, true));
        }

        // ---- generated assets match the code (M7) ----
        [Test]
        public void GeneratedAssets_MatchTheCode()
        {
            var ctrl = UnityEngine.Resources.Load<UnityEngine.RuntimeAnimatorController>("Arena/Fighter");
            Assert.IsNotNull(ctrl);
            var names = ctrl.animationClips.Select(c => c.name).ToList();
            foreach (var c in AnimationMap.Clips) CollectionAssert.Contains(names, c);
            foreach (var spec in CharacterRoster.Order)
            {
                var go = UnityEngine.Resources.Load<UnityEngine.GameObject>("Arena/Characters/" + spec.Name);
                Assert.IsNotNull(go, spec.Name);
                foreach (var slot in new[] { "handslot.r", "handslot.l" })
                    Assert.IsTrue(go.GetComponentsInChildren<UnityEngine.Transform>(true).Any(t => t.name == slot), spec.Name + " " + slot);
            }
            foreach (var p in CharacterRoster.AllProps()) Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.GameObject>("Arena/Props/" + p), p);
        }
    }
}
