#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Brains;

namespace ArenaDecision.Ollama
{
    public sealed class OllamaBrain : IBrain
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
            var res = await _client.SystemOneAsync(_model, r.Ficha, new[] { r.Question }, ct);
            return res[r.Question.Name];
        }
    }
}
