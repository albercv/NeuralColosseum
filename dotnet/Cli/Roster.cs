using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using ArenaDecision.Core.Brains;
using ArenaDecision.Ollama;

namespace ArenaDecision.Cli
{
    public static class Roster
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
            var entries = list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            foreach (var e in entries)
                if (e != "random" && e != "simple" && !(e.StartsWith("ollama:") && e.Length > 7))
                    throw new ArgumentException("Entrada de roster no válida: '" + e + "' (usa random, simple u ollama:<tag>)");
            var byName = new Dictionary<string, string>();
            foreach (var e in entries)
            {
                string name = e.StartsWith("ollama:") ? DisplayName(e.Substring(7)) : e.ToUpperInvariant();
                if (byName.TryGetValue(name, out var other) && other != e)
                    throw new ArgumentException("dos modelos distintos tendrían el mismo nombre: " + name);
                byName[name] = e;
            }
            if (entries.Count < 2 || entries.Count > 8) throw new ArgumentException("El roster necesita de 2 a 8 entradas.");
            return entries;
        }

        /// <summary>Fresh brains for match i; all Ollama seats share one client (no HTTP timeout: the runner's turn limit governs).</summary>
        public static List<IBrain> Build(IReadOnlyList<string> seats, ulong matchSeed, IReadOnlyList<int> rosterIndex, OllamaClient? client)
        {
            var brains = new List<IBrain>();
            for (int s = 0; s < seats.Count; s++)
            {
                string e = seats[s];
                if (e == "random") brains.Add(new RandomBot(matchSeed * 1000UL + (ulong)rosterIndex[s]));
                else if (e == "simple") brains.Add(new SimpleBot());
                else { string tag = e.Substring(7); brains.Add(new OllamaBrain(client!, tag, DisplayName(tag))); }
            }
            return brains;
        }

        /// <summary>Loads every distinct ollama: model once; false (after printing why) if any fails, so no batch starts.</summary>
        public static async System.Threading.Tasks.Task<bool> PreloadAllAsync(IEnumerable<string> roster, OllamaClient client, System.IO.TextWriter err, CancellationToken ct)
        {
            foreach (var tag in roster.Where(e => e.StartsWith("ollama:")).Select(e => e.Substring(7)).Distinct())
            {
                try { await client.PreloadAsync(tag, ct); }
                catch (Exception ex) when (!(ex is OperationCanceledException && ct.IsCancellationRequested))
                {
                    err.WriteLine("No se pudo cargar el modelo " + tag + ": " + ex.Message);
                    return false;
                }
            }
            return true;
        }

        public static OllamaClient NewClient(string url) =>
            new OllamaClient(new HttpClient { Timeout = Timeout.InfiniteTimeSpan }, new Uri(url));
    }
}
