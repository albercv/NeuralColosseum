using System;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Ollama;
using Xunit;

namespace ArenaDecision.Tests.OllamaTests
{
    public sealed class LiveFactAttribute : FactAttribute
    {
        public LiveFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("ARENA_LIVE") != "1") Skip = "set ARENA_LIVE=1 to run";
        }
    }

    public class OllamaLiveTests
    {
        [LiveFact] public async Task Tev1_Picks_AnOption_WithProbabilitiesSummingToOne()
        {
            var c = RulesConfig.Default;
            var s = MatchEngine.NewLevel1(new[] { "A", "B", "C" }, new SeededRng(1));
            var ficha = FichaBuilder.Build(s, 0, c);
            var plan = QuestionBuilder.ForActions(s, Rules.LegalActions(s, 0, c), c, new SeededRng(2));
            var q = plan.First;
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
            var client = new OllamaClient(http, new Uri("http://localhost:11434"));
            var brain = new OllamaBrain(client, "tev1:0.8b", "TEV1");
            Assert.True((await brain.PrepareAsync(CancellationToken.None)) > TimeSpan.Zero);
            var r = (await client.SystemOneAsync("tev1:0.8b", ficha, new[] { q }, CancellationToken.None))[q.Name];
            Assert.Contains(q.Options, o => o.Letter == r.Letter);
            Assert.InRange(r.Probabilities.Values.Sum(), 0.99, 1.01);
        }

        [LiveFact] public async Task ListDecisionModels_IncludesInstalledTev1()
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            var r = await new OllamaClient(http, new Uri("http://localhost:11434")).ListDecisionModelsAsync(CancellationToken.None);
            Assert.NotEmpty(r);
            Assert.Contains("tev1:4b-nvfp4", r);
        }
    }
}
