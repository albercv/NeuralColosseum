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
                var o = ParseOptions(args.Skip(1).ToArray());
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
        }

        static Dictionary<string, string> ParseOptions(string[] a)
        {
            var d = new Dictionary<string, string>();
            for (int i = 0; i < a.Length; i += 2)
            {
                if (!a[i].StartsWith("--") || i + 1 >= a.Length) throw new ArgumentException("Opción mal formada: " + a[i]);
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
            int turnLimit = Args.PosInt(Get(o, "turn-limit", "60"), "turn-limit");
            var dir = Path.GetDirectoryName(Path.GetFullPath(db));
            if (dir != null) Directory.CreateDirectory(dir);

            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

            var client = roster.Any(e => e.StartsWith("ollama:")) ? Roster.NewClient(Get(o, "ollama", "http://localhost:11434")) : null;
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
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "partida {0}/{1} · semilla {2} · gana {3} ({4}) · {5:F1} s",
                    i + 1, matches, ms, w.Name, w.Points, t.Elapsed.TotalSeconds));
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
            Console.Write(Report.Render(store.Results(Args.PosInt(Get(o, "batch"), "batch"))));
            return 0;
        }
    }
}
