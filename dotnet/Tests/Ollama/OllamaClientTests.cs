using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Ollama;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ArenaDecision.Tests.OllamaTests
{
    public sealed class FakeHandler : HttpMessageHandler
    {
        public HttpMethod? Method; public Uri? Uri; public string Body = "";
        public HttpStatusCode Status = HttpStatusCode.OK; public string Response = "{}";
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested(); Method = req.Method; Uri = req.RequestUri; Body = req.Content == null ? "" : await req.Content.ReadAsStringAsync();
            return new HttpResponseMessage(Status) { Content = new StringContent(Response, Encoding.UTF8, "application/json") };
        }
    }

    public class OllamaClientTests
    {
        private static readonly Uri Base = new Uri("http://localhost:11434");
        private static DecisionQuestion Q() => new DecisionQuestion("action", "Pick one.", new[]
        {
            new DecisionOption('A', "Move north", null, null), new DecisionOption('B', "End turn", null, null),
        });
        private const string Measured = "{\"model\":\"tev1:0.8b\",\"answers\":{\"action\":{\"type\":\"choice\",\"choice\":\"E\"," +
            "\"probabilities\":{\"A\":0.14,\"B\":0.15,\"C\":0.12,\"D\":0.15,\"E\":0.16,\"F\":0.11,\"G\":0.09,\"H\":0.08},\"confidence\":0.013}}," +
            "\"usage\":{\"input_tokens\":742,\"output_tokens\":0}}";
        private static DecisionQuestion Q8() => new DecisionQuestion("action", "Pick one.",
            "ABCDEFGH".Select(c => new DecisionOption(c, "opt " + c, null, null)).ToList());

        [Fact] public async Task Request_HasCriteriaLettersAndTexts()
        {
            var h = new FakeHandler { Response = Measured };
            await new OllamaClient(new HttpClient(h), Base).SystemOneAsync("m", "FICHA", new[] { Q8() }, CancellationToken.None);
            Assert.Equal(HttpMethod.Post, h.Method);
            Assert.Equal("/v1/systemone", h.Uri!.AbsolutePath);
            var j = JObject.Parse(h.Body);
            Assert.Equal("m", (string?)j["model"]);
            Assert.Equal("FICHA", (string?)j["state"]);
            Assert.Equal("choice", (string?)j["questions"]!["action"]!["type"]);
            Assert.Equal("Pick one.", (string?)j["questions"]!["action"]!["instructions"]);
            Assert.Equal("opt A", (string?)j["questions"]!["action"]!["criteria"]!["A"]);
            Assert.Equal("opt H", (string?)j["questions"]!["action"]!["criteria"]!["H"]);
        }

        [Fact] public async Task Parses_MeasuredResponse()
        {
            var h = new FakeHandler { Response = Measured };
            var r = await new OllamaClient(new HttpClient(h), Base).SystemOneAsync("m", "s", new[] { Q8() }, CancellationToken.None);
            var c = r["action"];
            Assert.Equal('E', c.Letter);
            Assert.Equal(0.16, c.Probabilities['E']);
            Assert.Equal(0.013, c.Confidence);
        }

        [Theory]
        [InlineData(500, "{}")]
        [InlineData(200, "not json")]
        [InlineData(200, "{\"answers\":{\"action\":{\"choice\":\"Z\"}}}")]
        [InlineData(200, "{\"answers\":{}}")]
        [InlineData(200, "{}")]
        public async Task Failures_Throw_DecisionFailed(int status, string body)
        {
            var h = new FakeHandler { Status = (HttpStatusCode)status, Response = body };
            await Assert.ThrowsAsync<DecisionFailedException>(() =>
                new OllamaClient(new HttpClient(h), Base).SystemOneAsync("m", "s", new[] { Q() }, CancellationToken.None));
        }

        [Fact] public async Task Cancellation_Propagates_NotWrapped()
        {
            var h = new FakeHandler { Response = Measured };
            var cts = new CancellationTokenSource(); cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
                new OllamaClient(new HttpClient(h), Base).SystemOneAsync("m", "s", new[] { Q8() }, cts.Token));
        }

        [Fact] public async Task Preload_PostsMinimalSystemOne_AndReturnsElapsed()
        {
            var h = new FakeHandler { Response = "{\"answers\":{\"ready\":{\"choice\":\"A\"}}}" };
            var t = await new OllamaClient(new HttpClient(h), Base).PreloadAsync("m", CancellationToken.None);
            Assert.Equal("/v1/systemone", h.Uri!.AbsolutePath);
            var j = JObject.Parse(h.Body);
            Assert.Equal("m", (string?)j["model"]);
            Assert.Equal("preload", (string?)j["state"]);
            Assert.NotNull(j["questions"]!["ready"]);
            Assert.True(t >= TimeSpan.Zero);
        }

        [Fact] public async Task Preload_Non2xx_Throws()
        {
            var h = new FakeHandler { Status = HttpStatusCode.NotFound };
            await Assert.ThrowsAsync<DecisionFailedException>(() => new OllamaClient(new HttpClient(h), Base).PreloadAsync("m", CancellationToken.None));
        }
    }
}
