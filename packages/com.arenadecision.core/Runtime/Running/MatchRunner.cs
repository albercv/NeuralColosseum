#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Core.Running
{
    /// <summary>Plays one whole level-1 match: preload, think clock, questions, actions, store and observer.</summary>
    public sealed class MatchRunner
    {
        public const string RulesVersion = "m1-2026-11-24";

        private readonly RulesConfig _rules;
        private readonly IMatchStore _store;
        private readonly IMatchObserver? _observer;
        private readonly TimeSpan _turnLimit;

        /// <summary>Tests inject MatchState.ForTest scenarios here.</summary>
        public Func<IReadOnlyList<string>, SeededRng, MatchState> StateFactory { get; set; } = MatchEngine.NewLevel1;

        public MatchRunner(RulesConfig rules, IMatchStore store, IMatchObserver? observer, TimeSpan turnLimit)
        {
            _rules = rules; _store = store; _observer = observer; _turnLimit = turnLimit;
        }

        public async Task<MatchResult> RunAsync(long batchId, ulong seed, IReadOnlyList<IBrain> seats, CancellationToken ct)
        {
            var names = UniqueNames(seats);
            var gameRng = new SeededRng(seed);
            var shuffleRng = gameRng.Fork(1);
            var state = StateFactory(names, gameRng);
            var engine = new MatchEngine(state, _rules, gameRng);
            long matchId = _store.BeginMatch(batchId, seed, RulesVersion, names);
            int cursor = 0;
            var failures = new int[seats.Count];
            var thinkMs = seats.Select(_ => new List<double>()).ToList();
            var probs = seats.Select(_ => new List<double>()).ToList();

            void Flush()
            {
                if (cursor >= state.Events.Count) return;
                var batch = state.Events.Skip(cursor).ToList();
                cursor = state.Events.Count;
                _store.RecordEvents(matchId, batch);
                _observer?.OnEvents(batch);
            }

            Flush();
            while (engine.BeginNextTurn() is int fid)
            {
                Flush();
                var brain = seats[fid];
                bool failed = false;
                TimeSpan load = TimeSpan.Zero;
                try { load = await brain.PrepareAsync(ct).ConfigureAwait(false); }
                catch (Exception) when (!ct.IsCancellationRequested) { failed = true; }

                long turnId = _store.RecordTurn(matchId, state.Round, fid, load);
                _observer?.OnTurnStarted(fid, load);
                var think = Stopwatch.StartNew();

                if (!failed)
                {
                    using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        cts.CancelAfter(_turnLimit);
                        DecisionQuestion? q = null;
                        int step = 1;
                        var ask = Stopwatch.StartNew();
                        try
                        {
                            var me = state.Fighters[fid];
                            while (me.Alive && !engine.LevelOver)
                            {
                                var legal = Rules.LegalActions(state, fid, _rules);
                                if (legal.Count < 2) break; // only EndTurn: brain not called
                                var ficha = FichaBuilder.Build(state, fid, _rules);
                                var plan = QuestionBuilder.ForActions(state, legal, _rules, shuffleRng);
                                step = 1; q = plan.First;
                                var opt = await AskAsync();
                                if (opt.Action == null)
                                {
                                    step = 2; q = plan.Second(opt.Kind!.Value, shuffleRng);
                                    opt = await AskAsync();
                                }
                                var action = opt.Action!;
                                if (action.Kind == ActionKind.EndTurn) break;
                                Rules.Apply(state, fid, action, _rules);
                                engine.TryFinishLevel();
                                Flush();

                                async Task<DecisionOption> AskAsync()
                                {
                                    ask.Restart();
                                    var c = await brain.ChooseAsync(new DecisionRequest(state, fid, ficha, q!, _rules), cts.Token).ConfigureAwait(false);
                                    var o = q!.Options.FirstOrDefault(x => x.Letter == c.Letter);
                                    if (o == null) throw new InvalidOperationException("Unknown letter '" + c.Letter + "'");
                                    var t = ask.Elapsed;
                                    _store.RecordDecision(turnId, step, q, c, t, null);
                                    _observer?.OnDecision(fid, q, c, t);
                                    thinkMs[fid].Add(t.TotalMilliseconds); probs[fid].Add(c.ChosenProbability);
                                    return o;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            if (ct.IsCancellationRequested) throw;
                            failed = true;
                            string err = ex is OperationCanceledException ? "turn time limit" : ex.Message;
                            if (q != null) _store.RecordDecision(turnId, step, q, null, ask.Elapsed, err);
                        }
                    }
                }

                think.Stop();
                if (failed) failures[fid]++;
                _store.FinishTurn(turnId, think.Elapsed, failed);
                if (!engine.LevelOver) engine.EndTurn();
                Flush();
            }
            Flush();

            var seatResults = state.Fighters.Select(f => new SeatResult(
                f.Id, f.Name, f.Points, 1 + state.Fighters.Count(o => o.Points > f.Points), f.Alive,
                thinkMs[f.Id].Count, failures[f.Id],
                thinkMs[f.Id].Count == 0 ? 0 : thinkMs[f.Id].Average(),
                probs[f.Id].Count == 0 ? 0 : probs[f.Id].Average())).ToList();
            var result = new MatchResult(matchId, seatResults, EventLog.Hash(state.Events));
            _store.EndMatch(matchId, result);
            return result;
        }

        // R4: duplicates get -2, -3 ... in seat order.
        private static List<string> UniqueNames(IReadOnlyList<IBrain> seats)
        {
            var seen = new Dictionary<string, int>();
            var names = new List<string>();
            foreach (var b in seats)
            {
                seen.TryGetValue(b.Name, out int n);
                seen[b.Name] = ++n;
                names.Add(n == 1 ? b.Name : b.Name + "-" + n);
            }
            return names;
        }
    }
}
