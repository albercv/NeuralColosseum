using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Cli;
using Newtonsoft.Json.Linq;
using Xunit;

namespace ArenaDecision.Tests.Cli
{
    public class ProbeTests
    {
        // Answers every question in the request with its first letter and uniform probabilities; fails the big-ficha request when asked to.
        sealed class Fake : HttpMessageHandler
        {
            public bool FailBig;
            public int Calls;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
            {
                Calls++;
                var j = JObject.Parse(req.Content!.ReadAsStringAsync().Result);
                if (FailBig && ((string)j["state"]!).Contains("LAST:\n")) // only the big ficha has event lines
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("{\"error\":\"context\"}") });
                var answers = new JObject();
                foreach (var q in ((JObject)j["questions"]!).Properties())
                {
                    var letters = ((JObject)q.Value["criteria"]!).Properties().Select(p => p.Name).ToList();
                    var probs = new JObject();
                    foreach (var l in letters) probs[l] = 1.0 / letters.Count;
                    answers[q.Name] = new JObject { ["type"] = "choice", ["choice"] = letters[0], ["probabilities"] = probs, ["confidence"] = 0.5 };
                }
                var body = new JObject { ["answers"] = answers, ["usage"] = new JObject { ["input_tokens"] = 1234, ["output_tokens"] = 0 } };
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body.ToString(), Encoding.UTF8, "application/json") });
            }
        }

        static Task<ProbeReport> Run(Fake f) =>
            Probe.RunAsync(new HttpClient(f), new Uri("http://localhost:11434"), "m:1b", CancellationToken.None);

        [Fact] public async Task Probe_RunsAllMeasurements_AndFormatsRow()
        {
            var r = await Run(new Fake());
            Assert.True(r.EightOptionsOk);
            Assert.True(r.TwoQuestionsOk);
            Assert.True(r.BigFichaOk);
            Assert.Equal(1234, r.BigFichaInputTokens);
            Assert.True(r.MedianDecisionMs >= 0 && r.P90DecisionMs >= r.MedianDecisionMs);
            string row = r.Row();
            Assert.Equal(string.Format("| m:1b | {0} | sí | sí | 1234 | sí | {1} | {2} |", r.PreloadMs, r.MedianDecisionMs, r.P90DecisionMs), row);
        }

        [Fact] public async Task Probe_BigFichaFailure_IsReported()
        {
            var r = await Run(new Fake { FailBig = true });
            Assert.False(r.BigFichaOk);
            Assert.Equal(-1, r.BigFichaInputTokens);
            Assert.True(r.EightOptionsOk);
            Assert.True(r.TwoQuestionsOk);
            Assert.True(r.MedianDecisionMs >= 0);
            Assert.Contains("| no | ", r.Row());
        }
    }
}
