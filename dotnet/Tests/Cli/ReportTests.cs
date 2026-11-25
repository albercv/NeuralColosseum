using System.Collections.Generic;
using System.Linq;
using ArenaDecision.Cli;
using ArenaDecision.Storage;
using Xunit;

namespace ArenaDecision.Tests.Cli
{
    public class ReportTests
    {
        // 20 matches: model beats RANDOM in `wins` of them; SIMPLE always scores 100, model scores simplePct*100 on average.
        static List<ResultRow> Rows(int wins, double modelPts)
        {
            var rows = new List<ResultRow>();
            for (int i = 0; i < 20; i++)
            {
                rows.Add(new ResultRow { MatchId = i + 1, Seat = 0, Name = "M", Points = (int)modelPts });
                rows.Add(new ResultRow { MatchId = i + 1, Seat = 1, Name = "RANDOM", Points = i < wins ? (int)modelPts - 1 : (int)modelPts + 1 });
                rows.Add(new ResultRow { MatchId = i + 1, Seat = 2, Name = "SIMPLE", Points = 100 });
            }
            return rows;
        }

        [Fact]
        public void GoNoGo_Thresholds()
        {
            Assert.True(Report.GoNoGo(Rows(14, 90), "M").Pass);
            var v13 = Report.GoNoGo(Rows(13, 90), "M");
            Assert.False(v13.Pass); Assert.Equal(13, v13.BeatsRandom); Assert.Equal(20, v13.Matches);
            Assert.False(Report.GoNoGo(Rows(14, 89), "M").Pass);
            Assert.False(Report.GoNoGo(new List<ResultRow>(), "M").Pass);
        }

        static List<ResultRow> Sums(string model, int n, int beats, int sm, int sr, int ss)
        {
            var rows = new List<ResultRow>();
            for (int i = 0; i < n; i++)
            {
                // spread the sums as evenly as integers allow
                int Part(int total) => total / n + (i < total % n ? 1 : 0);
                int mp = Part(sm), rp = i < beats ? mp - 1 : mp + 1;
                rows.Add(new ResultRow { MatchId = i + 1, Seat = 0, Name = model, Points = mp });
                rows.Add(new ResultRow { MatchId = i + 1, Seat = 1, Name = "RANDOM", Points = rp });
                rows.Add(new ResultRow { MatchId = i + 1, Seat = 2, Name = "SIMPLE", Points = Part(ss) });
            }
            return rows;
        }

        [Fact]
        public void GoNoGo_ExactNinetyPercent_AtN11()
        {
            // model sum 90 vs SIMPLE sum 100 over 11 matches is exactly 90%: must pass (mean gate vs RANDOM sum ~ 90 +/- beats)
            var rows = Sums("M", 11, 11, 90, 0, 100);
            // make RANDOM clearly lower overall
            foreach (var r in rows) if (r.Name == "RANDOM") r.Points = 0;
            Assert.True(Report.GoNoGo(rows, "M").Pass);
        }

        [Fact]
        public void GoNoGo_MeanGateFails_WhenBeatsPassButSumNotAbove()
        {
            var rows = Sums("M", 10, 7, 100, 0, 100);
            // wins 7/10 by 1 point, loses 3 by a lot: sum model 100 <= sum random
            int k = 0;
            foreach (var r in rows.FindAll(x => x.Name == "RANDOM")) { r.Points = (k < 7 ? 9 : 40); k++; }
            var v = Report.GoNoGo(rows, "M");
            Assert.Equal(7, v.BeatsRandom); Assert.False(v.Pass);
        }

        static List<MatchRow> Ms(string version, params string[] points)
        {
            var l = new List<MatchRow>();
            for (int i = 0; i < points.Length; i++) l.Add(new MatchRow { Id = i + 1, RulesVersion = version, PointsConfig = points[i] });
            return l;
        }

        [Fact]
        public void Render_CountsLivingWinnersAndShowsDisclosurePerMatch()
        {
            var rows = new[]
            {
                new ResultRow { MatchId = 1, Name = "A", Points = 25, Alive = true, Rank = 1 },
                new ResultRow { MatchId = 1, Name = "B", Points = 25, Alive = true, Rank = 1 },
                new ResultRow { MatchId = 2, Name = "A", Points = 150, Rank = 2 },
                new ResultRow { MatchId = 2, Name = "B", Points = 75, Rank = 3 },
            };
            var text = Report.Render(rows, Ms("m3.2", "kill=50;modelsKnowPoints=1", "kill=50;modelsKnowPoints=0"));
            string Wins(string name) => text.Split('\n').Single(l => l.StartsWith(name + " ")).Split(' ', System.StringSplitOptions.RemoveEmptyEntries)[3];
            Assert.Equal("1", Wins("A"));
            Assert.Equal("1", Wins("B"));
            Assert.Contains("partida 1 · kill=50;modelsKnowPoints=1", text);
            Assert.Contains("partida 2 · kill=50;modelsKnowPoints=0", text);
        }

        [Fact]
        public void Render_MixedPoints_Warns_AndSamePointsDoNot()
        {
            var rows = Sums("M", 2, 2, 100, 0, 100);
            Assert.Contains("aviso: el lote mezcla puntos distintos", Report.Render(rows, Ms("m1-x", "a", "b")));
            Assert.DoesNotContain("aviso", Report.Render(rows, Ms("m1-x", "a", "a")));
        }

        [Fact]
        public void Render_NullPointsNextToText_Warns()
        {
            var rows = Sums("M", 2, 2, 100, 0, 100);
            Assert.Contains("aviso: el lote mezcla puntos distintos", Report.Render(rows, Ms("m1-x", null!, "a")));
        }

        [Fact]
        public void Render_Verdict_OnlyForM1()
        {
            var rows = Sums("M", 2, 2, 100, 0, 100);
            Assert.Contains("M: PASA", Report.Render(rows, Ms("m1-x", "a", "a")));
            var text = Report.Render(rows, Ms("m2-2026-11-25", "a", "a"));
            Assert.Contains("M: sin veredicto: el umbral es del hito 1", text);
            Assert.DoesNotContain("PASA", text);
            var mixed = Report.Render(rows, Ms("m1-x", "a", "a").Concat(Ms("m2", "a")).ToList());
            Assert.Contains("M: sin veredicto: el umbral es del hito 1", mixed);
            Assert.DoesNotContain("PASA", mixed);
        }

        [Fact]
        public void Render_StrategySharesUseDeclarationsPerModel()
        {
            var declarations = new[]
            {
                new StrategyCountRow { Name = "M", Letter = "B", Count = 1 },
                new StrategyCountRow { Name = "M", Letter = "A", Count = 3 },
                new StrategyCountRow { Name = "RANDOM", Letter = "F", Count = 20 },
            };
            var text = Report.Render(Rows(14, 90), strategyCounts: declarations);
            Assert.Contains("M · estrategias (4): stealth 75.0% · extermination 25.0%", text);
            Assert.DoesNotContain("RANDOM · estrategias", text);
            Assert.DoesNotContain("estrategias", Report.Render(Rows(14, 90)));
        }

        [Fact]
        public void Render_GroupsByExactName_AndVerdictForDigitSuffixedModel()
        {
            var rows = Sums("FOO-8", 10, 10, 100, 0, 100);
            foreach (var r in rows) if (r.Name == "RANDOM") r.Points = 0;
            var text = Report.Render(rows);
            Assert.Contains("FOO-8: PASA", text);
            Assert.True(Report.GoNoGo(rows, "FOO-8").Pass);
        }
    }
}
