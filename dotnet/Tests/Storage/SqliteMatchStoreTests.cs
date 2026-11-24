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
                using (var store = new SqliteMatchStore(path))
                    result = await new MatchRunner(RulesConfig.Default, store, null, TimeSpan.FromSeconds(5))
                        .RunAsync(store.BeginBatch("b"), 42UL, Bots(), CancellationToken.None);

                using (var db = new SQLiteConnection(path, SQLiteOpenFlags.ReadOnly))
                {
                    Assert.Equal(mem.Events.Count, db.ExecuteScalar<int>("select count(*) from events"));
                    Assert.Equal(3, db.ExecuteScalar<int>("select count(*) from results"));
                    Assert.True(db.ExecuteScalar<int>("select count(*) from decisions") > 0);
                    Assert.Equal(3, db.ExecuteScalar<int>("select count(*) from seats"));
                    Assert.Equal(expected.EventHash, db.ExecuteScalar<string>("select event_hash from matches"));
                    Assert.Equal(result.EventHash, db.ExecuteScalar<string>("select event_hash from matches"));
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

        private static void Cleanup(string path)
        {
            foreach (var f in new[] { path, path + "-wal", path + "-shm" }) if (File.Exists(f)) File.Delete(f);
        }
    }
}
