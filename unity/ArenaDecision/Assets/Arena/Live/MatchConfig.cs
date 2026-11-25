using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ArenaDecision.Storage;

namespace ArenaDecision.Live
{
    public enum SeatKind { Human, Model, Random, Simple }

    public sealed class SeatChoice
    {
        public SeatKind Kind;
        public string Model; // only meaningful for SeatKind.Model
        public string Character; // CharacterRoster name
    }

    /// <summary>What the launch menu edits; ToRoster() feeds LiveRoster.Parse.</summary>
    public sealed class MatchConfig
    {
        public const int MinPlayers = 2, MaxPlayers = 8;
        public const string PreferredModel = "tev1:4b-nvfp4";

        public List<SeatChoice> Seats = new List<SeatChoice>();
        public ulong Seed = 1;
        public int Rounds = DefaultRounds; // 5-50, the match's round limit (menu «Rondas»)
        public bool ModelsKnowPoints = true;

        public const int MinRounds = PointsSettings.MinRounds, MaxRoundsLimit = PointsSettings.MaxRoundsLimit, DefaultRounds = 15;

        /// <summary>Menu «Rondas» field / `-arenaRounds`: a whole number of 5 to 50.</summary>
        public static bool ParseRounds(string text, out int rounds) =>
            int.TryParse((text ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out rounds) && rounds >= MinRounds && rounds <= MaxRoundsLimit;

        public static bool ShouldSyncRoundsField(string text, int rounds, bool focused) =>
            !focused && (!ParseRounds(text, out var n) || n != rounds);

        public bool TrySetRounds(string text)
        {
            if (!ParseRounds(text, out var n)) return false;
            Rounds = n;
            return true;
        }

        /// <summary>Saved `match.maxRounds` (15 when missing, invalid or unreadable).</summary>
        public static int LoadRounds(string db)
        {
            try { using (var s = new SqliteSettings(db)) return PointsSettings.LoadMaxRounds(s); }
            catch (Exception) { return DefaultRounds; }
        }

        public static void SaveRounds(string db, int rounds)
        {
            var dir = Path.GetDirectoryName(db);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var s = new SqliteSettings(db)) PointsSettings.SaveMaxRounds(s, rounds);
        }

        public static bool LoadModelsKnowPoints(string db)
        {
            try { using (var s = new SqliteSettings(db)) return PointsSettings.LoadModelsKnowPoints(s); }
            catch (Exception) { return true; }
        }

        public static void SaveModelsKnowPoints(string db, bool modelsKnowPoints)
        {
            var dir = Path.GetDirectoryName(db);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using (var s = new SqliteSettings(db)) PointsSettings.SaveModelsKnowPoints(s, modelsKnowPoints);
        }

        /// <summary>Spec defaults: seat 1 human, seat 2 the preferred (else first) decision model, seat 3 simple bot.</summary>
        public static MatchConfig Default(IReadOnlyList<string> models)
        {
            var c = new MatchConfig();
            string m = Pick(models);
            c.Seats.Add(new SeatChoice { Kind = SeatKind.Human });
            c.Seats.Add(m != null ? new SeatChoice { Kind = SeatKind.Model, Model = m } : new SeatChoice { Kind = SeatKind.Simple });
            c.Seats.Add(new SeatChoice { Kind = SeatKind.Simple });
            c.FillCharacters();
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
            FillCharacters();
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
            FillCharacters();
        }

        /// <summary>Give the previous character to the seat that already holds the new one.</summary>
        public void SetCharacter(int seat, string name)
        {
            var choice = Seats[seat];
            if (!CharacterRoster.Order.Any(c => c.Name == name)) throw new ArgumentException("Unknown character.", nameof(name));
            FillCharacters();
            var other = Seats.Find(s => s.Character == name);
            if (other != null) other.Character = choice.Character;
            choice.Character = name;
        }

        internal void FillCharacters()
        {
            var used = new HashSet<string>();
            foreach (var seat in Seats)
                if (!CharacterRoster.Order.Any(c => c.Name == seat.Character) || !used.Add(seat.Character))
                    seat.Character = null;
            if (used.Count == Seats.Count) return;

            var defaults = CharacterRoster.Assign(Seats.Count, Seats.FindIndex(s => s.Kind == SeatKind.Human));
            for (int i = 0; i < Seats.Count; i++)
                if (Seats[i].Character == null && used.Add(defaults[i].Name))
                    Seats[i].Character = defaults[i].Name;

            var available = new Queue<CharacterSpec>(CharacterRoster.Order.Where(c => !used.Contains(c.Name)));
            foreach (var seat in Seats)
                if (seat.Character == null) seat.Character = available.Dequeue().Name;
        }

        /// <summary>Resolve the selections into a snapshot in the same seat order as ToRoster().</summary>
        public CharacterSpec[] ToCharacters()
        {
            FillCharacters();
            return Seats.Select(s => Array.Find(CharacterRoster.Order, c => c.Name == s.Character)).ToArray();
        }

        private static bool ParseSeed(string text, out ulong seed) =>
            ulong.TryParse((text ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out seed);

        public static bool ShouldSyncSeedField(string text, ulong seed, bool focused) =>
            !focused && (!ParseSeed(text, out var n) || n != seed);

        /// <summary>Menu seed field: stores the seed when the text is a non-negative integer; otherwise leaves it untouched.</summary>
        public bool TrySetSeed(string text)
        {
            if (!ParseSeed(text, out var n)) return false;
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
