#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Prompt;

namespace ArenaDecision.Core.Brains
{
    public sealed class RandomBot : IBrain
    {
        private readonly SeededRng _rng;
        public string Name => "RANDOM";

        public RandomBot(ulong seed) { _rng = new SeededRng(seed); }

        public Task<TimeSpan> PrepareAsync(CancellationToken ct) => Task.FromResult(TimeSpan.Zero);

        public Task<BrainChoice> ChooseAsync(DecisionRequest r, CancellationToken ct)
        {
            var opts = r.Question.Options;
            var probs = new Dictionary<char, double>();
            foreach (var o in opts) probs[o.Letter] = 1.0 / opts.Count;
            return Task.FromResult(new BrainChoice(opts[_rng.NextInt(opts.Count)].Letter, probs, 0,
                r.StrategyQuestion == null ? null : StrategyPlan.FixedChoice(FighterStrategy.Opportunist)));
        }
    }
}
