using ArenaDecision.Core.Game;
using ArenaDecision.Live;
using NUnit.Framework;
using UnityEngine;

namespace ArenaDecision.EditorTests
{
    public class EffectsMapTests
    {
        private static GameEvent Ev(GameEventKind k, string detail = "") => new GameEvent(k, 1, 0, 1, detail: detail);

        [TestCase("strike", Fx.Spark)]
        [TestCase("shove", Fx.Spark)]
        [TestCase("spikes", Fx.Spark)]
        [TestCase("heavy", Fx.SparkBig)]
        public void Damage_MapsToHitSparks(string detail, Fx fx) => CollectionAssert.AreEqual(new[] { fx }, EffectsMap.For(Ev(GameEventKind.Damaged, detail)));

        [Test] public void Arrow_HasTrailAndSpark() => CollectionAssert.AreEqual(new[] { Fx.ArrowTrail, Fx.Spark }, EffectsMap.For(Ev(GameEventKind.Damaged, "arrow")));
        [Test] public void Fireball_HasProjectileAndBurst() => CollectionAssert.AreEqual(new[] { Fx.Fireball, Fx.Burst }, EffectsMap.For(Ev(GameEventKind.Damaged, "fireball")));
        [Test] public void BurnAndPoisonDamage_HaveNoOneShot() { Assert.IsEmpty(EffectsMap.For(Ev(GameEventKind.Damaged, "burn"))); Assert.IsEmpty(EffectsMap.For(Ev(GameEventKind.Damaged, "poison"))); }

        [TestCase(GameEventKind.Moved, Fx.Dust)]
        [TestCase(GameEventKind.Pushed, Fx.Dust)]
        [TestCase(GameEventKind.Healed, Fx.Heal)]
        [TestCase(GameEventKind.Defended, Fx.Guard)]
        [TestCase(GameEventKind.Burned, Fx.Embers)]
        [TestCase(GameEventKind.PrizeTaken, Fx.Sparkle)]
        [TestCase(GameEventKind.TrapTriggered, Fx.Puff)]
        public void Event_MapsToItsEffect(GameEventKind k, Fx fx) => CollectionAssert.AreEqual(new[] { fx }, EffectsMap.For(Ev(k)));

        [Test] public void OtherEvents_HaveNone() { Assert.IsEmpty(EffectsMap.For(Ev(GameEventKind.RoundStarted))); Assert.IsEmpty(EffectsMap.For(Ev(GameEventKind.Eliminated))); }

        [Test] public void EveryTexture_ShipsInResources()
        {
            foreach (var n in EffectsMap.Textures) Assert.IsNotNull(Resources.Load<Texture2D>("Arena/Fx/" + n), n);
        }

        private static ParticleSystem NewPs(Fx _) => new GameObject("fx").AddComponent<ParticleSystem>();

        [Test] public void Pool_ReusesSystemsAfterTheirTime()
        {
            var pool = new EffectPool(NewPs);
            try
            {
                var a = pool.Play(Fx.Spark, Vector3.zero, 0f, 0.5f);
                var b = pool.Play(Fx.Spark, Vector3.one, 0.1f, 0.5f);
                Assert.AreNotSame(a, b);
                Assert.AreEqual(2, pool.InUse);
                pool.Tick(0.55f); // a is done, b still plays
                Assert.AreEqual(1, pool.InUse);
                var c = pool.Play(Fx.Spark, Vector3.zero, 0.6f, 0.5f);
                Assert.AreSame(a, c);
                Assert.AreEqual(2, pool.Created);
            }
            finally { pool.Clear(); }
        }

        [Test] public void Pool_ResetsPerPlayChanges_OnRelease()
        {
            var pool = new EffectPool(NewPs, (ps, fx) => { var m = ps.main; m.startColor = Color.white; });
            try
            {
                var a = pool.Play(Fx.Spark, Vector3.zero, 0f, 0.5f);
                var m = a.main; m.startColor = Color.green; // a tinted one-shot
                pool.Tick(1f);
                Assert.AreEqual(Color.white, a.main.startColor.color);
            }
            finally { pool.Clear(); }
        }

        [Test] public void Pool_LoopsLastUntilReleased_AndClearEmptiesEverything()
        {
            var pool = new EffectPool(NewPs);
            ParticleSystem l = null;
            try
            {
                l = pool.Play(Fx.Embers, Vector3.zero, 0f, float.PositiveInfinity);
                pool.Tick(1000f);
                Assert.AreEqual(1, pool.InUse);
                pool.Release(l);
                Assert.AreEqual(0, pool.InUse);
                Assert.AreSame(l, pool.Play(Fx.Embers, Vector3.zero, 1f, 1f));
                pool.Release(l, 2f, 0.5f); // lingers: still in use until its particles are gone
                Assert.AreEqual(1, pool.InUse);
                pool.Tick(2.6f);
                Assert.AreEqual(0, pool.InUse);
            }
            finally { pool.Clear(); }
            Assert.AreEqual(0, pool.InUse); Assert.AreEqual(0, pool.Created);
            Assert.IsTrue(l == null); // destroyed
        }

        private static ArenaDecision.Core.Prompt.DecisionQuestion Q(params ArenaDecision.Core.Prompt.DecisionOption[] o) => new ArenaDecision.Core.Prompt.DecisionQuestion("q", "", o);

        [Test] public void AimOf_IsTheChosenFireballsTarget()
        {
            var ball = new ArenaDecision.Core.Prompt.DecisionOption('a', "", new GameAction(ActionKind.Fireball, 0, null, 3, 4), ActionKind.Fireball);
            var strike = new ArenaDecision.Core.Prompt.DecisionOption('b', "", new GameAction(ActionKind.Strike, 0, null, 2, 2), ActionKind.Strike);
            var kindLevel = new ArenaDecision.Core.Prompt.DecisionOption('c', "", null, ActionKind.Fireball);
            var q = Q(ball, strike, kindLevel);
            Assert.AreEqual(3, EffectsMap.AimOf(q, 'a'));
            Assert.AreEqual(-1, EffectsMap.AimOf(q, 'b'));
            Assert.AreEqual(-1, EffectsMap.AimOf(q, 'c')); // first question of a two-step ask: no target yet
            Assert.AreEqual(-1, EffectsMap.AimOf(q, 'z'));
            Assert.AreEqual(-1, EffectsMap.AimOf(null, 'a'));
        }

        [Test] public void ArcPath_StartsEndsAndRises()
        {
            var a = new Vector3(0, 0.6f, 0); var b = new Vector3(6, 0.6f, 0);
            Assert.That(Vector3.Distance(a, ArcPath.Pos(a, b, 0f)), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(b, ArcPath.Pos(a, b, 1f)), Is.LessThan(1e-4f));
            Assert.Greater(ArcPath.Pos(a, b, 0.5f).y, 0.6f + 0.2f);
            Assert.Greater(ArcPath.Tangent(a, b, 0.1f).y, 0f);
            Assert.Less(ArcPath.Tangent(a, b, 0.9f).y, 0f);
            Assert.That(ArcPath.Tangent(a, b, 0.5f).y, Is.EqualTo(0f).Within(1e-4f));
            Assert.Greater(ArcPath.Tangent(a, a, 0.5f).sqrMagnitude, 0f);
        }

        [Test] public void PrizeColors_DifferByKind()
        {
            Assert.AreNotEqual(EffectsMap.PrizeColor("Crystal"), EffectsMap.PrizeColor("Potion"));
            Assert.AreNotEqual(EffectsMap.PrizeColor("Potion"), EffectsMap.PrizeColor("Energy"));
        }
    }
}
