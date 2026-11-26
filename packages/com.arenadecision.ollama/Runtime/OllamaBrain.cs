#nullable enable
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Brains;

namespace ArenaDecision.Ollama
{
    public sealed class OllamaBrain : IModelBrain
    {
        private readonly OllamaClient _client;
        private readonly string _model;

        public string Name { get; }

        public OllamaBrain(OllamaClient client, string model, string displayName)
        {
            _client = client; _model = model; Name = displayName;
        }

        public Task<TimeSpan> PrepareAsync(CancellationToken ct) => _client.PreloadAsync(_model, ct);

        public async Task<BrainChoice> ChooseAsync(DecisionRequest r, CancellationToken ct)
        {
            var strategy = r.StrategyQuestion;
            var questions = (strategy == null ? new[] { r.Question } : new[] { r.Question, strategy })
                .Concat(r.DiplomacyQuestions).ToArray();
            var res = await _client.SystemOneAsync(_model, r.Ficha, questions, ct);
            var action = res[r.Question.Name];
            return strategy == null && r.DiplomacyQuestions.Count == 0 ? action
                : new BrainChoice(action.Letter, action.Probabilities, action.Confidence, strategy == null ? null : res[strategy.Name],
                    r.DiplomacyQuestions.ToDictionary(q => q.Name, q => res[q.Name]));
        }
    }
}
