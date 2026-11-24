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
        [Tooltip("Dirección de Ollama; -arenaOllama la sustituye")]
        public string ollamaUrl = "http://localhost:11434";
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
                    // A bad value only costs that one option (warning, default kept); -arenaQuitAtEnd must always work.
                    switch (a[i])
                    {
                        case "-arenaRoster": { var v = Value(a, ref i); if (v != null) roster = v; break; }
                        case "-arenaSeed":
                        {
                            var v = Value(a, ref i);
                            if (v != null && ulong.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out var n)) seed = n;
                            else if (v != null) Debug.LogWarning("Arena: -arenaSeed no válido '" + v + "', se usa " + seed);
                            break;
                        }
                        case "-arenaDb": { var v = Value(a, ref i); if (v != null) dbPath = v; break; }
                        case "-arenaOllama": { var v = Value(a, ref i); if (v != null) ollamaUrl = v; break; }
                        case "-arenaScreenshots": shots = Value(a, ref i); break;
                        case "-arenaQuitAtEnd": quitAtEnd = true; break;
                    }
                }
                if (string.IsNullOrEmpty(dbPath)) dbPath = Path.Combine(Application.persistentDataPath, "arena.db");
                player.Configure(shots, quitAtEnd);

                var seats = LiveRoster.Parse(roster);
                var client = seats.Any(e => e.StartsWith("ollama:")) ? LiveRoster.NewClient(ollamaUrl) : null;
                var brains = LiveRoster.Build(seats, seed, client, player.OnHumanRequest);
                player.human = brains.OfType<HumanBrain>().FirstOrDefault();
                string db = Path.GetFullPath(dbPath); ulong s = seed; var token = _cts.Token;
                Debug.Log("Arena: roster=" + roster + " seed=" + s + " db=" + db);
                var limit = TimeSpan.FromSeconds(player.human != null ? 1800 : 300); // R15 turn limit; humans get 30 min
                Task.Run(() => Run(db, s, brains, limit, token));
            }
            catch (Exception e)
            {
                Debug.LogException(e); player.Fail(e);
                if (quitAtEnd) player.QuitSoon();
            }
        }

        private async Task Run(string db, ulong s, List<IBrain> brains, TimeSpan turnLimit, CancellationToken ct)
        {
            try
            {
                var dir = Path.GetDirectoryName(db);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                MatchResult result;
                using (var store = new SqliteMatchStore(db))
                {
                    long batch = store.BeginBatch("unity-live");
                    var runner = new MatchRunner(RulesConfig.Default, store, player, turnLimit);
                    runner.StateFactory = (names, rng) => player.Capture(MatchEngine.NewLevel1(names, rng));
                    result = await runner.RunAsync(batch, s, brains, ct).ConfigureAwait(false);
                }
                player.Finish(result);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { } // app/scene shutting down: nothing to show
            catch (Exception e) { Debug.LogException(e); player.Fail(e); }
        }

        /// <summary>Value of option a[i]; null (with a warning) when missing or when the next token is another -flag.</summary>
        private static string Value(string[] a, ref int i)
        {
            if (i + 1 >= a.Length || a[i + 1].StartsWith("-"))
            {
                Debug.LogWarning("Arena: falta el valor de " + a[i]);
                return null;
            }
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
                if (e != "random" && e != "simple" && e != "human" && !(e.StartsWith("ollama:") && e.Length > 7))
                    throw new ArgumentException("Entrada de roster no válida: '" + e + "' (usa random, simple, human u ollama:<tag>)");
            if (entries.Count(e => e == "human") > 1) throw new ArgumentException("solo puede haber un humano");
            var byName = new Dictionary<string, string>();
            foreach (var e in entries)
            {
                string name = e.StartsWith("ollama:") ? DisplayName(e.Substring(7)) : e == "human" ? "TÚ" : e.ToUpperInvariant();
                if (byName.TryGetValue(name, out var other) && other != e)
                    throw new ArgumentException("dos modelos distintos tendrían el mismo nombre: " + name);
                byName[name] = e;
            }
            if (entries.Count < 2 || entries.Count > 8) throw new ArgumentException("El roster necesita de 2 a 8 entradas.");
            return entries;
        }

        /// <summary>One match, seats in roster order: RandomBot seed = seed*1000 + ROSTER index (same as CLI match 0); Ollama seats share the client.</summary>
        public static List<IBrain> Build(IReadOnlyList<string> seats, ulong seed, OllamaClient client, Action<HumanRequest> onHuman = null)
        {
            var brains = new List<IBrain>();
            for (int s = 0; s < seats.Count; s++)
            {
                string e = seats[s];
                if (e == "random") brains.Add(new RandomBot(seed * 1000UL + (ulong)s));
                else if (e == "simple") brains.Add(new SimpleBot());
                else if (e == "human") brains.Add(new HumanBrain(onHuman ?? (_ => { })));
                else { string tag = e.Substring(7); brains.Add(new OllamaBrain(client, tag, DisplayName(tag))); }
            }
            return brains;
        }

        public static OllamaClient NewClient(string url) =>
            new OllamaClient(new HttpClient { Timeout = Timeout.InfiniteTimeSpan }, new Uri(url));
    }
}
