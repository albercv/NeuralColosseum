using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Running;
using ArenaDecision.Storage;

namespace ArenaDecision.Cli
{
    public static class Program
    {
        public static async Task<int> Main(string[] args)
        {
            try
            {
                if (args.Length == 0) throw new ArgumentException("Uso: arena run|report|probe [--opción valor]...");
                var o = ParseOptions(args[0], args.Skip(1).ToArray());
                switch (args[0])
                {
                    case "run": return await RunAsync(o);
                    case "report": return Report_(o);
                    case "probe": return await ProbeCmd(o);
                    default: throw new ArgumentException("Comando desconocido: " + args[0]);
                }
            }
            catch (ArgumentException ex) { Console.Error.WriteLine(ex.Message); return 2; }
            catch (OperationCanceledException) { Console.Error.WriteLine("Cancelado."); return 130; }
            catch (Exception ex) { Console.Error.WriteLine("Error: " + ex.Message); return 1; }
        }

        static readonly Dictionary<string, string[]> Allowed = new Dictionary<string, string[]>
        {
            ["run"] = new[] { "roster", "matches", "seed", "db", "label", "ollama", "turn-limit" },
            ["report"] = new[] { "db", "batch" },
            ["probe"] = new[] { "model", "ollama", "notes" },
        };

        public static Dictionary<string, string> ParseOptions(string command, string[] a)
        {
            if (!Allowed.TryGetValue(command, out var allowed)) throw new ArgumentException("Comando desconocido: " + command);
            var d = new Dictionary<string, string>();
            for (int i = 0; i < a.Length; i += 2)
            {
                if (!a[i].StartsWith("--") || i + 1 >= a.Length) throw new ArgumentException("Opción mal formada: " + a[i]);
                if (!allowed.Contains(a[i].Substring(2))) throw new ArgumentException("opción desconocida: " + a[i]);
                d[a[i].Substring(2)] = a[i + 1];
            }
            return d;
        }

        static string Get(Dictionary<string, string> o, string k, string? def = null) =>
            o.TryGetValue(k, out var v) ? v : def ?? throw new ArgumentException("Falta --" + k);

        static async Task<int> RunAsync(Dictionary<string, string> o)
        {
            var roster = Roster.Parse(Get(o, "roster"));
            int matches = Args.PosInt(Get(o, "matches", "20"), "matches");
            ulong seed = Args.Seed(Get(o, "seed", "1"));
            string db = Get(o, "db", "data/arena.db");
            int turnLimit = Args.PosInt(Get(o, "turn-limit", "300"), "turn-limit");
            var dir = Path.GetDirectoryName(Path.GetFullPath(db));
            if (dir != null) Directory.CreateDirectory(dir);

            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

            var client = roster.Any(e => e.StartsWith("ollama:")) ? Roster.NewClient(Get(o, "ollama", "http://localhost:11434")) : null;
            if (client != null && !await Roster.PreloadAllAsync(roster, client, Console.Error, cts.Token)) return 1;
            using var store = new SqliteMatchStore(db);
            long batch = store.BeginBatch(Get(o, "label", "batch"));
            var runner = new MatchRunner(RulesConfig.Default, store, null, TimeSpan.FromSeconds(turnLimit));
            for (int i = 0; i < matches; i++)
            {
                int rot = i % roster.Count;
                var order = Enumerable.Range(0, roster.Count).Select(k => (k + rot) % roster.Count).ToList(); // rotated left
                ulong ms = seed + (ulong)i;
                var brains = Roster.Build(order.Select(k => roster[k]).ToList(), ms, order, client);
                var t = System.Diagnostics.Stopwatch.StartNew();
                var r = await runner.RunAsync(batch, ms, brains, cts.Token);
                var w = r.Seats.OrderBy(x => x.Rank).First();
                int fails = r.Seats.Sum(x => x.Failures);
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "partida {0}/{1} · semilla {2} · gana {3} ({4}) · {5:F1} s{6}",
                    i + 1, matches, ms, w.Name, w.Points, t.Elapsed.TotalSeconds, fails > 0 ? " · " + fails + " turnos fallidos" : ""));
            }
            Console.WriteLine("lote " + batch);
            return 0;
        }

        static async Task<int> ProbeCmd(Dictionary<string, string> o)
        {
            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
            return await Probe.CommandAsync(o, (k, d) => Get(o, k, d), cts.Token);
        }

        static int Report_(Dictionary<string, string> o)
        {
            string db = Get(o, "db");
            if (!File.Exists(db)) throw new ArgumentException("No existe la base de datos: " + db);
            using var store = new SqliteMatchStore(db);
            int batch = Args.PosInt(Get(o, "batch"), "batch");
            var rows = store.Results(batch);
            if (rows.Count == 0) { Console.Error.WriteLine("lote " + batch + " no existe"); return 1; }
            Console.Write(Report.Render(rows, store.Matches(batch)));
            return 0;
        }
    }
}
