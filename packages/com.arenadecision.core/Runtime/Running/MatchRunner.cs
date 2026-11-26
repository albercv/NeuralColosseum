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
        public const string RulesVersion = "m3.3-2026-11-26";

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
            for (int i = 0; i < seats.Count; i++)
            {
                state.Fighters[i].IsHuman = seats[i] is IHumanBrain;
                state.Fighters[i].CanProposePacts = seats[i] is IModelBrain && !state.Fighters[i].IsHuman;
            }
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
                var incoming = state.Proposals.Where(p => p.RecipientId == fid).ToArray();
                if (brain is RandomBot || brain is SimpleBot)
                {
                    foreach (var p in incoming)
                    {
                        bool accept = brain is RandomBot;
                        var q = PactQuestions.Reply(state, p, _rules);
                        char letter = accept ? 'A' : 'B';
                        var choice = new BrainChoice(letter, new Dictionary<char, double> { [letter] = 1 }, 1);
                        _store.RecordDecision(turnId, 1, q, choice, TimeSpan.Zero, null);
                        Rules.AnswerPact(state, fid, p, accept);
                    }
                    Flush();
                }

                using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    cts.CancelAfter(_turnLimit);
                    var ask = new Stopwatch();

                    IReadOnlyDictionary<string, BrainChoice>? diplomacyChoices = null;
                    Action? publishFirstAction = null;

                    // Only brain interaction (ChooseAsync + letter check) is a turn failure; everything else propagates.
                    async Task<DecisionOption?> Ask(string ficha, DecisionQuestion q, int step, DecisionQuestion? strategyQuestion = null,
                        IReadOnlyList<DecisionQuestion>? diplomacyQuestions = null)
                    {
                        ask.Restart();
                        BrainChoice? c = null; DecisionOption? o = null; string? err = null;
                        try
                        {
                            c = await brain.ChooseAsync(new DecisionRequest(state, fid, ficha, q, _rules, strategyQuestion, diplomacyQuestions), cts.Token).ConfigureAwait(false);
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
                            if (diplomacyQuestions != null)
                                foreach (var question in diplomacyQuestions)
                                    _store.RecordDecision(turnId, step, question, null, TimeSpan.Zero, err);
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
                        if (diplomacyQuestions?.Count > 0)
                            publishFirstAction = () => _observer?.OnDecision(fid, q, c!, t);
                        else _observer?.OnDecision(fid, q, c!, t);
                        if (!PactQuestions.IsDiplomacy(q.Name)) probs[fid].Add(c!.ChosenProbability);
                        diplomacyChoices = null;
                        if (diplomacyQuestions != null)
                        {
                            var valid = new Dictionary<string, BrainChoice>();
                            foreach (var question in diplomacyQuestions)
                            {
                                BrainChoice? answer = null;
                                c!.DiplomacyChoices?.TryGetValue(question.Name, out answer);
                                bool known = answer != null && question.Options.Any(x => x.Letter == answer.Letter);
                                _store.RecordDecision(turnId, step, question, known ? answer : null, TimeSpan.Zero,
                                    known ? null : answer == null ? "Missing answer" : "Unknown letter '" + answer.Letter + "'");
                                if (known) valid.Add(question.Name, answer!);
                            }
                            diplomacyChoices = valid;
                        }
                        return o;
                    }

                    // Models answer proposals in a request of their own, before choosing an action:
                    // the action is then built with the pact in force (and its betrayal hints).
                    if (incoming.Length > 0 && me.CanProposePacts && me.Alive && !engine.LevelOver)
                    {
                        var questions = incoming.Select(p => PactQuestions.Reply(state, p, _rules)).ToList();
                        var first = await Ask(FichaBuilder.Build(state, fid, _rules, strategies[fid]), questions[0], 0, null,
                            questions.Skip(1).ToList()).ConfigureAwait(false);
                        if (first != null)
                        {
                            Rules.AnswerPact(state, fid, incoming[0], first.Letter == 'A');
                            for (int i = 1; i < incoming.Length; i++)
                                if (diplomacyChoices != null && diplomacyChoices.TryGetValue(questions[i].Name, out var answer))
                                    Rules.AnswerPact(state, fid, incoming[i], answer.Letter == 'A');
                            Flush();
                        }
                        publishFirstAction = null; // a reply is not an action: the viewer ignores diplomacy decisions
                        diplomacyChoices = null;
                    }

                    bool firstDecision = true;
                    while (turnError == null && me.Alive && !engine.LevelOver)
                    {
                        var legal = Rules.LegalActions(state, fid, _rules);
                        if (legal.Count == 1 && legal[0].Kind != ActionKind.EndTurn && brain is IModelBrain)
                        {
                            // WRATH can leave a single legal action: it is forced, and a one-option question is invalid for
                            // the model server. Strategy and diplomacy wait for the next real decision.
                            Rules.Apply(state, fid, legal[0], _rules);
                            engine.TryFinishLevel();
                            Flush();
                            continue;
                        }
                        var replies = Array.Empty<Pact>(); // answered above
                        var recipients = firstDecision && me.CanProposePacts ? Rules.PactRecipients(state, fid, _rules).ToArray() : Array.Empty<int>();
                        var diplomacy = replies.Select(p => PactQuestions.Reply(state, p, _rules)).ToList();
                        if (recipients.Length > 0) diplomacy.Add(PactQuestions.To(state, recipients));
                        if (legal.Count == 1 && legal[0].Kind == ActionKind.EndTurn && diplomacy.Count == 0) break;
                        var currentStrategy = strategies[fid];
                        var ficha = FichaBuilder.Build(state, fid, _rules, currentStrategy);
                        var plan = QuestionBuilder.ForActions(state, legal, _rules, shuffleRng, allowSingle: true);
                        var strategyQuestion = firstDecision && state.Round >= nextStrategyRound[fid] ? StrategyPlan.Question : null;
                        firstDecision = false;
                        var opt = await Ask(ficha, plan.First, 1, strategyQuestion, diplomacy).ConfigureAwait(false);
                        int nextStep = 2;
                        if (diplomacyChoices != null && diplomacy.Count > 0)
                        {
                            for (int i = 0; i < replies.Length; i++)
                                if (diplomacyChoices.TryGetValue(diplomacy[i].Name, out var answer))
                                    Rules.AnswerPact(state, fid, replies[i], answer.Letter == 'A');
                            Flush();

                            if (diplomacyChoices.TryGetValue(PactQuestions.ToName, out var targetChoice) && targetChoice.Letter != 'A')
                            {
                                int recipient = recipients[targetChoice.Letter - 'B'];
                                if (Rules.PactRecipients(state, fid, _rules).Contains(recipient))
                                {
                                    var offer = PactQuestions.Offer(state, fid, recipient, _rules, out var offers);
                                    DecisionOption? selected;
                                    if (offer.Options.Count == 1)
                                    {
                                        // Picking the rival already picked its only affordable offer (a question needs two options).
                                        selected = offer.Options[0];
                                        _store.RecordDecision(turnId, nextStep++, offer,
                                            new BrainChoice(selected.Letter, new Dictionary<char, double> { [selected.Letter] = 1 }, 1), TimeSpan.Zero, null);
                                    }
                                    else
                                    {
                                        ficha = FichaBuilder.Build(state, fid, _rules, strategies[fid]);
                                        selected = await Ask(ficha, offer, nextStep++).ConfigureAwait(false);
                                    }
                                    if (selected != null)
                                    {
                                        var terms = offers[selected.Letter - 'A'];
                                        Rules.ProposePact(state, fid, recipient, terms.Rounds, terms.Leader, _rules);
                                        Flush();
                                    }
                                }
                            }
                        }
                        publishFirstAction?.Invoke();
                        publishFirstAction = null;
                        if (turnError != null) break;
                        if (opt != null && opt.Action == null)
                        {
                            if (diplomacy.Count > 0 || strategies[fid] != currentStrategy) ficha = FichaBuilder.Build(state, fid, _rules, strategies[fid]);
                            opt = await Ask(ficha, plan.Second(opt.Kind!.Value, shuffleRng), nextStep).ConfigureAwait(false);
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
