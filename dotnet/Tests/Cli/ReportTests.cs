using System.Collections.Generic;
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
    }
}
