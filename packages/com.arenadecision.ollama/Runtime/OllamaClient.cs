#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Prompt;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ArenaDecision.Ollama
{
    public sealed class OllamaClient
    {
        private readonly HttpClient _http;
        private readonly Uri _baseUri;

        public OllamaClient(HttpClient http, Uri baseUri) { _http = http; _baseUri = baseUri; }

        public async Task<IReadOnlyDictionary<string, BrainChoice>> SystemOneAsync(
            string model, string state, IReadOnlyList<DecisionQuestion> questions, CancellationToken ct)
        {
            var qs = new JObject();
            foreach (var q in questions)
            {
                var criteria = new JObject();
                foreach (var o in q.Options) criteria[o.Letter.ToString()] = o.Text;
                qs[q.Name] = new JObject { ["type"] = "choice", ["instructions"] = q.Instructions, ["criteria"] = criteria };
            }
            var body = new JObject { ["model"] = model, ["state"] = state, ["questions"] = qs };
            var text = await PostAsync("/v1/systemone", body, ct);

            JObject root;
            try { root = JObject.Parse(text); }
            catch (JsonException e) { throw new DecisionFailedException("Invalid JSON from systemone: " + Cut(text), e); }
            if (!(root["answers"] is JObject answers)) throw new DecisionFailedException("Response has no 'answers': " + Cut(text));

            var result = new Dictionary<string, BrainChoice>();
            foreach (var q in questions)
            {
                if (!(answers[q.Name] is JObject a)) throw new DecisionFailedException("No answer for '" + q.Name + "': " + Cut(text));
                var s = (string?)a["choice"];
                if (s == null || s.Length != 1 || !Has(q, s[0])) throw new DecisionFailedException("Invalid choice '" + s + "' for '" + q.Name + "': " + Cut(text));
                var probs = new Dictionary<char, double>();
                var pj = a["probabilities"] as JObject;
                foreach (var o in q.Options)
                {
                    var v = pj?[o.Letter.ToString()];
                    probs[o.Letter] = v != null && (v.Type == JTokenType.Float || v.Type == JTokenType.Integer) ? (double)v : 0.0;
                }
                var cf = a["confidence"];
                var conf = cf != null && (cf.Type == JTokenType.Float || cf.Type == JTokenType.Integer) ? (double)cf : 0.0;
                result[q.Name] = new BrainChoice(s[0], probs, conf);
            }
            return result;
        }

        public async Task<TimeSpan> PreloadAsync(string model, CancellationToken ct)
        {
            var sw = Stopwatch.StartNew();
            var ready = new DecisionQuestion("ready", "Answer A.", new[]
            {
                new DecisionOption('A', "yes", null, null), new DecisionOption('B', "no", null, null),
            });
            await SystemOneAsync(model, "preload", new[] { ready }, ct);
            return sw.Elapsed;
        }

        /// <summary>Installed models whose /api/show capabilities include "decision", sorted ordinal.</summary>
        public async Task<IReadOnlyList<string>> ListDecisionModelsAsync(CancellationToken ct)
        {
            var found = new List<string>();
            foreach (var name in Names(Parse(await SendAsync(HttpMethod.Get, "/api/tags", null, ct), "tags")))
            {
                var show = Parse(await SendAsync(HttpMethod.Post, "/api/show", new JObject { ["model"] = name }, ct), "show");
                if (show["capabilities"] is JArray caps)
                    foreach (var c in caps) if ((string?)c == "decision") { found.Add(name); break; }
            }
            found.Sort(StringComparer.Ordinal);
            return found;
        }

        private static IEnumerable<string> Names(JObject tags)
        {
            if (!(tags["models"] is JArray models)) throw new DecisionFailedException("Response has no 'models': " + Cut(tags.ToString(Formatting.None)));
            foreach (var m in models) { var n = (string?)m["name"]; if (n != null) yield return n; }
        }

        private static JObject Parse(string text, string what)
        {
            try { return JObject.Parse(text); }
            catch (JsonException e) { throw new DecisionFailedException("Invalid JSON from " + what + ": " + Cut(text), e); }
        }

        private static bool Has(DecisionQuestion q, char letter)
        {
            foreach (var o in q.Options) if (o.Letter == letter) return true;
            return false;
        }

        private static string Cut(string s) => s.Length <= 200 ? s : s.Substring(0, 200);

        private Task<string> PostAsync(string path, JObject body, CancellationToken ct) => SendAsync(HttpMethod.Post, path, body, ct);

        private async Task<string> SendAsync(HttpMethod method, string path, JObject? body, CancellationToken ct)
        {
            try
            {
                using var req = new HttpRequestMessage(method, new Uri(_baseUri, path));
                if (body != null) req.Content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
                using var resp = await _http.SendAsync(req, ct);
                var text = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode) throw new DecisionFailedException("HTTP " + (int)resp.StatusCode + ": " + Cut(text));
                return text;
            }
            catch (HttpRequestException e) { throw new DecisionFailedException("HTTP request failed: " + e.Message, e); }
            // HttpClient.Timeout surfaces as TaskCanceledException without our token being cancelled: that is a failure, not a caller timeout.
            catch (OperationCanceledException e) when (!ct.IsCancellationRequested) { throw new DecisionFailedException("HTTP request timed out: " + e.Message, e); }
        }
    }
}
