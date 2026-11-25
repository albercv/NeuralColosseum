using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Grid;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Core.Running;
using Xunit;

namespace ArenaDecision.Tests.Core
{
    public class MatchRunnerTests
    {
        private static readonly RulesConfig C = RulesConfig.Default;

        private sealed class FakeBrain : IBrain
        {
            public string Name { get; }
            public int Calls;
            public Func<DecisionRequest, CancellationToken, Task<char>> Pick;
            public Func<CancellationToken, Task<TimeSpan>> Prepare = _ => Task.FromResult(TimeSpan.Zero);
            public FakeBrain(string name, Func<DecisionRequest, CancellationToken, Task<char>> pick) { Name = name; Pick = pick; }
            public Task<TimeSpan> PrepareAsync(CancellationToken ct) => Prepare(ct);
            public async Task<BrainChoice> ChooseAsync(DecisionRequest r, CancellationToken ct)
            {
                Interlocked.Increment(ref Calls);
                char l = await Pick(r, ct);
                return new BrainChoice(l, new Dictionary<char, double> { [l] = 1.0 }, 1.0);
            }
        }

        private static char Find(DecisionRequest r, ActionKind k) =>
            r.Question.Options.First(o => o.Kind == k).Letter;
        private static bool Has(DecisionRequest r, ActionKind k) => r.Question.Options.Any(o => o.Kind == k);
        private static Task<char> EndTurn(DecisionRequest r, CancellationToken ct) => Task.FromResult(Find(r, ActionKind.EndTurn));

        private static MatchRunner Runner(InMemoryMatchStore store, int limitMs = 60000) =>
            new MatchRunner(C, store, null, TimeSpan.FromMilliseconds(limitMs));

        private static ArenaMap Open(int n) => ArenaMap.FromAscii(Enumerable.Repeat(new string('.', n), n).ToArray());

        [Fact] public async Task SameSeed_SameEventHash_WithRandomBots()
        {
            async Task<string> Play() => (await Runner(new InMemoryMatchStore()).RunAsync(1, 123,
                new IBrain[] { new RandomBot(1), new RandomBot(2), new RandomBot(3) }, CancellationToken.None)).EventHash;
            string a = await Play(), b = await Play();
            Assert.Equal(a, b);
            Assert.Equal(64, a.Length);
        }

        [Fact] public async Task DuplicateNames_GetSuffix_AndResultsCoverAllSeats()
        {
            var store = new InMemoryMatchStore();
            var r = await Runner(store).RunAsync(1, 5, new IBrain[] { new RandomBot(1), new RandomBot(2), new RandomBot(3) }, CancellationToken.None);
            Assert.Equal(new[] { "RANDOM", "RANDOM-2", "RANDOM-3" }, r.Seats.Select(s => s.Name));
            Assert.Equal(new[] { "RANDOM", "RANDOM-2", "RANDOM-3" }, store.Matches[0].SeatNames);
            Assert.Equal(r, store.Results[0].Result);
            Assert.All(r.Seats, s => Assert.InRange(s.Rank, 1, 3));
        }

        [Fact] public async Task ThrowingBrain_FailsTurn_MatchCompletes()
        {
            var store = new InMemoryMatchStore();
            var bad = new FakeBrain("BAD", (r, ct) => throw new InvalidOperationException("boom"));
            var res = await Runner(store).RunAsync(1, 9, new IBrain[] { bad, new RandomBot(1), new RandomBot(2) }, CancellationToken.None);
            Assert.True(res.Seats[0].Failures > 0);
            Assert.Equal(0, res.Seats[1].Failures);
            Assert.Contains(store.Events, e => e.Event.Kind == GameEventKind.LevelEnded);
            Assert.Contains(store.Decisions, d => d.Choice == null && d.Error == "boom");
            Assert.All(store.Turns.Where(t => t.FighterId == 0), t => Assert.True(t.Failed));
        }

        [Fact] public async Task UnknownLetter_FailsTurn()
        {
            var store = new InMemoryMatchStore();
            var bad = new FakeBrain("BAD", (r, ct) => Task.FromResult('Z'));
            var res = await Runner(store).RunAsync(1, 9, new IBrain[] { bad, new RandomBot(1) }, CancellationToken.None);
            Assert.True(res.Seats[0].Failures > 0);
            Assert.Equal(0, res.Seats[0].Decisions);
            Assert.Contains(store.Decisions, d => d.Choice == null && d.Error!.Contains("Z"));
        }

        [Fact] public async Task Timeout_FailsTurn()
        {
            var store = new InMemoryMatchStore();
            var slow = new FakeBrain("SLOW", null!);
            slow.Pick = async (r, ct) =>
            {
                if (slow.Calls == 1) await Task.Delay(5000, ct);
                return Find(r, ActionKind.EndTurn);
            };
            var res = await Runner(store, 100).RunAsync(1, 9, new IBrain[] { slow, new RandomBot(1) }, CancellationToken.None);
            var failedTurn = store.Turns.Single(t => t.Failed);
            Assert.True(failedTurn.Think < TimeSpan.FromSeconds(1));
            Assert.Equal("turn time limit", failedTurn.Error);
            Assert.True(res.Seats[0].MeanThinkMs * (res.Seats[0].Decisions + 1) >= 90); // R13: the timed-out decision counts in the mean
            Assert.Equal(res.Seats[0].Decisions + 1, store.Decisions.Count(d => store.Turns.Single(t => t.Id == d.TurnId).FighterId == 0));
            Assert.Equal(1, res.Seats[0].Failures);
            Assert.Contains(store.Decisions, d => d.Choice == null && d.Error == "turn time limit");
        }

        [Fact] public async Task OuterCancellation_Propagates()
        {
            using var cts = new CancellationTokenSource(100);
            var slow = new FakeBrain("SLOW", async (r, ct) => { await Task.Delay(5000, ct); return 'A'; });
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                Runner(new InMemoryMatchStore()).RunAsync(1, 9, new IBrain[] { slow, slow }, cts.Token));
        }

        [Fact] public async Task OnlyEndTurnLegal_BrainNotCalled()
        {
            // With 0 AP every fighter has only EndTurn legal.
            var cfg = RulesConfig.Default; cfg.ActionPoints = 0;
            var a = new FakeBrain("A", EndTurn); var b = new FakeBrain("B", EndTurn);
            var store = new InMemoryMatchStore();
            var res = await new MatchRunner(cfg, store, null, TimeSpan.FromSeconds(5)).RunAsync(1, 1, new IBrain[] { a, b }, CancellationToken.None);
            Assert.Equal(0, a.Calls + b.Calls);
            Assert.Contains(store.Events, e => e.Event.Kind == GameEventKind.LevelEnded);
            Assert.All(res.Seats, s => Assert.Equal(0, s.Failures));
        }

        [Fact] public async Task NoCalls_AfterLevelOver()
        {
            var store = new InMemoryMatchStore();
            var killer = new FakeBrain("K", (r, ct) => Task.FromResult(Has(r, ActionKind.Strike) ? Find(r, ActionKind.Strike) : Find(r, ActionKind.EndTurn)));
            var victim = new FakeBrain("V", EndTurn);
            var runner = Runner(store);
            runner.StateFactory = (names, rng) =>
            {
                var s = MatchState.ForTest(Open(5), ("K", "c3"), ("V", "c4"));
                s.Fighters[1].Hp = 1;
                return s;
            };
            var res = await runner.RunAsync(1, 3, new IBrain[] { killer, victim }, CancellationToken.None);
            Assert.Equal(1, killer.Calls);
            Assert.True(victim.Calls <= 1);
            Assert.True(res.Seats[0].Alive);
            Assert.Equal(1, res.Seats[0].Rank);
            Assert.Equal(1, store.Events.Count(e => e.Event.Kind == GameEventKind.LevelEnded));
            Assert.Equal(GameEventKind.LevelEnded, store.Events.Last().Event.Kind);
        }

        [Fact] public async Task DyingOnOwnFireball_StopsTurn()
        {
            var store = new InMemoryMatchStore();
            var caster = new FakeBrain("C", (r, ct) => Task.FromResult(Has(r, ActionKind.Fireball) ? Find(r, ActionKind.Fireball) : Find(r, ActionKind.EndTurn)));
            var runner = Runner(store);
            runner.StateFactory = (names, rng) =>
            {
                var s = MatchState.ForTest(Open(7), ("C", "c3"), ("P", "c4"), ("Q", "g7"));
                s.Fighters[0].Hp = 10;
                return s;
            };
            var res = await runner.RunAsync(1, 3, new IBrain[] { caster, new FakeBrain("P", EndTurn), new FakeBrain("Q", EndTurn) }, CancellationToken.None);
            Assert.Equal(1, caster.Calls);
            Assert.False(res.Seats[0].Alive);
            Assert.Equal(0, res.Seats[0].Failures);
        }

        [Fact] public async Task Ranks_SurvivorsFirst_ThenPoints_WithTiesInBothGroups()
        {
            var runner = new MatchRunner(new RulesConfig { MaxRounds = 1 }, new InMemoryMatchStore(), null, TimeSpan.FromSeconds(5));
            runner.StateFactory = (names, rng) =>
            {
                var s = MatchState.ForTest(Open(7), ("A", "a1"), ("B", "b1"), ("C", "c1"), ("D", "d1"), ("E", "e1"), ("F", "f1"));
                var points = new[] { 200, 15, 10, 15, 180, 200 };
                for (int i = 0; i < points.Length; i++)
                {
                    s.Fighters[i].Points = points[i];
                    s.Fighters[i].Alive = i >= 1 && i <= 3;
                    if (!s.Fighters[i].Alive) s.Fighters[i].Hp = 0;
                }
                return s;
            };
            var seats = "ABCDEF".Select(n => new FakeBrain(n.ToString(), EndTurn)).ToArray();
            var result = await runner.RunAsync(1, 3, seats, CancellationToken.None);
            Assert.Equal(new[] { 200, 65, 60, 65, 180, 200 }, result.Seats.Select(s => s.Points));
            Assert.Equal(new[] { 4, 1, 3, 1, 6, 4 }, result.Seats.Select(s => s.Rank));
        }

        [Fact] public async Task Ranks_NoSurvivorsAfterFireball_LeavesRankOneEmpty()
        {
            var runner = Runner(new InMemoryMatchStore());
            runner.StateFactory = (names, rng) =>
            {
                var s = MatchState.ForTest(Open(5), ("A", "c3"), ("B", "c4"));
                foreach (var f in s.Fighters) f.Hp = 10;
                return s;
            };
            Task<char> Fireball(DecisionRequest r, CancellationToken ct) => Task.FromResult(Find(r, ActionKind.Fireball));
            var result = await runner.RunAsync(1, 3, new[] { new FakeBrain("A", Fireball), new FakeBrain("B", Fireball) }, CancellationToken.None);
            Assert.All(result.Seats, s => Assert.False(s.Alive));
            Assert.Equal(new[] { 2, 3 }, result.Seats.OrderByDescending(s => s.Points).Select(s => s.Rank));
        }

        [Fact] public async Task LoadTime_NotInThinkTime()
        {
            var store = new InMemoryMatchStore();
            var a = new FakeBrain("A", async (r, ct) => { await Task.Delay(10, ct); return Find(r, ActionKind.EndTurn); });
            bool first = true;
            a.Prepare = async ct =>
            {
                if (!first) return TimeSpan.Zero;
                first = false; await Task.Delay(300, ct); return TimeSpan.FromMilliseconds(300);
            };
            await Runner(store).RunAsync(1, 3, new IBrain[] { a, new RandomBot(1) }, CancellationToken.None);
            var t = store.Turns.First(x => x.FighterId == 0);
            Assert.True(t.Load >= TimeSpan.FromMilliseconds(300));
            Assert.All(store.Turns.Where(x => x.FighterId == 0), x => Assert.True(x.Think < TimeSpan.FromMilliseconds(200)));
        }

        [Fact] public async Task PrepareThrows_FailsTurnWithError_MatchCompletes()
        {
            var store = new InMemoryMatchStore();
            var bad = new FakeBrain("BAD", EndTurn) { Prepare = _ => throw new InvalidOperationException("no model") };
            var res = await Runner(store).RunAsync(1, 9, new IBrain[] { bad, new RandomBot(1) }, CancellationToken.None);
            Assert.True(res.Seats[0].Failures > 0);
            Assert.Equal(0, bad.Calls);
            Assert.All(store.Turns.Where(t => t.FighterId == 0), t => { Assert.True(t.Failed); Assert.Contains("no model", t.Error); });
            Assert.Contains(store.Events, e => e.Event.Kind == GameEventKind.LevelEnded);
        }

        [Fact] public async Task PreloadTooSlow_FailsTurn_Preload()
        {
            var store = new InMemoryMatchStore();
            var slow = new FakeBrain("SLOW", EndTurn) { Prepare = async ct => { await Task.Delay(5000, ct); return TimeSpan.Zero; } };
            var runner = new MatchRunner(C, store, null, TimeSpan.FromSeconds(60), TimeSpan.FromMilliseconds(50));
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var res = await runner.RunAsync(1, 9, new IBrain[] { slow, new RandomBot(1) }, CancellationToken.None);
            Assert.True(res.Seats[0].Failures > 0);
            Assert.All(store.Turns.Where(t => t.FighterId == 0), t => { Assert.True(t.Failed); Assert.Contains("preload", t.Error); });
        }

        private sealed class Spy : IMatchObserver
        {
            public int Turns, Decisions; public List<GameEvent> Events = new List<GameEvent>();
            public List<string> Calls = new List<string>();
            public void OnTurnStarting(int fighterId) => Calls.Add("starting " + fighterId);
            public void OnTurnStarted(int fighterId, TimeSpan load) { Turns++; Calls.Add("started " + fighterId); }
            public void OnDecision(int fighterId, DecisionQuestion q, BrainChoice c, TimeSpan think) => Decisions++;
            public List<string> Failed = new List<string>();
            public void OnTurnFailed(int fighterId, string error) => Failed.Add(fighterId + ": " + error);
            public void OnEvents(IReadOnlyList<GameEvent> e) => Events.AddRange(e);
        }

        [Fact] public async Task PreloadThrows_ObserverGetsOnTurnFailed_WithTheError()
        {
            var spy = new Spy();
            var bad = new FakeBrain("BAD", EndTurn) { Prepare = _ => throw new InvalidOperationException("no model") };
            var res = await new MatchRunner(C, new InMemoryMatchStore(), spy, TimeSpan.FromSeconds(60))
                .RunAsync(1, 9, new IBrain[] { bad, new RandomBot(1) }, CancellationToken.None);
            Assert.Equal(res.Seats[0].Failures, spy.Failed.Count);
            Assert.True(spy.Failed.Count > 0);
            Assert.All(spy.Failed, f => Assert.Equal("0: preload failed: no model", f));
        }

        [Fact] public async Task Observer_GetsEverything_AndHashMatchesStoredEvents()
        {
            var store = new InMemoryMatchStore(); var spy = new Spy();
            MatchState? state = null;
            var runner = new MatchRunner(C, store, spy, TimeSpan.FromSeconds(60));
            runner.StateFactory = (n, rng) => state = MatchEngine.NewLevel1(n, rng);
            var res = await runner.RunAsync(1, 123, new IBrain[] { new RandomBot(1), new RandomBot(2) }, CancellationToken.None);
            Assert.True(spy.Turns > 0 && spy.Decisions > 0);
            Assert.Equal(store.Turns.Count, spy.Turns);
            Assert.Equal(state!.Events, spy.Events);
            Assert.Equal(res.EventHash, EventLog.Hash(store.Events.Where(e => e.MatchId == res.MatchId).Select(e => e.Event)));
        }

        [Fact] public async Task Observer_TurnStarting_PrecedesTurnStarted_ForEachTurn()
        {
            var spy = new Spy();
            await new MatchRunner(C, new InMemoryMatchStore(), spy, TimeSpan.FromSeconds(60))
                .RunAsync(1, 7, new IBrain[] { new RandomBot(1), new RandomBot(2) }, CancellationToken.None);
            Assert.True(spy.Turns > 0);
            Assert.Equal(2 * spy.Turns, spy.Calls.Count);
            for (int i = 0; i < spy.Calls.Count; i += 2)
            {
                Assert.StartsWith("starting ", spy.Calls[i]);
                Assert.Equal("started " + spy.Calls[i].Substring(9), spy.Calls[i + 1]);
            }
        }

        [Fact] public async Task StoreThrowing_Propagates_NotATurnFailure()
        {
            var store = new ThrowingStore();
            await Assert.ThrowsAsync<InvalidOperationException>(() => Runner(store).RunAsync(1, 1, new IBrain[] { new RandomBot(1), new RandomBot(2) }, CancellationToken.None));
        }

        private sealed class ThrowingStore : InMemoryMatchStore
        {
            public override void RecordDecision(long turnId, int step, DecisionQuestion q, BrainChoice? c, TimeSpan think, string? error) =>
                throw new InvalidOperationException("db down");
        }

        [Fact] public void EventLog_Serialize_IsStable()
        {
            var moved = new GameEvent(GameEventKind.Moved, 3, 1, null, new Coord(0, 0), new Coord(1, 1));
            var dmg = new GameEvent(GameEventKind.Damaged, 2, 0, 1, null, null, 12, "strike");
            Assert.Equal("Moved|3|1||a1|b2||", EventLog.Serialize(moved));
            Assert.Equal("Damaged|2|0|1|||12|strike", EventLog.Serialize(dmg));
            Assert.Equal(EventLog.Hash(new[] { moved, dmg }), EventLog.Hash(new[] { moved, dmg }));
            Assert.NotEqual(EventLog.Hash(new[] { moved, dmg }), EventLog.Hash(new[] { dmg, moved }));
        }
    }
}
