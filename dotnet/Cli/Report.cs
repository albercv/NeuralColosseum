using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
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

        // The runner suffixes duplicate names (RANDOM-2); the report groups them back.
        static string Base(string name) => Regex.Replace(name, "-[0-9]+$", "");

        public static Verdict GoNoGo(IReadOnlyList<ResultRow> rows, string model)
        {
            int n = 0, beats = 0; double m = 0, r = 0, s = 0;
            foreach (var g in rows.GroupBy(x => x.MatchId))
            {
                var mo = g.FirstOrDefault(x => x.Name == model);
                var ra = g.FirstOrDefault(x => x.Name == "RANDOM");
                var si = g.FirstOrDefault(x => x.Name == "SIMPLE");
                if (mo == null || ra == null || si == null) continue;
                n++; m += mo.Points; r += ra.Points; s += si.Points;
                if (mo.Points > ra.Points) beats++;
            }
            if (n == 0) return new Verdict(false, 0, 0, 0, 0, 0);
            m /= n; r /= n; s /= n;
            // integer-scaled comparisons avoid 0.9 * 100 = 90.00000000000001
            bool pass = beats * 10 >= n * 7 && m > r && m * 10 >= s * 9;
            return new Verdict(pass, beats, n, m, r, s);
        }

        public static string Render(IReadOnlyList<ResultRow> rows)
        {
            var sb = new StringBuilder();
            string F(double d) => d.ToString("F1", Inv);
            sb.AppendLine("cerebro".PadRight(26) + "partidas  pts_medios  victorias  ms_por_decisión  seguridad  fallos");
            var names = rows.Select(x => Base(x.Name)).Distinct().ToList();
            foreach (var name in names)
            {
                var mine = rows.Where(x => Base(x.Name) == name).ToList();
                // per-match mean first (two RANDOM seats count as one match), then mean of means
                var perMatch = mine.GroupBy(x => x.MatchId).ToList();
                double pts = perMatch.Average(g => g.Average(x => x.Points));
                int wins = mine.Count(x => x.Rank == 1);
                double ms = mine.Average(x => x.MeanThinkMs);
                double sec = mine.Average(x => x.MeanChosenProb) * 100;
                int fails = mine.Sum(x => x.Failures);
                sb.AppendLine(name.PadRight(26) + perMatch.Count.ToString(Inv).PadRight(10) + F(pts).PadRight(12) + wins.ToString(Inv).PadRight(11)
                    + F(ms).PadRight(17) + (F(sec) + "%").PadRight(11) + fails.ToString(Inv));
            }
            if (names.Contains("RANDOM") && names.Contains("SIMPLE"))
                foreach (var name in names.Where(x => x != "RANDOM" && x != "SIMPLE"))
                {
                    var v = GoNoGo(rows, name);
                    double pct = v.Matches == 0 ? 0 : 100.0 * v.BeatsRandom / v.Matches;
                    double ps = v.SimpleMean == 0 ? 0 : 100.0 * v.ModelMean / v.SimpleMean;
                    sb.AppendLine(name + ": " + (v.Pass ? "PASA" : "NO PASA") + " · supera a RANDOM en " + v.BeatsRandom + "/" + v.Matches
                        + " (" + F(pct) + "%) · media " + F(v.ModelMean) + " vs RANDOM " + F(v.RandomMean) + " · " + F(ps) + "% de SIMPLE (" + F(v.SimpleMean) + ")");
                }
            return sb.ToString();
        }
    }
}
