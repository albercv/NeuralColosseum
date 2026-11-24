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
    }

    /// <summary>Seat played by the person at the keyboard: ChooseAsync waits (runner thread) until Submit is called (main thread).</summary>
    public sealed class HumanBrain : IBrain
    {
        private sealed class Pending { public TaskCompletionSource<BrainChoice> Tcs; public HashSet<char> Letters; }

        private readonly Action<HumanRequest> _onRequest;
        private volatile Pending _pending;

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
            _pending = p;
            ct.Register(() => p.Tcs.TrySetCanceled(ct)); // also covers the turn limit and app shutdown
            _onRequest(new HumanRequest { FighterId = r.FighterId, Question = r.Question });
            return p.Tcs.Task;
        }

        /// <summary>True only if a request is pending, the letter is one of its options, and this call completed it.</summary>
        public bool Submit(char letter)
        {
            var p = _pending;
            if (p == null || !p.Letters.Contains(letter)) return false;
            return p.Tcs.TrySetResult(new BrainChoice(letter, new Dictionary<char, double> { [letter] = 1.0 }, 1.0));
        }
    }
}
