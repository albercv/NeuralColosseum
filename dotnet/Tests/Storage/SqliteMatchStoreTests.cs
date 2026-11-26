using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Running;
using ArenaDecision.Storage;
using SQLite;
using Xunit;

namespace ArenaDecision.Tests.Storage
{
    public class SqliteMatchStoreTests
    {
        private static IBrain[] Bots() => new IBrain[] { new RandomBot(1), new RandomBot(2), new RandomBot(3) };

        [Fact]
        public async Task RunMatch_PersistsEverything()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
            try
            {
                var mem = new InMemoryMatchStore();
                var expected = await new MatchRunner(RulesConfig.Default, mem, null, TimeSpan.FromSeconds(5))
                    .RunAsync(mem.BeginBatch("b"), 42UL, Bots(), CancellationToken.None);
                MatchResult result;
                var rules = new RulesConfig { ModelsKnowPoints = false };
                using (var store = new SqliteMatchStore(path))
                {
                    var otherBatch = store.BeginBatch("no declarations");
                    var batch = store.BeginBatch("b");
                    result = await new MatchRunner(rules, store, null, TimeSpan.FromSeconds(5))
                        .RunAsync(batch, 42UL, Bots(), CancellationToken.None);
                    Assert.Empty(store.StrategyCounts(otherBatch));
                    var counts = store.StrategyCounts(batch);
                    Assert.Equal(new[] { "RANDOM", "RANDOM-2", "RANDOM-3" }, counts.Select(r => r.Name));
                    Assert.All(counts, r => Assert.Equal("F", r.Letter));
                    Assert.Equal(mem.Decisions.Count(d => d.Question.Name == "strategy"), counts.Sum(r => r.Count));
                }

                using (var db = new SQLiteConnection(path, SQLiteOpenFlags.ReadOnly))
                {
                    Assert.Equal(mem.Events.Count, db.ExecuteScalar<int>("select count(*) from events"));
                    Assert.Equal(3, db.ExecuteScalar<int>("select count(*) from results"));
                    Assert.True(db.ExecuteScalar<int>("select count(*) from decisions") > 0);
                    var declarations = db.Query<DecisionRow>("select * from decisions where question_name = 'strategy'");
                    Assert.Equal(mem.Decisions.Count(d => d.Question.Name == "strategy"), declarations.Count);
                    Assert.NotEmpty(declarations);
                    Assert.All(declarations, d =>
                    {
                        Assert.Equal("opportunist — score by attacking the weakest rival when it pays off", d.OptionText);
                        Assert.Equal("A=0;B=0;C=0;D=0;E=0;F=1", d.Probabilities);
                    });
                    Assert.Equal(3, db.ExecuteScalar<int>("select count(*) from seats"));
                    Assert.Equal(expected.EventHash, db.ExecuteScalar<string>("select event_hash from matches"));
                    Assert.Equal(result.EventHash, db.ExecuteScalar<string>("select event_hash from matches"));
                    Assert.Equal(rules.PointsText(), db.ExecuteScalar<string>("select points_config from matches"));
                }
            }
            finally { Cleanup(path); }
        }

        [Fact]
        public async Task Results_FiltersByBatch()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
            try
            {
                using (var store = new SqliteMatchStore(path))
                {
                    var runner = new MatchRunner(RulesConfig.Default, store, null, TimeSpan.FromSeconds(5));
                    long b1 = store.BeginBatch("one"), b2 = store.BeginBatch("two");
                    var r1 = await runner.RunAsync(b1, 1UL, Bots(), CancellationToken.None);
                    await runner.RunAsync(b2, 2UL, Bots(), CancellationToken.None);
                    var rows = store.Results(b1);
                    Assert.Equal(3, rows.Count);
                    Assert.All(rows, r => Assert.Equal(r1.MatchId, r.MatchId));
                    Assert.Equal(new[] { 0, 1, 2 }, rows.Select(r => r.Seat).ToArray());
                    Assert.Equal(r1.Seats[0].Points, rows[0].Points);
                }
            }
            finally { Cleanup(path); }
        }

        [Fact]
        public void Settings_SurviveEndChestTreasureAndMaxRounds_RoundTrip_OldRoundAliveIgnored()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
            try
            {
                using (var s = new SqliteSettings(path))
                {
                    s.Set("points.roundAlive", "7"); // old key: ignored
                    Assert.Equal(50, PointsSettings.Load(s).SurviveEndPoints);
                    Assert.Equal(15, PointsSettings.LoadMaxRounds(s));
                    var c = RulesConfig.Default; c.SurviveEndPoints = 0; c.ChestTreasurePoints = 1000;
                    PointsSettings.Save(s, c); PointsSettings.SaveMaxRounds(s, 5);
                    c.ChestTreasurePoints = 1001;
                    Assert.Throws<ArgumentOutOfRangeException>(() => PointsSettings.Save(s, c));
                    Assert.Throws<ArgumentOutOfRangeException>(() => PointsSettings.SaveMaxRounds(s, 4));
                    Assert.Throws<ArgumentOutOfRangeException>(() => PointsSettings.SaveMaxRounds(s, 51));
                }
                using (var s = new SqliteSettings(path))
                {
                    var c = PointsSettings.Load(s);
                    Assert.Equal(0, c.SurviveEndPoints); Assert.Equal(1000, c.ChestTreasurePoints);
                    Assert.Equal(5, PointsSettings.LoadMaxRounds(s));
                    PointsSettings.SaveMaxRounds(s, 50); Assert.Equal(50, PointsSettings.LoadMaxRounds(s));
                    s.Set("match.maxRounds", "51"); Assert.Equal(15, PointsSettings.LoadMaxRounds(s));
                    s.Set("match.maxRounds", "4"); Assert.Equal(15, PointsSettings.LoadMaxRounds(s));
                    s.Set("match.maxRounds", "abc"); Assert.Equal(15, PointsSettings.LoadMaxRounds(s));
                    s.Set("points.chestTreasure", "-3"); Assert.Equal(150, PointsSettings.Load(s).ChestTreasurePoints);
                }
            }
            finally { Cleanup(path); }
        }

        [Fact]
        public void Settings_ModelsKnowPoints_DefaultsToTrueAndPersistsAcrossReopen()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
            try
            {
                using (var s = new SqliteSettings(path))
                {
                    Assert.True(PointsSettings.Load(s).ModelsKnowPoints);
                    PointsSettings.SaveModelsKnowPoints(s, false);
                }
                using (var s = new SqliteSettings(path))
                {
                    Assert.Equal("0", s.Get("match.modelsKnowPoints"));
                    Assert.False(PointsSettings.Load(s).ModelsKnowPoints);
                    PointsSettings.Save(s, RulesConfig.Default);
                    Assert.False(PointsSettings.Load(s).ModelsKnowPoints);
                    PointsSettings.SaveModelsKnowPoints(s, true);
                    Assert.Equal("1", s.Get("match.modelsKnowPoints"));
                    Assert.True(PointsSettings.Load(s).ModelsKnowPoints);
                    s.Set("match.modelsKnowPoints", "invalid");
                    Assert.True(PointsSettings.Load(s).ModelsKnowPoints);
                }
            }
            finally { Cleanup(path); }
        }

        [Fact]
        public void Settings_RoundTripAcrossReopen_AndBadValuesFallBackPerKey()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
            try
            {
                using (var s = new SqliteSettings(path))
                {
                    Assert.Null(s.Get("x"));
                    var c = RulesConfig.Default; c.SurviveEndPoints = 7; c.CrystalPoints = 0; c.PointsPerDamage = 1000; c.KillPoints = 3; c.LastStandingPoints = 9;
                    c.PactCostPerRound = 12; c.AllianceCost = 13; c.AllianceFailPoints = 14;
                    PointsSettings.Save(s, c);
                    s.Set("x", "1"); s.Set("x", "2");
                }
                using (var s = new SqliteSettings(path))
                {
                    Assert.Equal("2", s.Get("x"));
                    var c = PointsSettings.Load(s);
                    Assert.Equal("surviveEnd=7;crystal=0;damage=1000;kill=3;lastStanding=9;chestTreasure=150;pactPerRound=12;alliance=13;allianceFail=14;rounds=15;modelsKnowPoints=1", c.PointsText());
                    s.Set("points.surviveEnd", "-1"); s.Set("points.roundAlive", "5"); s.Set("points.crystal", "abc"); s.Set("points.damage", "1001");
                    s.Set("points.kill", "12.5"); // lastStanding and the alliance cost stay valid
                    s.Set("points.pactPerRound", "-8"); s.Set("points.allianceFail", "9999");
                    Assert.Equal("surviveEnd=50;crystal=50;damage=1;kill=50;lastStanding=9;chestTreasure=150;pactPerRound=25;alliance=13;allianceFail=100;rounds=15;modelsKnowPoints=1", PointsSettings.Load(s).PointsText());
                }
                using (var s = new SqliteSettings(path + ".none"))
                    Assert.Equal(RulesConfig.Default.PointsText(), PointsSettings.Load(s).PointsText());
            }
            finally { Cleanup(path); Cleanup(path + ".none"); }
        }

        [Fact]
        public async Task Match_StoresPointsConfig()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
            try
            {
                var cfg = RulesConfig.Default; cfg.CrystalPoints = 77;
                using (var store = new SqliteMatchStore(path))
                    await new MatchRunner(cfg, store, null, TimeSpan.FromSeconds(5)).RunAsync(store.BeginBatch("b"), 5UL, Bots(), CancellationToken.None);
                using var db = new SQLiteConnection(path, SQLiteOpenFlags.ReadOnly);
                Assert.Equal("surviveEnd=50;crystal=77;damage=1;kill=50;lastStanding=50;chestTreasure=150;pactPerRound=25;alliance=50;allianceFail=100;rounds=15;modelsKnowPoints=1", db.ExecuteScalar<string>("select points_config from matches"));
            }
            finally { Cleanup(path); }
        }

        [Fact]
        public void Settings_CreatesMissingDirectory()
        {
            var dir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "sub");
            var path = Path.Combine(dir, "a.db");
            try { using var s = new SqliteSettings(path); s.Set("k", "v"); Assert.Equal("v", s.Get("k")); }
            finally { Directory.Delete(Path.GetDirectoryName(dir)!, true); }
        }

        [Fact]
        public void Settings_Save_RejectsOutOfRange()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
            try
            {
                using var s = new SqliteSettings(path);
                foreach (var bad in new[] { -1, 1001 })
                {
                    var c = RulesConfig.Default; c.KillPoints = bad;
                    Assert.Throws<ArgumentOutOfRangeException>(() => PointsSettings.Save(s, c));
                }
            }
            finally { Cleanup(path); }
        }

        [Fact]
        public void OldDb_WithoutPointsConfig_IsMigrated()
        {
            var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".db");
            try
            {
                using (var raw = new SQLiteConnection(path))
                {
                    raw.Execute("create table batches (id integer primary key autoincrement, label text, created_at text)");
                    raw.Execute("create table matches (id integer primary key autoincrement, batch_id integer, seed text, rules_version text, started_at text, ended_at text, event_hash text)");
                    raw.Execute("insert into matches (batch_id, seed, rules_version, started_at) values (1, '1', 'm1-old', 'x')");
                }
                using var store = new SqliteMatchStore(path);
                long b = store.BeginBatch("n");
                store.BeginMatch(b, 2UL, "m2", new[] { "A" }, "roundAlive=1");
                var ms = store.Matches(b);
                Assert.Equal("roundAlive=1", ms.Single(m => m.RulesVersion == "m2").PointsConfig);
                Assert.Null(ms.Single(m => m.RulesVersion == "m1-old").PointsConfig);
            }
            finally { Cleanup(path); }
        }

        private static void Cleanup(string path)
        {
            foreach (var f in new[] { path, path + "-wal", path + "-shm" }) if (File.Exists(f)) File.Delete(f);
        }
    }
}
