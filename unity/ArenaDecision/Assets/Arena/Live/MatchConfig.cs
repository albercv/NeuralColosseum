using System;
using System.Collections.Generic;
using System.Linq;

namespace ArenaDecision.Live
{
    public enum SeatKind { Human, Model, Random, Simple }

    public sealed class SeatChoice
    {
        public SeatKind Kind;
        public string Model; // only meaningful for SeatKind.Model
    }

    /// <summary>What the launch menu edits; ToRoster() feeds LiveRoster.Parse.</summary>
    public sealed class MatchConfig
    {
        public const int MinPlayers = 2, MaxPlayers = 8;
        public const string PreferredModel = "tev1:4b-nvfp4";

        public List<SeatChoice> Seats = new List<SeatChoice>();
        public ulong Seed = 1;

        /// <summary>Spec defaults: seat 1 human, seat 2 the preferred (else first) decision model, seat 3 simple bot.</summary>
        public static MatchConfig Default(IReadOnlyList<string> models)
        {
            var c = new MatchConfig();
            string m = Pick(models);
            c.Seats.Add(new SeatChoice { Kind = SeatKind.Human });
            c.Seats.Add(m != null ? new SeatChoice { Kind = SeatKind.Model, Model = m } : new SeatChoice { Kind = SeatKind.Simple });
            c.Seats.Add(new SeatChoice { Kind = SeatKind.Simple });
            return c;
        }

        public static string Pick(IReadOnlyList<string> models) =>
            models == null || models.Count == 0 ? null : models.Contains(PreferredModel) ? PreferredModel : models[0];

        /// <summary>One human at most: choosing Human elsewhere turns the previous human into a simple bot. Model gets a default when models are known.</summary>
        public void SetKind(int seat, SeatKind k, IReadOnlyList<string> models = null)
        {
            if (seat < 0 || seat >= Seats.Count) throw new ArgumentOutOfRangeException(nameof(seat));
            if (k == SeatKind.Human)
                for (int i = 0; i < Seats.Count; i++)
                    if (i != seat && Seats[i].Kind == SeatKind.Human) Seats[i].Kind = SeatKind.Simple;
            Seats[seat].Kind = k;
            if (k == SeatKind.Model && models != null && models.Count > 0 && (Seats[seat].Model == null || !models.Contains(Seats[seat].Model)))
                Seats[seat].Model = Pick(models); // missing or stale (uninstalled) model
        }

        /// <summary>Model seats whose model is missing or not installed (and the list did not fail) get the preferred (else first) one; with no models at all they become simple bots. What the dropdown shows is then what the roster uses.</summary>
        public void Normalize(IReadOnlyList<string> models, bool listFailed = false)
        {
            // A failed listing says nothing about what is installed: keep the user's model.
            foreach (var s in Seats.Where(x => x.Kind == SeatKind.Model && (x.Model == null || (!listFailed && !models.Contains(x.Model)))))
            {
                s.Model = Pick(models);
                if (s.Model == null) s.Kind = SeatKind.Simple;
            }
        }

        /// <summary>Clamped to 2–8; new seats are simple bots.</summary>
        public void SetPlayers(int n)
        {
            n = Math.Max(MinPlayers, Math.Min(MaxPlayers, n));
            while (Seats.Count > n) Seats.RemoveAt(Seats.Count - 1);
            while (Seats.Count < n) Seats.Add(new SeatChoice { Kind = SeatKind.Simple });
        }

        /// <summary>Menu seed field: stores the seed when the text is a non-negative integer; otherwise leaves it untouched.</summary>
        public bool TrySetSeed(string text)
        {
            if (!ulong.TryParse((text ?? "").Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)) return false;
            Seed = n;
            return true;
        }

        public bool HasHuman => Seats.Any(s => s.Kind == SeatKind.Human);

        public IEnumerable<string> DistinctModels => Seats.Where(s => s.Kind == SeatKind.Model).Select(s => s.Model).Distinct();

        public string ToRoster() => string.Join(",", Seats.Select(s =>
        {
            switch (s.Kind)
            {
                case SeatKind.Human: return "human";
                case SeatKind.Random: return "random";
                case SeatKind.Simple: return "simple";
                default:
                    if (string.IsNullOrEmpty(s.Model)) throw new InvalidOperationException("Hay un asiento «Modelo IA» sin modelo.");
                    return "ollama:" + s.Model;
            }
        }));
    }
}
