#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ArenaDecision.Core.Brains;
using ArenaDecision.Core.Game;
using ArenaDecision.Core.Prompt;
using ArenaDecision.Core.Running;
using SQLite;

namespace ArenaDecision.Storage
{
    public sealed class SqliteMatchStore : IMatchStore, IDisposable
    {
        private readonly SQLiteConnection _db;
        private readonly Dictionary<long, int> _seq = new Dictionary<long, int>();

        public SqliteMatchStore(string path)
        {
            _db = new SQLiteConnection(path, SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.FullMutex);
            _db.ExecuteScalar<string>("PRAGMA journal_mode=WAL");
            _db.CreateTable<BatchRow>(); _db.CreateTable<MatchRow>(); _db.CreateTable<SeatRow>();
            _db.CreateTable<TurnRow>(); _db.CreateTable<DecisionRow>(); _db.CreateTable<EventRow>();
            _db.CreateTable<ResultRow>();
        }

        private static string Now() => DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
        private static double Ms(TimeSpan t) => t.TotalMilliseconds;

        public long BeginBatch(string label)
        {
            var r = new BatchRow { Label = label, CreatedAt = Now() };
            _db.Insert(r); return r.Id;
        }

        public long BeginMatch(long batchId, ulong seed, string rulesVersion, IReadOnlyList<string> seatNames, string pointsText)
        {
            var m = new MatchRow { BatchId = batchId, Seed = seed.ToString(CultureInfo.InvariantCulture), RulesVersion = rulesVersion, StartedAt = Now(), PointsConfig = pointsText };
            _db.RunInTransaction(() =>
            {
                _db.Insert(m);
                for (int i = 0; i < seatNames.Count; i++) _db.Insert(new SeatRow { MatchId = m.Id, Seat = i, Name = seatNames[i] });
            });
            _seq[m.Id] = 0;
            return m.Id;
        }

        public long RecordTurn(long matchId, int round, int fighterId, TimeSpan load)
        {
            var t = new TurnRow { MatchId = matchId, Round = round, FighterId = fighterId, LoadMs = Ms(load) };
            _db.Insert(t); return t.Id;
        }

        public void RecordDecision(long turnId, int step, DecisionQuestion q, BrainChoice? c, TimeSpan think, string? error)
        {
            var d = new DecisionRow
            {
                TurnId = turnId, Step = step, QuestionName = q.Name, ThinkMs = Ms(think), Error = error,
                Options = string.Join("\n", q.Options.Select(o => o.Letter + ": " + o.Text)),
            };
            if (c != null)
            {
                d.Letter = c.Letter.ToString();
                d.OptionText = q.Options.FirstOrDefault(o => o.Letter == c.Letter)?.Text;
                d.Probabilities = string.Join(";", c.Probabilities.OrderBy(p => p.Key)
                    .Select(p => p.Key + "=" + p.Value.ToString("R", CultureInfo.InvariantCulture)));
                d.Confidence = c.Confidence;
            }
            _db.Insert(d);
        }

        public void FinishTurn(long turnId, TimeSpan think, bool failed, string? error)
        {
            _db.Execute("UPDATE turns SET think_ms=?, failed=?, error=? WHERE id=?", Ms(think), failed ? 1 : 0, error, turnId);
        }

        public void RecordEvents(long matchId, IReadOnlyList<GameEvent> events)
        {
            _seq.TryGetValue(matchId, out int seq);
            _db.RunInTransaction(() =>
            {
                foreach (var e in events)
                    _db.Insert(new EventRow { MatchId = matchId, Seq = seq++, Round = e.Round, Kind = e.Kind.ToString(), Data = EventLog.Serialize(e) });
            });
            _seq[matchId] = seq;
        }

        public void EndMatch(long matchId, MatchResult r)
        {
            _db.RunInTransaction(() =>
            {
                _db.Execute("UPDATE matches SET ended_at=?, event_hash=? WHERE id=?", Now(), r.EventHash, matchId);
                foreach (var s in r.Seats)
                    _db.Insert(new ResultRow
                    {
                        MatchId = matchId, Seat = s.Seat, Name = s.Name, Points = s.Points, Rank = s.Rank, Alive = s.Alive,
                        Decisions = s.Decisions, Failures = s.Failures, MeanThinkMs = s.MeanThinkMs, MeanChosenProb = s.MeanChosenProb,
                    });
            });
        }

        public IReadOnlyList<ResultRow> Results(long batchId) =>
            _db.Query<ResultRow>(
                "SELECT r.* FROM results r JOIN matches m ON m.id = r.match_id WHERE m.batch_id = ? ORDER BY r.match_id, r.seat", batchId);

        public IReadOnlyList<MatchRow> Matches(long batchId) =>
            _db.Query<MatchRow>("SELECT * FROM matches WHERE batch_id = ? ORDER BY id", batchId);

        public IReadOnlyList<StrategyCountRow> StrategyCounts(long batchId) =>
            _db.Query<StrategyCountRow>(
                "SELECT r.name AS Name, d.letter AS Letter, COUNT(*) AS Count FROM matches m "
                + "JOIN turns t ON t.match_id = m.id JOIN decisions d ON d.turn_id = t.id "
                + "JOIN results r ON r.match_id = m.id AND r.seat = t.fighter_id "
                + "WHERE m.batch_id = ? AND d.question_name = ? AND d.error IS NULL AND d.option_text IS NOT NULL "
                + "GROUP BY r.name, d.letter ORDER BY r.name, d.letter", batchId, StrategyPlan.QuestionName);

        public IReadOnlyList<DiplomacyCountRow> DiplomacyCounts(long batchId) =>
            _db.Query<DiplomacyCountRow>(
                "SELECT r.name AS Name, e.kind AS Kind, COUNT(*) AS Count FROM matches m "
                + "JOIN events e ON e.match_id = m.id JOIN results r ON r.match_id = m.id "
                + "AND e.data LIKE (e.kind || '|' || e.round || '|' || r.seat || '|%') "
                + "WHERE m.batch_id = ? AND e.kind IN (?, ?, ?, ?, ?) GROUP BY r.name, e.kind", batchId,
                nameof(GameEventKind.PactProposed), nameof(GameEventKind.PactAccepted), nameof(GameEventKind.PactRejected),
                nameof(GameEventKind.Betrayal), nameof(GameEventKind.WrathStarted));

        public void Dispose() => _db.Dispose();
    }
}
