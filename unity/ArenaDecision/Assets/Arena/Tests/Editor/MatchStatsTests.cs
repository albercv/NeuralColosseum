using System.Collections.Generic;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Running;
using ArenaDecision.Live;
using NUnit.Framework;

namespace ArenaDecision.EditorTests
{
    public class MatchStatsTests
    {
        [TestCase(3)]
        [TestCase(15)]
        public void ScoreSourcesAndRoundTotalsReconcileWithFinalResults(int maxRounds)
        {
            var rules = new RulesConfig { MaxRounds = maxRounds, PointsPerDamage = 3 };
            var seats = new[]
            {
                new SeatResult(0, "Bot", 0, 2, false, 4, 0, 33, 1),
                new SeatResult(1, "Model", 348, 1, true, 17, 2, 1234, 0.62),
                new SeatResult(2, "Human", 0, 2, false, 6, 0, 5500, 1),
            };
            var ownFireball = new GameEvent(GameEventKind.Damaged, 1, 1, 1, amount: 5, detail: "fireball");
            var spikes = new GameEvent(GameEventKind.Eliminated, 2, 1, 0, amount: 19, detail: "spikes");
            var poison = new GameEvent(GameEventKind.Eliminated, 3, 1, 2, amount: 19, detail: "poison");
            var events = new List<GameEvent>
            {
                new GameEvent(GameEventKind.RoundStarted, 1, -1, amount: 1),
                new GameEvent(GameEventKind.Damaged, 1, 1, 0, amount: 12),
                new GameEvent(GameEventKind.PrizeTaken, 1, 1, amount: 37, detail: "Crystal"),
                new GameEvent(GameEventKind.PrizeTaken, 1, 1, detail: "Potion"),
                ownFireball,
                new GameEvent(GameEventKind.KeyTaken, 1, 0),
                new GameEvent(GameEventKind.RoundStarted, 2, -1, amount: 2),
                new GameEvent(GameEventKind.TrapTriggered, 2, 1, 0, amount: 20, detail: "Spikes"),
                new GameEvent(GameEventKind.Damaged, 2, 1, 0, amount: 20, detail: "spikes"),
                spikes,
                new GameEvent(GameEventKind.KeyDropped, 2, 0),
                new GameEvent(GameEventKind.KeyTaken, 2, 1),
                new GameEvent(GameEventKind.ChestOpened, 2, 1, amount: 101, detail: "Treasure"),
                new GameEvent(GameEventKind.PrizeTaken, 2, 1, detail: "Energy"),
                new GameEvent(GameEventKind.RoundStarted, 3, -1, amount: 3),
                new GameEvent(GameEventKind.TrapTriggered, 3, 1, 2, detail: "Poison"),
                new GameEvent(GameEventKind.PoisonTick, 3, 1, 2, amount: 0),
                new GameEvent(GameEventKind.Damaged, 3, 1, 2, amount: 8, detail: "poison"),
                poison,
                new GameEvent(GameEventKind.SurviveEnd, System.Math.Min(4, maxRounds), 1, amount: 23),
                new GameEvent(GameEventKind.LevelEnded, 4, 1, amount: 29),
            };

            var stats = MatchStats.Build(events, seats, rules, new[] { false, true, false }, humanId: 2);
            events.Clear();
            Assert.AreEqual(3, stats.Rounds);
            var model = stats.Fighters[0];
            var bot = stats.Fighters[1];
            var human = stats.Fighters[2];
            Assert.AreSame(seats[1], model.Result);
            Assert.AreSame(seats[0], bot.Result);
            Assert.AreSame(seats[2], human.Result);
            Assert.AreEqual(120, model.DamagePoints);
            Assert.AreEqual(38, model.EliminationPoints);
            Assert.AreEqual(37, model.CrystalPoints);
            Assert.AreEqual(101, model.TreasurePoints);
            Assert.AreEqual(23, model.SurvivePoints);
            Assert.AreEqual(29, model.LastStandingPoints);
            CollectionAssert.AreEqual(new[] { 73, 253, 348 }, model.PointsByRound);
            foreach (var fighter in stats.Fighters)
            {
                Assert.AreEqual(fighter.Result.Points, fighter.TotalPoints);
                Assert.AreEqual(fighter.Result.Points, fighter.PointsByRound[stats.Rounds - 1]);
            }

            Assert.AreEqual(40, model.DamageDealt);
            Assert.AreEqual(5, model.DamageTaken);
            Assert.AreEqual(2, model.Eliminations);
            Assert.AreEqual(1, model.Crystals);
            Assert.AreEqual(1, model.Potions);
            Assert.AreEqual(1, model.Energy);
            Assert.AreEqual(0, model.Traps);
            Assert.IsTrue(model.TookKey);
            Assert.AreEqual(ChestContent.Treasure, model.OpenedChest);
            Assert.IsTrue(model.Result.Alive);
            Assert.IsNull(model.Death);
            Assert.AreEqual(17, model.Result.Decisions);
            Assert.AreEqual(2, model.Result.Failures);
            Assert.AreEqual(1.234, model.MeanThinkSeconds);
            Assert.AreEqual(0.62, model.MeanConfidence);

            Assert.AreEqual(32, bot.DamageTaken);
            Assert.AreEqual(8, human.DamageTaken);
            Assert.AreEqual(1, bot.Traps);
            Assert.AreEqual(1, human.Traps);
            Assert.IsTrue(bot.TookKey);
            Assert.IsNull(bot.OpenedChest);
            Assert.AreSame(spikes, bot.Death);
            Assert.AreSame(poison, human.Death);
            Assert.IsNull(bot.MeanThinkSeconds);
            Assert.AreEqual(1.0, bot.MeanConfidence);
            Assert.IsNull(human.MeanThinkSeconds);
            Assert.IsNull(human.MeanConfidence);
        }

        [TestCase("spikes")]
        [TestCase("poison")]
        [TestCase("burn")]
        [TestCase("fireball")]
        public void SelfEliminationRecordsItsCauseWithoutAwardingPoints(string cause)
        {
            var death = new GameEvent(GameEventKind.Eliminated, 1, 0, 0, amount: 0, detail: cause);
            var events = new[]
            {
                new GameEvent(GameEventKind.RoundStarted, 1, -1, amount: 1),
                new GameEvent(GameEventKind.Damaged, 1, 0, 0, amount: 9, detail: cause),
                death,
                new GameEvent(GameEventKind.LevelEnded, 1, -1, amount: 0),
            };
            var seat = new SeatResult(0, "Bot", 0, 1, false, 2, 0, 0, 1);
            var stats = MatchStats.Build(events, new[] { seat }, RulesConfig.Default);
            var fighter = stats.Fighters[0];

            Assert.AreEqual(1, stats.Rounds);
            Assert.AreSame(death, fighter.Death);
            Assert.AreEqual(9, fighter.DamageTaken);
            Assert.AreEqual(0, fighter.DamageDealt);
            Assert.AreEqual(0, fighter.Eliminations);
            Assert.AreEqual(0, fighter.TotalPoints);
            CollectionAssert.AreEqual(new[] { 0 }, fighter.PointsByRound);
        }

        [Test]
        public void PlaybackOnlyExposesStatsAtTheResult()
        {
            var history = new PlaybackHistory();
            var stats = MatchStats.Build(new GameEvent[0], new SeatResult[0], RulesConfig.Default);
            history.Append(new LiveItem { Kind = ItemKind.Result, Stats = stats });
            Assert.AreSame(stats, history.At(history.Head).Terminal.Stats);
            Assert.IsNull(history.At(history.Head - 1).Terminal);
            Assert.AreSame(stats, history.At(history.Head).Terminal.Stats);
        }
    }
}
