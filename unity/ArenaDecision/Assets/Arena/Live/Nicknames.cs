using System;
using System.Collections.Generic;
using System.Linq;

namespace ArenaDecision.Live
{
    /// <summary>On-screen names for the seats of a match (display only: MatchState, the ficha, SQLite and the CLI keep the canonical names).</summary>
    public static class Nicknames
    {
        /// <summary>One nickname per roster entry, in seat order; repeats become "Flash", "Flash 2", "Flash 3".</summary>
        public static string[] For(IReadOnlyList<string> rosterEntries)
        {
            var seen = new Dictionary<string, int>();
            return rosterEntries.Select(e =>
            {
                string n = One(e);
                seen[n] = seen.TryGetValue(n, out var k) ? k + 1 : 1;
                return seen[n] == 1 ? n : n + " " + seen[n];
            }).ToArray();
        }

        /// <summary>Shown under the nickname on the card: the ollama tag as written, or a Spanish bot label.</summary>
        public static string ModelLabel(string rosterEntry) =>
            rosterEntry.StartsWith("ollama:", StringComparison.Ordinal) ? rosterEntry.Substring(7)
            : rosterEntry == "random" ? "Bot aleatorio" : rosterEntry == "simple" ? "Bot cazador" : "Humano";

        private static string One(string e)
        {
            if (e == "random") return "Azar";
            if (e == "simple") return "Cazador";
            if (e == "human") return "TÚ";
            string tag = e.StartsWith("ollama:", StringComparison.Ordinal) ? e.Substring(7) : e;
            int i = tag.IndexOf(':');
            string family = i < 0 ? tag : tag.Substring(0, i), size = i < 0 ? "" : tag.Substring(i + 1);
            if (family == "pplx-decider-flash") return "Flash";
            if (family == "pplx-decider") return "Pplex";
            if (family == "nimble-v3") return "Nimble";
            if (family == "tev1" && size.StartsWith("4b", StringComparison.Ordinal)) return "Tevo";
            if (family == "tev1" && size.StartsWith("0.8b", StringComparison.Ordinal)) return "Tevito";
            string w = tag.Split('-', ':', '.')[0];
            if (w.Length == 0) w = tag; // tag starting with a separator
            return char.ToUpperInvariant(w[0]) + w.Substring(1);
        }
    }
}
