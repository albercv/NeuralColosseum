using System;
using System.IO;
using ArenaDecision.Core.Game;
using ArenaDecision.Live;
using ArenaDecision.Storage;
using NUnit.Framework;
using UnityEngine;

namespace ArenaDecision.EditorTests
{
    public class AudioTests
    {
        [TestCase(GameEventKind.RoundStarted, AudioClipId.RoundStart)]
        [TestCase(GameEventKind.PactProposed, AudioClipId.PactProposed)]
        [TestCase(GameEventKind.PactAccepted, AudioClipId.PactAccepted)]
        [TestCase(GameEventKind.PactRejected, AudioClipId.PactRejected)]
        [TestCase(GameEventKind.PactLapsed, AudioClipId.PactEnded)]
        [TestCase(GameEventKind.PactEnded, AudioClipId.PactEnded)]
        [TestCase(GameEventKind.Betrayal, AudioClipId.Betrayal)]
        [TestCase(GameEventKind.WrathStarted, AudioClipId.Wrath)]
        [TestCase(GameEventKind.TurnStarted, AudioClipId.None)]
        [TestCase(GameEventKind.Moved, AudioClipId.Footstep)]
        [TestCase(GameEventKind.Damaged, AudioClipId.Hurt)]
        [TestCase(GameEventKind.Pushed, AudioClipId.None)]
        [TestCase(GameEventKind.Defended, AudioClipId.Defend)]
        [TestCase(GameEventKind.Healed, AudioClipId.Heal)]
        [TestCase(GameEventKind.Burned, AudioClipId.None)]
        [TestCase(GameEventKind.BurnTick, AudioClipId.Burn)]
        [TestCase(GameEventKind.Eliminated, AudioClipId.Death)]
        [TestCase(GameEventKind.TurnEnded, AudioClipId.None)]
        [TestCase(GameEventKind.LevelEnded, AudioClipId.None)]
        [TestCase(GameEventKind.PrizeSpawned, AudioClipId.None)]
        [TestCase(GameEventKind.PrizeTaken, AudioClipId.Prize)]
        [TestCase(GameEventKind.TrapTriggered, AudioClipId.Spikes)]
        [TestCase(GameEventKind.TrapsDetected, AudioClipId.Detect)]
        [TestCase(GameEventKind.PoisonTick, AudioClipId.Poison)]
        [TestCase(GameEventKind.RoundAlive, AudioClipId.None)]
        [TestCase(GameEventKind.SurviveEnd, AudioClipId.None)]
        [TestCase(GameEventKind.ChestSpawned, AudioClipId.ChestAppears)]
        [TestCase(GameEventKind.KeyTaken, AudioClipId.KeyPickup)]
        [TestCase(GameEventKind.KeyDropped, AudioClipId.None)]
        [TestCase(GameEventKind.ChestOpened, AudioClipId.ChestOpen)]
        public void EventCue(GameEventKind kind, AudioClipId clip) => CheckCue(AudioMap.ForEvent(kind), clip);

        [TestCase(GameEventKind.Damaged, "strike", AudioClipId.Strike)]
        [TestCase(GameEventKind.Damaged, "heavy", AudioClipId.HeavyStrike)]
        [TestCase(GameEventKind.Damaged, "shove", AudioClipId.Shove)]
        [TestCase(GameEventKind.Damaged, "arrow", AudioClipId.ArrowHit)]
        [TestCase(GameEventKind.Damaged, "fireball", AudioClipId.Explosion)]
        [TestCase(GameEventKind.AllianceSettled, "1:2:8:0:3", AudioClipId.AllianceKept)]
        [TestCase(GameEventKind.AllianceSettled, "1:2:8:100:1", AudioClipId.AllianceBroken)]
        [TestCase(GameEventKind.AllianceSettled, "1:2:8:0:0", AudioClipId.AllianceBroken)]
        [TestCase(GameEventKind.Damaged, "spikes", AudioClipId.Hurt)]
        [TestCase(GameEventKind.Damaged, "burn", AudioClipId.None)]
        [TestCase(GameEventKind.Damaged, "poison", AudioClipId.None)]
        [TestCase(GameEventKind.TrapTriggered, "Spikes", AudioClipId.Spikes)]
        [TestCase(GameEventKind.TrapTriggered, "Poison", AudioClipId.Poison)]
        [TestCase(GameEventKind.TrapTriggered, "Exhaustion", AudioClipId.Exhaustion)]
        public void EventDetailCue(GameEventKind kind, string detail, AudioClipId clip) => CheckCue(AudioMap.ForEvent(kind, detail), clip);

        [Test]
        public void ProjectileAndUiCues()
        {
            CheckCue(AudioMap.ForDecision(ActionKind.Arrow), AudioClipId.ArrowShot);
            CheckCue(AudioMap.ForDecision(ActionKind.Fireball), AudioClipId.FireballCast);
            CheckCue(AudioMap.ForDecision(null), AudioClipId.None);
            CheckCue(AudioMap.ForDecision(ActionKind.Move), AudioClipId.None);
            CheckCue(AudioMap.UiClick, AudioClipId.UiClick);
            CheckCue(AudioMap.YourTurn, AudioClipId.YourTurn);
            Assert.Less(AudioMap.ForEvent(GameEventKind.Moved).Volume, AudioMap.ForEvent(GameEventKind.Damaged, "strike").Volume);
        }

        private static void CheckCue(AudioCue cue, AudioClipId clip)
        {
            Assert.AreEqual(clip, cue.Clip);
            if (clip == AudioClipId.None) { Assert.Zero(cue.Volume); return; }
            Assert.That(cue.Volume, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
            Assert.That(cue.MinPitch, Is.GreaterThan(0f).And.LessThanOrEqualTo(1f));
            Assert.GreaterOrEqual(cue.MaxPitch, 1f);
        }

        [Test]
        public void PlayerResourcesContainEveryClip()
        {
            foreach (AudioClipId id in Enum.GetValues(typeof(AudioClipId)))
            {
                if (id == AudioClipId.None) continue;
                var clip = Resources.Load<AudioClip>(AudioView.ClipFolder + id);
                Assert.IsNotNull(clip, id.ToString());
                Assert.Greater(clip.samples, 0, id.ToString());
                if (id == AudioClipId.MatchMusic) Assert.GreaterOrEqual(clip.length, 60f);
            }
        }

        [Test]
        public void PreferencesDefaultClampAndPersist()
        {
            string db = Path.Combine(Path.GetTempPath(), "arena-audio-" + Guid.NewGuid() + ".db");
            try
            {
                using (var s = new SqliteSettings(db))
                {
                    CheckPreferences(AudioPreferences.Load(s), 60, 80, false);
                    s.Set("audio.music", "-5");
                    s.Set("audio.sfx", "120");
                    s.Set("audio.muted", "TRUE");
                    CheckPreferences(AudioPreferences.Load(s), 0, 100, true);
                    s.Set("audio.music", "invalid");
                    s.Set("audio.sfx", "");
                    s.Set("audio.muted", "invalid");
                    CheckPreferences(AudioPreferences.Load(s), 60, 80, false);
                    new AudioPreferences(140, -2, true).Save(s);
                }
                using (var s = new SqliteSettings(db))
                {
                    CheckPreferences(AudioPreferences.Load(s), 100, 0, true);
                    new AudioPreferences(31, 72, false).Save(s);
                    CheckPreferences(AudioPreferences.Load(s), 31, 72, false);
                }
            }
            finally { File.Delete(db); }
        }

        private static void CheckPreferences(AudioPreferences preferences, int music, int effects, bool muted)
        {
            Assert.AreEqual(music, preferences.Music);
            Assert.AreEqual(effects, preferences.Effects);
            Assert.AreEqual(muted, preferences.Muted);
        }

        [Test]
        public void PoolReusesFreeAndExpiredVoicesAndCapsSimultaneousPlay()
        {
            var pool = new AudioVoicePool(3);
            Assert.AreEqual(0, pool.Take(0, 3)); // includes any delay before the clip starts
            Assert.AreEqual(1, pool.Take(0, 1));
            Assert.AreEqual(2, pool.Take(0, 2));
            Assert.AreEqual(1, pool.Take(0.5, 4)); // full: reclaim the slot whose playback ends first
            Assert.AreEqual(2, pool.Take(2, 2));
            pool.Release(1);
            Assert.AreEqual(1, pool.Take(2, 1));
            for (int i = 0; i < 100; i++) Assert.That(pool.Take(2, 1 + i), Is.InRange(0, 2));
            Assert.AreEqual(3, pool.Capacity);
        }
    }
}
