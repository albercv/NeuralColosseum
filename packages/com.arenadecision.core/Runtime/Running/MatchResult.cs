#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ArenaDecision.Core.Game;

namespace ArenaDecision.Core.Running
{
    public sealed class SeatResult
    {
        public int Seat { get; }
        public string Name { get; }
        public int Points { get; }
        /// <summary>Competition rank, with survivors ahead of eliminated fighters. Rank 1 is reserved for living winners.</summary>
        public int Rank { get; }
        public bool Alive { get; }
        public int Decisions { get; }
        public int Failures { get; }
        public double MeanThinkMs { get; }
        public double MeanChosenProb { get; }

        public SeatResult(int seat, string name, int points, int rank, bool alive, int decisions, int failures,
            double meanThinkMs, double meanChosenProb)
        {
            Seat = seat; Name = name; Points = points; Rank = rank; Alive = alive; Decisions = decisions;
            Failures = failures; MeanThinkMs = meanThinkMs; MeanChosenProb = meanChosenProb;
        }
    }

    public sealed class MatchResult
    {
        public long MatchId { get; }
        public IReadOnlyList<SeatResult> Seats { get; }
        public string EventHash { get; }

        public MatchResult(long matchId, IReadOnlyList<SeatResult> seats, string eventHash)
        {
            MatchId = matchId; Seats = seats; EventHash = eventHash;
        }
    }

    /// <summary>Canonical text form of events; the hash must match across .NET and Unity (Mono).</summary>
    public static class EventLog
    {
        public static string Serialize(GameEvent e)
        {
            var inv = CultureInfo.InvariantCulture;
            return e.Kind + "|" + e.Round.ToString(inv) + "|" + e.ActorId.ToString(inv) + "|"
                + (e.TargetId.HasValue ? e.TargetId.Value.ToString(inv) : "") + "|"
                + (e.From.HasValue ? e.From.Value.Name : "") + "|"
                + (e.To.HasValue ? e.To.Value.Name : "") + "|"
                + (e.Amount.HasValue ? e.Amount.Value.ToString(inv) : "") + "|" + e.Detail;
        }

        public static string Hash(IEnumerable<GameEvent> events)
        {
            var bytes = Encoding.UTF8.GetBytes(string.Join("\n", events.Select(Serialize)));
            using (var sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }
    }
}
