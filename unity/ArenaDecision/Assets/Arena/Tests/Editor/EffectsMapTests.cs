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

        [Test] public void Pool_LoopsLastUntilReleased_AndClearEmptiesEverything()
        {
            var pool = new EffectPool(NewPs);
            var l = pool.Play(Fx.Embers, Vector3.zero, 0f, float.PositiveInfinity);
            pool.Tick(1000f);
            Assert.AreEqual(1, pool.InUse);
            pool.Release(l);
            Assert.AreEqual(0, pool.InUse);
            Assert.AreSame(l, pool.Play(Fx.Embers, Vector3.zero, 1f, 1f));
            pool.Clear();
            Assert.AreEqual(0, pool.InUse); Assert.AreEqual(0, pool.Created);
            Assert.IsTrue(l == null); // destroyed
        }
    }
}
