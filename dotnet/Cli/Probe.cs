using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Ollama;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ArenaDecision.Cli
{
    public sealed class ProbeReport
    {
        public string Model { get; }
        public long PreloadMs { get; }
        public bool EightOptionsOk { get; }
        public bool TwoQuestionsOk { get; }
        public int BigFichaInputTokens { get; }   // -1 when the request failed
        public bool BigFichaOk { get; }
        public long MedianDecisionMs { get; }     // -1 when no decision succeeded
        public long P90DecisionMs { get; }

        public ProbeReport(string model, long preloadMs, bool eight, bool two, int bigTokens, bool bigOk, long median, long p90)
        {
            Model = model; PreloadMs = preloadMs; EightOptionsOk = eight; TwoQuestionsOk = two;
            BigFichaInputTokens = bigTokens; BigFichaOk = bigOk; MedianDecisionMs = median; P90DecisionMs = p90;
        }

        static string YesNo(bool b) => b ? "sí" : "no";

        public string Row() => string.Format(CultureInfo.InvariantCulture, "| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} |",
            Model, PreloadMs, YesNo(EightOptionsOk), YesNo(TwoQuestionsOk), BigFichaInputTokens, YesNo(BigFichaOk), MedianDecisionMs, P90DecisionMs);

        public string Block() => string.Format(CultureInfo.InvariantCulture,
            "modelo {0}\n  precarga: {1} ms\n  8 opciones: {2}\n  2 preguntas en una petición: {3}\n  ficha grande: {4} input_tokens, ok={5}\n  10 decisiones: mediana {6} ms, p90 {7} ms\n",
            Model, PreloadMs, YesNo(EightOptionsOk), YesNo(TwoQuestionsOk), BigFichaInputTokens, YesNo(BigFichaOk), MedianDecisionMs, P90DecisionMs);
    }

    public static class Probe
    {
        public const string RowHeader =
            "| modelo | precarga ms | 8 opciones | 2 preguntas | tokens ficha grande | ficha grande ok | mediana ms | p90 ms |\n|---|---|---|---|---|---|---|---|\n";

        static readonly string[] Names = { "ALFA", "BETA", "GAMA", "DELTA", "EPSILON", "ZETA", "ETA", "TETA" };
        static readonly RulesConfig Rc = RulesConfig.Default;

        /// <summary>Level-1 state with 8 fighters; the first fighter to act has started its turn.</summary>
        static (MatchState s, int fid, IReadOnlyList<GameAction> legal) Scenario(ulong seed)
        {
            var s = MatchEngine.NewLevel1(Names, new SeededRng(seed));
            var e = new MatchEngine(s, Rc, new SeededRng(seed + 1000));
            int fid = e.BeginNextTurn() ?? 0;
            return (s, fid, Rules.LegalActions(s, fid, Rc));
        }

        static DecisionQuestion Eight(MatchState s, IReadOnlyList<GameAction> legal)
        {
            var opts = Enumerable.Range(0, 8).Select(i => new DecisionOption((char)('A' + i),
                i < legal.Count ? legal[i].Describe(s, Rc) : "Wait " + (i + 1), null, null)).ToList();
            return new DecisionQuestion("action", "Pick your next action.", opts);
        }

        static readonly DecisionQuestion YesNo = new DecisionQuestion("confirm", "Is the arena a grid?", new[]
        {
            new DecisionOption('A', "yes", null, null), new DecisionOption('B', "no", null, null),
        });

        public static async Task<ProbeReport> RunAsync(HttpClient http, Uri baseUri, string model, CancellationToken ct)
        {
            var client = new OllamaClient(http, baseUri);
            long preload = (long)(await client.PreloadAsync(model, ct)).TotalMilliseconds;

            var (s, fid, legal) = Scenario(1);
            string ficha = FichaBuilder.Build(s, fid, Rc);
            var q8 = Eight(s, legal);

            bool eight = false, two = false;
            try
            {
                var r = await client.SystemOneAsync(model, ficha, new[] { q8 }, ct);
                eight = r["action"].Probabilities.Count == 8 && Math.Abs(r["action"].Probabilities.Values.Sum() - 1.0) <= 0.01;
            }
            catch (DecisionFailedException) { }
            try
            {
                var r = await client.SystemOneAsync(model, ficha, new[] { q8, YesNo }, ct);
                two = r.ContainsKey("action") && r.ContainsKey("confirm");
            }
            catch (DecisionFailedException) { }

            var (bigTokens, bigOk) = await BigFichaAsync(http, baseUri, model, ct);

            var times = new List<long>();
            for (ulong seed = 1; seed <= 10; seed++)
            {
                var (ss, f, lg) = Scenario(seed);
                var q = QuestionBuilder.ForActions(ss, lg, Rc, new SeededRng(seed)).First;
                var sw = System.Diagnostics.Stopwatch.StartNew();
                try { await client.SystemOneAsync(model, FichaBuilder.Build(ss, f, Rc), new[] { q }, ct); times.Add(sw.ElapsedMilliseconds); }
                catch (DecisionFailedException) { }
            }
            times.Sort();
            long median = times.Count == 0 ? -1 : (times[(times.Count - 1) / 2] + times[times.Count / 2]) / 2;
            long p90 = times.Count == 0 ? -1 : times[(int)Math.Ceiling(times.Count * 0.9) - 1];
            return new ProbeReport(model, preload, eight, two, bigTokens, bigOk, median, p90);
        }

        // Raw POST (same body shape as OllamaClient) because the client does not expose usage.input_tokens.
        static async Task<(int tokens, bool ok)> BigFichaAsync(HttpClient http, Uri baseUri, string model, CancellationToken ct)
        {
            var (s, fid, legal) = Scenario(1);
            for (int i = 0; i < 30; i++)
                s.Events.Add(new GameEvent(GameEventKind.Damaged, 1 + i / 6, fid, (fid + 1) % 8, null, null, 2, "strike"));
            string ficha = FichaBuilder.Build(s, fid, Rc);
            var q = QuestionBuilder.ForActions(s, legal, Rc, new SeededRng(1)).First;
            var criteria = new JObject();
            foreach (var o in q.Options) criteria[o.Letter.ToString()] = o.Text;
            var body = new JObject
            {
                ["model"] = model, ["state"] = ficha,
                ["questions"] = new JObject { [q.Name] = new JObject { ["type"] = "choice", ["instructions"] = q.Instructions, ["criteria"] = criteria } },
            };
            try
            {
                using var content = new StringContent(body.ToString(Formatting.None), Encoding.UTF8, "application/json");
                using var resp = await http.PostAsync(new Uri(baseUri, "/v1/systemone"), content, ct);
                if (!resp.IsSuccessStatusCode) return (-1, false);
                var j = JObject.Parse(await resp.Content.ReadAsStringAsync());
                int tokens = (int?)j["usage"]?["input_tokens"] ?? -1;
                string? choice = (string?)j["answers"]?[q.Name]?["choice"];
                return (tokens, choice != null && choice.Length == 1 && q.Options.Any(o => o.Letter == choice[0]));
            }
            catch (HttpRequestException) { return (-1, false); }
            catch (JsonException) { return (-1, false); }
        }

        public static async Task<int> CommandAsync(Dictionary<string, string> o, Func<string, string?, string> get, CancellationToken ct)
        {
            string model = get("model", null);
            string notes = get("notes", "docs/notes/2026-11-24-modelos.md");
            var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            var rep = await RunAsync(http, new Uri(get("ollama", "http://localhost:11434")), model, ct);
            Console.Write(rep.Block());
            var dir = Path.GetDirectoryName(Path.GetFullPath(notes));
            if (dir != null) Directory.CreateDirectory(dir);
            if (!File.Exists(notes))
                File.WriteAllText(notes, "# Modelos: sondas (Task 12)\n\nResultados de `arena probe` por modelo (spec §10, puntos 1-5).\n\n" + RowHeader);
            File.AppendAllText(notes, rep.Row() + "\n");
            return 0;
        }
    }
}
