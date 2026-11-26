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
        public const string RulesVersion = "m3.2-2026-11-25";

        private readonly RulesConfig _rules;
        private readonly IMatchStore _store;
        private readonly IMatchObserver? _observer;
        private readonly TimeSpan _turnLimit;
        private readonly TimeSpan _preloadLimit;

        /// <summary>Tests inject MatchState.ForTest scenarios here.</summary>
        public Func<IReadOnlyList<string>, SeededRng, MatchState> StateFactory { get; set; } = MatchEngine.NewLevel1;

        /// <summary>Receives the initial state after the turn order is set, before any turns play.</summary>
        public Action<MatchState>? OnMatchInitialized { get; set; }

        public MatchRunner(RulesConfig rules, IMatchStore store, IMatchObserver? observer, TimeSpan turnLimit, TimeSpan? preloadLimit = null)
        {
            _rules = rules; _store = store; _observer = observer; _turnLimit = turnLimit;
            _preloadLimit = preloadLimit ?? TimeSpan.FromMinutes(5);
        }

        public async Task<MatchResult> RunAsync(long batchId, ulong seed, IReadOnlyList<IBrain> seats, CancellationToken ct)
        {
            var names = UniqueNames(seats);
            var gameRng = new SeededRng(seed);
            var shuffleRng = gameRng.Fork(1);
            var state = StateFactory(names, gameRng);
            var engine = new MatchEngine(state, _rules, gameRng);
            long matchId = _store.BeginMatch(batchId, seed, RulesVersion, names, _rules.PointsText());
            OnMatchInitialized?.Invoke(state);
            int cursor = 0;
            var failures = new int[seats.Count];
            var thinkMs = seats.Select(_ => new List<double>()).ToList();
            var probs = seats.Select(_ => new List<double>()).ToList();
            var strategies = new FighterStrategy?[seats.Count];
            var nextStrategyRound = new int[seats.Count];

            void Flush()
            {
                if (cursor >= state.Events.Count) return;
                var batch = state.Events.Skip(cursor).ToList();
                _store.RecordEvents(matchId, batch);
                cursor = state.Events.Count; // only after the store accepted them
                _observer?.OnEvents(batch);
            }

            Flush();
            while (engine.BeginNextTurn() is int fid)
            {
                Flush();
                var brain = seats[fid];
                var me = state.Fighters[fid];
                string? turnError = null;
                TimeSpan load = TimeSpan.Zero;
                _observer?.OnTurnStarting(fid);
                using (var pcts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    pcts.CancelAfter(_preloadLimit);
                    try { load = await brain.PrepareAsync(pcts.Token).ConfigureAwait(false); }
                    catch (Exception ex)
                    {
                        if (ct.IsCancellationRequested) throw;
                        turnError = ex is OperationCanceledException && pcts.IsCancellationRequested
                            ? "preload time limit" : "preload failed: " + ex.Message;
                    }
                }

                long turnId = _store.RecordTurn(matchId, state.Round, fid, load);
                _observer?.OnTurnStarted(fid, load);
                var think = Stopwatch.StartNew();

                using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    cts.CancelAfter(_turnLimit);
                    var ask = new Stopwatch();

                    // Only brain interaction (ChooseAsync + letter check) is a turn failure; everything else propagates.
                    async Task<DecisionOption?> Ask(string ficha, DecisionQuestion q, int step, DecisionQuestion? strategyQuestion = null)
                    {
                        ask.Restart();
                        BrainChoice? c = null; DecisionOption? o = null; string? err = null;
                        try
                        {
                            c = await brain.ChooseAsync(new DecisionRequest(state, fid, ficha, q, _rules, strategyQuestion), cts.Token).ConfigureAwait(false);
                            o = q.Options.FirstOrDefault(x => x.Letter == c.Letter);
                            if (o == null) err = "Unknown letter '" + c.Letter + "'";
                        }
                        catch (Exception ex)
                        {
                            if (ct.IsCancellationRequested) throw;
                            err = ex is OperationCanceledException && cts.IsCancellationRequested ? "turn time limit"
                                : ex is OperationCanceledException ? "brain cancelled: " + ex.Message : ex.Message;
                        }
                        var t = ask.Elapsed;
                        thinkMs[fid].Add(t.TotalMilliseconds);
                        if (err != null)
                        {
                            _store.RecordDecision(turnId, step, q, null, t, err);
                            turnError = err;
                            return null;
                        }
                        _store.RecordDecision(turnId, step, q, c, t, null);
                        if (strategyQuestion != null)
                        {
                            var declaration = c!.StrategyChoice;
                            var strategy = declaration == null ? null : StrategyPlan.FromLetter(declaration.Letter);
                            if (declaration == null || strategy.HasValue)
                            {
                                // Keep the fixed cadence when a declaration was deferred past its scheduled round.
                                nextStrategyRound[fid] = state.Round + 5 - (state.Round - 1) % 5;
                                if (declaration != null)
                                {
                                    strategies[fid] = strategy;
                                    // The action row already accounts for the time of this shared request.
                                    _store.RecordDecision(turnId, step, strategyQuestion, declaration, TimeSpan.Zero, null);
                                    _observer?.OnDecision(fid, strategyQuestion, declaration, TimeSpan.Zero);
                                }
                            }
                            else
                                _store.RecordDecision(turnId, step, strategyQuestion, null, TimeSpan.Zero, "Unknown letter '" + declaration.Letter + "'");
                        }
                        _observer?.OnDecision(fid, q, c!, t);
                        probs[fid].Add(c!.ChosenProbability);
                        return o;
                    }

                    bool firstDecision = true;
                    while (turnError == null && me.Alive && !engine.LevelOver)
                    {
                        var legal = Rules.LegalActions(state, fid, _rules);
                        if (legal.Count < 2) break; // only EndTurn: brain not called
                        var currentStrategy = strategies[fid];
                        var ficha = FichaBuilder.Build(state, fid, _rules, currentStrategy);
                        var plan = QuestionBuilder.ForActions(state, legal, _rules, shuffleRng);
                        var strategyQuestion = firstDecision && state.Round >= nextStrategyRound[fid] ? StrategyPlan.Question : null;
                        firstDecision = false;
                        var opt = await Ask(ficha, plan.First, 1, strategyQuestion).ConfigureAwait(false);
                        if (opt != null && opt.Action == null)
                        {
                            if (strategies[fid] != currentStrategy) ficha = FichaBuilder.Build(state, fid, _rules, strategies[fid]);
                            opt = await Ask(ficha, plan.Second(opt.Kind!.Value, shuffleRng), 2).ConfigureAwait(false);
                        }
                        if (opt == null) break;
                        var action = opt.Action!;
                        if (action.Kind == ActionKind.EndTurn) break;
                        Rules.Apply(state, fid, action, _rules);
                        engine.TryFinishLevel();
                        Flush();
                    }
                }

                think.Stop();
                if (turnError != null) failures[fid]++;
                _store.FinishTurn(turnId, think.Elapsed, turnError != null, turnError);
                if (turnError != null) _observer?.OnTurnFailed(fid, turnError);
                if (!engine.LevelOver) engine.EndTurn();
                Flush();
            }
            Flush();

            // Reserve rank 1 for a living winner, even when the entire field is eliminated.
            int firstRank = state.Fighters.Any(f => f.Alive) ? 1 : 2;
            var seatResults = state.Fighters.Select(f => new SeatResult(
                f.Id, f.Name, f.Points, firstRank + state.Fighters.Count(o => o.Alive == f.Alive ? o.Points > f.Points : o.Alive), f.Alive,
                probs[f.Id].Count, failures[f.Id],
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
