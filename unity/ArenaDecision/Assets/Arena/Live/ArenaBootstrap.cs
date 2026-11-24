using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Running;
using ArenaDecision.Ollama;
using ArenaDecision.Storage;
using UnityEngine;

namespace ArenaDecision.Live
{
    /// <summary>Starts one match on a worker thread; EventPlayer shows it. Command line overrides the Inspector fields.</summary>
    public sealed class ArenaBootstrap : MonoBehaviour
    {
        public string roster = "ollama:tev1:0.8b,random,simple";
        public ulong seed = 1;
        [Tooltip("Vacío = Application.persistentDataPath/arena.db")]
        public string dbPath = "";
        public EventPlayer player;

        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        private void Start()
        {
            Application.runInBackground = true; // the player keeps playing when launched unfocused from a shell
            string shots = null; bool quitAtEnd = false;
            try
            {
                var a = Environment.GetCommandLineArgs();
                for (int i = 0; i < a.Length; i++)
                {
                    switch (a[i])
                    {
                        case "-arenaRoster": roster = Value(a, ref i); break;
                        case "-arenaSeed": seed = ulong.Parse(Value(a, ref i), CultureInfo.InvariantCulture); break;
                        case "-arenaDb": dbPath = Value(a, ref i); break;
                        case "-arenaScreenshots": shots = Value(a, ref i); break;
                        case "-arenaQuitAtEnd": quitAtEnd = true; break;
                    }
                }
                if (string.IsNullOrEmpty(dbPath)) dbPath = Path.Combine(Application.persistentDataPath, "arena.db");
                player.Configure(shots, quitAtEnd);

                var seats = LiveRoster.Parse(roster);
                var client = seats.Any(e => e.StartsWith("ollama:")) ? LiveRoster.NewClient() : null;
                var brains = LiveRoster.Build(seats, seed, client);
                string db = Path.GetFullPath(dbPath); ulong s = seed; var token = _cts.Token;
                Debug.Log("Arena: roster=" + roster + " seed=" + s + " db=" + db);
                Task.Run(() => Run(db, s, brains, token));
            }
            catch (Exception e) { Debug.LogException(e); player.Fail(e); }
        }

        private async Task Run(string db, ulong s, List<IBrain> brains, CancellationToken ct)
        {
            try
            {
                var dir = Path.GetDirectoryName(db);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                MatchResult result;
                using (var store = new SqliteMatchStore(db))
                {
                    long batch = store.BeginBatch("unity-live");
                    var runner = new MatchRunner(RulesConfig.Default, store, player, TimeSpan.FromSeconds(300)); // R15 turn limit
                    runner.StateFactory = (names, rng) => player.Capture(MatchEngine.NewLevel1(names, rng));
                    result = await runner.RunAsync(batch, s, brains, ct).ConfigureAwait(false);
                }
                player.Finish(result);
            }
            catch (Exception e) { Debug.LogException(e); player.Fail(e); }
        }

        private static string Value(string[] a, ref int i)
        {
            if (i + 1 >= a.Length) throw new ArgumentException("Falta el valor de " + a[i]);
            return a[++i];
        }

        private void OnDestroy() => _cts.Cancel();
    }

    /// <summary>Copy of dotnet/Cli/Roster.cs rules (the CLI is a net10.0 exe that Unity cannot reference).</summary>
    public static class LiveRoster
    {
        public static string DisplayName(string tag)
        {
            int i = tag.IndexOf(':');
            if (i < 0) return tag.ToUpperInvariant();
            string size = tag.Substring(i + 1);
            int dash = size.IndexOf('-');
            if (dash >= 0) size = size.Substring(0, dash);
            return (tag.Substring(0, i) + "-" + size).ToUpperInvariant();
        }

        public static List<string> Parse(string list)
        {
            var entries = list.Split(',').Select(e => e.Trim()).Where(e => e.Length > 0).ToList();
            foreach (var e in entries)
                if (e != "random" && e != "simple" && !(e.StartsWith("ollama:") && e.Length > 7))
                    throw new ArgumentException("Entrada de roster no válida: '" + e + "' (usa random, simple u ollama:<tag>)");
            if (entries.Count < 2 || entries.Count > 8) throw new ArgumentException("El roster necesita de 2 a 8 entradas.");
            return entries;
        }

        /// <summary>One match, seats in roster order: RandomBot seed = seed*1000 + index; Ollama seats share the client.</summary>
        public static List<IBrain> Build(IReadOnlyList<string> seats, ulong seed, OllamaClient client)
        {
            var brains = new List<IBrain>();
            for (int s = 0; s < seats.Count; s++)
            {
                string e = seats[s];
                if (e == "random") brains.Add(new RandomBot(seed * 1000UL + (ulong)s));
                else if (e == "simple") brains.Add(new SimpleBot());
                else { string tag = e.Substring(7); brains.Add(new OllamaBrain(client, tag, DisplayName(tag))); }
            }
            return brains;
        }

        public static OllamaClient NewClient() =>
            new OllamaClient(new HttpClient { Timeout = Timeout.InfiniteTimeSpan }, new Uri("http://localhost:11434"));
    }
}
