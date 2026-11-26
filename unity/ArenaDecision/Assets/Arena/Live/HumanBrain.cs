using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Live
{
    public sealed class HumanRequest
    {
        public int FighterId;
        public DecisionQuestion Question;
        public ArenaDecision.Core.Game.MatchState State; // read on the runner thread only (it is paused while the human chooses)
        public ArenaDecision.Core.Game.RulesConfig Rules; // the match's config (point values etc.)
        internal Task Done;

        /// <summary>True until this very request is answered or cancelled.</summary>
        public bool IsOpen => Done != null && !Done.IsCompleted;
    }

    /// <summary>Seat played by the person at the keyboard: ChooseAsync waits (runner thread) until Submit is called (main thread).</summary>
    public sealed class HumanBrain : IHumanBrain
    {
        private sealed class Pending { public TaskCompletionSource<BrainChoice> Tcs; public HashSet<char> Letters; public HumanRequest Request; public CancellationTokenRegistration Reg; }

        private readonly Action<HumanRequest> _onRequest;
        private volatile Pending _pending;

        private int _cancelCallbacks;
        /// <summary>How many times a token cancellation reached a request's callback (tests: proves the registration is disposed on Submit).</summary>
        public int CancelCallbackCount => _cancelCallbacks;

        public HumanBrain(Action<HumanRequest> onRequest) { _onRequest = onRequest; }

        public string Name => "TÚ";

        public bool IsPending { get { var p = _pending; return p != null && !p.Tcs.Task.IsCompleted; } }

        public Task<TimeSpan> PrepareAsync(CancellationToken ct) => Task.FromResult(TimeSpan.Zero);

        public Task<BrainChoice> ChooseAsync(DecisionRequest r, CancellationToken ct)
        {
            var p = new Pending
            {
                Tcs = new TaskCompletionSource<BrainChoice>(TaskCreationOptions.RunContinuationsAsynchronously),
                Letters = new HashSet<char>(r.Question.Options.Select(o => o.Letter)),
            };
            p.Request = new HumanRequest { FighterId = r.FighterId, Question = r.Question, State = r.State, Rules = r.Rules, Done = p.Tcs.Task };
            _pending = p;
            p.Reg = ct.Register(() => { Interlocked.Increment(ref _cancelCallbacks); p.Tcs.TrySetCanceled(ct); }); // also covers the turn limit, abandon and app shutdown
            _onRequest(p.Request);
            return p.Tcs.Task;
        }

        public bool Submit(char letter) => Submit(letter, null);

        /// <summary>True only if a request is pending, it is `only` (when given), the letter is one of its options, and this call completed it.</summary>
        public bool Submit(char letter, HumanRequest only)
        {
            var p = _pending;
            if (p == null || !p.Letters.Contains(letter) || (only != null && !ReferenceEquals(only, p.Request))) return false;
            if (!p.Tcs.TrySetResult(new BrainChoice(letter, new Dictionary<char, double> { [letter] = 1.0 }, 1.0))) return false;
            p.Reg.Dispose(); // the token outlives the request: do not leave the callback registered
            return true;
        }
    }
}
