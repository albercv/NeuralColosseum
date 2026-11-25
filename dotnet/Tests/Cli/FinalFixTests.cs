using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Cli;
using ArenaDecision.Ollama;
using ArenaDecision.Storage;
using ArenaDecision.Tests.OllamaTests;
using System.Collections.Generic;
using Xunit;

namespace ArenaDecision.Tests.Cli
{
    public class FinalFixTests
    {
        [Fact] public void ParseOptions_RejectsUnknownOption()
        {
            var ex = Assert.Throws<ArgumentException>(() => Program.ParseOptions("run", new[] { "--roster", "random,simple", "--x", "1" }));
            Assert.Equal("opción desconocida: --x", ex.Message);
            Assert.Throws<ArgumentException>(() => Program.ParseOptions("report", new[] { "--turn-limit", "5" }));
            Assert.Throws<ArgumentException>(() => Program.ParseOptions("probe", new[] { "--batch", "5" }));
        }

        [Fact] public void ParseOptions_AcceptsEachCommandsOptions()
        {
            Assert.Equal(7, Program.ParseOptions("run", new[] { "--roster", "a", "--matches", "1", "--seed", "1", "--db", "d", "--label", "l", "--ollama", "u", "--turn-limit", "9" }).Count);
            Assert.Equal(2, Program.ParseOptions("report", new[] { "--db", "d", "--batch", "1" }).Count);
            Assert.Equal(3, Program.ParseOptions("probe", new[] { "--model", "m", "--ollama", "u", "--notes", "n" }).Count);
        }

        [Fact] public void ParseOptions_HidePointsIsAStandaloneRunFlag()
        {
            var options = Program.ParseOptions("run", new[] { "--roster", "a", "--hide-points", "--matches", "1" });
            Assert.True(options.ContainsKey("hide-points"));
            Assert.Equal("1", options["matches"]);
            Assert.Throws<ArgumentException>(() => Program.ParseOptions("report", new[] { "--hide-points" }));
        }

        [Fact] public void Roster_RejectsDifferentEntriesWithSameDisplayName()
        {
            var ex = Assert.Throws<ArgumentException>(() => Roster.Parse("ollama:tev1:4b-nvfp4,ollama:tev1:4b-q4_K_M"));
            Assert.Equal("dos modelos distintos tendrían el mismo nombre: TEV1-4B", ex.Message);
        }

        [Fact] public void Roster_AllowsIdenticalEntries() => Assert.Equal(2, Roster.Parse("random,random").Count);

        [Fact] public async Task Preflight_PreloadFails_ReportsTagAndReturnsFalse()
        {
            var client = new OllamaClient(new HttpClient(new FakeHandler { Status = HttpStatusCode.InternalServerError, Response = "boom" }), new Uri("http://localhost:11434"));
            var err = new StringWriter();
            bool ok = await Roster.PreloadAllAsync(new[] { "random", "ollama:tev1:4b", "ollama:tev1:4b" }, client, err, CancellationToken.None);
            Assert.False(ok);
            Assert.StartsWith("No se pudo cargar el modelo tev1:4b: ", err.ToString());
        }

        [Fact] public async Task Preflight_PreloadsEachDistinctTagOnce()
        {
            var h = new FakeHandler { Response = "{\"model\":\"m\",\"answers\":{\"ready\":{\"type\":\"choice\",\"choice\":\"A\",\"probabilities\":{\"A\":0.9,\"B\":0.1},\"confidence\":0.5}},\"usage\":{\"input_tokens\":5,\"output_tokens\":0}}" };
            var client = new OllamaClient(new HttpClient(h), new Uri("http://localhost:11434"));
            Assert.True(await Roster.PreloadAllAsync(new[] { "ollama:m", "simple", "ollama:m" }, client, new StringWriter(), CancellationToken.None));
        }

        static ResultRow Row(long m, string name, int pts, int fails = 0) => new ResultRow { MatchId = m, Name = name, Points = pts, Rank = 1, Failures = fails };

        [Fact] public void Report_ModelWithFailedTurns_HasNoVerdict_BotsNeverDo()
        {
            var rows = new List<ResultRow>
            {
                Row(1, "M", 150, 2), Row(1, "RANDOM", 10), Row(1, "SIMPLE", 100), Row(1, "RANDOM-2", 5),
            };
            var text = Report.Render(rows);
            Assert.Contains("M: SIN VEREDICTO (2 turnos fallidos)", text);
            Assert.DoesNotContain("PASA", text);
            Assert.DoesNotContain("RANDOM: ", text);
            Assert.DoesNotContain("RANDOM-2: ", text);
            Assert.DoesNotContain("SIMPLE: ", text);
        }

        [Fact] public void Report_ModelWithoutFailures_StillGetsVerdict()
        {
            var rows = new List<ResultRow> { Row(1, "M", 150), Row(1, "RANDOM", 10), Row(1, "SIMPLE", 100) };
            Assert.Contains("M: PASA", Report.Render(rows));
        }
    }
}
