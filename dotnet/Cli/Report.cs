using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Storage;

namespace ArenaDecision.Cli
{
    public sealed class Verdict
    {
        public bool Pass { get; }
        public int BeatsRandom { get; }
        public int Matches { get; }
        public double ModelMean { get; }
        public double RandomMean { get; }
        public double SimpleMean { get; }
        public Verdict(bool pass, int beatsRandom, int matches, double modelMean, double randomMean, double simpleMean)
        { Pass = pass; BeatsRandom = beatsRandom; Matches = matches; ModelMean = modelMean; RandomMean = randomMean; SimpleMean = simpleMean; }
    }

    public static class Report
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public static Verdict GoNoGo(IReadOnlyList<ResultRow> rows, string model)
        {
            int n = 0, beats = 0; long sm = 0, sr = 0, ss = 0;
            foreach (var g in rows.GroupBy(x => x.MatchId))
            {
                var mo = g.FirstOrDefault(x => x.Name == model);
                var ra = g.FirstOrDefault(x => x.Name == "RANDOM");
                var si = g.FirstOrDefault(x => x.Name == "SIMPLE");
                if (mo == null || ra == null || si == null) continue;
                n++; sm += mo.Points; sr += ra.Points; ss += si.Points;
                if (mo.Points > ra.Points) beats++;
            }
            if (n == 0) return new Verdict(false, 0, 0, 0, 0, 0);
            // exact integer arithmetic on the sums (same n on both sides of each comparison)
            bool pass = beats * 10 >= n * 7 && sm > sr && sm * 10 >= ss * 9;
            return new Verdict(pass, beats, n, (double)sm / n, (double)sr / n, (double)ss / n);
        }

        public static bool IsBot(string name) => System.Text.RegularExpressions.Regex.IsMatch(name, "^(RANDOM|SIMPLE)(-[0-9]+)?$");

        public static string Render(IReadOnlyList<ResultRow> rows, IReadOnlyList<MatchRow>? matches = null,
            IReadOnlyList<StrategyCountRow>? strategyCounts = null, IReadOnlyList<DiplomacyCountRow>? diplomacyCounts = null)
        {
            var sb = new StringBuilder();
            // no match info (old callers) keeps the milestone-1 verdict
            bool m1 = matches == null || matches.All(m => m.RulesVersion.StartsWith("m1", StringComparison.Ordinal));
            string F(double d) => d.ToString("F1", Inv);
            sb.AppendLine("cerebro".PadRight(26) + "partidas  pts_medios  victorias  ms_por_decisión  seguridad  fallos");
            var names = rows.Select(x => x.Name).Distinct().ToList();
            foreach (var name in names)
            {
                var mine = rows.Where(x => x.Name == name).ToList();
                // per-match mean first (two RANDOM seats count as one match), then mean of means
                var perMatch = mine.GroupBy(x => x.MatchId).ToList();
                double pts = perMatch.Average(g => g.Average(x => x.Points));
                int wins = mine.Count(x => x.Alive && x.Rank == 1);
                double ms = mine.Average(x => x.MeanThinkMs);
                double sec = mine.Average(x => x.MeanChosenProb) * 100;
                int fails = mine.Sum(x => x.Failures);
                sb.AppendLine(name.PadRight(26) + perMatch.Count.ToString(Inv).PadRight(10) + F(pts).PadRight(12) + wins.ToString(Inv).PadRight(11)
                    + F(ms).PadRight(17) + (F(sec) + "%").PadRight(11) + fails.ToString(Inv));
            }
            if (strategyCounts != null)
            {
                foreach (var model in strategyCounts.Where(r => !IsBot(r.Name)).GroupBy(r => r.Name))
                {
                    var declared = model.Where(r => r.Letter.Length == 1 && StrategyPlan.FromLetter(r.Letter[0]).HasValue)
                        .OrderBy(r => r.Letter).ToList();
                    int total = declared.Sum(r => r.Count);
                    if (total == 0) continue;
                    sb.AppendLine(model.Key + " · estrategias (" + total.ToString(Inv) + "): " + string.Join(" · ", declared.Select(r =>
                        StrategyPlan.Id(StrategyPlan.FromLetter(r.Letter[0])!.Value) + " " + F(100.0 * r.Count / total) + "%")));
                }
            }
            if (diplomacyCounts != null)
                foreach (var name in names.Where(x => !IsBot(x)))
                {
                    int Count(GameEventKind kind) => diplomacyCounts.Where(r => r.Name == name && r.Kind == kind.ToString()).Sum(r => r.Count);
                    sb.AppendLine($"{name} · propuestas {Count(GameEventKind.PactProposed)} · aceptadas {Count(GameEventKind.PactAccepted)}"
                        + $" · rechazadas {Count(GameEventKind.PactRejected)} · traiciones {Count(GameEventKind.Betrayal)} · iras sufridas {Count(GameEventKind.WrathStarted)}");
                }
            if (matches != null)
            {
                if (matches.Select(m => m.PointsConfig ?? "").Distinct().Count() > 1)
                    sb.AppendLine("aviso: el lote mezcla puntos distintos");
                foreach (var match in matches.Where(m => !string.IsNullOrEmpty(m.PointsConfig)))
                    sb.AppendLine("partida " + match.Id.ToString(Inv) + " · " + match.PointsConfig);
            }
            foreach (var name in names.Where(x => !IsBot(x)))
            {
                int failed = rows.Where(x => x.Name == name).Sum(x => x.Failures);
                if (failed > 0) { sb.AppendLine(name + ": SIN VEREDICTO (" + failed + " turnos fallidos)"); continue; }
                if (!m1) { sb.AppendLine(name + ": sin veredicto: el umbral es del hito 1"); continue; }
                if (names.Contains("RANDOM") && names.Contains("SIMPLE"))
                {
                    var v = GoNoGo(rows, name);
                    double pct = v.Matches == 0 ? 0 : 100.0 * v.BeatsRandom / v.Matches;
                    double ps = v.SimpleMean == 0 ? 0 : 100.0 * v.ModelMean / v.SimpleMean;
                    sb.AppendLine(name + ": " + (v.Pass ? "PASA" : "NO PASA") + " · supera a RANDOM en " + v.BeatsRandom + "/" + v.Matches
                        + " (" + F(pct) + "%) · media " + F(v.ModelMean) + " vs RANDOM " + F(v.RandomMean) + " · " + F(ps) + "% de SIMPLE (" + F(v.SimpleMean) + ")");
                }
            }
            return sb.ToString();
        }
    }
}
